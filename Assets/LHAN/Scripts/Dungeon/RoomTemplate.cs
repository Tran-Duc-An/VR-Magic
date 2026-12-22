using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Dungeon
{
    [CreateAssetMenu(menuName = "LHAN/Room Template")]
    public sealed class RoomTemplate : ScriptableObject
    {
        public string id;
        public RoomSize size;
        public string[] rows;
    }

    /// <summary>Validation rules for room templates (design doc §3.5).</summary>
    public static class RoomTemplateRules
    {
        private const string Walkable = ".S+sGK";

        public static int ExpectedSize(RoomSize size)
        {
            switch (size)
            {
                case RoomSize.Small: return 5;
                case RoomSize.Boss: return 9;
                default: return 7;
            }
        }

        public static bool IsHub(RoomTemplate template) => template != null && template.id == "HUB1";

        public static bool IsCombatTemplate(RoomTemplate template)
        {
            if (template == null || string.IsNullOrEmpty(template.id)) return false;
            string id = template.id;
            return id.Length >= 2 && id[0] == 'C' && char.IsDigit(id[1]);
        }

        public static List<string> Validate(RoomTemplate template)
        {
            var errors = new List<string>();
            if (template == null)
            {
                errors.Add("Template is null.");
                return errors;
            }
            if (string.IsNullOrEmpty(template.id)) errors.Add("Template id is empty.");
            if (template.rows == null || template.rows.Length == 0)
            {
                errors.Add("No rows defined.");
                return errors;
            }

            int expected = ExpectedSize(template.size);
            if (template.rows.Length != expected)
                errors.Add("Grid height " + template.rows.Length + " != " + expected + " for " + template.size + ".");

            int width = Normalize(template.rows[0]).Length;
            if (width != expected)
                errors.Add("Grid width " + width + " != " + expected + " for " + template.size + ".");
            for (int r = 0; r < template.rows.Length; r++)
            {
                string row = Normalize(template.rows[r]);
                if (row.Length != width)
                    errors.Add("Row " + r + " length " + row.Length + " != " + width + ".");
            }

            if (template.rows.Length != expected || width != expected) return errors;

            var grid = Grid(template);
            bool hub = IsHub(template);
            if (!hub)
            {
                int middle = expected / 2;
                // North and South edge middles and their inward neighbours.
                CheckPlus(errors, grid, middle, 0);
                CheckPlus(errors, grid, middle, 1);
                CheckPlus(errors, grid, middle, expected - 1);
                CheckPlus(errors, grid, middle, expected - 2);
                // West and East edge middles and their inward neighbours.
                CheckPlus(errors, grid, 0, middle);
                CheckPlus(errors, grid, 1, middle);
                CheckPlus(errors, grid, expected - 1, middle);
                CheckPlus(errors, grid, expected - 2, middle);
            }

            if (IsCombatTemplate(template))
            {
                int spawns = 0;
                for (int y = 0; y < grid.Length; y++)
                for (int x = 0; x < grid[y].Length; x++)
                    if (grid[y][x] == 'S') spawns++;
                if (spawns < 6) errors.Add("Combat template has " + spawns + " spawn points; needs at least 6.");
            }

            if (!AllWalkableConnected(grid, expected))
                errors.Add("Walkable tiles (. S + s G K) are not 4-connected.");

            return errors;
        }

        /// <summary>Returns the template rows as one character per tile (spaces removed).</summary>
        public static string[] Grid(RoomTemplate template)
        {
            var grid = new string[template.rows.Length];
            for (int r = 0; r < template.rows.Length; r++) grid[r] = Normalize(template.rows[r]);
            return grid;
        }

        public static string Normalize(string row)
            => row == null ? string.Empty : row.Replace(" ", string.Empty);

        private static void CheckPlus(List<string> errors, string[] grid, int x, int y)
        {
            char cell = grid[y][x];
            if (cell != '+')
                errors.Add("Door lane tile (" + x + "," + y + ") is '" + cell + "', expected '+'.");
        }

        private static bool AllWalkableConnected(string[] grid, int size)
        {
            int startX = -1, startY = -1;
            int walkableCount = 0;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                if (Walkable.IndexOf(grid[y][x]) < 0) continue;
                walkableCount++;
                if (startX < 0) { startX = x; startY = y; }
            }
            if (walkableCount == 0) return true;

            var visited = new bool[size * size];
            var queue = new Queue<int>();
            queue.Enqueue(startY * size + startX);
            visited[startY * size + startX] = true;
            int reached = 0;
            int[] dx = { 0, 1, 0, -1 };
            int[] dy = { 1, 0, -1, 0 };
            while (queue.Count > 0)
            {
                int index = queue.Dequeue();
                reached++;
                int x = index % size;
                int y = index / size;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + dx[d];
                    int ny = y + dy[d];
                    if (nx < 0 || nx >= size || ny < 0 || ny >= size) continue;
                    int next = ny * size + nx;
                    if (visited[next] || Walkable.IndexOf(grid[ny][nx]) < 0) continue;
                    visited[next] = true;
                    queue.Enqueue(next);
                }
            }
            return reached == walkableCount;
        }
    }
}
