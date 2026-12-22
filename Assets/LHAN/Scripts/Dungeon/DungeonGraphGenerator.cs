using System;
using System.Collections.Generic;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Dungeon
{
    public static class DungeonGraphGenerator
    {
        public const int MaxAttempts = 50;
        private static readonly Vector2Int[] Deltas =
        {
            new Vector2Int(0, 1),
            new Vector2Int(1, 0),
            new Vector2Int(0, -1),
            new Vector2Int(-1, 0)
        };

        public static FloorPlan Generate(int runSeed, int floorIndex, FloorRecipe recipe)
        {
            if (recipe == null) throw new ArgumentNullException(nameof(recipe));

            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                var rng = Rng.For(runSeed, floorIndex, RngStream.Layout, attempt);
                if (TryGenerate(runSeed, floorIndex, recipe, rng, out FloorPlan plan))
                    return plan;
            }
            return GenerateFallback(runSeed, floorIndex, recipe);
        }

        private static bool TryGenerate(int seed, int floorIndex, FloorRecipe recipe, System.Random rng, out FloorPlan plan)
        {
            plan = new FloorPlan { Seed = seed, FloorIndex = floorIndex };
            var occupied = new HashSet<Vector2Int>();
            var rooms = new List<RoomNode>();
            var edges = new List<(int a, int b)>();

            var spawn = CreateRoom(rooms.Count, RoomType.Spawn, new Vector2Int(4, 4), 0, true);
            rooms.Add(spawn);
            occupied.Add(spawn.Cell);
            plan.Spawn = spawn;

            int dir = rng.Next(4);
            var previous = spawn;
            int mainCount = recipe.requiredCombat + 1;
            for (int i = 1; i <= mainCount; i++)
            {
                var candidateDirections = new List<Dir>();
                AddWeightedDirection(candidateDirections, (Dir)((dir + 4) % 4), 60, rng);
                AddWeightedDirection(candidateDirections, (Dir)((dir + 1) % 4), 20, rng);
                AddWeightedDirection(candidateDirections, (Dir)((dir + 3) % 4), 20, rng);

                RoomNode next = null;
                foreach (var candidate in candidateDirections)
                {
                    var delta = Deltas[(int)candidate];
                    var cell = previous.Cell + delta;
                    if (!IsFreeForMainPath(cell, occupied, previous.Cell)) continue;
                    next = CreateRoom(
                        rooms.Count,
                        i == mainCount ? (floorIndex == 3 ? RoomType.Boss : RoomType.Portal) : RoomType.Combat,
                        cell,
                        i,
                        true);
                    dir = (int)candidate;
                    break;
                }
                if (next == null) return false;

                rooms.Add(next);
                occupied.Add(next.Cell);
                edges.Add((previous.Id, next.Id));
                next.Door[(dir + 2) % 4] = true;
                previous.Door[dir] = true;
                previous = next;
            }

            plan.Exit = previous;
            if (CountOccupiedNeighbours(previous.Cell, occupied) != 1) return false;

            var sideTypes = new List<RoomType> { LootRoom(recipe), RoomType.Special };
            int optionalCombat = rng.Next(recipe.optionalCombat.x, recipe.optionalCombat.y + 1);
            for (int i = 0; i < optionalCombat; i++)
                sideTypes.Add(rng.NextDouble() < recipe.championChance ? RoomType.Champion : RoomType.Combat);

            Shuffle(sideTypes, rng);
            int branchCount = Mathf.Clamp(Mathf.CeilToInt(sideTypes.Count / 2f), 1, 3);
            int cursor = 0;
            for (int branch = 0; branch < branchCount && cursor < sideTypes.Count; branch++)
            {
                int remainingBranches = branchCount - branch;
                int remainingTypes = sideTypes.Count - cursor;
                int chunk = Mathf.CeilToInt((float)remainingTypes / remainingBranches);
                var chunkTypes = sideTypes.GetRange(cursor, chunk);
                cursor += chunk;

                int exitId = previous.Id;
                var roots = rooms.FindAll(r => r.Type == RoomType.Combat && r.OnMainPath && r.Id != exitId);
                if (roots.Count == 0) return false;
                var root = roots[rng.Next(roots.Count)];
                var parent = root;
                foreach (var type in chunkTypes)
                {
                    if (!TryPlaceAdjacent(parent, occupied, out Vector2Int cell, rng))
                        return false;
                    var room = CreateRoom(rooms.Count, type, cell, parent.Depth + 1, false);
                    rooms.Add(room);
                    occupied.Add(cell);
                    int linkDir = GetDirection(parent.Cell, cell);
                    parent.Door[linkDir] = true;
                    room.Door[(linkDir + 2) % 4] = true;
                    edges.Add((parent.Id, room.Id));
                    parent = room;
                }
            }

            if (rooms.Count < 5) return false;
            foreach (var room in rooms)
            {
                if (room.Cell.x < 0 || room.Cell.x > 8 || room.Cell.y < 0 || room.Cell.y > 8)
                    return false;
                if (room.Type == RoomType.Special || room.Type == LootRoom(recipe))
                {
                    if (room.OnMainPath) return false;
                }
            }
            for (int i = 0; i < rooms.Count; i++)
                for (int j = i + 1; j < rooms.Count; j++)
                    if (rooms[i].Type == RoomType.Champion && rooms[j].Type == RoomType.Champion &&
                        rooms[i].Cell.ManhattanDistance(rooms[j].Cell) == 1)
                        return false;

            AssignTemplates(rooms, recipe, rng);
            plan.Rooms = rooms;
            plan.Edges = edges;
            return true;
        }

        private static RoomType LootRoom(FloorRecipe recipe) => recipe.lootRoom;

        private static FloorPlan GenerateFallback(int seed, int floorIndex, FloorRecipe recipe)
        {
            var plan = new FloorPlan { Seed = seed, FloorIndex = floorIndex, UsedFallback = true };
            var rooms = new List<RoomNode>();
            var edges = new List<(int a, int b)>();
            var spawn = CreateRoom(0, RoomType.Spawn, new Vector2Int(4, 4), 0, true);
            rooms.Add(spawn);
            plan.Spawn = spawn;
            var previous = spawn;

            for (int i = 1; i <= recipe.requiredCombat; i++)
            {
                var combat = CreateRoom(rooms.Count, RoomType.Combat, new Vector2Int(4 + i, 4), i, true);
                AddEdge(previous, combat, 1, rooms, edges);
                rooms.Add(combat);
                previous = combat;
            }

            var exit = CreateRoom(
                rooms.Count,
                floorIndex == 3 ? RoomType.Boss : RoomType.Portal,
                new Vector2Int(4 + recipe.requiredCombat + 1, 4),
                recipe.requiredCombat + 1,
                true);
            AddEdge(previous, exit, 1, rooms, edges);
            rooms.Add(exit);
            plan.Exit = exit;

            var loot = CreateRoom(rooms.Count, LootRoom(recipe), new Vector2Int(5, 5), 2, false);
            var firstCombat = rooms[1];
            AddEdge(firstCombat, loot, 0, rooms, edges);
            rooms.Add(loot);

            var special = CreateRoom(rooms.Count, RoomType.Special, new Vector2Int(5, 3), 2, false);
            AddEdge(firstCombat, special, 2, rooms, edges);
            rooms.Add(special);

            var rng = Rng.For(seed, floorIndex, RngStream.Layout, 99);
            AssignTemplates(rooms, recipe, rng);
            plan.Rooms = rooms;
            plan.Edges = edges;
            return plan;
        }

        private static RoomNode CreateRoom(int id, RoomType type, Vector2Int cell, int depth, bool main)
            => new RoomNode
            {
                Id = id,
                Type = type,
                Cell = cell,
                Depth = depth,
                OnMainPath = main
            };

        private static void AddEdge(RoomNode a, RoomNode b, int dir, List<RoomNode> rooms, List<(int a, int b)> edges)
        {
            a.Door[dir] = true;
            b.Door[(dir + 2) % 4] = true;
            edges.Add((a.Id, b.Id));
        }

        private static bool TryPlaceAdjacent(RoomNode parent, HashSet<Vector2Int> occupied, out Vector2Int cell, System.Random rng)
        {
            var dirs = new[] { 0, 1, 2, 3 };
            Shuffle(dirs, rng);
            foreach (var dir in dirs)
            {
                var candidate = parent.Cell + Deltas[dir];
                if (candidate.x < 0 || candidate.x > 8 || candidate.y < 0 || candidate.y > 8) continue;
                if (occupied.Contains(candidate)) continue;
                bool touchesOther = false;
                foreach (var other in occupied)
                {
                    if (other == parent.Cell) continue;
                    if (other.ManhattanDistance(candidate) == 1)
                    {
                        touchesOther = true;
                        break;
                    }
                }
                if (!touchesOther)
                {
                    cell = candidate;
                    return true;
                }
            }
            cell = default;
            return false;
        }

        private static void AssignTemplates(List<RoomNode> rooms, FloorRecipe recipe, System.Random rng)
        {
            string lastCombatTemplate = null;
            foreach (var room in rooms)
            {
                RoomTemplate picked = PickTemplate(room.Type, recipe, rng, ref lastCombatTemplate);
                room.TemplateId = picked != null ? picked.id : room.Type.ToString();
                room.Rotation = rng.Next(4) * 90;
                room.Mirror = rng.Next(2) == 1;
            }
        }

        private static RoomTemplate PickTemplate(RoomType type, FloorRecipe recipe, System.Random rng,
            ref string lastCombatTemplate)
        {
            switch (type)
            {
                case RoomType.Combat:
                case RoomType.Champion:
                {
                    var pool = recipe.combatTemplates;
                    if (pool == null || pool.Length == 0) return null;
                    RoomTemplate picked = pool[rng.Next(pool.Length)];
                    if (type == RoomType.Combat && pool.Length > 1)
                    {
                        for (int guard = 0; picked != null && picked.id == lastCombatTemplate && guard < 20; guard++)
                            picked = pool[rng.Next(pool.Length)];
                    }
                    if (type == RoomType.Combat) lastCombatTemplate = picked != null ? picked.id : null;
                    return picked;
                }
                case RoomType.Special:
                    return recipe.specialTemplate;
                case RoomType.Boss:
                    return recipe.bossTemplate;
                case RoomType.Spawn:
                    return FindSmallTemplate(recipe, "SP1");
                case RoomType.Chest:
                    return FindSmallTemplate(recipe, "CH1");
                case RoomType.Shop:
                    return FindSmallTemplate(recipe, "SH1");
                case RoomType.Portal:
                    return FindSmallTemplate(recipe, "PO1");
                default:
                    return null;
            }
        }

        private static RoomTemplate FindSmallTemplate(FloorRecipe recipe, string id)
        {
            if (recipe.smallTemplates == null) return null;
            foreach (var template in recipe.smallTemplates)
                if (template != null && template.id == id) return template;
            return null;
        }

        private static void AddWeightedDirection(List<Dir> list, Dir dir, int weight, System.Random rng)
        {
            int count = Mathf.Max(1, weight / 20);
            for (int i = 0; i < count; i++) list.Add(dir);
        }

        private static bool IsFreeForMainPath(Vector2Int cell, HashSet<Vector2Int> occupied, Vector2Int previous)
        {
            if (cell.x < 0 || cell.x > 8 || cell.y < 0 || cell.y > 8) return false;
            if (occupied.Contains(cell)) return false;
            foreach (var other in occupied)
            {
                if (other == previous) continue;
                if (other.ManhattanDistance(cell) == 1) return false;
            }
            return true;
        }

        private static int CountOccupiedNeighbours(Vector2Int cell, HashSet<Vector2Int> occupied)
        {
            int count = 0;
            foreach (var delta in Deltas)
                if (occupied.Contains(cell + delta)) count++;
            return count;
        }

        private static int GetDirection(Vector2Int a, Vector2Int b)
        {
            if (b.y > a.y) return 0;
            if (b.x > a.x) return 1;
            if (b.y < a.y) return 2;
            return 3;
        }

        private static void Shuffle<T>(IList<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }

    internal static class Vector2IntDungeonExtensions
    {
        public static int ManhattanDistance(this Vector2Int a, Vector2Int b)
            => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }
}
