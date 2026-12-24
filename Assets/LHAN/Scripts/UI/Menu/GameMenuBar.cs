using System;
using System.Collections.Generic;
using LHAN.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>
    /// GDD §6.8: a Mac menu bar in the game's iron and brass. Click or press-drag-release to choose, slide between open menus,
    /// arrows, Enter and Esc work, F2 opens it. On menu screens it is always there; during play it hides like Firefox in full
    /// screen and comes back when the pointer rests on the top edge. Play stands still while a menu or alert is open.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class GameMenuBar : MonoBehaviour
    {
        public const float Height = 36f;
        private const float RowHeight = 32f, LineHeight = 14f, Pad = 12f, RevealDelay = 0.25f, FlashSeconds = 0.09f, SubDelay = 0.12f;
        private const string PinKey = "LHAN.MenuBarPinned.v1";
        private static readonly Color BarColor = new Color(0.075f, 0.07f, 0.075f, 0.97f), Brass = new Color(0.62f, 0.47f, 0.22f, 1f),
            Selected = new Color(0.86f, 0.68f, 0.34f, 1f);

        public static GameMenuBar Instance { get; private set; }

        private sealed class RowView { public Rect Rect; public Image Back; public GameMenuItem Item; public readonly List<Graphic> Ink = new List<Graphic>(); }

        private Canvas canvas;
        private RectTransform bar, dropdown, submenu;
        private Image catcher;
        private RowView[] titles;
        private readonly List<RowView> rows = new List<RowView>(), subRows = new List<RowView>();
        private Rect dropRect, subRect;
        private MenuModel model;
        private GameAlert alert;
        private GameWindow[] windows;
        private int shownMenu = -1, shownSub = -1, hoverRow = -1;
        private float offset, topSince = -1f, pressedAt, hoverSince, flashUntil = -1f;
        private bool pressing, frozen, capturing, revealed;
        private Vector2 lastPointer;
        private GameMenuItem flashing;
        private Action afterClose;

        public MenuModel Model => model;
        public GameAlert Alert => alert;
        public GameWindow[] Windows => windows;
        public bool Shown => offset > -Height + 0.5f;
        public T Window<T>() where T : GameWindow => Array.Find(windows, w => w is T) as T;
        public bool Pinned
        {
            get => PlayerPrefs.GetInt(PinKey, 0) == 1;
            set => PlayerPrefs.SetInt(PinKey, value ? 1 : 0);
        }

        /// <summary>Called by the Boot service, so the bar survives scene changes.</summary>
        public static void Create(Transform parent)
        {
            if (Instance != null) return;
            var go = new GameObject("MenuBar");
            go.transform.SetParent(parent, false);
            Instance = go.AddComponent<GameMenuBar>();
        }

        private void Awake()
        {
            Instance = this;
            var windowLayer = UiFactory.CanvasLayer(transform, "Windows", 80).transform;
            windows = new GameWindow[]
            {
                GameWindow.Create<KeyboardWindow>(windowLayer), GameWindow.Create<DomesticSkinsWindow>(windowLayer),
                GameWindow.Create<WebcamWindow>(windowLayer), GameWindow.Create<CrankWindow>(windowLayer), GameWindow.Create<HandPoseWindow>(windowLayer),
                GameWindow.Create<HeadPoseWindow>(windowLayer), GameWindow.Create<EyePoseWindow>(windowLayer)
            };
            var layer = UiFactory.CanvasLayer(transform, "Bar", 90);
            canvas = layer.GetComponent<Canvas>();
            catcher = UiFactory.Image(layer.transform, "Catcher", Vector2.zero, Vector2.zero, null, Color.clear);
            catcher.rectTransform.anchorMin = Vector2.zero;
            catcher.rectTransform.anchorMax = Vector2.one;
            catcher.rectTransform.offsetMin = catcher.rectTransform.offsetMax = Vector2.zero;
            catcher.raycastTarget = true;
            catcher.gameObject.SetActive(false);
            model = new MenuModel(GameMenus.Build(this));
            BuildBar(layer.transform);
            alert = GameAlert.Create(layer.transform);
        }

        private TMP_Text hint;

        private void OnDestroy()
        {
            if (Instance != this) return;
            MouseLook.Tick(false, false);
            Unfreeze();
            UiInputGate.Set(false, false);
            Instance = null;
        }

        /// <summary>Runs once menus and alerts are gone and time runs again.</summary>
        public static void AfterClose(Action action) { if (Instance != null) Instance.afterClose = action; else action?.Invoke(); }

        private void BuildBar(Transform layer)
        {
            var back = UiFactory.Image(layer, "Bar", new Vector2(0f, Height), Vector2.zero, null, BarColor);
            back.raycastTarget = true;
            bar = back.rectTransform;
            bar.anchorMax = Vector2.one;
            bar.sizeDelta = new Vector2(0f, Height);
            var line = UiFactory.Image(bar, "Line", Vector2.zero, Vector2.zero, null, Brass).rectTransform;
            line.anchorMin = Vector2.zero;
            line.anchorMax = new Vector2(1f, 0f);
            line.offsetMin = Vector2.zero;
            line.offsetMax = new Vector2(0f, 2f);
            hint = Label(bar, "", 17, UiTheme.Muted, TextAlignmentOptions.MidlineRight);
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = hint.rectTransform.pivot = Vector2.one;
            hint.rectTransform.anchoredPosition = new Vector2(-16f, 0f);
            hint.rectTransform.sizeDelta = new Vector2(620f, Height - 2f);
            titles = new RowView[model.Menus.Count];
            float x = 14f;
            for (int i = 0; i < titles.Length; i++)
            {
                var view = new RowView { Item = model.Menus[i] };
                var text = Label(bar, view.Item.Text, 20, i == 0 ? UiTheme.Gold : UiTheme.Ink);
                if (i == 0) text.font = UiTheme.TitleFont;
                float width = Mathf.Ceil(text.GetPreferredValues(view.Item.Text).x) + 28f;
                view.Rect = new Rect(x, 0f, width, Height - 2f);
                view.Back = UiFactory.Image(bar, "Back" + i, view.Rect.size, view.Rect.position, null, Selected);
                view.Back.enabled = false;
                Put(text, new Rect(x + 14f, 0f, width - 14f, Height - 2f));
                text.transform.SetAsLastSibling();
                view.Ink.Add(text);
                titles[i] = view;
                x += width;
            }
            offset = 0f;
        }

        private static TMP_Text Label(Transform parent, string value, int size, Color color, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
            => UiFactory.Text(parent, "Label", value, new Vector2(10f, 10f), Vector2.zero, size, color, align);

        private static void Put(Component item, Rect rect)
        {
            var t = (RectTransform)item.transform;
            t.anchoredPosition = new Vector2(rect.x, -rect.y);
            t.sizeDelta = rect.size;
        }

        private Vector2 Area => canvas.pixelRect.size / canvas.scaleFactor;

        /// <summary>Canvas units, y down from the top left, like the rects here.</summary>
        private Vector2 Pointer(Mouse mouse)
        {
            var p = mouse.position.ReadValue() / canvas.scaleFactor;
            return new Vector2(p.x, Area.y - p.y);
        }

        private static bool InPlay
        {
            get
            {
                var run = RunManager.Instance;
                return run != null && (run.State == RunState.FloorPlay || run.State == RunState.RoomCombat ||
                    run.State == RunState.BossIntro || run.State == RunState.BossFight);
            }
        }

        private static bool Walking => InPlay || RunManager.Instance != null && RunManager.Instance.State == RunState.Hub;

        private void Update()
        {
            var mouse = Mouse.current;
            // A caught pointer is nowhere: it must not touch windows or bring the bar down.
            var pointer = mouse != null && !MouseLook.Captured ? Pointer(mouse) : new Vector2(-1f, 100000f);
            bool wasModal = model.IsOpen || alert.Visible;
            if (SceneFlow.Busy && model.IsOpen) model.Close();
            if (flashing != null) Flash();
            else if (!alert.Visible && !SceneFlow.Busy)
            {
                HandleKeys(Keyboard.current);
                if (mouse != null && flashing == null) HandlePointer(mouse, pointer);
            }
            lastPointer = pointer;
            Slide(pointer);
            Draw();
            bool modal = model.IsOpen || alert.Visible;
            if (modal && InPlay && !frozen && Time.timeScale > 0f) { frozen = true; Time.timeScale = 0f; }
            if (!modal) Unfreeze();
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = !modal;
            // A press that began on a window belongs to it until the button is released.
            bool onUi = Shown && pointer.y >= 0f && pointer.y < Height + offset;
            if (Walking && !modal && !SceneFlow.Busy && !HowToPlay.Running && Keyboard.current != null && Keyboard.current.leftAltKey.wasPressedThisFrame)
            {
                if (MouseLook.Free) MouseLook.Catch(); else MouseLook.Release();
            }
            foreach (var window in windows) onUi |= window.Visible && window.Bounds.Contains(pointer);
            bool held = mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed);
            bool pressed = mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame);
            bool back = pressed && MouseLook.Free && !onUi && !modal && !wasModal;
            if (back) MouseLook.Catch();
            if (pressed) capturing = onUi || modal || wasModal || back; // the click that closes a menu or catches the pointer does nothing else
            else if (!held) capturing = false;
            UiInputGate.Set(modal, capturing || onUi && !held);
            MouseLook.Tick(Walking, modal || HowToPlay.Running);
            hint.text = MouseLook.Captured ? "Option: free the pointer" : MouseLook.Free ? "Click the game or press Option to turn with the mouse" : "";
            if (!modal && afterClose != null)
            {
                var run = afterClose;
                afterClose = null;
                run();
            }
        }

        private void Unfreeze()
        {
            if (!frozen) return;
            frozen = false;
            if (InPlay) Time.timeScale = 1f;
        }

        private void HandleKeys(Keyboard keys)
        {
            if (keys == null) return;
            if (keys.f2Key.wasPressedThisFrame)
            {
                if (model.IsOpen) { model.Close(); return; }
                model.OpenMenu(0);
                model.Vertical(1);
            }
            foreach (var window in windows)
                if (keys[window.Shortcut].wasPressedThisFrame) window.Toggle();
            if (!model.IsOpen) return;
            if (keys.escapeKey.wasPressedThisFrame) { model.Close(); return; }
            if (keys.upArrowKey.wasPressedThisFrame) model.Vertical(-1);
            if (keys.downArrowKey.wasPressedThisFrame) model.Vertical(1);
            if (keys.leftArrowKey.wasPressedThisFrame) model.Horizontal(-1);
            if (keys.rightArrowKey.wasPressedThisFrame) model.Horizontal(1);
            if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) Choose();
        }

        private static int At(IReadOnlyList<RowView> views, Vector2 p)
        {
            for (int i = 0; i < views.Count; i++) if (views[i].Rect.Contains(p)) return i;
            return -1;
        }

        private void HandlePointer(Mouse mouse, Vector2 p)
        {
            int title = Shown ? At(titles, p) : -1;
            bool inSub = model.SubOpen && shownSub >= 0 && subRect.Contains(p), inDrop = !inSub && model.IsOpen && shownMenu >= 0 && dropRect.Contains(p);
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (title >= 0)
                {
                    if (model.Open == title) model.Close();
                    else { model.OpenMenu(title); pressing = true; pressedAt = Time.unscaledTime; }
                    return;
                }
                if (model.IsOpen && !inSub && !inDrop) { model.Close(); return; }
            }
            if (!model.IsOpen) { pressing = false; return; }
            if ((p - lastPointer).sqrMagnitude > 0.01f)
            {
                if (title >= 0 && title != model.Open) model.OpenMenu(title);
                else if (inSub) model.PointSub(At(subRows, p));
            }
            if (inDrop) HoverRow(At(rows, p), (p - lastPointer).sqrMagnitude > 0.01f);
            else if (!inSub) hoverRow = -1;
            if (!mouse.leftButton.wasReleasedThisFrame) return;
            bool longPress = pressing && Time.unscaledTime - pressedAt > 0.3f;
            pressing = false;
            if (inSub && model.SubRow >= 0 || inDrop && At(rows, p) == model.Row && model.Row >= 0 && model.Current.Children == null) Choose();
            else if (longPress && !inDrop && !inSub && title < 0) model.Close();
        }

        /// <summary>A short wait before leaving a row whose submenu is open, so the pointer can cut the corner to it.</summary>
        private void HoverRow(int row, bool moved)
        {
            if (moved && row != hoverRow) { hoverRow = row; hoverSince = Time.unscaledTime; }
            if (hoverRow < 0 || hoverRow != row) return;
            if (!model.SubOpen || row == model.Row || Time.unscaledTime - hoverSince > SubDelay) { if (row != model.Row || moved) model.Point(row); }
        }

        private void Choose()
        {
            var item = model.Choose();
            if (item == null || !item.IsEnabled) return;
            flashing = item;
            flashUntil = Time.unscaledTime + FlashSeconds;
        }

        private void Flash()
        {
            if (Time.unscaledTime < flashUntil) return;
            var item = flashing;
            flashing = null;
            model.Close();
            afterClose = item.Run;
        }

        private void Slide(Vector2 pointer)
        {
            bool atTop = pointer.y < 6f && pointer.x >= 0f && pointer.x <= Area.x;
            if (!atTop) topSince = -1f;
            else if (topSince < 0f) topSince = Time.unscaledTime;
            if (atTop && Time.unscaledTime - topSince > RevealDelay) revealed = true;
            if (pointer.y > Height + 8f && !model.IsOpen) revealed = false;
            bool show = !SceneFlow.Busy && (!InPlay || Pinned || revealed || model.IsOpen);
            float target = show ? 0f : -Height;
            offset = model.IsOpen ? 0f : Mathf.MoveTowards(offset, target, Time.unscaledDeltaTime * Height / 0.16f);
            bar.anchoredPosition = new Vector2(0f, -offset);
        }

        private void Draw()
        {
            catcher.gameObject.SetActive(model.IsOpen);
            for (int i = 0; i < titles.Length; i++) Light(titles[i], i == model.Open, i == 0 ? UiTheme.Gold : UiTheme.Ink);
            if (shownMenu != model.Open)
            {
                if (dropdown != null) Destroy(dropdown.gameObject);
                dropdown = null;
                shownMenu = model.Open;
                hoverRow = -1;
                DropSub();
                if (model.IsOpen) dropdown = BuildPanel(model.Rows, new Vector2(titles[shownMenu].Rect.x, Height), 0f, rows, out dropRect);
            }
            int sub = model.SubOpen ? model.Row : -1;
            if (shownSub != sub)
            {
                DropSub();
                shownSub = sub;
                if (sub >= 0) submenu = BuildPanel(model.SubRows, new Vector2(dropRect.xMax - 6f, rows[sub].Rect.y - Pad), dropRect.x + 6f, subRows, out subRect);
            }
            bool blinkOff = flashing != null && flashUntil - Time.unscaledTime > FlashSeconds * 0.5f;
            if (model.IsOpen)
                for (int i = 0; i < rows.Count; i++) Light(rows[i], i == model.Row && !(blinkOff && model.SubRow < 0), Ink(rows[i]));
            if (submenu != null)
                for (int i = 0; i < subRows.Count; i++) Light(subRows[i], i == model.SubRow && !blinkOff, Ink(subRows[i]));
        }

        private void DropSub()
        {
            if (submenu != null) Destroy(submenu.gameObject);
            submenu = null;
            shownSub = -1;
            subRows.Clear();
        }

        private static Color Ink(RowView row) => row.Item.IsEnabled ? UiTheme.Ink : new Color(0.5f, 0.47f, 0.43f, 0.75f);

        private static void Light(RowView row, bool on, Color normal)
        {
            if (row.Back != null) row.Back.enabled = on;
            foreach (var ink in row.Ink)
            {
                ink.color = on ? UiTheme.InkDark : normal;
                // Dark letters on brass draw thinner than light ones on iron.
                if (ink is TMP_Text text) text.fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
            }
        }

        /// <param name="flipTo">Right edge to use when the panel would leave the screen (submenus); 0 just slides it in.</param>
        private RectTransform BuildPanel(GameMenuItem[] items, Vector2 at, float flipTo, List<RowView> views, out Rect rect)
        {
            views.Clear();
            var root = UiFactory.Image(canvas.transform, "Menu", Vector2.zero, Vector2.zero, "panel_tooltip", UiTheme.Panel, false, true);
            root.raycastTarget = true;
            root.pixelsPerUnitMultiplier = 1.6f;
            float label = 0f, shortcut = 0f, height = Pad * 2f;
            var probe = Label(root.transform, "", 21, UiTheme.Ink);
            foreach (var item in items)
            {
                height += item.IsSeparator ? LineHeight : RowHeight;
                if (item.IsSeparator) continue;
                label = Mathf.Max(label, probe.GetPreferredValues(item.Text).x);
                shortcut = Mathf.Max(shortcut, item.Children != null ? 20f : probe.GetPreferredValues(item.Shortcut).x);
            }
            Destroy(probe.gameObject);
            float width = Mathf.Ceil(Mathf.Max(230f, 30f + label + 44f + shortcut + 14f)) + Pad * 2f;
            if (at.x + width > Area.x) at.x = flipTo > 0f ? flipTo - width : Area.x - width;
            rect = new Rect(at, new Vector2(width, height));
            Put(root, rect);
            float y = Pad, inner = width - Pad * 2f;
            foreach (var item in items)
            {
                float h = item.IsSeparator ? LineHeight : RowHeight;
                var view = new RowView { Item = item, Rect = new Rect(at.x + Pad, at.y + y, inner, h) };
                if (item.IsSeparator) UiFactory.Image(root.transform, "Separator", new Vector2(inner - 16f, 1f), new Vector2(Pad + 8f, y + h * 0.5f), null, new Color(0.62f, 0.47f, 0.22f, 0.6f));
                else
                {
                    view.Back = UiFactory.Image(root.transform, "Back", new Vector2(inner, h), new Vector2(Pad, y), null, Selected);
                    view.Back.enabled = false;
                    if (item.IsChecked) Check(view, root.transform, new Vector2(Pad + 10f, y + h * 0.5f));
                    var text = Label(root.transform, item.Text, 21, UiTheme.Ink);
                    Put(text, new Rect(Pad + 30f, y, label + 8f, h));
                    view.Ink.Add(text);
                    if (item.Children != null)
                        view.Ink.Add(UiFactory.Image(root.transform, "Arrow", new Vector2(18f, 18f), new Vector2(Pad + inner - 26f, y + (h - 18f) * 0.5f), "glyph_arrow_right"));
                    else if (item.Shortcut.Length > 0)
                    {
                        var key = Label(root.transform, item.Shortcut, 21, UiTheme.Ink, TextAlignmentOptions.MidlineRight);
                        Put(key, new Rect(Pad + inner - 14f - shortcut - 8f, y, shortcut + 8f, h));
                        view.Ink.Add(key);
                    }
                }
                views.Add(view);
                y += h;
            }
            return root.rectTransform;
        }

        /// <summary>The fonts have no check mark, so it is two strokes.</summary>
        private static void Check(RowView view, Transform parent, Vector2 centre)
        {
            foreach (var (size, at, angle) in new[] { (new Vector2(7f, 2.5f), new Vector2(-3f, 2f), -45f), (new Vector2(13f, 2.5f), new Vector2(4f, 0f), 50f) })
            {
                var stroke = UiFactory.Image(parent, "Check", size, Vector2.zero, null, UiTheme.Ink);
                stroke.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                stroke.rectTransform.anchoredPosition = new Vector2(centre.x + at.x, -centre.y - at.y);
                stroke.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                view.Ink.Add(stroke);
            }
        }

        public void ResetWindows()
        {
            foreach (var window in windows) window.ResetPosition();
        }
    }
}
