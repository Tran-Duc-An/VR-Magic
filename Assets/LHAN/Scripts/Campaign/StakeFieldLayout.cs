using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Bach Dang area 2 (docs/CAMPAIGN_MODE.md §5.5). West is left, row A is north, one letter is one 4 m tile.</summary>
    public static class StakeFieldLayout
    {
        public const float Tile = 4f;
        public const int Columns = 9, RowCount = 8;
        public const float Width = Columns * Tile, Depth = RowCount * Tile;

        /// <summary>S enemy entry, K stakes, C crates, R rocks, &gt; clear lane, . open ground.</summary>
        public static readonly string[] Rows =
        {
            ".S..S..S.",
            ".KK..KK.S",
            ".KKC.KK..",
            ">.......>",
            ">.......>",
            ".KKR.KK..",
            ".KK..KK.S",
            ".S..S..S."
        };

        public static Vector3 Centre(int column, int row)
            => new Vector3((column - (Columns - 1) * 0.5f) * Tile, 0f, ((RowCount - 1) * 0.5f - row) * Tile);

        public static List<Vector3> Find(char letter)
        {
            var found = new List<Vector3>();
            for (int row = 0; row < RowCount; row++)
                for (int column = 0; column < Columns; column++)
                    if (Rows[row][column] == letter) found.Add(Centre(column, row));
            return found;
        }

        /// <summary>True when the point, in area space, stands on a stake tile.</summary>
        public static bool OnStakes(Vector3 local)
        {
            int column = Mathf.FloorToInt((local.x + Width * 0.5f) / Tile);
            int row = Mathf.FloorToInt((Depth * 0.5f - local.z) / Tile);
            return column >= 0 && column < Columns && row >= 0 && row < RowCount && Rows[row][column] == 'K';
        }
    }
}
