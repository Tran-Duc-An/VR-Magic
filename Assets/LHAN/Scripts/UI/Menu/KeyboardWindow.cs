using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>What each key and button does in the game. The window labels and lists them from here.</summary>
    public static class KeyGuide
    {
        public static readonly Dictionary<Key, (string cap, string action)> Keys = new Dictionary<Key, (string, string)>
        {
            [Key.W] = ("Forwd", "Walk forward"), [Key.LeftShift] = ("Run", "Run (with W)"), [Key.RightShift] = ("Run", "Run (with W)"),
            [Key.A] = ("Left", "Step left"), [Key.S] = ("Back", "Walk backwards"), [Key.D] = ("Right", "Step right"), [Key.LeftAlt] = ("Mouse", "Free or catch the mouse pointer"),
            [Key.Q] = ("Dash ←", "Dash left"), [Key.E] = ("Dash →", "Dash right"), [Key.Z] = ("Dash", "Dash the way you walk; back when standing"),
            [Key.C] = ("Block", "Block"), [Key.X] = ("Duck", "Duck"), [Key.LeftCtrl] = ("Duck", "Duck"), [Key.Space] = ("Jump", "Jump"),
            [Key.R] = ("Spell", "Spell (hold, release)"), [Key.F] = ("Use", "Interact, hold to confirm"),
            [Key.Digit1] = ("Swap", "Swap weapon"), [Key.Digit2] = ("Potion", "Drink potion"), [Key.Digit3] = ("Skill", "Hero skill"),
            [Key.Escape] = ("Pause", "Pause"), [Key.P] = ("Pause", "Pause"), [Key.Digit0] = ("Centre", "Set straight ahead (webcam)"),
            [Key.J] = ("Slash", "Slash"), [Key.L] = ("Shoot", "Shoot (hold)"), [Key.K] = ("Block", "Block (hold)"),
            [Key.U] = ("Thrust", "Thrust"), [Key.I] = ("Overhd", "Overhead blow"), [Key.O] = ("Spell", "Spell (hold, release)"),
            [Key.F1] = ("Help", "Show controls"), [Key.F2] = ("Menu", "Menu bar"), [Key.F3] = ("Keys", "This window"), [Key.F4] = ("Skins", "Domestic Skins"), [Key.F5] = ("Webcam", "Webcam"), [Key.F6] = ("Crank", "Crank Control"),
            [Key.F7] = ("Hand", "Hand Pose"), [Key.F8] = ("Head", "Head Pose"), [Key.F9] = ("Eyes", "Eye Pose"),
            [Key.Enter] = ("Choose", "Choose in menus"), [Key.UpArrow] = ("", "Up in menus"), [Key.DownArrow] = ("", "Down in menus"),
            [Key.LeftArrow] = ("", "Left in menus"), [Key.RightArrow] = ("", "Right in menus")
        };

        /// <summary>A Mac keyboard: key, cap and width in key units. Every row is 15 units wide.</summary>
        public static readonly (Key key, string cap, float width)[][] Rows =
        {
            Row("Escape:Esc:1.5 F1 F2 F3 F4 F5 F6 F7 F8 F9 F10 F11 F12:F12:2.5"),
            Row("Backquote:` Digit1:1 Digit2:2 Digit3:3 Digit4:4 Digit5:5 Digit6:6 Digit7:7 Digit8:8 Digit9:9 Digit0:0 Minus:- Equals:= Backspace:Delete:2"),
            Row("Tab:Tab:1.5 Q W E R T Y U I O P LeftBracket:[ RightBracket:] Backslash:\\:1.5"),
            Row("CapsLock:Caps:1.75 A S D F G H J K L Semicolon:; Quote:' Enter:Return:2.25"),
            Row("LeftShift:Shift:2.25 Z X C V B N M Comma:, Period:. Slash:/ RightShift:Shift:2.75"),
            Row("LeftCtrl:Ctrl:1.25 LeftAlt:Option:1.25 LeftMeta:Cmd:1.25 Space:Space:4.75 RightMeta:Cmd:1.25 RightAlt:Option:1.25 LeftArrow:← UpArrow:↑ DownArrow:↓ RightArrow:→")
        };

        private static (Key, string, float)[] Row(string text) => text.Split(' ').Select(part =>
        {
            var p = part.Split(':');
            return ((Key)System.Enum.Parse(typeof(Key), p[0]), p.Length > 1 ? p[1] : p[0],
                p.Length > 2 ? float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture) : 1f);
        }).ToArray();

        public static string Cap(Key key)
        {
            foreach (var row in Rows) foreach (var k in row) if (k.key == key) return k.cap;
            return key.ToString();
        }
    }

    /// <summary>Window ▸ Debug ▸ View Keyboard Control: every key and mouse button, lit while it is down, with its game action.</summary>
    public sealed class KeyboardWindow : GameWindow
    {
        private const float Unit = 46f, Gap = 4f, MouseWidth = 150f;
        private const int RecentMax = 8;
        private static readonly Color Up = new Color(0.17f, 0.165f, 0.17f, 1f), UpBound = new Color(0.25f, 0.215f, 0.16f, 1f), Down = new Color(0.96f, 0.72f, 0.28f, 1f);

        private sealed class Cap { public Image Back; public TMP_Text Text, Action; public ButtonControl Control; public Key Key; public bool Bound, Lit; public string Name, Does; public float LitUntil; }

        private readonly List<Cap> caps = new List<Cap>();
        private readonly List<string> recent = new List<string>();
        private Cap wheelUp, wheelDown, moved;
        private TMP_Text now, history;
        private Keyboard boundKeyboard;
        private Mouse boundMouse;

        protected override string Id => "Keyboard";
        protected override string Title => "Keyboard Control";
        public override Key Shortcut => Key.F3;
        protected override Vector2 Size => new Vector2(Unit * 15f + MouseWidth + 20f + Edge * 2f, TitleHeight + Edge * 2f + Unit * 6f + 78f);
        protected override Vector2 Home => new Vector2(24f, 268f);

        /// <summary>For the automated checks: what is lit right now.</summary>
        public string Pressed => string.Join(" + ", caps.Where(c => c.Lit).Select(c => c.Name));

        protected override void Build(RectTransform content)
        {
            for (int r = 0; r < KeyGuide.Rows.Length; r++)
            {
                float x = 0f;
                foreach (var (key, cap, width) in KeyGuide.Rows[r])
                {
                    bool bound = KeyGuide.Keys.TryGetValue(key, out var guide);
                    var made = Make(content, cap, bound ? guide.cap : "", new Rect(x, r * Unit, width * Unit - Gap, Unit - Gap), bound);
                    made.Key = key;
                    made.Does = bound ? guide.action : "no action";
                    x += width * Unit;
                }
            }
            float left = Unit * 15f + 20f, half = MouseWidth * 0.5f;
            MakeMouse(content, "Left Click", "Left", "Slash", new Rect(left, 0f, half - Gap, Unit * 2f - Gap), "Slash");
            MakeMouse(content, "Right Click", "Right", "Shoot", new Rect(left + half, 0f, half - Gap, Unit * 2f - Gap), "Shoot");
            MakeMouse(content, "Middle Click", "Middle", "Block", new Rect(left, Unit * 2f, MouseWidth - Gap, Unit - Gap), "Block");
            wheelUp = MakeMouse(content, "Wheel Up", "Wheel ↑", "Thrust", new Rect(left, Unit * 3f, MouseWidth - Gap, Unit - Gap), "Thrust");
            wheelDown = MakeMouse(content, "Wheel Down", "Wheel ↓", "Overhead", new Rect(left, Unit * 4f, MouseWidth - Gap, Unit - Gap), "Overhead");
            moved = MakeMouse(content, "Mouse Move", "Move", "Turn", new Rect(left, Unit * 5f, MouseWidth - Gap, Unit - Gap), "Turn and look");
            float full = Unit * 15f + 20f + MouseWidth;
            now = UiFactory.Text(content, "Now", "", new Vector2(full, 30f), new Vector2(0f, Unit * 6f + 8f), 21, UiTheme.Gold);
            history = UiFactory.Text(content, "Recent", "", new Vector2(full, 26f), new Vector2(0f, Unit * 6f + 42f), 18, UiTheme.Muted);
            now.overflowMode = history.overflowMode = TextOverflowModes.Ellipsis;
        }

        private Cap MakeMouse(Transform parent, string name, string cap, string action, Rect rect, string does)
        {
            var made = Make(parent, cap, action, rect, true);
            made.Name = name;
            made.Does = does;
            return made;
        }

        private Cap Make(Transform parent, string cap, string action, Rect rect, bool bound)
        {
            var back = UiFactory.Image(parent, "Key " + cap, rect.size, rect.position, null, bound ? UpBound : Up);
            bool two = action.Length > 0;
            var text = UiFactory.Text(back.transform, "Cap", cap, new Vector2(rect.width, 24f), new Vector2(0f, two ? 7f : 0f), cap.Length > 2 ? 16 : 20, bound ? UiTheme.Ink : UiTheme.Muted, TextAlignmentOptions.Center, true);
            TMP_Text label = two ? UiFactory.Text(back.transform, "Action", action, new Vector2(rect.width, 16f), new Vector2(0f, -11f), 13, UiTheme.Gold, TextAlignmentOptions.Center, true) : null;
            var made = new Cap { Back = back, Text = text, Action = label, Bound = bound, Name = cap };
            caps.Add(made);
            return made;
        }

        private void OnEnable() { recent.Clear(); boundKeyboard = null; boundMouse = null; }

        private void BindDevices()
        {
            if (boundKeyboard == Keyboard.current && boundMouse == Mouse.current) return;
            boundKeyboard = Keyboard.current;
            boundMouse = Mouse.current;
            foreach (var cap in caps)
                cap.Control = cap.Key != Key.None ? boundKeyboard?[cap.Key]
                    : cap.Name == "Left Click" ? boundMouse?.leftButton : cap.Name == "Right Click" ? boundMouse?.rightButton
                    : cap.Name == "Middle Click" ? boundMouse?.middleButton : null;
        }

        // Reads the devices directly: it shows the hardware, even while a menu keeps the keys from the game.
        private void Update()
        {
            BindDevices();
            float wheel = boundMouse != null ? boundMouse.scroll.ReadValue().y : 0f, time = Time.unscaledTime;
            if (wheel > 0.1f) wheelUp.LitUntil = time + 0.2f;
            if (wheel < -0.1f) wheelDown.LitUntil = time + 0.2f;
            if (LHAN.Core.MouseLook.TurnedLately) moved.LitUntil = time + 0.05f;
            bool changed = false;
            foreach (var cap in caps)
            {
                bool lit = cap.Control != null ? cap.Control.isPressed : time < cap.LitUntil;
                if (lit == cap.Lit) continue;
                cap.Lit = lit;
                changed = true;
                cap.Back.color = lit ? Down : cap.Bound ? UpBound : Up;
                cap.Text.color = lit ? UiTheme.InkDark : cap.Bound ? UiTheme.Ink : UiTheme.Muted;
                cap.Text.fontStyle = lit ? FontStyles.Bold : FontStyles.Normal;
                if (cap.Action != null)
                {
                    cap.Action.color = lit ? UiTheme.InkDark : UiTheme.Gold;
                    cap.Action.fontStyle = cap.Text.fontStyle;
                }
                if (!lit) continue;
                recent.Insert(0, cap.Name);
                if (recent.Count > RecentMax) recent.RemoveAt(RecentMax);
            }
            if (changed || now.text.Length == 0)
            {
                var lit = caps.Where(c => c.Lit).ToList();
                now.text = lit.Count == 0 ? "Press any key. Lit keys are down; brown keys do something in the game."
                    : Pressed + "   →   " + string.Join(", ", lit.Select(c => c.Does).Distinct());
                history.text = "Recent:  " + string.Join("  ·  ", recent);
            }
        }
    }
}
