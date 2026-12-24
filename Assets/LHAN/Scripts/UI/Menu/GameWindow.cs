using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>
    /// A floating window inside the game: drag it by the title bar, close it with the round button on the left. It opens once,
    /// comes to the front when clicked, stays on screen and remembers where it was put. On a Mac it can also be a real, separate
    /// window (<see cref="Separate"/>); that choice is remembered for each window.
    /// </summary>
    public abstract class GameWindow : MonoBehaviour, IPointerDownHandler
    {
        public const float TitleHeight = 40f, Edge = 14f;
        private RectTransform frame;
        private Transform layer;
        private NativeWindow native;
        private bool keepInside;

        protected abstract string Id { get; }
        protected abstract string Title { get; }
        /// <summary>The function key that opens and closes it.</summary>
        public abstract UnityEngine.InputSystem.Key Shortcut { get; }
        /// <summary>It is there to be clicked, so opening it frees the pointer.</summary>
        protected virtual bool NeedsPointer => false;
        protected abstract Vector2 Size { get; }
        /// <summary>Canvas units from the top left.</summary>
        protected abstract Vector2 Home { get; }
        protected abstract void Build(RectTransform content);

        private string Key => "LHAN.Window." + Id + ".v1";
        private RectTransform Area => (RectTransform)transform.parent;

        public string Name => Title;
        public bool IsSeparate => native != null;

        /// <summary>A real macOS window instead of one drawn inside the game.</summary>
        public bool Separate
        {
            get => !keepInside && NativeWindow.Supported && PlayerPrefs.GetInt(Key + ".Separate", 0) == 1;
            set
            {
                if (!NativeWindow.Supported || value == Separate) return;
                PlayerPrefs.SetInt(Key + ".Separate", value ? 1 : 0);
                if (Visible) Settle();
            }
        }

        /// <summary>Canvas units, y down from the top left. Empty while the window is separate.</summary>
        public Rect Bounds => IsSeparate ? default : new Rect(frame.anchoredPosition.x, -frame.anchoredPosition.y, Size.x * frame.localScale.x, Size.y * frame.localScale.y);

        public static T Create<T>(Transform layer) where T : GameWindow
        {
            var go = new GameObject(typeof(T).Name, typeof(RectTransform));
            go.transform.SetParent(layer, false);
            go.SetActive(false);
            var window = go.AddComponent<T>();
            window.layer = layer;
            window.BuildFrame();
            return window;
        }

        private void BuildFrame()
        {
            frame = (RectTransform)transform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0f, 1f);
            frame.sizeDelta = Size;
            var back = UiFactory.Image(frame, "Frame", Size, Vector2.zero, "panel_tooltip", UiTheme.Panel, false, true);
            back.raycastTarget = true;
            var bar = UiFactory.Image(frame, "TitleBar", new Vector2(Size.x - 12f, TitleHeight - 6f), new Vector2(6f, 6f), null, new Color(0.13f, 0.125f, 0.13f, 1f));
            bar.raycastTarget = true;
            bar.gameObject.AddComponent<DragSurface>().Dragged = delta => MoveTo(frame.anchoredPosition + delta, true);
            UiFactory.Image(frame, "TitleLine", new Vector2(Size.x - 12f, 2f), new Vector2(6f, TitleHeight), null, new Color(0.62f, 0.47f, 0.22f, 1f));
            var title = UiFactory.Text(bar.transform, "Title", Title, new Vector2(Size.x - 120f, 30f), Vector2.zero, 20, UiTheme.Gold, TextAlignmentOptions.Center, true);
            title.font = UiTheme.TitleFont;
            var close = UiFactory.Image(bar.transform, "Close", new Vector2(18f, 18f), new Vector2(10f, 8f), "disc", UiTheme.Hp);
            close.raycastTarget = true;
            var button = close.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.75f, 0.7f);
            colors.normalColor = colors.selectedColor = new Color(0.85f, 0.85f, 0.85f);
            button.colors = colors;
            button.onClick.AddListener(Hide);
            if (NativeWindow.Supported)
            {
                var pop = UiFactory.Image(bar.transform, "PopOut", new Vector2(84f, 26f), new Vector2(Size.x - 12f - 90f, 4f), null, new Color(0.25f, 0.215f, 0.16f, 1f));
                pop.raycastTarget = true;
                UiFactory.Text(pop.transform, "Label", "Separate", new Vector2(84f, 24f), Vector2.zero, 16, UiTheme.Ink, TextAlignmentOptions.Center, true);
                var popButton = pop.gameObject.AddComponent<Button>();
                popButton.navigation = new Navigation { mode = Navigation.Mode.None };
                popButton.onClick.AddListener(() => Separate = true);
            }
            Build(UiFactory.Rect(frame, "Content", new Vector2(Size.x - Edge * 2f, Size.y - TitleHeight - Edge * 2f), new Vector2(Edge, TitleHeight + Edge)));
        }

        public bool Visible => gameObject.activeSelf;

        public void Show()
        {
            gameObject.SetActive(true);
            if (NeedsPointer && !HowToPlay.Running) LHAN.Core.MouseLook.Release();
            Settle();
        }

        /// <summary>Puts the open window where the player wants it: in the game or on the desktop.</summary>
        private void Settle()
        {
            if (Separate)
            {
                if (native == null) native = NativeWindow.Open(this, frame, Title, new Vector2(Size.x, Size.y - TitleHeight), TitleHeight, Key);
                if (native != null) { native.Front(); return; }
                Toasts.Show("macOS did not open a separate window.");
            }
            Undock();
            frame.localScale = Vector3.one;
            transform.SetAsLastSibling();
            string saved = PlayerPrefs.GetString(Key, string.Empty);
            var at = Home;
            var parts = saved.Split(',');
            if (parts.Length == 2 && int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int y)) at = new Vector2(x, y);
            MoveTo(new Vector2(at.x, -at.y), false);
        }

        /// <summary>Shows it inside the game at a place and size of the caller's choice, until <see cref="EndShowAt"/>. Nothing remembered changes.</summary>
        public void ShowAt(Vector2 at, float scale)
        {
            keepInside = true;
            Show();
            frame.localScale = new Vector3(scale, scale, 1f);
            frame.anchoredPosition = new Vector2(at.x, -at.y);
        }

        public void EndShowAt(bool stayOpen)
        {
            keepInside = false;
            Hide();
            if (stayOpen) Show();
        }

        private void Undock()
        {
            if (native == null) return;
            native.Close();
            native = null;
            frame.SetParent(layer, false);
            frame.localScale = Vector3.one;
            frame.localRotation = Quaternion.identity;
            frame.localPosition = Vector3.zero;
        }

        public void Hide()
        {
            bool wasOpen = Visible;
            Undock();
            gameObject.SetActive(false);
            if (wasOpen && NeedsPointer) LHAN.Core.MouseLook.Catch(); // back to the game
        }
        public void Toggle() { if (Visible) Hide(); else Show(); }

        public void ResetPosition()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.DeleteKey(Key + ".Desktop");
            if (IsSeparate) { Undock(); Settle(); return; }
            MoveTo(new Vector2(Home.x, -Home.y), false);
        }

        public void OnPointerDown(PointerEventData eventData) => transform.SetAsLastSibling();

        private void MoveTo(Vector2 position, bool remember)
        {
            Canvas.ForceUpdateCanvases();
            var area = Area.rect.size;
            position.x = Mathf.Round(Mathf.Clamp(position.x, 0f, Mathf.Max(0f, area.x - Size.x)));
            position.y = Mathf.Round(Mathf.Clamp(position.y, Mathf.Min(-GameMenuBar.Height, Size.y - area.y), -GameMenuBar.Height));
            frame.anchoredPosition = position;
            if (remember) PlayerPrefs.SetString(Key, (int)position.x + "," + (int)-position.y);
        }

        /// <summary>A button that never keeps the focus, so Enter and Space stay with the game.</summary>
        protected static Button MakeButton(Transform parent, string name, string label, Vector2 size, Vector2 at, int fontSize, Action click)
        {
            var button = UiFactory.Button(parent, name, label, size, at, fontSize, false);
            button.onClick.AddListener(() =>
            {
                EventSystem.current?.SetSelectedGameObject(null);
                click();
            });
            return button;
        }
    }

    /// <summary>Reports left-button drags in canvas units, and the wheel.</summary>
    public sealed class DragSurface : MonoBehaviour, IPointerDownHandler, IDragHandler, IInitializePotentialDragHandler, IScrollHandler
    {
        public Action<Vector2> Dragged;
        public Action<float> Scrolled;
        public Action DoubleClicked;

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

        public void OnPointerDown(PointerEventData e)
        {
            ExecuteEvents.ExecuteHierarchy<IPointerDownHandler>(transform.parent.gameObject, e, ExecuteEvents.pointerDownHandler);
            if (e.button == PointerEventData.InputButton.Left && e.clickCount == 2) DoubleClicked?.Invoke();
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            // Not cached: a window changes canvas when it moves between the game and the desktop.
            Dragged?.Invoke(e.delta / GetComponentInParent<Canvas>().rootCanvas.scaleFactor);
        }

        public void OnScroll(PointerEventData e) => Scrolled?.Invoke(e.scrollDelta.y);
    }

    /// <summary>A bar whose value follows the pointer from the first press, 0 to 1 from left to right.</summary>
    public sealed class SlideSurface : MonoBehaviour, IPointerDownHandler, IDragHandler, IInitializePotentialDragHandler
    {
        public Action<float> Changed;

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnPointerDown(PointerEventData e) => Slide(e);
        public void OnDrag(PointerEventData e) => Slide(e);

        private void Slide(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            var rect = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, GetComponentInParent<Canvas>().rootCanvas.worldCamera, out var at))
                Changed?.Invoke(Mathf.InverseLerp(rect.rect.xMin + 8f, rect.rect.xMax - 8f, at.x));
        }
    }
}
