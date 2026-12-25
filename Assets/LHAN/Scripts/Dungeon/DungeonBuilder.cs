using System;
using System.Collections.Generic;
using LHAN.Audio;
using LHAN.Combat;
using LHAN.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LHAN.Dungeon
{
    public sealed class RoomRuntime : MonoBehaviour
    {
        public RoomNode Node;
        public Bounds Interior;
        public bool Cleared;
        public bool Visited;
        public Vector3 CentreAnchor { get; set; }
        public Vector3 PlayerSpawn { get; set; }
        public readonly List<DoorController> Doors = new List<DoorController>();
        public readonly List<Vector3> SpawnPoints = new List<Vector3>();
        public readonly List<Vector3> PedestalPoints = new List<Vector3>();
        public readonly List<Vector3> NpcPoints = new List<Vector3>();
        public readonly List<Vector3> PortalPoints = new List<Vector3>();

        public void Lock()
        {
            foreach (var door in Doors) door?.SetState(DoorState.WaveLocked);
        }

        public void Unlock()
        {
            Cleared = true;
            foreach (var door in Doors) door?.SetState(DoorState.Open);
        }
    }

    public sealed class DoorController : MonoBehaviour
    {
        [SerializeField] private Collider doorCollider;
        [SerializeField] private Renderer doorRenderer;

        public DoorState State { get; private set; } = DoorState.Open;
        public bool IsPassable => State == DoorState.Open;

        public void Setup(Collider collider, Renderer renderer)
        {
            doorCollider = collider;
            doorRenderer = renderer;
            ApplyState();
        }

        public void SetState(DoorState state)
        {
            if (State == state)
            {
                ApplyState();
                return;
            }

            DoorState previous = State;
            State = state;
            ApplyState();

            if (state == DoorState.WaveLocked && previous != DoorState.WaveLocked)
                FindFirstObjectByType<AudioManager>()?.Play(SfxId.DoorClose, transform.position);
            else if (state == DoorState.Open && previous == DoorState.WaveLocked)
                FindFirstObjectByType<AudioManager>()?.Play(SfxId.DoorOpen, transform.position);
        }

        private void ApplyState()
        {
            if (doorCollider != null) doorCollider.enabled = !IsPassable;
            if (doorRenderer != null) doorRenderer.enabled = State == DoorState.WaveLocked;
        }
    }

    public sealed class CorridorRuntime : MonoBehaviour
    {
        public int RoomAId;
        public int RoomBId;
        public Bounds Bounds;
        public int FloorTileCount;
    }

    public sealed class DungeonBuilder : MonoBehaviour
    {
        public const float TileSize = 4f;
        public const float CellPitch = 40f;

        private const float WallHeight = 4f;
        private const float WallThickness = 1f;
        private const float FloorThickness = 0.2f;

        private static readonly Vector2Int[] DirectionDeltas =
        {
            new Vector2Int(0, 1),
            new Vector2Int(1, 0),
            new Vector2Int(0, -1),
            new Vector2Int(-1, 0)
        };

        private static Mesh sharedCubeMesh;

        public FloorPlan Plan { get; private set; }
        public IReadOnlyList<RoomRuntime> Rooms => rooms;
        public IReadOnlyList<CorridorRuntime> Corridors => corridors;

        private readonly List<RoomRuntime> rooms = new List<RoomRuntime>();
        private readonly List<CorridorRuntime> corridors = new List<CorridorRuntime>();
        private readonly List<Mesh> generatedMeshes = new List<Mesh>();

        private Transform dungeonRoot;
        private DungeonKit kit;
        private System.Random dressing;

        public void Build(FloorPlan plan, FloorRecipe recipe)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            Clear();

            Plan = plan;
            dungeonRoot = new GameObject("DungeonRoot").transform;
            dungeonRoot.SetParent(transform, false);

            kit = DungeonKit.Load();
            if (kit == null) throw new InvalidOperationException("Missing Resources/" + DungeonKit.ResourcePath + "; run LHAN > Build > World Kit and Daylight.");
            dressing = Rng.For(plan.Seed, plan.FloorIndex, RngStream.Decor, 11);

            var templates = CollectTemplates(recipe);
            var nodesById = new Dictionary<int, RoomNode>(plan.Rooms.Count);
            var runtimesById = new Dictionary<int, RoomRuntime>(plan.Rooms.Count);
            var validDoors = CollectValidDoors(plan, nodesById);

            foreach (var node in plan.Rooms)
            {
                if (node == null || runtimesById.ContainsKey(node.Id)) continue;
                templates.TryGetValue(node.TemplateId ?? string.Empty, out RoomTemplate template);
                int sizeTiles = template != null && template.rows != null && template.rows.Length > 0
                    ? template.rows.Length
                    : RoomSizeInTiles(node.Type);
                var room = BuildRoom(node, sizeTiles, validDoors, template);
                rooms.Add(room);
                runtimesById.Add(node.Id, room);
            }

            BuildCorridors(plan, runtimesById);
            BuildSurroundings();
        }

        public void Clear()
        {
            if (dungeonRoot != null) DestroyRuntimeObject(dungeonRoot.gameObject);
            dungeonRoot = null;
            rooms.Clear();
            corridors.Clear();
            Plan = null;

            foreach (var mesh in generatedMeshes)
                if (mesh != null) DestroyRuntimeObject(mesh);
            generatedMeshes.Clear();
        }

        public RoomRuntime RoomAt(Vector3 worldPos)
        {
            foreach (var room in rooms)
                if (room != null && room.Interior.Contains(worldPos)) return room;
            return null;
        }

        private static Dictionary<string, RoomTemplate> CollectTemplates(FloorRecipe recipe)
        {
            var templates = new Dictionary<string, RoomTemplate>(StringComparer.Ordinal);
            if (recipe == null) return templates;
            AddTemplates(templates, recipe.combatTemplates);
            AddTemplates(templates, recipe.smallTemplates);
            if (recipe.specialTemplate != null) templates[recipe.specialTemplate.id] = recipe.specialTemplate;
            if (recipe.bossTemplate != null) templates[recipe.bossTemplate.id] = recipe.bossTemplate;
            if (recipe.hubTemplate != null) templates[recipe.hubTemplate.id] = recipe.hubTemplate;
            return templates;
        }

        private static void AddTemplates(Dictionary<string, RoomTemplate> templates, RoomTemplate[] list)
        {
            if (list == null) return;
            foreach (var template in list)
                if (template != null) templates[template.id] = template;
        }

        private RoomRuntime BuildRoom(RoomNode node, int sizeTiles, HashSet<long> validDoors, RoomTemplate template)
        {
            var root = new GameObject("Room_" + node.Id + "_" + node.Type);
            root.transform.SetParent(dungeonRoot, false);
            root.transform.localPosition = GridToLocal(node.Cell);
            root.layer = LhanLayers.Ground;

            var runtime = root.AddComponent<RoomRuntime>();
            runtime.Node = node;
            float roomSize = sizeTiles * TileSize;
            runtime.Interior = new Bounds(root.transform.position + Vector3.up,
                new Vector3(roomSize, WallHeight, roomSize));

            var look = new List<CombineInstance>(sizeTiles * sizeTiles * 2);
            float half = roomSize * 0.5f;
            for (int x = 0; x < sizeTiles; x++)
            for (int z = 0; z < sizeTiles; z++)
            {
                bool lane = x == sizeTiles / 2 || z == sizeTiles / 2;
                bool edge = x == 0 || z == 0 || x == sizeTiles - 1 || z == sizeTiles - 1;
                AddPiece(look, edge && !lane ? "FloorEdge" : "Floor",
                    new Vector3((x - (sizeTiles - 1) * 0.5f) * TileSize, 0f, (z - (sizeTiles - 1) * 0.5f) * TileSize), 0f);
            }

            var floorCollider = root.AddComponent<BoxCollider>();
            floorCollider.center = new Vector3(0f, -FloorThickness * 0.5f, 0f);
            floorCollider.size = new Vector3(roomSize, FloorThickness, roomSize);

            var wallBoxes = new List<CombineInstance>(sizeTiles * 4);
            for (int d = 0; d < DirectionDeltas.Length; d++)
            {
                Vector2Int direction = DirectionDeltas[d];
                for (int i = 0; i < sizeTiles; i++)
                {
                    if (i == sizeTiles / 2 && validDoors.Contains(DoorKey(node.Id, d))) continue;

                    float offset = (i - (sizeTiles - 1) * 0.5f) * TileSize;
                    Vector3 centre = direction.x != 0
                        ? new Vector3(direction.x * (half + WallThickness * 0.5f), WallHeight * 0.5f, offset)
                        : new Vector3(offset, WallHeight * 0.5f, direction.y * (half + WallThickness * 0.5f));
                    Vector3 size = direction.x != 0
                        ? new Vector3(WallThickness, WallHeight, TileSize)
                        : new Vector3(TileSize, WallHeight, WallThickness);
                    AddBox(wallBoxes, centre, size);

                    // The front of a wall piece is +Z, so it is turned to face the room.
                    float yaw = Quaternion.LookRotation(new Vector3(-direction.x, 0f, -direction.y)).eulerAngles.y;
                    var foot = new Vector3(centre.x, 0f, centre.z);
                    AddPiece(look, "Wall", foot, yaw);
                    if (i == 0 || i == sizeTiles - 1 || Mathf.Abs(i - sizeTiles / 2) == 1 && validDoors.Contains(DoorKey(node.Id, d))) continue;
                    double roll = dressing.NextDouble();
                    if (roll < 0.34) AddPiece(look, "Banner", foot, yaw);
                    else if (roll < 0.46) AddPiece(look, "WallArms", foot, yaw);
                    else if (roll < 0.62) AddPiece(look, "WallTorch", foot, yaw);
                }

                if (!validDoors.Contains(DoorKey(node.Id, d))) continue;
                foreach (int side in new[] { -1, 1 })
                    AddPiece(look, "DoorPost", direction.x != 0
                        ? new Vector3(direction.x * (half + WallThickness * 0.5f), 0f, side * TileSize * 0.5f)
                        : new Vector3(side * TileSize * 0.5f, 0f, direction.y * (half + WallThickness * 0.5f)), direction.x != 0 ? 90f : 0f);
            }
            foreach (int cx in new[] { -1, 1 })
                foreach (int cz in new[] { -1, 1 })
                    AddPiece(look, "Post", new Vector3(cx * (half + WallThickness * 0.5f), 0f, cz * (half + WallThickness * 0.5f)), 0f);
            AddMeshPart(root.transform, "Stone", Combine(look), stone).layer = LhanLayers.Ground;

            // What you see has gaps and cracks; what you bump into is a plain box.
            Mesh wallMesh = Combine(wallBoxes);
            var wallObject = new GameObject("WallModules");
            wallObject.transform.SetParent(root.transform, false);
            wallObject.layer = LhanLayers.Wall;
            if (wallMesh.vertexCount > 0)
            {
                var wallCollider = wallObject.AddComponent<MeshCollider>();
                wallCollider.sharedMesh = wallMesh;
            }

            if (template != null && template.rows != null && template.rows.Length == sizeTiles)
                BuildTemplateContent(root.transform, runtime, node, template);

            for (int d = 0; d < DirectionDeltas.Length; d++)
                if (validDoors.Contains(DoorKey(node.Id, d)))
                    CreateDoor(root.transform, runtime, node, d, half);

            return runtime;
        }

        /// <summary>Places props, spawn points and the centrepiece anchor from the template grid (§3.5–3.7).</summary>
        private void BuildTemplateContent(Transform roomRoot, RoomRuntime runtime, RoomNode node, RoomTemplate template)
        {
            string[] grid = RoomTemplateRules.Grid(template);
            int size = grid.Length;
            int middle = (size - 1) / 2;
            int quarterTurns = ((node.Rotation % 360) + 360) % 360 / 90;
            Quaternion propRotation = Quaternion.Euler(0f, quarterTurns * 90f, 0f);

            for (int row = 0; row < size; row++)
            {
                string line = grid[row];
                if (line.Length != size) continue;
                for (int col = 0; col < size; col++)
                {
                    int gx = col - middle;
                    int gz = middle - row; // row 0 is the north edge
                    if (node.Mirror) gx = -gx;
                    for (int t = 0; t < quarterTurns; t++)
                    {
                        int nx = gz;
                        int nz = -gx;
                        gx = nx;
                        gz = nz;
                    }

                    Vector3 local = new Vector3(gx * TileSize, 0f, gz * TileSize);
                    Vector3 world = roomRoot.position + local;
                    switch (line[col])
                    {
                        case 'S':
                            runtime.SpawnPoints.Add(world);
                            break;
                        case '@':
                            runtime.CentreAnchor = world;
                            if (node.Type == RoomType.Spawn) runtime.PlayerSpawn = world;
                            if (node.Type == RoomType.Portal) runtime.PortalPoints.Add(world);
                            break;
                        case 'P':
                            AddProp(roomRoot, "Pillar", local, new Vector3(1.2f, WallHeight, 1.2f), propRotation, true);
                            break;
                        case 'p':
                            AddProp(roomRoot, "DecoratedPillar", local, new Vector3(1.2f, WallHeight, 1.2f), propRotation, true);
                            break;
                        case 'B':
                            AddProp(roomRoot, "BarrelCluster", local, new Vector3(2f, 1.8f, 1.8f), propRotation);
                            break;
                        case 'X':
                            AddProp(roomRoot, "ExplosiveKeg", local, new Vector3(2.1f, 1.3f, 1.2f), propRotation);
                            break;
                        case 'C':
                            AddProp(roomRoot, "Crates", local, new Vector3(2f, 2f, 2f), propRotation);
                            break;
                        case 'c':
                            AddProp(roomRoot, "SmallCrate", local, new Vector3(1f, 1f, 1f), propRotation);
                            break;
                        case 'T':
                            AddProp(roomRoot, "LongTable", local, new Vector3(3.5f, 1f, 1.7f), propRotation);
                            break;
                        case 'R':
                            AddProp(roomRoot, "Rubble", local, new Vector3(2.4f, 1f, 2.2f), propRotation);
                            break;
                        case 'W':
                            AddProp(roomRoot, "LowWall", local, new Vector3(4f, 2f, 1f), propRotation);
                            break;
                        case 'L':
                        {
                            var prop = AddProp(roomRoot, "FloorTorch", local, new Vector3(0.6f, 1.1f, 0.6f), propRotation, true);
                            if (Daylight.Everywhere) break;
                            var lightObject = new GameObject("TorchLight");
                            lightObject.transform.SetParent(prop.transform, false);
                            lightObject.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                            var light = lightObject.AddComponent<Light>();
                            light.type = LightType.Point;
                            light.color = new Color(1f, 0.541f, 0.239f); // #FF8A3D
                            light.intensity = 5f;
                            light.range = 7f;
                            light.shadows = LightShadows.None;
                            break;
                        }
                        case '$':
                            AddProp(roomRoot, "ShopPedestal", local, new Vector3(1.2f, 1.1f, 1.2f), propRotation);
                            runtime.PedestalPoints.Add(world);
                            break;
                        case 'N':
                            runtime.NpcPoints.Add(world);
                            break;
                        case 'O':
                            runtime.PortalPoints.Add(world);
                            break;
                        case 's':
                            kit.Place("Bones", roomRoot, local, dressing.Next(360), dressing);
                            break;
                        case 'K':
                            kit.Place("SpikeTile", roomRoot, local, 0f, dressing);
                            break;
                        case 'G':
                            kit.Place("GrateTile", roomRoot, local, 0f, dressing);
                            break;
                    }
                }
            }
        }

        private GameObject AddProp(Transform parent, string propName, Vector3 localPosition, Vector3 size, Quaternion rotation, bool capsule = false)
        {
            var prop = kit.Place(propName, parent, localPosition, rotation.eulerAngles.y, dressing);
            foreach (var part in prop.GetComponentsInChildren<Transform>()) part.gameObject.layer = LhanLayers.Cover;
            if (capsule)
            {
                var added = prop.AddComponent<CapsuleCollider>();
                added.center = new Vector3(0f, size.y * 0.5f, 0f);
                added.radius = Mathf.Min(size.x, size.z) * 0.5f;
                added.height = size.y;
            }
            else
            {
                var added = prop.AddComponent<BoxCollider>();
                added.center = new Vector3(0f, size.y * 0.5f, 0f);
                added.size = size;
            }
            return prop;
        }

        private const float WoodMargin = 34f, WoodStep = 6.5f, WoodClearance = 5f;

        /// <summary>Grass and trees outside the walls, so the open sky is over a place and not over nothing. Nobody can walk there.</summary>
        private void BuildSurroundings()
        {
            if (rooms.Count == 0) return;
            var taken = new List<Bounds>();
            foreach (var room in rooms) taken.Add(room.Interior);
            foreach (var corridor in corridors) taken.Add(corridor.Bounds);
            var all = taken[0];
            foreach (var area in taken) all.Encapsulate(area);

            var ground = AddMeshPart(dungeonRoot, "Grass", Combine(new List<CombineInstance>
            {
                new CombineInstance { mesh = GetCubeMesh(), transform = Matrix4x4.TRS(new Vector3(all.center.x, -0.4f, all.center.z), Quaternion.identity, new Vector3(900f, 0.5f, 900f)) }
            }), kit.grass);
            ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // One mesh per 40 m square, so what is behind the camera is not drawn.
            var chunks = new Dictionary<Vector2Int, List<CombineInstance>>();
            Material wood = null;
            for (float x = all.min.x - WoodMargin; x < all.max.x + WoodMargin; x += WoodStep)
            for (float z = all.min.z - WoodMargin; z < all.max.z + WoodMargin; z += WoodStep)
            {
                var at = new Vector3(x + ((float)dressing.NextDouble() - 0.5f) * WoodStep, -0.15f, z + ((float)dressing.NextDouble() - 0.5f) * WoodStep);
                bool free = true;
                foreach (var area in taken)
                    if (at.x > area.min.x - WoodClearance && at.x < area.max.x + WoodClearance && at.z > area.min.z - WoodClearance && at.z < area.max.z + WoodClearance) { free = false; break; }
                if (!free) continue;
                double roll = dressing.NextDouble();
                string id = roll < 0.55 ? "Tree" : roll < 0.75 ? "Bush" : roll < 0.8 ? "Rock" : null;
                if (id == null || !kit.Pick(id, dressing, out KitPiece piece)) continue;
                wood = piece.material;
                var key = new Vector2Int(Mathf.FloorToInt(x / CellPitch), Mathf.FloorToInt(z / CellPitch));
                if (!chunks.TryGetValue(key, out var list)) chunks.Add(key, list = new List<CombineInstance>());
                float size = 0.8f + (float)dressing.NextDouble() * 0.5f;
                list.Add(new CombineInstance { mesh = piece.mesh, transform = Matrix4x4.TRS(at, Quaternion.Euler(0f, dressing.Next(360), 0f), Vector3.one * size) * piece.Matrix });
            }
            foreach (var chunk in chunks) AddMeshPart(dungeonRoot, "Wood", Combine(chunk.Value), wood);
        }

        private void BuildCorridors(FloorPlan plan, Dictionary<int, RoomRuntime> roomsById)
        {
            foreach (var edge in plan.Edges)
            {
                if (edge.a == edge.b ||
                    !roomsById.TryGetValue(edge.a, out RoomRuntime roomA) ||
                    !roomsById.TryGetValue(edge.b, out RoomRuntime roomB))
                    continue;

                int direction = GetDirection(roomA.Node.Cell, roomB.Node.Cell);
                if (direction < 0 ||
                    !roomA.Node.Door[direction] ||
                    !roomB.Node.Door[(direction + 2) % 4])
                    continue;

                Vector2Int delta = DirectionDeltas[direction];
                int sizeA = RoomSizeInTiles(roomA.Node.Type);
                int sizeB = RoomSizeInTiles(roomB.Node.Type);
                float length = CellPitch - (sizeA + sizeB) * TileSize * 0.5f;
                int tileCount = Mathf.RoundToInt(length / TileSize);
                if (tileCount <= 0 || !Mathf.Approximately(length, tileCount * TileSize)) continue;

                Vector3 centre = (roomA.transform.localPosition + roomB.transform.localPosition) * 0.5f +
                    new Vector3(delta.x, 0f, delta.y) * (sizeA - sizeB) * TileSize * 0.25f;
                var corridorRoot = new GameObject("Corridor_" + edge.a + "_" + edge.b);
                corridorRoot.transform.SetParent(dungeonRoot, false);
                corridorRoot.transform.localPosition = centre;
                var runtime = corridorRoot.AddComponent<CorridorRuntime>();
                runtime.RoomAId = edge.a;
                runtime.RoomBId = edge.b;
                runtime.FloorTileCount = tileCount;
                runtime.Bounds = new Bounds(corridorRoot.transform.position,
                    delta.x != 0
                        ? new Vector3(length, WallHeight, TileSize)
                        : new Vector3(TileSize, WallHeight, length));

                var look = new List<CombineInstance>(tileCount * 3);
                var sideWalls = new List<CombineInstance>(tileCount * 2);
                float lateral = TileSize * 0.5f + WallThickness * 0.5f;
                for (int i = 0; i < tileCount; i++)
                {
                    float along = (i - (tileCount - 1) * 0.5f) * TileSize;
                    AddPiece(look, "Floor", delta.x != 0 ? new Vector3(along, 0f, 0f) : new Vector3(0f, 0f, along), 0f);

                    Vector3 sideA = delta.x != 0
                        ? new Vector3(along, WallHeight * 0.5f, -lateral)
                        : new Vector3(-lateral, WallHeight * 0.5f, along);
                    Vector3 sideB = delta.x != 0
                        ? new Vector3(along, WallHeight * 0.5f, lateral)
                        : new Vector3(lateral, WallHeight * 0.5f, along);
                    Vector3 sideSize = delta.x != 0
                        ? new Vector3(TileSize, WallHeight, WallThickness)
                        : new Vector3(WallThickness, WallHeight, TileSize);
                    AddBox(sideWalls, sideA, sideSize);
                    AddBox(sideWalls, sideB, sideSize);
                    AddPiece(look, "Wall", new Vector3(sideA.x, 0f, sideA.z), delta.x != 0 ? 0f : 90f);
                    AddPiece(look, "Wall", new Vector3(sideB.x, 0f, sideB.z), delta.x != 0 ? 180f : 270f);
                }

                var floorObject = AddMeshPart(corridorRoot.transform, "CorridorStone", Combine(look), stone);
                floorObject.layer = LhanLayers.Ground;
                var floorCollider = floorObject.AddComponent<BoxCollider>();
                floorCollider.center = new Vector3(0f, -FloorThickness * 0.5f, 0f);
                floorCollider.size = delta.x != 0
                    ? new Vector3(length, FloorThickness, TileSize)
                    : new Vector3(TileSize, FloorThickness, length);

                Mesh wallMesh = Combine(sideWalls);
                var wallsObject = new GameObject("CorridorSideWalls");
                wallsObject.transform.SetParent(corridorRoot.transform, false);
                wallsObject.layer = LhanLayers.Wall;
                var wallsCollider = wallsObject.AddComponent<MeshCollider>();
                wallsCollider.sharedMesh = wallMesh;
                corridors.Add(runtime);
            }
        }

        private HashSet<long> CollectValidDoors(FloorPlan plan, Dictionary<int, RoomNode> nodesById)
        {
            foreach (var node in plan.Rooms)
                if (node != null && !nodesById.ContainsKey(node.Id))
                    nodesById.Add(node.Id, node);

            var validDoors = new HashSet<long>();
            foreach (var edge in plan.Edges)
            {
                if (edge.a == edge.b ||
                    !nodesById.TryGetValue(edge.a, out RoomNode a) ||
                    !nodesById.TryGetValue(edge.b, out RoomNode b))
                    continue;

                int direction = GetDirection(a.Cell, b.Cell);
                if (direction < 0 ||
                    !a.Door[direction] ||
                    !b.Door[(direction + 2) % 4])
                    continue;

                validDoors.Add(DoorKey(a.Id, direction));
                validDoors.Add(DoorKey(b.Id, (direction + 2) % 4));
            }
            return validDoors;
        }

        private void CreateDoor(Transform roomRoot, RoomRuntime runtime, RoomNode node, int directionIndex, float half)
        {
            Vector2Int direction = DirectionDeltas[directionIndex];
            bool sideways = direction.x != 0;
            float reach = half + WallThickness * 0.15f;
            var doorObject = new GameObject("Door_" + (Dir)directionIndex);
            doorObject.transform.SetParent(roomRoot, false);
            doorObject.transform.localPosition = new Vector3(direction.x * reach, WallHeight * 0.5f, direction.y * reach);
            doorObject.transform.localRotation = Quaternion.Euler(0f, sideways ? 90f : 0f, 0f);
            doorObject.layer = LhanLayers.Wall;

            kit.Pick("Portcullis", dressing, out KitPiece bars);
            doorObject.AddComponent<MeshFilter>().sharedMesh = bars.mesh;
            var renderer = doorObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = bars.material;
            var collider = doorObject.AddComponent<BoxCollider>();
            collider.center = Vector3.zero;
            collider.size = new Vector3(TileSize, WallHeight, 0.3f);
            var controller = doorObject.AddComponent<DoorController>();
            controller.Setup(collider, renderer);
            runtime.Doors.Add(controller);
        }

        private Material stone;

        private void AddPiece(List<CombineInstance> into, string id, Vector3 at, float yaw)
        {
            if (!kit.Pick(id, dressing, out KitPiece piece)) return;
            stone = piece.material; // walls, floors and what hangs on them share one texture
            into.Add(new CombineInstance { mesh = piece.mesh, transform = Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), Vector3.one) * piece.Matrix });
        }

        private GameObject AddMeshPart(Transform parent, string partName, Mesh mesh, Material material)
        {
            var part = new GameObject(partName);
            part.transform.SetParent(parent, false);
            var filter = part.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return part;
        }

        private Mesh Combine(List<CombineInstance> boxes)
        {
            var mesh = new Mesh { name = "LHAN Dungeon Geometry" };
            mesh.indexFormat = IndexFormat.UInt32;
            if (boxes.Count > 0) mesh.CombineMeshes(boxes.ToArray(), true, true);
            generatedMeshes.Add(mesh);
            return mesh;
        }

        private static void AddBox(List<CombineInstance> boxes, Vector3 centre, Vector3 size)
        {
            boxes.Add(new CombineInstance
            {
                mesh = GetCubeMesh(),
                transform = Matrix4x4.TRS(centre, Quaternion.identity, size)
            });
        }

        private static Mesh GetCubeMesh()
        {
            if (sharedCubeMesh != null) return sharedCubeMesh;
            var temporary = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sharedCubeMesh = temporary.GetComponent<MeshFilter>().sharedMesh;
            DestroyRuntimeObject(temporary);
            return sharedCubeMesh;
        }

        private static int RoomSizeInTiles(RoomType type)
        {
            switch (type)
            {
                case RoomType.Boss: return 9;
                case RoomType.Combat:
                case RoomType.Champion:
                case RoomType.Special: return 7;
                default: return 5;
            }
        }

        private static int GetDirection(Vector2Int from, Vector2Int to)
        {
            Vector2Int delta = to - from;
            for (int i = 0; i < DirectionDeltas.Length; i++)
                if (delta == DirectionDeltas[i]) return i;
            return -1;
        }

        private static long DoorKey(int roomId, int direction)
            => ((long)roomId << 32) | (uint)direction;

        private static Vector3 GridToLocal(Vector2Int cell)
            => new Vector3((cell.x - 4) * CellPitch, 0f, (cell.y - 4) * CellPitch);

        private static void DestroyRuntimeObject(UnityEngine.Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private void OnDestroy()
        {
            Clear();
        }
    }
}
