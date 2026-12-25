using System.Collections.Generic;

namespace LHAN.Dungeon
{
    /// <summary>The complete room template list from design doc §3.6.</summary>
    public static class RoomTemplates
    {
        public sealed class Definition
        {
            public readonly string Id;
            public readonly RoomSize Size;
            public readonly string[] Rows;

            public Definition(string id, RoomSize size, params string[] rows)
            {
                Id = id;
                Size = size;
                Rows = rows;
            }
        }

        public static readonly Definition[] All =
        {
            new Definition("C01", RoomSize.Normal, "...+...", ".PS+SP.", ".S...S.", "++...++", ".S...S.", ".PS+SP.", "...+..."),
            new Definition("C02", RoomSize.Normal, "B..+..B", ".S.+.S.", ".BS.SB.", "++.s.++", ".BS.SB.", ".S.+.S.", "B..+..B"),
            new Definition("C03", RoomSize.Normal, ".S.+.S.", "SW.+.WS", ".......", "++.R.++", ".......", "SW.+.WS", ".S.+.S."),
            new Definition("C04", RoomSize.Normal, "T..+..T", ".S.+.S.", ".Sc.cS.", "++...++", ".Sc.cS.", ".S.+.S.", "T..+..T"),
            new Definition("C05", RoomSize.Normal, "Ls.+.sL", "sS.+.Ss", ".SR.RS.", "++...++", ".SR.RS.", "sS.+.Ss", "Ls.+.sL"),
            new Definition("C06", RoomSize.Normal, "..S+S..", ".p.+.p.", "S.....S", "++.X.++", "S.....S", ".p.+.p.", "..S+S.."),
            new Definition("C07", RoomSize.Normal, ".S.+.S.", "S.K+K.S", ".K...K.", "++...++", ".K...K.", "S.K+K.S", ".S.+.S."),
            new Definition("C08", RoomSize.Normal, "R..+..R", ".S.+.S.", ".SC.RS.", "++...++", ".SR.CS.", ".S.+.S.", "R..+..R"),
            new Definition("SP1", RoomSize.Small, "L.+.L", "..+..", "++@++", "..+..", "L.+.L"),
            new Definition("CH1", RoomSize.Small, "c.+.c", "..+..", "++@++", "..+..", "c.+.c"),
            new Definition("SH1", RoomSize.Small, "$.+.$", "..+..", "++@++", "..+..", "$.+.$"),
            new Definition("PO1", RoomSize.Small, "L.+.L", ".s+s.", "++@++", ".s+s.", "L.+.L"),
            new Definition("SP7", RoomSize.Normal, "L..+..L", ".s.+.s.", ".......", "++.@.++", ".......", ".s.+.s.", "L..+..L"),
            new Definition("BOSS1", RoomSize.Boss, "L...+...L", ".P..+..P.", ".........", "...S.S...", "++..@..++", "...S.S...", ".........", ".P..+..P.", "L...+...L"),
            new Definition("HUB1", RoomSize.Normal, "L.....L", "...O...", "..N.N..", ".N...N.", "...@...", ".......", "L.....L")
        };

        public static readonly string[] CombatIds = { "C01", "C02", "C03", "C04", "C05", "C06", "C07", "C08" };
        public static readonly string[] SmallIds = { "SP1", "CH1", "SH1", "PO1" };
    }
}
