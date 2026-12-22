using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using UnityEngine.SceneManagement;

namespace CyclingToWalking.HandSpells
{
    public enum CrankGameState { Title, Playing, BuffSelect, Victory, Defeat }

    /// <summary>
    /// Crank Knight: a small offline 3D dungeon crawler (Soul Knight rooms, third-person camera).
    /// Builds the dungeon from primitives at startup (4 rooms: entrance, two fight rooms, boss),
    /// spawns the knight and enemies, opens/closes doors like Soul Knight, and runs combat with
    /// the existing hand-gesture spells. Movement comes from CrankFeedClient (CrankLink app).
    /// </summary>
    public class CrankKnightGame : MonoBehaviour
    {
        [Header("Scene references (set by CrankKnightSetup)")]
        public CrankFeedClient crank;
        public SpellCaster caster;
        public HandLoadout loadout;
        public HandTrackingHub hub;
        public GestureEngine engine;
        public Transform cameraTransform;

        [Header("Materials (set by CrankKnightSetup)")]
        public Material floorMat, floorAltMat, wallMat, pillarMat, doorMat, torchMat;
        public Material playerMat, playerAccentMat, darkMat, enemyMat, casterMat, bossMat, eyeMat;
        public Material projectileMat, coinMat, healthMat, healthBackMat;

        [Header("Rules")]
        public float roomSize = 20f;
        public float wallHeight = 4.6f;
        public float doorWidth = 3.4f;
        public float doorHeight = 3.7f;

        [Header("Roguelike run")]
        [Tooltip("Floors in one run: the boss of the last floor ends the run.")]
        public int totalFloors = 3;

        [Header("Buffs (1-of-3 end-of-floor picks)")]
        [SerializeField] private BuffDef[] buffPool;
        [SerializeField] private int buffsOffered = 3;

        public event Action<BuffDef[]> ShowBuffSelect;

        private const float InnerHalf = 9.3f;

        private class Room
        {
            public string name;
            public int index;
            public Vector2Int cell;
            public Vector3 center;
            public bool boss, locked, cleared, visited;
            public readonly List<CrankEnemy> enemies = new List<CrankEnemy>();
            public readonly List<Door> doors = new List<Door>();
        }

        private class Door
        {
            public GameObject go;
            public Collider collider;
            public Renderer renderer;
            public Room a, b;
        }

        private class Coin
        {
            public Transform t;
            public Vector3 position;
            public float y, vy, age;
        }

        private readonly List<Room> rooms = new List<Room>();
        private readonly List<Door> doors = new List<Door>();
        private readonly List<Coin> coins = new List<Coin>();
        private Transform dungeonRoot, enemiesRoot;
        private CrankKnightPlayer player;
        private Room currentRoom;

        public CrankGameState State { get; private set; } = CrankGameState.Title;
        public int Floor { get; private set; } = 1;
        public int TotalFloors => totalFloors;
        public CrankKnightPlayer Player => player;
        public GestureEngine Engine => engine;
        public RoomView CurrentRoom => currentRoom == null ? default : new RoomView(currentRoom.name, currentRoom.enemies.Count, currentRoom.boss);
        public int Coins { get; private set; }
        public int Kills { get; private set; }
        public int SpellsCast { get; private set; }
        public float Elapsed { get; private set; }
        public string BannerText { get; private set; } = "";
        public Color BannerColor { get; private set; } = Color.white;
        public float BannerUntil { get; private set; }
        public BuffDef[] PendingBuffs { get; private set; }
        private bool inBuffSelect;
        public string ElementName => loadout != null && loadout.Get(HandSide.Right) != null ? loadout.Get(HandSide.Right).displayName : "-";

        public struct RoomView
        {
            public string name;
            public int enemiesLeft;
            public bool boss;
            public RoomView(string n, int e, bool b) { name = n; enemiesLeft = e; boss = b; }
        }

        /// <summary>Snapshot of every room for the minimap: grid cell, boss/cleared/locked flags, current marker.</summary>
        public struct MinimapRoom
        {
            public Vector2Int cell;
            public bool boss;
            public bool cleared;
            public bool locked;
            public bool isCurrent;
            public MinimapRoom(Vector2Int c, bool b, bool cl, bool l, bool cur) { cell = c; boss = b; cleared = cl; locked = l; isCurrent = cur; }
        }

        /// <summary>All rooms in the current floor, for the minimap.</summary>
        public MinimapRoom[] MinimapRooms
        {
            get
            {
                var list = new MinimapRoom[rooms.Count];
                for (int i = 0; i < rooms.Count; i++)
                {
                    var r = rooms[i];
                    list[i] = new MinimapRoom(r.cell, r.boss, r.cleared, r.locked, currentRoom == r);
                }
                return list;
            }
        }

        public float RoomSize => roomSize;

        private void Awake()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            SetupAtmosphere();
            GenerateFloor();
            SpawnPlayer();
            BuildWorld();
            // The Crank Knight HUD draws its own element chips (bottom-left picker is for the other scenes).
            if (loadout != null) loadout.showPicker = false;
            if (caster != null) caster.CastOrigin = player != null ? player.transform : null;
            // Start the run immediately (title/ability select happen in separate scenes).
            StartRun();
        }

        private void OnEnable()
        {
            SpellCaster.SpellCast += HandleSpellCast;
        }

        private void OnDisable()
        {
            SpellCaster.SpellCast -= HandleSpellCast;
            Time.timeScale = 1f;
        }

        private void Start()
        {
            if (caster != null && player != null) caster.CastOrigin = player.transform;
        }

        /// <summary>Start the run: apply selected element and starting buff from AbilitySelect.</summary>
        public void StartRun()
        {
            State = CrankGameState.Playing;
            Elapsed = 0f;
            Time.timeScale = 1f;
            if (caster != null && player != null) caster.CastOrigin = player.transform;

            // Apply starting element from AbilitySelect scene.
            var mgr = SceneFlowManager.Instance;
            if (mgr != null && loadout != null)
            {
                var element = FindElementByName(mgr.selectedElementName);
                if (element != null) loadout.Set(HandSide.Right, element);
            }

            // Apply starting buff.
            if (mgr != null && mgr.activeBuffs != null)
            {
                foreach (var buffName in mgr.activeBuffs)
                {
                    var buff = FindBuffByName(buffName);
                    if (buff != null) ApplyStartingBuff(buff);
                }
            }
        }

        private ElementDef FindElementByName(string name)
        {
            if (loadout == null || string.IsNullOrEmpty(name)) return null;
            foreach (var e in loadout.options)
                if (e.displayName == name) return e;
            return null;
        }

        private BuffDef FindBuffByName(string name)
        {
            if (buffPool == null) return null;
            foreach (var b in buffPool) if (b.displayName == name) return b;
            return null;
        }

        private void ApplyStartingBuff(BuffDef buff)
        {
            if (buff == null) return;
            if (player != null)
            {
                player.AddMaxHealth(buff.maxHealthAdd);
                player.Heal(player.MaxHealth * 0.5f);
            }
        }

        public void RestartRun() => Restart();

        private void HandleSpellCast(SpellSpec spec) => SpellsCast++;

        private void SetupAtmosphere()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.20f, 0.21f, 0.27f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.008f;
            RenderSettings.fogColor = new Color(0.06f, 0.07f, 0.1f);
            RenderSettings.skybox = null;
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.03f, 0.035f, 0.055f);
                cam.farClipPlane = 120f;
            }
            var sun = Object.FindAnyObjectByType<Light>();
            if (sun != null && sun.type == LightType.Directional)
            {
                sun.intensity = 0.9f;
                sun.color = new Color(0.65f, 0.74f, 1f);
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.75f;
                sun.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
            }
        }

        #region Dungeon

        private static readonly string[] FightRoomNames =
            { "Hall of Bones", "The Chapel", "Rusted Vault", "Bone Gallery", "The Sunken Stair", "Cracked Altar" };
        private static readonly string[] BossNames = { "The Warden", "The Bone Choir", "The Iron Saint", "The Last Bell" };

        /// <summary>
        /// UnityEngine.Random floor for the current run: a new chain of rooms from the entrance, with one boss
        /// room at the far end. Deep floors hold more rooms.
        /// </summary>
        private void GenerateFloor()
        {
            rooms.Clear();
            doors.Clear();
            coins.Clear();

            dungeonRoot = new GameObject("Dungeon").transform;
            enemiesRoot = new GameObject("Enemies").transform;
            enemiesRoot.SetParent(dungeonRoot, false);

            int count = Mathf.Clamp(3 + Floor, 3, 7);
            var used = new HashSet<Vector2Int>();
            Vector2Int[] dirs =
            {
                new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1)
            };
            var cells = new List<Vector2Int> { Vector2Int.zero };
            used.Add(Vector2Int.zero);
            Vector2Int cur = Vector2Int.zero;
            for (int guard = 0; guard < 300 && cells.Count < count; guard++)
            {
                Vector2Int next = cur + dirs[UnityEngine.Random.Range(0, dirs.Length)];
                if (next.x == 0 && next.y == 0) continue;
                if (!used.Add(next)) continue;
                cells.Add(next);
                cur = next;
            }

            string bossName = BossNames[Mathf.Clamp(Floor - 1, 0, BossNames.Length - 1)];
            int namePick = UnityEngine.Random.Range(0, FightRoomNames.Length);
            for (int i = 0; i < cells.Count; i++)
            {
                bool isBoss = i == cells.Count - 1;
                bool isEntrance = i == 0;
                string name = isBoss ? bossName
                    : isEntrance ? "Entrance"
                    : FightRoomNames[(namePick + i) % FightRoomNames.Length];
                AddRoom(name, cells[i], isBoss);
            }
        }

        /// <summary>Next floor of the run: new rooms, the knight keeps health (plus a heal) and coins.</summary>
        private void AdvanceFloor()
        {
            Floor++;
            if (dungeonRoot != null) Destroy(dungeonRoot.gameObject);
            GenerateFloor();
            currentRoom = null;
            if (player != null)
            {
                player.ResetTo(rooms[0].center + new Vector3(0f, 0.06f, 0f), 90f);
                player.Heal(player.MaxHealth * 0.5f);
            }
            BuildWorld();
            ShowBanner("FLOOR " + Floor + " — " + rooms[rooms.Count - 1].name.ToUpperInvariant(),
                new Color(0.85f, 0.95f, 1f), 3f);
        }

        private void BuildWorld()
        {
            Vector2Int[] dirs = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            foreach (var room in rooms)
            {
                BuildFloor(room);
                BuildTorches(room);
                foreach (var d in dirs)
                {
                    var neighbor = FindRoom(room.cell + d);
                    bool hasDoor = neighbor != null;
                    // Shared walls are built once, by the west / south room (its East / North side).
                    if (hasDoor && (d.x < 0 || d.y < 0)) continue;
                    BuildWall(room, d, hasDoor);
                    if (hasDoor) CreateDoor(room, neighbor, d);
                }
                SpawnEnemies(room);
            }
            RefreshDoors();
        }

        private void AddRoom(string name, Vector2Int cell, bool boss)
        {
            rooms.Add(new Room
            {
                name = name,
                index = rooms.Count,
                cell = cell,
                center = new Vector3(cell.x * roomSize, 0f, cell.y * roomSize),
                boss = boss
            });
        }

        private Room FindRoom(Vector2Int cell)
        {
            foreach (var r in rooms) if (r.cell == cell) return r;
            return null;
        }

        private Room RoomAt(Vector3 pos)
        {
            foreach (var r in rooms)
            {
                float dx = Mathf.Abs(pos.x - r.center.x);
                float dz = Mathf.Abs(pos.z - r.center.z);
                if (dx <= InnerHalf + 0.5f && dz <= InnerHalf + 0.5f) return r;
            }
            return null;
        }

        public bool GetRoomBounds(int roomIndex, out Vector3 min, out Vector3 max)
        {
            if (roomIndex < 0 || roomIndex >= rooms.Count) { min = max = Vector3.zero; return false; }
            Vector3 c = rooms[roomIndex].center;
            min = new Vector3(c.x - InnerHalf, 0f, c.z - InnerHalf);
            max = new Vector3(c.x + InnerHalf, wallHeight, c.z + InnerHalf);
            return true;
        }

        private void BuildFloor(Room room)
        {
            AddBox(dungeonRoot, "Floor", room.center + Vector3.down * 0.25f,
                new Vector3(roomSize + 1f, 0.5f, roomSize + 1f), floorMat, true);
            AddBox(dungeonRoot, "Inlay", room.center + Vector3.up * 0.02f,
                new Vector3(roomSize * 0.52f, 0.03f, roomSize * 0.52f), floorAltMat, false);
            AddBox(dungeonRoot, "Inlay2", room.center + Vector3.up * 0.035f,
                new Vector3(roomSize * 0.28f, 0.03f, roomSize * 0.28f), floorMat, false);
        }

        private void BuildTorches(Room room)
        {
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 p = room.center + new Vector3(sx * 8.1f, 2.75f, sz * 8.1f);
                AddBox(dungeonRoot, "Torch", p, new Vector3(0.24f, 0.34f, 0.24f), torchMat, false);
                var lgo = new GameObject("Torch Light");
                lgo.transform.SetParent(dungeonRoot, false);
                lgo.transform.position = p + new Vector3(0f, 0.25f, 0f);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.62f, 0.32f);
                l.range = 15f;
                l.intensity = 5.5f;
                l.shadows = LightShadows.None;
                VfxKit.Emitter(lgo.transform, VfxArt.FlameMat, 24f,
                    new Vector2(0.28f, 0.52f), new Vector2(0.18f, 0.48f),
                    new Vector2(0.08f, 0.16f),
                    new Color(1f, 0.78f, 0.32f), new Color(1f, 0.18f, 0.05f),
                    true, 0.09f);
                VfxKit.Emitter(lgo.transform, VfxArt.SmokeMat, 5f,
                    new Vector2(1.0f, 1.8f), new Vector2(0.12f, 0.32f),
                    new Vector2(0.12f, 0.22f),
                    new Color(0.18f, 0.16f, 0.14f, 0.5f), new Color(0.05f, 0.05f, 0.05f, 0.2f),
                    true, 0.10f);
            }
            // One soft fire glow in the middle of each room so the floor reads clearly.
            var centerGo = new GameObject("Room Light");
            centerGo.transform.SetParent(dungeonRoot, false);
            centerGo.transform.position = room.center + new Vector3(0f, 4.2f, 0f);
            var center = centerGo.AddComponent<Light>();
            center.type = LightType.Point;
            center.color = new Color(1f, 0.72f, 0.46f);
            center.range = 24f;
            center.intensity = 3.2f;
            center.shadows = LightShadows.None;
        }

        private void BuildWall(Room room, Vector2Int dir, bool opening)
        {
            bool alongZ = dir.x != 0;
            Vector3 wallCenter = room.center + new Vector3(dir.x, 0f, dir.y) * (roomSize * 0.5f);
            float length = roomSize + 1f;
            if (!opening)
            {
                AddBox(dungeonRoot, "Wall", wallCenter + Vector3.up * (wallHeight * 0.5f),
                    alongZ ? new Vector3(1f, wallHeight, length) : new Vector3(length, wallHeight, 1f), wallMat, true);
                return;
            }

            float segLen = (length - doorWidth) * 0.5f;
            float offset = (doorWidth + segLen) * 0.5f;
            Vector3 segScale = alongZ ? new Vector3(1f, wallHeight, segLen) : new Vector3(segLen, wallHeight, 1f);
            Vector3 side = alongZ ? Vector3.forward : Vector3.right;
            AddBox(dungeonRoot, "Wall", wallCenter - side * offset + Vector3.up * (wallHeight * 0.5f), segScale, wallMat, true);
            AddBox(dungeonRoot, "Wall", wallCenter + side * offset + Vector3.up * (wallHeight * 0.5f), segScale, wallMat, true);
            float lintelH = wallHeight - doorHeight;
            Vector3 lintelScale = alongZ ? new Vector3(1f, lintelH, doorWidth) : new Vector3(doorWidth, lintelH, 1f);
            AddBox(dungeonRoot, "Lintel", wallCenter + Vector3.up * (doorHeight + lintelH * 0.5f), lintelScale, wallMat, true);
            // Stone frame around the opening.
            Vector3 frameScale = alongZ ? new Vector3(1.2f, doorHeight, 0.5f) : new Vector3(0.5f, doorHeight, 1.2f);
            AddBox(dungeonRoot, "DoorFrame", wallCenter - side * (doorWidth * 0.5f) + Vector3.up * (doorHeight * 0.5f), frameScale, pillarMat, false);
            AddBox(dungeonRoot, "DoorFrame", wallCenter + side * (doorWidth * 0.5f) + Vector3.up * (doorHeight * 0.5f), frameScale, pillarMat, false);
        }

        private void CreateDoor(Room a, Room b, Vector2Int dir)
        {
            bool alongZ = dir.x != 0;
            Vector3 boundary = a.center + new Vector3(dir.x, 0f, dir.y) * (roomSize * 0.5f);
            var doorGo = AddBox(dungeonRoot, "Door", boundary + Vector3.up * (doorHeight * 0.5f),
                alongZ ? new Vector3(0.4f, doorHeight, doorWidth) : new Vector3(doorWidth, doorHeight, 0.4f), doorMat, true).gameObject;
            var door = new Door
            {
                go = doorGo,
                collider = doorGo.GetComponent<Collider>(),
                renderer = doorGo.GetComponent<Renderer>(),
                a = a,
                b = b
            };
            doors.Add(door);
            a.doors.Add(door);
            b.doors.Add(door);
        }

        private void RefreshDoors()
        {
            foreach (var d in doors)
            {
                bool locked = (d.a != null && d.a.locked) || (d.b != null && d.b.locked);
                if (d.collider != null) d.collider.enabled = locked;
                if (d.renderer != null) d.renderer.enabled = locked;
            }
        }

        private Transform AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (!collider && col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat != null ? mat : FallbackMaterial(new Color(0.3f, 0.3f, 0.35f));
            return go.transform;
        }

        private static Material fallback;
        private static Material FallbackMaterial(Color c)
        {
            if (fallback == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                fallback = new Material(sh != null ? sh : Shader.Find("Standard"));
            }
            return fallback;
        }

        #endregion

        #region Player & enemies

        private void SpawnPlayer()
        {
            var go = new GameObject("Player");
            go.transform.position = rooms[0].center + new Vector3(0f, 0.06f, 0f);
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.9f;
            cc.radius = 0.42f;
            cc.center = new Vector3(0f, 0.95f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.04f;
            player = go.AddComponent<CrankKnightPlayer>();
            player.Setup(crank, cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null));
            var vis = CrankKnightPlayer.BuildKnightVisual(go.transform,
                playerMat != null ? playerMat : FallbackMaterial(new Color(0.55f, 0.6f, 0.72f)),
                playerAccentMat != null ? playerAccentMat : FallbackMaterial(new Color(0.7f, 0.15f, 0.12f)),
                darkMat != null ? darkMat : FallbackMaterial(new Color(0.08f, 0.08f, 0.1f)));
            player.BindVisual(vis);
            // The right arm and hand repeat the tracked hand gesture (palm direction, wrist, finger curl).
            var handRig = vis.gameObject.AddComponent<CrankKnightHandRig>();
            handRig.Build(playerMat, playerAccentMat);
            handRig.BindHub(hub != null ? hub : Object.FindAnyObjectByType<HandTrackingHub>());
            handRig.BindPlayer(player);
            var trackedHands = Object.FindAnyObjectByType<HandVisualizer>(FindObjectsInactive.Include);
            handRig.BindFirstPersonHands(trackedHands);
            // Charge FX follows the knight's own right hand instead of the tracked hand's world position.
            var chargeFx = Object.FindAnyObjectByType<ChargeVisualizer>();
            if (chargeFx != null) chargeFx.RightHandAnchor = handRig.HandTransform;
            // A small lantern over the knight so the action around the player is always readable.
            var lanternGo = new GameObject("Lantern");
            lanternGo.transform.SetParent(go.transform, false);
            lanternGo.transform.localPosition = new Vector3(0f, 2.6f, 0.2f);
            var lantern = lanternGo.AddComponent<Light>();
            lantern.type = LightType.Point;
            lantern.color = new Color(1f, 0.9f, 0.76f);
            lantern.range = 10f;
            lantern.intensity = 1.5f;
            lantern.shadows = LightShadows.None;
            player.ResetTo(rooms[0].center + new Vector3(0f, 0.06f, 0f), 90f);
            player.Died += OnPlayerDied;
        }

        private void SpawnEnemies(Room room)
        {
            if (room.index == 0) return; // entrance: safe room
            if (room.boss)
            {
                SpawnEnemy(room, CrankEnemy.Kind.Boss, new Vector3(4f, 0f, 0f));
                return;
            }

            int count = Mathf.Clamp(2 + Floor + UnityEngine.Random.Range(0, 2), 2, 5);
            for (int i = 0; i < count; i++)
            {
                var kind = UnityEngine.Random.value < 0.3f ? CrankEnemy.Kind.Caster : CrankEnemy.Kind.Melee;
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float dist = UnityEngine.Random.Range(3.5f, 6.5f);
                var offset = new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                SpawnEnemy(room, kind, offset);
            }
        }

        private Material Mat(Material m, Color fallbackColor) => m != null ? m : FallbackMaterial(fallbackColor);

        private void SpawnEnemy(Room room, CrankEnemy.Kind kind, Vector3 offset)
        {
            var go = new GameObject("Enemy " + kind);
            go.transform.SetParent(enemiesRoot, false);
            go.transform.position = room.center + offset;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);

            Material body, accent, eyes = Mat(eyeMat, new Color(1f, 0.3f, 0.2f));
            float hp, speed, dmg, size;
            switch (kind)
            {
                case CrankEnemy.Kind.Caster:
                    body = Mat(casterMat, new Color(0.32f, 0.22f, 0.5f));
                    accent = Mat(projectileMat, new Color(0.9f, 0.3f, 0.9f));
                    size = 1f; hp = 42f; speed = 2.4f; dmg = 7f;
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Capsule, "Robe", new Vector3(0f, 0.8f, 0f), new Vector3(0.62f, 0.82f, 0.5f), body);
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Sphere, "Hood", new Vector3(0f, 1.62f, 0f), new Vector3(0.46f, 0.48f, 0.46f), body);
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Sphere, "EyeL", new Vector3(-0.09f, 1.64f, 0.2f), Vector3.one * 0.07f, eyes);
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Sphere, "EyeR", new Vector3(0.09f, 1.64f, 0.2f), Vector3.one * 0.07f, eyes);
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Cube, "Staff", new Vector3(0.42f, 1.05f, 0.14f), new Vector3(0.06f, 1.55f, 0.06f), Mat(darkMat, Color.black));
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Sphere, "StaffOrb", new Vector3(0.42f, 1.88f, 0.14f), Vector3.one * 0.2f, accent);
                    break;
                case CrankEnemy.Kind.Boss:
                    body = Mat(bossMat, new Color(0.35f, 0.1f, 0.08f));
                    accent = Mat(eyeMat, new Color(1f, 0.3f, 0.15f));
                    size = 1.65f; hp = 420f; speed = 2.1f; dmg = 16f;
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Capsule, "Body", new Vector3(0f, 1.5f, 0f), new Vector3(1.15f, 1.5f, 0.95f), body);
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Sphere, "Head", new Vector3(0f, 2.8f, 0.05f), Vector3.one * 0.64f, body);
                    var hornL = CrankKnightPlayer.AddPart(visual, PrimitiveType.Cube, "HornL", new Vector3(-0.3f, 3.15f, 0f), new Vector3(0.12f, 0.5f, 0.12f), Mat(darkMat, Color.black));
                    hornL.localRotation = Quaternion.Euler(0f, 0f, 28f);
                    var hornR = CrankKnightPlayer.AddPart(visual, PrimitiveType.Cube, "HornR", new Vector3(0.3f, 3.15f, 0f), new Vector3(0.12f, 0.5f, 0.12f), Mat(darkMat, Color.black));
                    hornR.localRotation = Quaternion.Euler(0f, 0f, -28f);
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Sphere, "Core", new Vector3(0f, 1.75f, 0.46f), Vector3.one * 0.42f, accent);
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Sphere, "ShoulderL", new Vector3(-0.68f, 2.35f, 0f), Vector3.one * 0.56f, body);
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Sphere, "ShoulderR", new Vector3(0.68f, 2.35f, 0f), Vector3.one * 0.56f, body);
                    break;
                default:
                    body = Mat(enemyMat, new Color(0.35f, 0.42f, 0.3f));
                    size = 1f; hp = 55f; speed = 3.1f; dmg = 7f;
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.85f, 0f), new Vector3(0.7f, 0.85f, 0.55f), body);
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.68f, 0.02f), new Vector3(0.42f, 0.44f, 0.42f), body);
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Sphere, "EyeL", new Vector3(-0.1f, 1.7f, 0.2f), Vector3.one * 0.07f, eyes);
                    CrankKnightPlayer.AddPart(visual, PrimitiveType.Sphere, "EyeR", new Vector3(0.1f, 1.7f, 0.2f), Vector3.one * 0.07f, eyes);
                    var club = CrankKnightPlayer.AddPart(visual, PrimitiveType.Cube, "Club", new Vector3(0.44f, 1.0f, 0.12f), new Vector3(0.13f, 0.72f, 0.13f), Mat(darkMat, Color.black));
                    club.localRotation = Quaternion.Euler(0f, 0f, -18f);
                    break;
            }

            // Deeper floors hold tougher enemies.
            hp *= 1f + 0.35f * (Floor - 1);
            dmg *= 1f + 0.2f * (Floor - 1);

            // Hit volume for spells and aim raycasts (the visual parts have no colliders).
            var cap = go.AddComponent<CapsuleCollider>();
            cap.radius = 0.48f * size;
            cap.height = 1.9f * size;
            cap.center = new Vector3(0f, 0.95f * size, 0f);

            var e = go.AddComponent<CrankEnemy>();
            e.Setup(kind, room.index, player, this, visual, hp, speed, dmg, size);
            room.enemies.Add(e);
            go.SetActive(false);
        }

        #endregion

        #region Flow

        private void Update()
        {
            if (State == CrankGameState.Title)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                    StartRun();
                return;
            }
            if (State == CrankGameState.BuffSelect)
            {
                if (PendingBuffs != null && PendingBuffs.Length > 0)
                {
                    for (int i = 0; i < PendingBuffs.Length && i < 3; i++)
                        if (Input.GetKeyDown(KeyCode.Alpha1 + i)) ApplyBuff(PendingBuffs[i]);
                }
                return;
            }
            if (State == CrankGameState.Playing)
            {
                Elapsed += Time.deltaTime;
                if (player != null && player.Alive)
                {
                    // ---------- Debug movement (no crank / camera needed) ----------
                    float debugStrafe = 0f;
                    if (Input.GetKey(KeyCode.Q)) debugStrafe -= 1f;
                    if (Input.GetKey(KeyCode.E)) debugStrafe += 1f;
                    if (Mathf.Abs(debugStrafe) > 0.01f)
                    {
                        Vector3 strafe = transform.right * (debugStrafe * 4f * Time.deltaTime);
                        player.transform.position += strafe;
                    }

                    // ---------- Debug abilities ----------
                    if (Input.GetKeyDown(KeyCode.M)) player.Shout();

                    var room = RoomAt(player.transform.position);
                    if (room != null && room != currentRoom)
                    {
                        currentRoom = room;
                        room.visited = true;
                        if (room.enemies.Count > 0 && !room.cleared) ActivateRoom(room);
                        else ShowBanner(room.name, new Color(1f, 0.9f, 0.72f), 1.5f);
                    }

                    // ---------- Debug room / floor control ----------
                    if (Input.GetKeyDown(KeyCode.F)) ForceClearCurrentRoom();
                    if (Input.GetKeyDown(KeyCode.G)) SpawnTestEnemy();
                    if (Input.GetKeyDown(KeyCode.N)) AdvanceFloorDebug();
                }
                if (loadout != null)
                {
                    for (int i = 0; i < loadout.options.Count && i < 9; i++)
                        if (Input.GetKeyDown(KeyCode.Alpha1 + i)) loadout.Set(HandSide.Right, loadout.options[i]);
                }
                UpdateCoins(Time.deltaTime);
            }
            else if (Input.GetKeyDown(KeyCode.R))
            {
                Restart();
            }
        }

        private void ForceClearCurrentRoom()
        {
            if (currentRoom == null) return;
            for (int i = currentRoom.enemies.Count - 1; i >= 0; i--) currentRoom.enemies[i].Kill();
            currentRoom.cleared = true;
            currentRoom.locked = false;
            RefreshDoors();
            ShowBanner("DEBUG — ROOM CLEARED", new Color(0.5f, 1f, 0.62f), 2f);
        }

        private void SpawnTestEnemy()
        {
            if (currentRoom == null || player == null) return;
            var offset = new Vector3(UnityEngine.Random.Range(-3f, 3f), 0f, UnityEngine.Random.Range(-3f, 3f));
            SpawnEnemy(currentRoom, CrankEnemy.Kind.Melee, offset);
            currentRoom.cleared = false;
            currentRoom.locked = true;
            RefreshDoors();
            ShowBanner("DEBUG — ENEMY SPAWNED", new Color(1f, 0.82f, 0.55f), 2f);
        }

        private void AdvanceFloorDebug()
        {
            Floor++;
            AdvanceFloor();
            ShowBanner("DEBUG — FLOOR " + Floor, new Color(0.85f, 0.95f, 1f), 3f);
        }

        private void ActivateRoom(Room room)
        {
            room.locked = true;
            RefreshDoors();
            if (room.boss) ShowBanner("THE WARDEN AWAKENS", new Color(1f, 0.4f, 0.3f), 2.6f);
            else ShowBanner(room.name.ToUpperInvariant() + " — SEALED", new Color(1f, 0.82f, 0.55f), 2.2f);
            ProceduralAudio.Play(SfxKind.Rumble, room.center, 0.7f, 0.7f);
            foreach (var e in room.enemies)
            {
                e.gameObject.SetActive(true);
                e.Activate();
            }
        }

        public void EnemyDied(CrankEnemy enemy)
        {
            Kills++;
            if (enemy.RoomIndex < 0 || enemy.RoomIndex >= rooms.Count) return;
            var room = rooms[enemy.RoomIndex];
            room.enemies.Remove(enemy);
            int n = enemy.EnemyKind == CrankEnemy.Kind.Boss ? 28 : (enemy.EnemyKind == CrankEnemy.Kind.Caster ? 2 : 3);
            SpawnCoins(enemy.transform.position, n);
            if (room.enemies.Count > 0 || room.cleared) return;

            room.cleared = true;
            room.locked = false;
            RefreshDoors();
            if (room.boss)
            {
                ProceduralAudio.Play(SfxKind.Chime, room.center, 1f, 0.8f);
                if (Floor < totalFloors) OpenBuffSelect();
                else
                {
                    State = CrankGameState.Victory;
                    GotoEndScene(true, "VICTORY", "ALL " + totalFloors + " FLOORS CLEARED.");
                }
            }
            else
            {
                ShowBanner("ROOM CLEARED", new Color(0.5f, 1f, 0.62f), 2.2f);
                if (player != null) player.Heal(18f);
                ProceduralAudio.Play(SfxKind.Chime, player != null ? player.Center : room.center, 0.8f, 1f);
            }
        }

        /// <summary>Boss cleared but more floors remain: pause and offer 1-of-3 buffs.</summary>
        private void OpenBuffSelect()
        {
            inBuffSelect = true;
            State = CrankGameState.BuffSelect;
            Time.timeScale = 0f;
            var picks = PickBuffs(buffsOffered);
            PendingBuffs = picks;
            ShowBuffSelect?.Invoke(picks);
            ShowBanner("FLOOR CLEARED — PICK A BOON", new Color(0.5f, 1f, 0.62f), 60f);
        }

        /// <summary>Player chose a buff: apply it, heal slightly, resume and advance floor.</summary>
        public void ApplyBuff(BuffDef buff)
        {
            if (buff == null || !inBuffSelect) return;
            inBuffSelect = false;
            PendingBuffs = null;
            if (player != null)
            {
                player.AddMaxHealth(buff.maxHealthAdd);
                player.Heal(player.MaxHealth * 0.5f);
            }
            Floor++;
            AdvanceFloor();
            Time.timeScale = 1f;
            ProceduralAudio.Play(SfxKind.Chime, player != null ? player.Center : Vector3.zero, 0.9f, 1f);
        }

        private BuffDef[] PickBuffs(int count)
        {
            var picks = new List<BuffDef>();
            var pool = new List<BuffDef>(buffPool);
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int idx = UnityEngine.Random.Range(0, pool.Count);
                picks.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            return picks.ToArray();
        }

        private void OnPlayerDied()
        {
            State = CrankGameState.Defeat;
            GotoEndScene(false, "DEFEAT", "THE DUNGEON CLAIMS ANOTHER KNIGHT. FLOOR " + Floor + ".");
        }

        private void GotoEndScene(bool vic, string title, string subtitle)
        {
            var mgr = SceneFlowManager.Instance;
            if (mgr != null)
            {
                mgr.victory = vic;
                mgr.endTitle = title;
                mgr.endSubtitle = subtitle;
                mgr.floor = Floor;
                mgr.coins = Coins;
                mgr.kills = Kills;
                mgr.spellsCast = SpellsCast;
                mgr.elapsed = Elapsed;
            }
            Time.timeScale = 1f;
            SceneManager.LoadScene("Assets/LHAN/Scenes/End.unity");
        }

        public void ShowBanner(string text, Color color, float seconds)
        {
            BannerText = text;
            BannerColor = color;
            BannerUntil = Time.unscaledTime + seconds;
        }

        private void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("Assets/LHAN/Scenes/Start.unity");
        }

        #endregion

        #region Coins

        private void SpawnCoins(Vector3 around, int count)
        {
            Material mat = Mat(coinMat, new Color(1f, 0.8f, 0.2f));
            for (int i = 0; i < count; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "Coin";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(dungeonRoot, false);
                go.transform.localScale = new Vector3(0.22f, 0.035f, 0.22f);
                go.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 90f);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                Vector2 c = UnityEngine.Random.insideUnitCircle * 1.1f;
                var coin = new Coin
                {
                    t = go.transform,
                    position = new Vector3(around.x + c.x, 0f, around.z + c.y),
                    y = 0.7f,
                    vy = UnityEngine.Random.Range(2.5f, 4.5f)
                };
                coins.Add(coin);
            }
        }

        private void UpdateCoins(float dt)
        {
            if (player == null) return;
            Vector3 pp = player.transform.position + Vector3.up * 0.6f;
            for (int i = coins.Count - 1; i >= 0; i--)
            {
                var c = coins[i];
                if (c.t == null) { coins.RemoveAt(i); continue; }
                c.age += dt;
                if (c.vy != 0f || c.y > 0.35f)
                {
                    c.vy -= 14f * dt;
                    c.y += c.vy * dt;
                    if (c.y <= 0.35f) { c.y = 0.35f; c.vy = c.vy < -1.2f ? -c.vy * 0.35f : 0f; }
                }
                Vector3 pos = new Vector3(c.position.x, c.y, c.position.z);
                float dist = Vector3.Distance(pos, pp);
                if (c.age > 0.35f && dist < 3.2f)
                {
                    Vector3 toPlayer = (pp - pos);
                    pos += toPlayer.normalized * Mathf.Min(toPlayer.magnitude, (4f + 8f / Mathf.Max(dist, 0.3f)) * dt);
                    c.position.x = pos.x; c.position.z = pos.z; c.y = pos.y;
                }
                c.t.position = pos;
                c.t.Rotate(0f, 240f * dt, 0f, Space.World);
                if (c.age > 0.35f && Vector3.Distance(pos, pp) < 0.75f)
                {
                    Coins++;
                    if (player != null) player.AddCoins(1);
                    ProceduralAudio.Play(SfxKind.Chime, pos, 0.55f, UnityEngine.Random.Range(1.05f, 1.25f));
                    coins.RemoveAt(i);
                    Destroy(c.t.gameObject);
                }
            }
        }

        #endregion
    }
}
