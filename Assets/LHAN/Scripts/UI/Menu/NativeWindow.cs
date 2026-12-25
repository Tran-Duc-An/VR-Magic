using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>
    /// Shows a <see cref="GameWindow"/> in a real macOS window. Its own camera draws the window into a texture, the plugin
    /// (Native~/MacWindows) shows the pixels, and mouse events come back the same way. The keyboard stays with the game.
    /// </summary>
    public sealed class NativeWindow : MonoBehaviour
    {
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX && !UNITY_EDITOR
        private const string Lib = "LHANWindows";
        [DllImport(Lib)] private static extern int lw_open(string title, float width, float height, float x, float y, int hasPosition);
        [DllImport(Lib)] private static extern void lw_close(int window);
        [DllImport(Lib)] private static extern void lw_close_all();
        [DllImport(Lib)] private static extern void lw_front(int window);
        [DllImport(Lib)] private static extern int lw_info(int window, [Out] float[] out5);
        [DllImport(Lib)] private static extern int lw_poll(int window, out Event e);
        [DllImport(Lib)] private static extern unsafe void lw_image(int window, void* rgba, int width, int height);
        public static bool Supported => !Application.isBatchMode;
#else
        private static int lw_open(string title, float width, float height, float x, float y, int hasPosition) => 0;
        private static void lw_close(int window) { }
        private static void lw_close_all() { }
        private static void lw_front(int window) { }
        private static int lw_info(int window, float[] out5) => 0;
        private static int lw_poll(int window, out Event e) { e = default; return 0; }
        private static unsafe void lw_image(int window, void* rgba, int width, int height) { }
        public static bool Supported => false;
#endif
        [StructLayout(LayoutKind.Sequential)]
        private struct Event { public Kind Kind; public float X, Y, DX, DY; public int Clicks; }
        private enum Kind { None, Move, Down, Up, Drag, Scroll, Exit, Close, Dock }

        private const float PointsPerUnit = 0.9f, FramesPerSecond = 30f;
        private static int opened;

        private readonly float[] info = new float[5];
        private readonly List<Graphic> graphics = new List<Graphic>();
        private GameWindow owner;
        private RectTransform frame;
        private Canvas canvas;
        private CanvasScaler scaler;
        private Camera view;
        private RenderTexture texture;
        private Vector2 size, last;
        private string key;
        private int id;
        private bool reading;
        private byte[] pixels;
        private float nextRead;
        private PointerEventData press;
        private GameObject hover;

        /// <summary>Windows from a run that ended without cleaning up.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CloseLeftovers()
        {
            if (!Supported) return;
            try { lw_close_all(); } catch (DllNotFoundException) { }
        }

        public static NativeWindow Open(GameWindow owner, RectTransform frame, string title, Vector2 size, float titleHeight, string key)
        {
            var parts = PlayerPrefs.GetString(key + ".Desktop", string.Empty).Split(',');
            int x = 0, y = 0, width = 0;
            bool saved = parts.Length == 3 && int.TryParse(parts[0], out x) && int.TryParse(parts[1], out y) && int.TryParse(parts[2], out width) && width > 100;
            float scale = saved ? width / size.x : PointsPerUnit;
            int id;
            try { id = lw_open(title, size.x * scale, size.y * scale, x, y, saved ? 1 : 0); }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
            {
                Debug.LogWarning("[LHAN] Separate windows need Assets/LHAN/Plugins/macOS/LHANWindows.bundle: " + e.Message);
                return null;
            }
            if (id == 0) return null;
            var go = new GameObject("NativeWindow " + title);
            DontDestroyOnLoad(go);
            go.transform.position = new Vector3(0f, -800f - 40f * (opened++ % 10), 0f);
            var window = go.AddComponent<NativeWindow>();
            window.owner = owner;
            window.frame = frame;
            window.size = size;
            window.key = key;
            window.id = id;
            window.view = go.AddComponent<Camera>();
            window.view.orthographic = true;
            window.view.clearFlags = CameraClearFlags.SolidColor;
            window.view.backgroundColor = Color.black;
            window.view.nearClipPlane = 0.1f;
            window.view.farClipPlane = 3f;
            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)); // no raycaster: the game's own pointer must not reach it
            canvasObject.transform.SetParent(go.transform, false);
            window.canvas = canvasObject.GetComponent<Canvas>();
            window.canvas.renderMode = RenderMode.ScreenSpaceCamera;
            window.canvas.worldCamera = window.view;
            window.canvas.planeDistance = 1f;
            window.scaler = canvasObject.GetComponent<CanvasScaler>();
            window.Resize();
            frame.SetParent(canvasObject.transform, false);
            frame.localScale = Vector3.one;
            frame.localRotation = Quaternion.identity;
            frame.localPosition = Vector3.zero;
            frame.anchoredPosition = new Vector2(0f, titleHeight + 2f); // macOS draws the title bar, so ours stays above the edge
            return window;
        }

        public void Front() => lw_front(id);

        public void Close()
        {
            if (id == 0) return;
            if (lw_info(id, info) == 1) PlayerPrefs.SetString(key + ".Desktop", (int)info[3] + "," + (int)info[4] + "," + Mathf.RoundToInt(info[0]));
            lw_close(id);
            id = 0;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (id != 0) lw_close(id);
            id = 0;
            if (view != null) view.targetTexture = null;
            if (texture != null) { texture.Release(); Destroy(texture); }
        }

        /// <summary>Draws at the window's own pixel size, so text stays sharp at every size and on Retina screens.</summary>
        private void Resize()
        {
            if (lw_info(id, info) == 0) return;
            int width = Mathf.Clamp(Mathf.RoundToInt(info[0] * info[2]), 64, 4096), height = Mathf.Clamp(Mathf.RoundToInt(info[1] * info[2]), 64, 4096);
            if (texture != null && texture.width == width && texture.height == height) return;
            var old = texture;
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "NativeWindow" };
            view.targetTexture = texture;
            scaler.scaleFactor = width / size.x;
            if (old != null) { old.Release(); Destroy(old); }
        }

        private void Update()
        {
            Resize();
            while (id != 0 && lw_poll(id, out var e) == 1) Handle(e);
        }

        private void LateUpdate()
        {
            if (id == 0 || reading || Time.unscaledTime < nextRead) return;
            nextRead = Time.unscaledTime + 1f / FramesPerSecond;
            reading = true;
            int width = texture.width, height = texture.height;
            AsyncGPUReadback.Request(texture, 0, TextureFormat.RGBA32, request =>
            {
                reading = false;
                if (this == null || id == 0 || request.hasError) return;
                int stride = width * 4;
                if (pixels == null || pixels.Length != stride * height) pixels = new byte[stride * height];
                unsafe
                {
                    // Unity's first row is the bottom one, macOS wants the top one.
                    byte* source = (byte*)request.GetData<byte>().GetUnsafeReadOnlyPtr();
                    fixed (byte* flipped = pixels)
                    {
                        for (int row = 0; row < height; row++) UnsafeUtility.MemCpy(flipped + (long)row * stride, source + (long)(height - 1 - row) * stride, stride);
                        lw_image(id, flipped, width, height);
                    }
                }
            });
        }

        private void Handle(Event e)
        {
            if (e.Kind == Kind.Close) { owner.Hide(); return; }
            if (e.Kind == Kind.Dock) { owner.Separate = false; return; }
            var at = new Vector2(e.X * texture.width, e.Y * texture.height);
            var data = press ?? new PointerEventData(EventSystem.current);
            data.position = at;
            data.delta = at - last;
            data.button = PointerEventData.InputButton.Left;
            last = at;
            var target = e.Kind == Kind.Exit ? null : Hit(at);
            if (press == null) Hover(target, data);
            switch (e.Kind)
            {
                case Kind.Down:
                    press = data;
                    data.pressPosition = at;
                    data.clickCount = e.Clicks;
                    if (target == null) break;
                    data.pointerPress = ExecuteEvents.ExecuteHierarchy(target, data, ExecuteEvents.pointerDownHandler);
                    data.pointerDrag = ExecuteEvents.GetEventHandler<IDragHandler>(target);
                    data.rawPointerPress = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
                    break;
                case Kind.Drag:
                    if (press != null && data.pointerDrag != null) ExecuteEvents.Execute(data.pointerDrag, data, ExecuteEvents.dragHandler);
                    break;
                case Kind.Up:
                    if (press == null) break;
                    press = null;
                    if (data.pointerPress != null) ExecuteEvents.Execute(data.pointerPress, data, ExecuteEvents.pointerUpHandler);
                    var click = target != null ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(target) : null;
                    if (click != null && click == data.rawPointerPress) ExecuteEvents.Execute(click, data, ExecuteEvents.pointerClickHandler);
                    break;
                case Kind.Scroll:
                    data.scrollDelta = new Vector2(e.DX, e.DY);
                    if (target != null) ExecuteEvents.ExecuteHierarchy(target, data, ExecuteEvents.scrollHandler);
                    break;
            }
        }

        private void Hover(GameObject target, PointerEventData data)
        {
            var next = target != null ? ExecuteEvents.GetEventHandler<IPointerEnterHandler>(target) : null;
            if (next == hover) return;
            if (hover != null) ExecuteEvents.Execute(hover, data, ExecuteEvents.pointerExitHandler);
            hover = next;
            if (hover != null) ExecuteEvents.Execute(hover, data, ExecuteEvents.pointerEnterHandler);
        }

        /// <summary>The topmost clickable graphic under a pixel of the texture.</summary>
        private GameObject Hit(Vector2 at)
        {
            Graphic best = null;
            frame.GetComponentsInChildren(false, graphics);
            foreach (var graphic in graphics)
                if (graphic.raycastTarget && graphic.isActiveAndEnabled && (best == null || graphic.depth > best.depth) &&
                    RectTransformUtility.RectangleContainsScreenPoint(graphic.rectTransform, at, view)) best = graphic;
            return best != null ? best.gameObject : null;
        }
    }
}
