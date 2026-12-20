using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    public enum RoomType { Spawn, Combat, Champion, Chest, Shop, Special, Boss, Portal }

    /// <summary>One room in the floor graph: grid cell, type, and which of its 4 sockets connect.</summary>
    [Serializable]
    public class RoomNode
    {
        public Vector2Int cell;
        public RoomType type;
        public string displayName;
        public bool boss;
        public bool locked;
        public bool cleared;
        public bool visited;
        public bool connected;      // reachable from spawn
        // connection[i]: 0=+X(East), 1=-X(West), 2=+Z(North), 3=-Z(South)
        public readonly bool[] connections = new bool[4];
        public readonly List<RoomNode> neighbors = new List<RoomNode>();
        public Vector3 center => new Vector3(cell.x * DungeonGraphGenerator.RoomSize, 0f, cell.y * DungeonGraphGenerator.RoomSize);
        public int enemyCount;
        public float difficulty;
    }

    /// <summary>
    /// Seeded procedural floor graph. Always: 1 Spawn, 2 required Combat (3 on boss floor),
    /// 0-2 optional Combat/Champion, 1 Chest/Shop, 1 Special (!), 1 Portal/Boss room. Grows
    /// 1-3 branches off the first Combat room, guaranteeing >= 5 rooms. System.Random(seed) so
    /// layouts replay deterministically.
    /// </summary>
    public class DungeonGraphGenerator
    {
        public const float RoomSize = 20f;

        private static readonly Vector2Int[] Dir =
        {
            new Vector2Int(1, 0),   // East
            new Vector2Int(-1, 0),  // West
            new Vector2Int(0, 1),   // North
            new Vector2Int(0, -1),  // South
        };
        private static readonly string[] OppositeDirName = { "West", "East", "South", "North" };
        private static readonly string[] DirName = { "East", "West", "North", "South" };

        private static readonly string[] SpawnNames = { "Entry Courtyard", "The Crank Rig", "Gatehouse", "Bell Courtyard" };
        private static readonly string[] CombatNames =
            { "Hall of Bones", "The Chapel", "Rusted Vault", "Bone Gallery", "The Sunken Stair", "Cracked Altar", "Ash Gallery" };
        private static readonly string[] ChampionNames =
            { "The Bone Warden's Guard", "Champion of the Crypt", "Iron Sentinel", "Hollow Knight" };
        private static readonly string[] ChestNames = { "Treasure Vault", "The Miser's Chest", "Glint Hoard" };
        private static readonly string[] SpecialNames = { "The Shrine", "The Forge", "The Healing Well", "The Whispering Well" };
        private static readonly string[] BossNames = { "The Warden", "The Bone Choir", "The Iron Saint", "The Last Bell", "The Crank King" };

        public int Seed;
        public int Floor;
        public bool BossFloor;
        public int TotalFloors;
        public readonly List<RoomNode> Rooms = new List<RoomNode>();
        public RoomNode SpawnRoom;
        public RoomNode BossRoom;
        public RoomNode ChestRoom;
        public RoomNode SpecialRoom;

        private readonly System.Random rng;

        public DungeonGraphGenerator(int seed, int floor, bool bossFloor, int totalFloors)
        {
            Seed = seed;
            Floor = floor;
            BossFloor = bossFloor;
            TotalFloors = totalFloors;
            rng = new System.Random(seed);
        }

        public void Generate()
        {
            Rooms.Clear();
            SpawnRoom = BossRoom = ChestRoom = SpecialRoom = null;

            // 1) Spawn at origin.
            var spawn = Add(Vector2Int.zero, RoomType.Spawn, Pick(SpawnNames), false);
            SpawnRoom = spawn;

            // 2) First Combat room in a random cardinal direction from Spawn.
            int firstDir = rng.Next(4);
            var combat1 = Add(spawn.cell + Dir[firstDir], RoomType.Combat, Pick(CombatNames), false);
            Connect(spawn, combat1, firstDir);

            // 3) Grow 1-3 branches off Combat1 using a frontier random walk.
            int branches = 1 + rng.Next(3);
            var frontier = new List<Vector2Int> { combat1.cell };
            int placedCombat = 1;
            int targetCombat = BossFloor ? 3 : 2;
            int maxOptional = 2;
            int optionalPlaced = 0;

            while (frontier.Count > 0)
            {
                int idx = rng.Next(frontier.Count);
                var curCell = frontier[idx];
                frontier.RemoveAt(idx);
                var cur = FindRoom(curCell);
                if (cur == null) continue;

                // Each frontier cell spawns 0-2 new branches.
                int newBranches = rng.Next(3);
                for (int b = 0; b < newBranches; b++)
                {
                    int d = rng.Next(4);
                    var nextCell = curCell + Dir[d];
                    if (FindRoom(nextCell) != null) continue;
                    if (Rooms.Count >= 14) break; // cap floor size

                    bool isCombat = placedCombat < targetCombat && rng.Next(3) == 0;
                    bool isOptional = !isCombat && optionalPlaced < maxOptional && rng.Next(2) == 0;
                    RoomType type;
                    if (isCombat) { type = RoomType.Combat; placedCombat++; }
                    else if (isOptional) { type = RoomType.Champion; optionalPlaced++; }
                    else type = RoomType.Combat;

                    var next = Add(nextCell, type, type == RoomType.Champion ? Pick(ChampionNames) : Pick(CombatNames), false);
                    Connect(cur, next, d);
                    frontier.Add(nextCell);
                }
            }

            // Guarantee required combat count: extend from combat1 if short.
            while (placedCombat < targetCombat && Rooms.Count < 14)
            {
                var baseRoom = combat1;
                var dirs = Shuffle(Dir);
                bool extended = false;
                foreach (var d in dirs)
                {
                    var nextCell = baseRoom.cell + d;
                    if (FindRoom(nextCell) != null) continue;
                    var next = Add(nextCell, RoomType.Combat, Pick(CombatNames), false);
                    Connect(baseRoom, next, Array.IndexOf(Dir, d));
                    placedCombat++;
                    extended = true;
                    break;
                }
                if (!extended) break;
            }

            // Ensure at least 5 rooms total.
            while (Rooms.Count < 5 && Rooms.Count < 14)
            {
                var cur = Rooms[rng.Next(Rooms.Count)];
                var dirs = Shuffle(Dir);
                bool added = false;
                foreach (var d in dirs)
                {
                    var nextCell = cur.cell + d;
                    if (FindRoom(nextCell) != null) continue;
                    var type = Rooms.Count < 8 ? RoomType.Combat : RoomType.Combat;
                    var next = Add(nextCell, type, Pick(CombatNames), false);
                    Connect(cur, next, Array.IndexOf(Dir, d));
                    added = true;
                    break;
                }
                if (!added) break;
            }

            // 4) Assign special rooms: Boss at the farthest reachable cell, Chest + Special nearby.
            AssignSpecialRooms();
            MarkConnected();
        }

        private RoomNode Add(Vector2Int cell, RoomType type, string name, bool boss)
        {
            var node = new RoomNode
            {
                cell = cell,
                type = type,
                displayName = name,
                boss = boss,
                difficulty = 1f + 0.35f * (Floor - 1) + (boss ? 1f : 0f),
            };
            Rooms.Add(node);
            return node;
        }

        private RoomNode FindRoom(Vector2Int cell)
        {
            foreach (var r in Rooms) if (r.cell == cell) return r;
            return null;
        }

        private void Connect(RoomNode a, RoomNode b, int dirIndex)
        {
            a.connections[dirIndex] = true;
            int opp = Opposite(dirIndex);
            b.connections[opp] = true;
            if (!a.neighbors.Contains(b)) a.neighbors.Add(b);
            if (!b.neighbors.Contains(a)) b.neighbors.Add(a);
        }

        private static int Opposite(int dirIndex) => dirIndex ^ 1;

        private T Pick<T>(T[] array) => array[rng.Next(array.Length)];

        private Vector2Int[] Shuffle(Vector2Int[] array)
        {
            var copy = (Vector2Int[])array.Clone();
            for (int i = copy.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var tmp = copy[i]; copy[i] = copy[j]; copy[j] = tmp;
            }
            return copy;
        }

        private void AssignSpecialRooms()
        {
            // Boss: farthest reachable room from spawn (by cell distance).
            RoomNode farthest = null; int bestDist = -1;
            foreach (var r in Rooms)
            {
                if (r.type == RoomType.Spawn) continue;
                int d = Mathf.Abs(r.cell.x) + Mathf.Abs(r.cell.y);
                if (d > bestDist) { bestDist = d; farthest = r; }
            }
            if (farthest != null)
            {
                farthest.type = RoomType.Boss;
                farthest.boss = true;
                farthest.displayName = Pick(BossNames);
                BossRoom = farthest;
            }

            // Chest: a non-boss, non-spawn room.
            foreach (var r in Rooms)
            {
                if (r != SpawnRoom && r != BossRoom && r.type != RoomType.Champion)
                {
                    r.type = RoomType.Chest;
                    r.displayName = Pick(ChestNames);
                    ChestRoom = r;
                    break;
                }
            }

            // Special: another non-boss, non-spawn, non-chest room.
            foreach (var r in Rooms)
            {
                if (r != SpawnRoom && r != BossRoom && r != ChestRoom && r.type != RoomType.Champion)
                {
                    r.type = RoomType.Special;
                    r.displayName = Pick(SpecialNames);
                    SpecialRoom = r;
                    break;
                }
            }
        }

        private void MarkConnected()
        {
            // BFS from spawn over open connections.
            var seen = new HashSet<RoomNode> { SpawnRoom };
            var queue = new Queue<RoomNode>();
            queue.Enqueue(SpawnRoom);
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                cur.connected = true;
                for (int i = 0; i < 4; i++)
                {
                    if (!cur.connections[i]) continue;
                    var next = NeighborInDir(cur, i);
                    if (next != null && !seen.Contains(next))
                    {
                        seen.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }
        }

        private RoomNode NeighborInDir(RoomNode r, int dirIndex)
        {
            var target = r.cell + Dir[dirIndex];
            foreach (var n in Rooms) if (n.cell == target) return n;
            return null;
        }

        public int RequiredCombatCount => BossFloor ? 3 : 2;
    }
}
