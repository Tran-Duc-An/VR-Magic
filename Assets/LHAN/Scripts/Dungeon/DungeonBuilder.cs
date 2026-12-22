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
        private readonly List<Material> generatedMaterials = new List<Material>();

        private Transform dungeonRoot;
        private Material floorMaterial;
        private Material corridorMaterial;
        private Material wallMaterial;
        private Material doorMaterial;
        private Material propMaterial;
        private Material propDarkMaterial;
        private Material propRedMaterial;
        private Material propLightMaterial;
        private Material propGoldMaterial;

        public void Build(FloorPlan plan, FloorRecipe recipe)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            Clear();

            Plan = plan;
            dungeonRoot = new GameObject("DungeonRoot").transform;
            dungeonRoot.SetParent(transform, false);

            CreateMaterials();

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

            foreach (var material in generatedMaterials)
                if (material != null) DestroyRuntimeObject(material);
            generatedMaterials.Clear();
            floorMaterial = null;
            corridorMaterial = null;
            wallMaterial = null;
            doorMaterial = null;
            propMaterial = null;
            propDarkMaterial = null;
            propRedMaterial = null;
            propLightMaterial = null;
            propGoldMaterial = null;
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

            var floorTiles = new List<CombineInstance>(sizeTiles * sizeTiles);
            float half = roomSize * 0.5f;
            for (int x = 0; x < sizeTiles; x++)
            for (int z = 0; z < sizeTiles; z++)
            {
                Vector3 centre = new Vector3(
                    (x - (sizeTiles - 1) * 0.5f) * TileSize,
                    -FloorThickness * 0.5f,
                    (z - (sizeTiles - 1) * 0.5f) * TileSize);
                AddBox(floorTiles, centre, new Vector3(TileSize, FloorThickness, TileSize));
            }

            Mesh floorMesh = Combine(floorTiles);
            var floorObject = AddMeshPart(root.transform, "FloorTiles", floorMesh, floorMaterial);
            floorObject.layer = LhanLayers.Ground;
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
                }
            }

            Mesh wallMesh = Combine(wallBoxes);
            var wallObject = AddMeshPart(root.transform, "WallModules", wallMesh, wallMaterial);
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
                            AddProp(roomRoot, "Pillar", local, new Vector3(1.2f, WallHeight, 1.2f), propMaterial, propRotation, true);
                            break;
                        case 'p':
                            AddProp(roomRoot, "DecoratedPillar", local, new Vector3(1.2f, WallHeight, 1.2f), propLightMaterial, propRotation, true);
                            break;
                        case 'B':
                            AddProp(roomRoot, "BarrelCluster", local, new Vector3(2f, 1.6f, 2f), propMaterial, propRotation);
                            AddDecor(roomRoot, "BarrelSmall", local + new Vector3(0.9f, 0.4f, 0f),
                                new Vector3(0.7f, 0.8f, 0.7f), propDarkMaterial);
                            break;
                        case 'X':
                            AddProp(roomRoot, "ExplosiveKeg", local, new Vector3(1.2f, 1.2f, 1.2f), propRedMaterial, propRotation);
                            break;
                        case 'C':
                            AddProp(roomRoot, "Crates", local, new Vector3(2f, 2f, 2f), propMaterial, propRotation);
                            break;
                        case 'c':
                            AddProp(roomRoot, "SmallCrate", local, new Vector3(1f, 1f, 1f), propMaterial, propRotation);
                            break;
                        case 'T':
                            AddProp(roomRoot, "LongTable", local, new Vector3(3.6f, 1f, 1.2f), propDarkMaterial, propRotation);
                            break;
                        case 'R':
                            AddProp(roomRoot, "Rubble", local, new Vector3(2.4f, 0.8f, 2.4f), propDarkMaterial, propRotation);
                            break;
                        case 'W':
                            AddProp(roomRoot, "LowWall", local, new Vector3(4f, 2f, 1f), propMaterial, propRotation);
                            break;
                        case 'L':
                        {
                            var prop = AddProp(roomRoot, "FloorTorch", local, new Vector3(0.6f, 1f, 0.6f), propLightMaterial, propRotation, true);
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
                            AddProp(roomRoot, "ShopPedestal", local, new Vector3(1.2f, 0.9f, 1.2f), propMaterial, propRotation);
                            runtime.PedestalPoints.Add(world);
                            break;
                        case 'N':
                            runtime.NpcPoints.Add(world);
                            break;
                        case 'O':
                            runtime.PortalPoints.Add(world);
                            break;
                        case 's':
                            AddDecor(roomRoot, "Bones", local + new Vector3(0f, 0.12f, 0f),
                                new Vector3(0.5f, 0.24f, 0.5f), propGoldMaterial);
                            break;
                        case 'K':
                            AddDecor(roomRoot, "SpikeTile", local + new Vector3(0f, 0.04f, 0f),
                                new Vector3(TileSize * 0.94f, 0.06f, TileSize * 0.94f), propRedMaterial);
                            break;
                        case 'G':
                            AddDecor(roomRoot, "GrateTile", local + new Vector3(0f, 0.03f, 0f),
                                new Vector3(TileSize * 0.94f, 0.05f, TileSize * 0.94f), propDarkMaterial);
                            break;
                    }
                }
            }
        }

        private GameObject AddProp(Transform parent, string propName, Vector3 localPosition, Vector3 size, Material material,
            Quaternion rotation, bool capsule = false)
        {
            var prop = new GameObject(propName);
            prop.transform.SetParent(parent, false);
            prop.transform.localPosition = localPosition;
            prop.transform.localRotation = rotation;
            prop.layer = LhanLayers.Cover;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(prop.transform, false);
            visual.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            visual.transform.localScale = size;
            visual.layer = LhanLayers.Cover;
            var filter = visual.AddComponent<MeshFilter>();
            filter.sharedMesh = GetCubeMesh();
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;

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

        private void AddDecor(Transform parent, string decorName, Vector3 localPosition, Vector3 size, Material material)
        {
            var decor = new GameObject(decorName);
            decor.transform.SetParent(parent, false);
            decor.transform.localPosition = localPosition;
            decor.transform.localScale = size;
            decor.layer = 0;
            var filter = decor.AddComponent<MeshFilter>();
            filter.sharedMesh = GetCubeMesh();
            var renderer = decor.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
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

                var floorTiles = new List<CombineInstance>(tileCount);
                var sideWalls = new List<CombineInstance>(tileCount * 2);
                float lateral = TileSize * 0.5f + WallThickness * 0.5f;
                for (int i = 0; i < tileCount; i++)
                {
                    float along = (i - (tileCount - 1) * 0.5f) * TileSize;
                    Vector3 tileCentre = delta.x != 0
                        ? new Vector3(along, -FloorThickness * 0.5f, 0f)
                        : new Vector3(0f, -FloorThickness * 0.5f, along);
                    AddBox(floorTiles, tileCentre, new Vector3(
                        delta.x != 0 ? TileSize : TileSize,
                        FloorThickness,
                        delta.x != 0 ? TileSize : TileSize));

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
                }

                Mesh floorMesh = Combine(floorTiles);
                var floorObject = AddMeshPart(corridorRoot.transform, "CorridorFloorTiles", floorMesh, corridorMaterial);
                floorObject.layer = LhanLayers.Ground;
                var floorCollider = floorObject.AddComponent<BoxCollider>();
                floorCollider.center = new Vector3(0f, -FloorThickness * 0.5f, 0f);
                floorCollider.size = delta.x != 0
                    ? new Vector3(length, FloorThickness, TileSize)
                    : new Vector3(TileSize, FloorThickness, length);

                Mesh wallMesh = Combine(sideWalls);
                var wallsObject = AddMeshPart(corridorRoot.transform, "CorridorSideWalls", wallMesh, wallMaterial);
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
            Vector3 position;
            Vector3 scale;
            if (direction.x != 0)
            {
                position = new Vector3(direction.x * (half + WallThickness * 0.15f), WallHeight * 0.5f, 0f);
                scale = new Vector3(0.3f, WallHeight, TileSize);
            }
            else
            {
                position = new Vector3(0f, WallHeight * 0.5f, direction.y * (half + WallThickness * 0.15f));
                scale = new Vector3(TileSize, WallHeight, 0.3f);
            }

            var doorObject = new GameObject("Door_" + (Dir)directionIndex);
            doorObject.transform.SetParent(roomRoot, false);
            doorObject.transform.localPosition = position;
            doorObject.transform.localScale = scale;
            doorObject.layer = LhanLayers.Wall;

            var filter = doorObject.AddComponent<MeshFilter>();
            filter.sharedMesh = GetCubeMesh();
            var renderer = doorObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = doorMaterial;
            var collider = doorObject.AddComponent<BoxCollider>();
            var controller = doorObject.AddComponent<DoorController>();
            controller.Setup(collider, renderer);
            runtime.Doors.Add(controller);
        }

        private void CreateMaterials()
        {
            floorMaterial = CreateMaterial("LHAN Dungeon Floor", new Color(0.16f, 0.15f, 0.17f));
            corridorMaterial = CreateMaterial("LHAN Dungeon Corridor", new Color(0.12f, 0.12f, 0.14f));
            wallMaterial = CreateMaterial("LHAN Dungeon Stone", new Color(0.24f, 0.23f, 0.27f));
            doorMaterial = CreateMaterial("LHAN Dungeon Door", new Color(0.32f, 0.09f, 0.045f));
            propMaterial = CreateMaterial("LHAN Dungeon Prop", new Color(0.36f, 0.29f, 0.22f));
            propDarkMaterial = CreateMaterial("LHAN Dungeon Prop Dark", new Color(0.22f, 0.19f, 0.16f));
            propRedMaterial = CreateMaterial("LHAN Dungeon Prop Red", new Color(1f, 0.271f, 0.227f)); // #FF453A
            propLightMaterial = CreateMaterial("LHAN Dungeon Prop Light", new Color(0.62f, 0.56f, 0.44f));
            propGoldMaterial = CreateMaterial("LHAN Dungeon Prop Bone", new Color(0.80f, 0.76f, 0.64f));
        }

        private Material CreateMaterial(string materialName, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var material = new Material(shader) { name = materialName, color = color };
            generatedMaterials.Add(material);
            return material;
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
            if (boxes.Count > 2500) mesh.indexFormat = IndexFormat.UInt32;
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
