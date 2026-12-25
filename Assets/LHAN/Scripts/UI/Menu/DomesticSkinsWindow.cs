using System.Collections.Generic;
using System.Linq;
using LHAN.Combat;
using LHAN.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>
    /// Window ▸ Domestic Skins: the Vietnamese soldiers, one page each. Arrows and dots turn the page, a left drag turns the
    /// character, the wheel zooms and a double click faces it forward again.
    /// </summary>
    public sealed class DomesticSkinsWindow : GameWindow
    {
        private const float StageWidth = 552f, StageHeight = 520f, DegreesPerUnit = 0.6f;
        private SkinStage stage;
        private RawImage view;
        private List<SkinDef> skins = new List<SkinDef>();
        private readonly List<Image> dots = new List<Image>();
        private Transform dotRow;
        private TMP_Text title, era, wearLabel;
        private Button previous, next, wear;
        private int page = -1;

        protected override string Id => "DomesticSkins";
        protected override string Title => "Domestic Skins";
        public override UnityEngine.InputSystem.Key Shortcut => UnityEngine.InputSystem.Key.F4;
        protected override bool NeedsPointer => true;
        protected override Vector2 Size => new Vector2(StageWidth + Edge * 2f, TitleHeight + Edge * 2f + StageHeight + 208f);
        protected override Vector2 Home => new Vector2(1300f, 120f);

        public int Page => page;
        public int PageCount => skins.Count;
        public float Yaw => stage != null ? stage.Yaw(page) : 0f;

        public static List<SkinDef> Domestic(IEnumerable<SkinDef> all) => all.Where(s => s != null && s.IsDomestic).OrderBy(s => s.order).ToList();

        protected override void Build(RectTransform content)
        {
            var well = UiFactory.Rect(content, "Stage", new Vector2(StageWidth, StageHeight), Vector2.zero);
            view = well.gameObject.AddComponent<RawImage>();
            var drag = well.gameObject.AddComponent<DragSurface>();
            drag.Dragged = delta => stage?.Turn(page, -delta.x * DegreesPerUnit);
            drag.Scrolled = amount => stage?.Zoom(amount);
            drag.DoubleClicked = () => stage?.Face(page);
            previous = Arrow(content, "Previous", "glyph_arrow_left", 8f, -1);
            next = Arrow(content, "Next", "glyph_arrow_right", StageWidth - 60f, 1);
            UiFactory.Text(content, "Hint", "Drag to turn  ·  Scroll to zoom  ·  Double-click to face front", new Vector2(StageWidth, 24f),
                new Vector2(0f, StageHeight + 4f), 17, UiTheme.Muted, TextAlignmentOptions.Center);
            title = UiFactory.Text(content, "Name", "", new Vector2(StageWidth, 44f), new Vector2(0f, StageHeight + 30f), 32, UiTheme.Gold, TextAlignmentOptions.Center);
            title.font = UiTheme.TitleFont;
            era = UiFactory.Text(content, "Era", "", new Vector2(StageWidth, 30f), new Vector2(0f, StageHeight + 78f), 21, UiTheme.Ink, TextAlignmentOptions.Center);
            dotRow = UiFactory.Rect(content, "Dots", new Vector2(StageWidth, 20f), new Vector2(0f, StageHeight + 116f));
            wear = MakeButton(content, "Wear", "Wear This Skin", new Vector2(280f, 56f), new Vector2((StageWidth - 280f) * 0.5f, StageHeight + 146f), 22, Wear);
            wearLabel = wear.GetComponentInChildren<TMP_Text>();
        }

        private Button Arrow(Transform parent, string name, string sprite, float x, int step)
        {
            var button = MakeButton(parent, name, "", new Vector2(52f, 52f), new Vector2(x, (StageHeight - 52f) * 0.5f), 20, () => Go(page + step));
            button.GetComponent<Image>().sprite = UiTheme.Sprite("btn_square_normal");
            button.transition = Selectable.Transition.ColorTint;
            UiFactory.Image(button.transform, "Glyph", new Vector2(26f, 26f), Vector2.zero, sprite, null, true);
            return button;
        }

        private void OnEnable()
        {
            var run = RunManager.Instance;
            if (run == null || view == null) return;
            skins = Domestic(run.Loadout.Skins);
            stage = SkinStage.Create(skins, (int)(StageWidth * 2f), (int)(StageHeight * 2f));
            view.texture = stage.Texture;
            foreach (var dot in dots) Destroy(dot.gameObject);
            dots.Clear();
            for (int i = 0; i < skins.Count; i++)
            {
                int index = i;
                var dot = UiFactory.Image(dotRow, "Dot" + i, new Vector2(14f, 14f), new Vector2(StageWidth * 0.5f + (i - (skins.Count - 1) * 0.5f) * Mathf.Min(28f, (StageWidth - 14f) / skins.Count) - 7f, 3f), "disc", UiTheme.Muted);
                dot.raycastTarget = true;
                var button = dot.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => Go(index));
                dots.Add(dot);
            }
            page = -1;
            Go(Mathf.Max(0, skins.IndexOf(run.Loadout.Skin)));
            stage.Snap();
        }

        private void OnDisable()
        {
            if (stage != null) Destroy(stage.gameObject);
            stage = null;
        }

        public void Go(int index)
        {
            if (skins.Count == 0) return;
            index = Mathf.Clamp(index, 0, skins.Count - 1);
            if (index == page) return;
            page = index;
            stage.Focus(page);
            var skin = skins[page];
            title.text = skin.displayName;
            era.text = skin.era + (skin.firstPass ? "  ·  first pass" : "");
            previous.interactable = page > 0;
            next.interactable = page < skins.Count - 1;
            for (int i = 0; i < dots.Count; i++) dots[i].color = i == page ? UiTheme.Gold : new Color(0.4f, 0.37f, 0.33f, 1f);
        }

        private void Wear() => RunManager.Instance?.WearSkin(skins[page]);

        private void Update()
        {
            var run = RunManager.Instance;
            if (run == null || page < 0) return;
            bool worn = run.Loadout.Skin == skins[page], can = run.CanChangeSkin;
            wear.interactable = can && !worn;
            string text = worn ? "Wearing" : can ? "Wear This Skin" : "Change in the Hub";
            if (wearLabel.text != text) wearLabel.text = text;
        }
    }

    /// <summary>The row of characters the window looks at: far below the level, with its own camera and lights.</summary>
    public sealed class SkinStage : MonoBehaviour
    {
        private const float Spacing = 1.25f, SlideSeconds = 0.22f;
        private readonly List<Transform> models = new List<Transform>();
        private float[] yaws;
        private List<SkinDef> skins;
        private Camera view;
        private float position, from, target, slide = 1f, distance = 3.7f;

        public RenderTexture Texture { get; private set; }
        public float Yaw(int index) => index >= 0 && index < yaws.Length ? yaws[index] : 0f;

        public static SkinStage Create(List<SkinDef> skins, int width, int height)
        {
            var root = new GameObject("DomesticSkinStage");
            DontDestroyOnLoad(root);
            root.transform.position = new Vector3(0f, -400f, 0f);
            var stage = root.AddComponent<SkinStage>();
            stage.yaws = new float[skins.Count];
            stage.skins = skins;
            for (int i = 0; i < skins.Count; i++) stage.models.Add(stage.Stand(skins[i], i));
            stage.Texture = new RenderTexture(width, height, 24) { antiAliasing = 4, name = "DomesticSkins" };
            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(root.transform, false);
            stage.view = cameraObject.AddComponent<Camera>();
            stage.view.targetTexture = stage.Texture;
            stage.view.clearFlags = CameraClearFlags.SolidColor;
            stage.view.backgroundColor = new Color(0.055f, 0.05f, 0.055f, 1f);
            stage.view.fieldOfView = 34f;
            stage.view.nearClipPlane = 0.1f;
            stage.view.farClipPlane = 12f;
            stage.Lamp(cameraObject.transform, new Vector3(-1.6f, 1.4f, 0.6f), new Color(1f, 0.93f, 0.82f), 9f);
            stage.Lamp(cameraObject.transform, new Vector3(1.9f, 0.6f, 1f), new Color(0.62f, 0.74f, 1f), 4f);
            stage.Lamp(cameraObject.transform, new Vector3(0.8f, 1.6f, 5.6f), new Color(1f, 0.72f, 0.4f), 7f);
            stage.Aim();
            return stage;
        }

        private Transform Stand(SkinDef skin, int index)
        {
            var pivot = new GameObject(skin.id).transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = new Vector3(index * Spacing, 0f, 0f);
            pivot.localRotation = Facing(0f);
            return pivot;
        }

        /// <summary>Only the page in view and its neighbours are there; the rest are made when needed and switched off after.</summary>
        private void ShowAround(int index)
        {
            for (int i = 0; i < models.Count; i++)
            {
                bool near = Mathf.Abs(i - index) <= 1;
                if (models[i].gameObject.activeSelf != near) models[i].gameObject.SetActive(near);
                if (near && models[i].childCount == 0) Dress(models[i], skins[i], i); // after: a hidden Animator has no states
            }
        }

        private static void Dress(Transform pivot, SkinDef skin, int index)
        {
            if (skin.modelPrefab == null) return;
            var model = Instantiate(skin.modelPrefab, pivot, false);
            foreach (var body in model.GetComponentsInChildren<Collider>()) body.enabled = false;
            var animator = model.GetComponentInChildren<Animator>();
            if (animator == null) return;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime; // the ability screen stops game time
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            if (animator.HasState(0, Animator.StringToHash("Relaxed"))) animator.Play("Relaxed", 0, index * 0.17f);
        }

        /// <summary>Models look along +Z and the camera stands on the -Z side.</summary>
        private static Quaternion Facing(float yaw) => Quaternion.Euler(0f, 180f + yaw, 0f);

        private void Lamp(Transform parent, Vector3 at, Color color, float intensity)
        {
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = at;
            lamp.type = LightType.Point;
            lamp.range = 9f;
            lamp.color = color;
            lamp.intensity = intensity;
        }

        public void Focus(int index)
        {
            ShowAround(index);
            from = position;
            target = index * Spacing;
            slide = 0f;
            for (int i = 0; i < models.Count; i++) if (i != index) Face(i);
        }

        public void Snap() { slide = 1f; position = target; Aim(); }

        public void Turn(int index, float degrees)
        {
            if (index < 0 || index >= models.Count) return;
            yaws[index] = Mathf.Repeat(yaws[index] + degrees + 180f, 360f) - 180f;
            models[index].localRotation = Facing(yaws[index]);
        }

        public void Face(int index)
        {
            if (index < 0 || index >= models.Count) return;
            yaws[index] = 0f;
            models[index].localRotation = Facing(0f);
        }

        public void Zoom(float amount)
        {
            distance = Mathf.Clamp(distance - Mathf.Clamp(amount, -1f, 1f) * 0.15f, 1.6f, 4.4f);
            Aim();
        }

        private void Update()
        {
            if (slide >= 1f) return;
            slide = Mathf.Min(1f, slide + Time.unscaledDeltaTime / SlideSeconds);
            position = Mathf.Lerp(from, target, 1f - (1f - slide) * (1f - slide));
            Aim();
        }

        /// <summary>Closer in, the camera rises from the waist to the face.</summary>
        private void Aim()
        {
            float height = Mathf.Lerp(1.45f, 0.95f, Mathf.InverseLerp(1.6f, 3.7f, distance));
            view.transform.localPosition = new Vector3(position, height, -distance);
        }

        private void OnDestroy()
        {
            if (view != null) view.targetTexture = null;
            if (Texture != null) { Texture.Release(); Destroy(Texture); }
        }
    }
}
