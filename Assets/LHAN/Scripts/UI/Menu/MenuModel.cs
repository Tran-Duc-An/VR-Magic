using System;
using System.Collections.Generic;

namespace LHAN.UI
{
    /// <summary>One command, submenu or separator. Labels, checks and enabled states are read when the menu opens.</summary>
    public sealed class GameMenuItem
    {
        public string Label = string.Empty, Shortcut = string.Empty;
        public Func<string> DynamicLabel;
        public Func<bool> Enabled, Checked;
        public Action Run;
        public GameMenuItem[] Children;

        public string Text => DynamicLabel != null ? DynamicLabel() : Label;
        public bool IsSeparator => Run == null && Children == null;
        public bool IsEnabled => !IsSeparator && (Enabled == null || Enabled());
        public bool IsChecked => Checked != null && Checked();

        public static GameMenuItem Line() => new GameMenuItem();
        public static GameMenuItem Command(string label, Action run, string shortcut = "", Func<bool> enabled = null, Func<bool> check = null)
            => new GameMenuItem { Label = label, Run = run, Shortcut = shortcut, Enabled = enabled, Checked = check };
        public static GameMenuItem Toggle(Func<string> label, Action run, string shortcut = "", Func<bool> enabled = null)
            => new GameMenuItem { DynamicLabel = label, Run = run, Shortcut = shortcut, Enabled = enabled };
        public static GameMenuItem Menu(string label, params GameMenuItem[] children) => new GameMenuItem { Label = label, Children = children };
    }

    /// <summary>What is open and highlighted, with Mac keyboard rules. No drawing, so it can be tested.</summary>
    public sealed class MenuModel
    {
        public readonly IReadOnlyList<GameMenuItem> Menus;
        public int Open { get; private set; } = -1;
        public int Row { get; private set; } = -1;
        public int SubRow { get; private set; } = -1;
        public bool SubOpen { get; private set; }

        public MenuModel(IReadOnlyList<GameMenuItem> menus) => Menus = menus;

        public bool IsOpen => Open >= 0;
        public GameMenuItem[] Rows => IsOpen ? Menus[Open].Children : Array.Empty<GameMenuItem>();
        public GameMenuItem Current => IsOpen && Row >= 0 ? Rows[Row] : null;
        public GameMenuItem[] SubRows => SubOpen && Current != null ? Current.Children : Array.Empty<GameMenuItem>();

        public void OpenMenu(int index)
        {
            Open = Wrap(index, Menus.Count);
            Row = SubRow = -1;
            SubOpen = false;
        }

        public void Close()
        {
            Open = Row = SubRow = -1;
            SubOpen = false;
        }

        /// <summary>Pointer over a row: a submenu opens, a separator or grey row highlights nothing.</summary>
        public void Point(int row)
        {
            if (row == Row) { SubRow = -1; return; }
            Row = row >= 0 && row < Rows.Length && Rows[row].IsEnabled ? row : -1;
            SubRow = -1;
            SubOpen = Current?.Children != null;
        }

        public void PointSub(int row) => SubRow = row >= 0 && row < SubRows.Length && SubRows[row].IsEnabled ? row : -1;

        public void Vertical(int direction)
        {
            if (!IsOpen) return;
            if (SubOpen && SubRow >= 0) { SubRow = Next(SubRows, SubRow, direction); return; }
            Row = Next(Rows, Row, direction);
            SubOpen = false;
        }

        public void Horizontal(int direction)
        {
            if (!IsOpen) return;
            if (direction > 0 && Current?.Children != null && SubRow < 0) { EnterSub(); return; }
            if (direction < 0 && SubRow >= 0) { SubOpen = false; SubRow = -1; return; }
            OpenMenu(Open + direction);
            Vertical(1);
        }

        /// <summary>The command to run, or null when there is none (a submenu opens instead).</summary>
        public GameMenuItem Choose()
        {
            if (SubRow >= 0) return SubRows[SubRow];
            if (Current?.Children != null) { EnterSub(); return null; }
            return Current;
        }

        private void EnterSub()
        {
            SubOpen = true;
            SubRow = Next(SubRows, -1, 1);
        }

        private static int Next(GameMenuItem[] rows, int from, int direction)
        {
            int at = from < 0 && direction < 0 ? 0 : from;
            for (int i = 0; i < rows.Length; i++)
            {
                at = Wrap(at + direction, rows.Length);
                if (rows[at].IsEnabled) return at;
            }
            return -1;
        }

        private static int Wrap(int value, int count) => count == 0 ? -1 : (value % count + count) % count;
    }
}
