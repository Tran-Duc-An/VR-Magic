using System;
using System.Collections.Generic;
using LHAN.Campaign;
using LHAN.Core;
using LHAN.Dungeon;
using LHAN.Player;
using LHAN.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LHAN.EditorTools
{
    /// <summary>Shared pieces for the battle scenes: the route, its edges and gates, props and paints.</summary>
    internal static class WarKit
    {
        public const string Art = "Assets/LHAN/Art/Campaign", Scenes = "Assets/LHAN/Scenes/Campaign";
        public const float LaneWidth = 8f;
        /// <summary>Built-in "Ignore Raycast": only the camera asks for it.</summary>
        private const int SceneryLayer = 2;
        private static readonly Dictionary<string, Object> made = new Dictionary<string, Object>();
        private static readonly HashSet<Transform> movers = new HashSet<Transform>();
        private static System.Random random = new System.Random(1);

        public static float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
        public static string ScenePath(SceneId id) => Scenes + "/" + id + ".unity";

        // ---- Scene ------------------------------------------------------------------------------------------------

        /// <summary>Builds one battle scene from nothing. It never overwrites: battle scenes are edited by hand afterwards.</summary>
        public static void Build(SceneId id, int seed, WarMood[] moods, Action<Transform, WarDirector> fill)
        {
            string path = ScenePath(id);
            if (System.IO.File.Exists(path))
            {
                Debug.LogWarning("[LHAN] " + path + " exists and may hold hand edits, so it was not rebuilt. Delete it first to start again.");
                return;
            }
            var def = AssetDatabase.LoadAssetAtPath<WarDef>(CampaignFactory.WarPath(id));
            if (def == null) { Debug.LogError("[LHAN] No battle data for " + id); return; }
            SceneBuilder.EnsureFolder(Art);
            SceneBuilder.EnsureFolder(Scenes);
            made.Clear();
            movers.Clear();
            random = new System.Random(seed);

            var scene = SceneBuilder.NewContentScene(id, out Transform content);
            SceneBuilder.BuildLighting(content);
            SceneBuilder.BuildPlayerAndRig(content);
            var rig = new SerializedObject(content.GetComponentInChildren<ThirdPersonCameraRig>());
            rig.FindProperty("farClip").floatValue = 260f;
            rig.FindProperty("collisionMask").intValue |= 1 << SceneryLayer;
            rig.ApplyModifiedPropertiesWithoutUndo();

            var battle = new GameObject("Battle", typeof(WaveDirector), typeof(WarDirector));
            battle.transform.SetParent(content, false);
            var director = battle.GetComponent<WarDirector>();
            director.def = def;
            director.moods = moods;
            var sun = content.GetComponentInChildren<Light>();
            SceneBuilder.SetSerialized(director, "sun", sun);
            moods[0].Show(sun, content.GetComponentInChildren<Camera>());
            var start = Group(battle.transform, "PlayerStart");
            start.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 90f, 0f));
            director.playerStart = start;

            fill(battle.transform, director);
            Finish(battle.transform);

            var ui = SceneBuilder.BuildSceneUi(content, "Fader", "EventSystem", "Screens/UiPoseNavigator", "Screens/HubScreen");
            var toasts = ui != null ? ui.transform.Find("Toasts") : null;
            if (toasts != null) Object.DestroyImmediate(toasts.GetComponent<Toasts>());

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, path);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == path)) scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[LHAN] Created " + path);
        }

        /// <summary>Scenery is batched and casts no shadow far from the route (§9.4).</summary>
        private static void Finish(Transform root)
        {
            // The camera stands behind the player, so what closes a way behind them must stay low.
            foreach (var zone in root.GetComponentsInChildren<WarZone>(true))
                if (zone.entry != null && new SerializedObject(zone.entry).FindProperty("look").objectReferenceValue is Transform look)
                    look.localScale = Vector3.Scale(look.localScale, new Vector3(1f, 0.5f, 1f));
            foreach (var item in root.GetComponentsInChildren<Renderer>(true))
            {
                bool moves = false;
                for (var t = item.transform; t != null && t != root; t = t.parent) if (movers.Contains(t)) moves = true;
                if (!moves) GameObjectUtility.SetStaticEditorFlags(item.gameObject, StaticEditorFlags.BatchingStatic);
                // The camera must not look from inside a cliff, a house or a hull. These colliders touch nothing else.
                Vector3 whole = item.bounds.size;
                if (!moves && item.gameObject.layer == 0 && !item.TryGetComponent(out Collider _) && Mathf.Max(whole.x, whole.z) > 2.4f && whole.y > 0.9f || !moves && item.name == "Awning")
                {
                    item.gameObject.layer = SceneryLayer;
                    item.gameObject.AddComponent<MeshCollider>().excludeLayers = ~0;
                }
                if (Mathf.Abs(item.bounds.center.z) > 24f || item.bounds.size.magnitude > 60f) item.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ---- Route ------------------------------------------------------------------------------------------------

        /// <summary>A fight area with walls, an 8 m way in and out, and places where enemies come from.</summary>
        public static WarZone Area(Transform root, string name, float x, float width, float depth, bool wayOut = true, IEnumerable<Vector3> entries = null)
        {
            var area = Group(root, name);
            area.localPosition = new Vector3(x, 0f, 0f);
            var zone = area.gameObject.AddComponent<WarZone>();
            zone.size = new Vector2(width, depth);
            float w = width * 0.5f + 0.5f, d = depth * 0.5f + 0.5f, side = depth * 0.5f - LaneWidth * 0.5f + 1f, mid = LaneWidth * 0.5f + side * 0.5f;
            Wall(area, "North", new Vector3(0f, 0f, d), new Vector3(width + 2f, 0f, 1f));
            Wall(area, "South", new Vector3(0f, 0f, -d), new Vector3(width + 2f, 0f, 1f));
            foreach (float s in new[] { 1f, -1f })
            {
                Wall(area, "West", new Vector3(-w, 0f, mid * s), new Vector3(1f, 0f, side));
                if (wayOut) Wall(area, "East", new Vector3(w, 0f, mid * s), new Vector3(1f, 0f, side));
            }
            if (!wayOut) Wall(area, "East", new Vector3(w, 0f, 0f), new Vector3(1f, 0f, depth + 2f));
            var points = Group(area, "EnemyEntries");
            if (entries == null)
            {
                float z = depth * 0.5f - 2.5f;
                entries = new[] { new Vector3(width * 0.3f, 0f, z), new Vector3(width * 0.3f, 0f, -z), new Vector3(0f, 0f, z), new Vector3(0f, 0f, -z),
                    new Vector3(width * 0.5f - 2.5f, 0f, depth * 0.25f), new Vector3(width * 0.5f - 2.5f, 0f, -depth * 0.25f) };
            }
            var list = new List<Transform>();
            foreach (var p in entries) { var e = Group(points, "Entry"); e.localPosition = p; list.Add(e); }
            zone.enemyEntries = list.ToArray();
            return zone;
        }

        public static void Path(Transform root, float from, float to)
        {
            var path = Group(root, "Path");
            float middle = (from + to) * 0.5f;
            foreach (float s in new[] { 1f, -1f }) Wall(path, "Side", new Vector3(middle, 0f, (LaneWidth * 0.5f + 0.5f) * s), new Vector3(to - from, 0f, 1f));
        }

        /// <summary>Unseen, and low enough for the camera to look over.</summary>
        public static void Wall(Transform parent, string name, Vector3 at, Vector3 size)
        {
            var wall = new GameObject("Wall" + name, typeof(BoxCollider)) { layer = LhanLayers.Wall };
            wall.transform.SetParent(parent, false);
            wall.transform.localPosition = at + Vector3.up * 1.25f;
            wall.GetComponent<BoxCollider>().size = new Vector3(size.x, 2.5f, size.z);
        }

        /// <summary>Closes the lane. The look rises when it shuts; without a look the scenery itself is the gate.</summary>
        public static WarGate Gate(Transform parent, float x, Action<Transform> look)
        {
            var holder = new GameObject("Gate", typeof(BoxCollider), typeof(WarGate)) { layer = LhanLayers.Wall };
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = new Vector3(x, 0f, 0f);
            var box = holder.GetComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.25f, 0f);
            box.size = new Vector3(1.2f, 2.5f, LaneWidth + 0.4f);
            var gate = holder.GetComponent<WarGate>();
            SceneBuilder.SetSerialized(gate, "block", box);
            Moves(holder.transform);
            if (look == null) return gate;
            var body = Group(holder.transform, "Look");
            look(body);
            SceneBuilder.SetSerialized(gate, "look", body);
            return gate;
        }

        public static WarBanner Banner(Transform root, float x, Material cloth)
        {
            var holder = Group(root, "Checkpoint");
            holder.localPosition = new Vector3(x, 0f, 0f);
            Moves(holder);
            Box(holder, "Pole", new Vector3(0f, 2.6f, 3.1f), new Vector3(0.1f, 5.2f, 0.1f), Paint("DarkWood", "#3A281B"));
            Shape(holder, "Base", Mound(5), new Vector3(0f, 0f, 3.1f), Vector3.zero, new Vector3(1.1f, 0.5f, 1.1f), Paint("Stone", "#5C5B56"));
            var flag = Group(holder, "Flag");
            flag.localPosition = new Vector3(0f, 4.2f, 3.1f);
            Box(flag, "Cloth", new Vector3(-0.02f, 0f, -0.75f), new Vector3(0.04f, 1.5f, 1.4f), cloth);
            Box(flag, "Edge", new Vector3(-0.02f, 0f, -1.5f), new Vector3(0.05f, 1.5f, 0.12f), Paint("Gold", "#C99A3B", 0.3f));
            var banner = holder.gameObject.AddComponent<WarBanner>();
            SceneBuilder.SetSerialized(banner, "flag", flag);
            return banner;
        }

        public static HazardField Hazard(Transform parent, HazardKind kind, Vector2 patch, params Vector3[] centres)
        {
            var field = Group(parent, kind.ToString()).gameObject.AddComponent<HazardField>();
            field.kind = kind;
            field.patch = patch;
            field.centres = centres;
            return field;
        }

        /// <summary>A place where arrows or stones can fall.</summary>
        public static StrikeZone Strikes(WarZone zone, bool rocks)
        {
            var strikes = Group(zone.transform, "Strikes").gameObject.AddComponent<StrikeZone>();
            Moves(strikes.transform);
            strikes.size = zone.size - new Vector2(6f, 5f);
            var mark = Shape(strikes.transform, "Mark", Keep("Mark", LowPoly.Mark), Vector3.zero, Vector3.zero, Vector3.one, Paint("Warning", "#E8180A", 0f, 0f, 1.3f), Glass(Paint("WarningFill", "#D81408", 0f, 0f, 0.4f), 0.24f));
            var missile = Group(strikes.transform, "Missile").gameObject;
            if (rocks) Shape(missile.transform, "Rock", Mound(7), Vector3.zero, Vector3.zero, new Vector3(2.4f, 1.9f, 2.2f), Paint("Stone", "#5C5B56"));
            else
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 2.4f, far = 0.28f * Mathf.Sqrt(i);
                    var arrow = Box(missile.transform, "Arrow", new Vector3(Mathf.Cos(a) * far * 1.7f, 0.5f, Mathf.Sin(a) * far * 1.7f), new Vector3(0.035f, 1.2f, 0.035f), Paint("Bamboo", "#8A8A48"));
                    arrow.transform.localRotation = Quaternion.Euler(R(4f, 16f), 0f, R(-8f, 8f));
                    Box(arrow.transform, "Feather", new Vector3(0f, 0.42f, 0f), new Vector3(3.6f, 0.16f, 0.5f), Paint("Feather", "#D8D2C0"));
                }
            mark.SetActive(false);
            missile.SetActive(false);
            SceneBuilder.SetSerialized(strikes, "mark", mark);
            SceneBuilder.SetSerialized(strikes, "missile", missile);
            if (rocks) { strikes.radius = 3f; strikes.warning = 1.5f; strikes.playerDamage = 2; strikes.enemyDamage = 20; strikes.every = 8f; strikes.atEnemies = true; strikes.quietBelow = 1; }
            zone.strikes = strikes;
            return strikes;
        }

        // ---- Props ------------------------------------------------------------------------------------------------

        public static Mesh Mound(int seed) => Keep("Mound" + seed, () => LowPoly.Mound("Mound" + seed, seed, 0.6f));
        public static Mesh HullMesh(bool big) => big ? Keep("YuanHull", () => LowPoly.Hull("YuanHull", 22f, 6.4f, 4.2f, 2.2f, 0.9f)) : Keep("TranHull", () => LowPoly.Hull("TranHull", 8f, 1.9f, 0.9f, 0.7f, 0.35f));

        /// <summary>Low banks along both sides of the route. They show the edge without hiding the view.</summary>
        public static void Banks(Transform parent, float from, float to, float z, Material paint, float height = 2.2f)
        {
            for (float x = from; x <= to; x += 4f)
                foreach (float s in new[] { 1f, -1f })
                    Shape(parent, "Bank", Mound(3), new Vector3(x + R(-0.5f, 0.5f), 0f, (z + R(0f, 0.6f)) * s), new Vector3(0f, R(0f, 360f), 0f), new Vector3(R(5.4f, 6.6f), height * R(1f, 1.6f), R(3.4f, 4f)), paint);
        }

        public static void Crates(Transform parent, Vector3 at)
        {
            var paint = Paint("Crate", "#73502E", 0.15f);
            var big = Box(parent, "Crate", at + new Vector3(-0.5f, 0.65f, 0.2f), new Vector3(1.5f, 1.3f, 1.5f), paint, LhanLayers.Cover, true);
            var small = Box(parent, "Crate", at + new Vector3(0.95f, 0.5f, -0.4f), new Vector3(1.1f, 1f, 1.1f), paint, LhanLayers.Cover, true);
            var top = Box(parent, "Crate", at + new Vector3(-0.4f, 1.75f, 0.1f), new Vector3(1f, 0.9f, 1f), paint, LhanLayers.Cover, true);
            big.transform.Rotate(0f, R(-20f, 20f), 0f); small.transform.Rotate(0f, R(-40f, 40f), 0f); top.transform.Rotate(0f, R(0f, 60f), 0f);
        }

        public static void Rocks(Transform parent, Vector3 at, float size = 1f)
        {
            var stone = Shape(parent, "Rocks", Mound(7), at, new Vector3(0f, R(0f, 360f), 0f), new Vector3(3.2f, 2.8f, 2.8f) * size, Paint("Stone", "#5C5B56"));
            stone.layer = LhanLayers.Cover;
            stone.AddComponent<BoxCollider>();
        }

        public static Transform Cart(Transform parent, Vector3 at, float yaw, bool broken, bool solid)
        {
            var cart = Group(parent, "Cart");
            cart.localPosition = at;
            cart.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var body = Group(cart, "Body");
            if (broken) body.localRotation = Quaternion.Euler(0f, 0f, 14f);
            var wood = Paint("DarkWood", "#3A281B");
            Box(body, "Bed", new Vector3(0f, 0.8f, 0f), new Vector3(2.6f, 0.15f, 1.4f), wood);
            foreach (float s in new[] { 1f, -1f })
            {
                Box(body, "Side", new Vector3(0f, 1.1f, 0.68f * s), new Vector3(2.6f, 0.5f, 0.08f), Paint("Crate", "#73502E"));
                Box(body, "Shaft", new Vector3(2.1f, 0.75f, 0.5f * s), new Vector3(1.9f, 0.09f, 0.09f), wood);
                if (broken && s > 0f) continue;
                Wheel(cart, new Vector3(-0.2f, 0.6f, 0.85f * s), 1.2f);
            }
            for (int i = 0; i < 3; i++) Shape(body, "Sack", Mound(5), new Vector3(-0.8f + i * 0.75f, 0.85f, R(-0.2f, 0.2f)), new Vector3(0f, R(0f, 360f), 0f), new Vector3(0.9f, 0.9f, 0.8f), Paint("Sack", "#A08C62"));
            if (!solid) return cart;
            cart.gameObject.layer = LhanLayers.Cover;
            var box = cart.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.8f, 0f);
            box.size = new Vector3(2.8f, 1.6f, 1.8f);
            return cart;
        }

        private static void Wheel(Transform parent, Vector3 at, float size)
        {
            var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(wheel.GetComponent<Collider>());
            wheel.name = "Wheel";
            wheel.transform.SetParent(parent, false);
            wheel.transform.localPosition = at;
            wheel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            wheel.transform.localScale = new Vector3(size, 0.06f, size);
            wheel.GetComponent<Renderer>().sharedMaterial = Paint("DarkWood", "#3A281B");
        }

        public static Transform Cannon(Transform parent, Vector3 at, float yaw)
        {
            var gun = Group(parent, "Cannon");
            gun.localPosition = at;
            gun.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Box(gun, "Carriage", new Vector3(-0.3f, 0.6f, 0f), new Vector3(2f, 0.35f, 0.7f), Paint("DarkWood", "#3A281B"));
            foreach (float s in new[] { 1f, -1f }) Wheel(gun, new Vector3(0f, 0.6f, 0.55f * s), 1.2f);
            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(barrel.GetComponent<Collider>());
            barrel.name = "Barrel";
            barrel.transform.SetParent(gun, false);
            barrel.transform.localPosition = new Vector3(0.45f, 1.1f, 0f);
            barrel.transform.localRotation = Quaternion.Euler(0f, 0f, -80f);
            barrel.transform.localScale = new Vector3(0.48f, 1.15f, 0.48f);
            barrel.GetComponent<Renderer>().sharedMaterial = Paint("Bronze", "#6B5230", 0.45f, 0.4f);
            return gun;
        }

        public static Transform Tent(Transform parent, Vector3 at, float yaw, float size, Material cloth)
        {
            var tent = Group(parent, "Tent");
            tent.localPosition = at;
            tent.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Shape(tent, "Cloth", Keep("Tent", LowPoly.Tent), Vector3.zero, Vector3.zero, new Vector3(4.4f, 2.8f, 5f) * size, cloth);
            Box(tent, "Pole", new Vector3(0f, 1.45f * size, 2.4f * size), new Vector3(0.1f, 2.9f * size, 0.1f), Paint("DarkWood", "#3A281B"));
            return tent;
        }

        public static Transform House(Transform parent, Vector3 at, float yaw, Vector3 size, Material wall, Material roof)
        {
            var house = Group(parent, "House");
            house.localPosition = at;
            house.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Box(house, "Walls", new Vector3(0f, size.y * 0.5f, 0f), size, wall);
            var wood = Paint("DarkWood", "#3A281B");
            for (int i = 0; i < 4; i++) Box(house, "Post", new Vector3(size.x * (i / 3f - 0.5f), size.y * 0.5f, size.z * 0.5f + 0.5f), new Vector3(0.22f, size.y, 0.22f), wood);
            Box(house, "Door", new Vector3(0f, 1.2f, size.z * 0.5f + 0.02f), new Vector3(1.8f, 2.4f, 0.08f), wood);
            Shape(house, "Roof", Keep("Roof", LowPoly.Roof), new Vector3(0f, size.y - 0.1f, 0f), Vector3.zero, new Vector3(size.x * 1.25f, size.y * 0.75f, size.z * 1.55f), roof);
            return house;
        }

        public static void Flag(Transform parent, Vector3 at, Material cloth, float height = 5f)
        {
            Box(parent, "FlagPole", at + Vector3.up * height * 0.5f, new Vector3(0.09f, height, 0.09f), Paint("DarkWood", "#3A281B"));
            Box(parent, "Flag", at + new Vector3(0f, height - 0.8f, -0.65f), new Vector3(0.04f, 1.4f, 1.2f), cloth);
        }

        /// <summary>Distant or friendly soldiers. They stand; they never fight (§5.8).</summary>
        public static Transform Troop(Transform parent, Vector3 at, float yaw, int columns, int rows, Material cloth, float gap = 1.3f)
        {
            var troop = Group(parent, "Troop");
            troop.localPosition = at;
            troop.localRotation = Quaternion.Euler(0f, yaw, 0f);
            for (int x = 0; x < columns; x++)
                for (int z = 0; z < rows; z++)
                    Shape(troop, "Soldier", Keep("Soldier", LowPoly.Soldier), new Vector3((x - (columns - 1) * 0.5f) * gap + R(-0.2f, 0.2f), 0f, -z * gap + R(-0.2f, 0.2f)),
                        new Vector3(0f, R(-14f, 14f), 0f), Vector3.one * R(0.96f, 1.06f), cloth, Paint("Skin", "#9A6B48"), Paint("Iron", "#5E6166", 0.4f, 0.3f));
            return troop;
        }

        public static Flames Fire(Transform parent, Vector3 at, float size, int tongues = 5, bool light = true, float spread = 0.5f)
        {
            var fire = Group(parent, "Fire");
            Moves(fire);
            fire.localPosition = at;
            for (int i = 0; i < tongues; i++)
            {
                float a = i * 2.4f, far = spread * Mathf.Sqrt(i) * size * 0.7f, s = size * R(0.6f, 1.1f);
                Shape(fire, "Tongue", Keep("Flame", LowPoly.Flame), new Vector3(Mathf.Cos(a) * far, 0f, Mathf.Sin(a) * far), new Vector3(0f, a * 60f, 0f), new Vector3(s * 0.8f, s * 1.3f, s * 0.8f),
                    i % 3 == 0 ? Glass(Paint("FlameHot", "#FF9A2A", 0f, 0f, 1.1f), 0.8f) : Glass(Paint("Flame", "#F04808", 0f, 0f, 1.2f), 0.6f)).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var flames = fire.gameObject.AddComponent<Flames>();
            if (!light) return flames;
            var glow = Group(fire, "Glow").gameObject.AddComponent<Light>();
            glow.transform.localPosition = Vector3.up * (1.2f * size + 0.4f);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.55f, 0.22f);
            glow.range = 6f + size * 5f;
            glow.intensity = 5f + size * 6f;
            glow.shadows = LightShadows.None;
            SceneBuilder.SetSerialized(flames, "glow", glow);
            return flames;
        }

        public static void Brazier(Transform parent, Vector3 at)
        {
            foreach (float s in new[] { 1f, -1f }) Box(parent, "Leg", at + new Vector3(0.18f * s, 0.55f, 0f), new Vector3(0.07f, 1.1f, 0.4f), Paint("DarkWood", "#3A281B"));
            Shape(parent, "Bowl", Mound(5), at + Vector3.up * 1f, Vector3.zero, new Vector3(0.9f, 0.4f, 0.9f), Paint("Iron", "#5E6166", 0.4f, 0.3f));
            Fire(parent, at + Vector3.up * 1.2f, 0.6f, 4, true, 0.3f);
        }

        public static void Trees(Transform parent, float from, float to, float near, float far, float step, bool mangrove, Material wood, Material leaves)
        {
            for (float x = from; x < to; x += step)
                foreach (float s in new[] { 1f, -1f })
                {
                    int kind = 1 + random.Next(3);
                    Shape(parent, "Tree", Keep((mangrove ? "Mangrove" : "Tree") + kind, () => LowPoly.Tree(kind, mangrove)), new Vector3(x + R(-step, step) * 0.4f, 0f, R(near, far) * s),
                        new Vector3(0f, R(0f, 360f), 0f), Vector3.one * R(0.9f, 1.6f), wood, leaves);
                }
        }

        public static void Bamboo(Transform parent, Vector3 at, float size = 1f)
        {
            int kind = 1 + random.Next(2);
            Shape(parent, "Bamboo", Keep("Bamboo" + kind, () => LowPoly.Bamboo(kind)), at, new Vector3(0f, R(0f, 360f), 0f), Vector3.one * (size * R(0.85f, 1.15f)), Paint("Bamboo", "#8A8A48"), Paint("BambooLeaf", "#5B7340"));
        }

        public static void Hill(Transform parent, Vector3 at, float wide, float high, Material paint)
        {
            int kind = 1 + random.Next(3);
            Shape(parent, "Hill", Keep("Hill" + kind, () => LowPoly.Hill(kind)), at, new Vector3(0f, R(0f, 360f), 0f), new Vector3(wide, high, wide), paint);
        }

        public static Transform YuanShip(Transform parent, Vector3 at, float yaw, float size)
        {
            var ship = Group(parent, "YuanShip");
            Moves(ship);
            ship.localPosition = at;
            ship.localRotation = Quaternion.Euler(0f, yaw, 0f);
            ship.localScale = Vector3.one * size;
            var hull = Paint("YuanHull", "#382B24", 0.25f);
            Shape(ship, "Hull", HullMesh(true), Vector3.zero, Vector3.zero, Vector3.one, hull, Paint("Deck", "#805E3B", 0.2f));
            foreach (var mast in new[] { new Vector3(2.5f, 13f, 1.1f), new Vector3(-5f, 10f, 0.8f) })
            {
                Box(ship, "Mast", new Vector3(0f, mast.y * 0.5f + 1f, mast.x), new Vector3(0.35f, mast.y, 0.35f), Paint("WetWood", "#3D291A", 0.4f));
                Shape(ship, "Sail", Keep("Sail", () => LowPoly.Sail(6f, 8f)), new Vector3(0f, mast.y * 0.4f, mast.x + 0.3f), new Vector3(0f, 18f, 0f), Vector3.one * mast.z, Paint("YuanSail", "#8C949E", 0.05f));
            }
            Box(ship, "Cabin", new Vector3(0f, 5f, -7.6f), new Vector3(3.6f, 2f, 3.4f), hull);
            return ship;
        }

        public static Transform SmallBoat(Transform parent, Vector3 at, float yaw, Material flag, Material cloth, int crew = 3)
        {
            var boat = Group(parent, "Boat");
            Moves(boat);
            boat.localPosition = at;
            boat.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Shape(boat, "Hull", HullMesh(false), Vector3.zero, Vector3.zero, Vector3.one * 1.3f, Paint("TranHull", "#5C331F", 0.3f), Paint("Deck", "#805E3B", 0.2f));
            if (flag != null)
            {
                Box(boat, "FlagPole", new Vector3(0f, 2.6f, -3f), new Vector3(0.08f, 3.4f, 0.08f), Paint("WetWood", "#3D291A", 0.4f));
                Box(boat, "Flag", new Vector3(0f, 3.7f, -3.65f), new Vector3(0.03f, 1f, 1.3f), flag);
            }
            for (int i = 0; i < crew; i++)
                Shape(boat, "Fighter", Keep("Soldier", LowPoly.Soldier), new Vector3(0f, 0.65f, -1.6f + i * 1.7f), Vector3.zero, Vector3.one * 0.9f, cloth, Paint("Skin", "#9A6B48"), Paint("Iron", "#5E6166", 0.4f, 0.3f));
            return boat;
        }

        /// <summary>Pointed bamboo or wood fence across the lane.</summary>
        public static void Fence(Transform parent, float width, Material paint, float height = 2.3f)
        {
            for (float z = -width * 0.5f; z <= width * 0.5f; z += 0.42f)
                Box(parent, "Post", new Vector3(R(-0.06f, 0.06f), height * 0.5f, z), new Vector3(0.14f, height * R(0.9f, 1.1f), 0.14f), paint).transform.localRotation = Quaternion.Euler(0f, 45f, R(-4f, 4f));
            foreach (float y in new[] { 0.7f, 1.6f }) Box(parent, "Rail", new Vector3(0.12f, y, 0f), new Vector3(0.1f, 0.12f, width + 0.3f), Paint("DarkWood", "#3A281B"));
        }

        /// <summary>A line of standing shields.</summary>
        public static void Shields(Transform parent, float width, Material face)
        {
            for (float z = -width * 0.5f + 0.5f; z < width * 0.5f; z += 1.02f)
            {
                var one = Box(parent, "Shield", new Vector3(0f, 0.95f, z), new Vector3(0.12f, 1.9f, 0.96f), face);
                one.transform.localRotation = Quaternion.Euler(0f, R(-5f, 5f), R(6f, 12f));
                Box(one.transform, "Boss", new Vector3(-0.7f, 0.05f, 0f), new Vector3(1f, 0.2f, 0.34f), Paint("Iron", "#5E6166", 0.4f, 0.3f));
            }
        }

        // ---- Basics -----------------------------------------------------------------------------------------------

        public static void Moves(Transform t) => movers.Add(t);

        public static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        public static void Ground(Transform parent, string name, float x0, float x1, float z0, float z1, Material paint, float top = 0f, bool solid = true, float thick = 3f)
            => Box(parent, name, new Vector3((x0 + x1) * 0.5f, top - thick * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, thick, z1 - z0), paint, LhanLayers.Ground, solid);

        public static GameObject Box(Transform parent, string name, Vector3 at, Vector3 size, Material material, int layer = 0, bool solid = false)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = layer;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = at;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) Object.DestroyImmediate(box.GetComponent<Collider>());
            return box;
        }

        public static GameObject Shape(Transform parent, string name, Mesh mesh, Vector3 at, Vector3 turn, Vector3 size, params Material[] materials)
        {
            var shape = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = at;
            shape.transform.localRotation = Quaternion.Euler(turn);
            shape.transform.localScale = size;
            shape.GetComponent<MeshFilter>().sharedMesh = mesh;
            shape.GetComponent<MeshRenderer>().sharedMaterials = materials;
            return shape;
        }

        public static void Fill(Object target, string field, IReadOnlyList<Object> items)
        {
            var data = new SerializedObject(target);
            var list = data.FindProperty(field);
            list.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        public static Mesh Keep(string name, Func<Mesh> build)
        {
            string path = Art + "/" + name + ".asset";
            if (made.TryGetValue(path, out Object old) && old != null) return (Mesh)old;
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var fresh = build();
            // Refill an existing asset in place, so its GUID stays the same.
            if (mesh == null) AssetDatabase.CreateAsset(mesh = fresh, path);
            else { EditorUtility.CopySerialized(fresh, mesh); mesh.name = name; }
            made[path] = mesh;
            return mesh;
        }

        public static Material Glass(Material material, float alpha)
        {
            Color color = material.GetColor("_BaseColor");
            color.a = alpha;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Tufts and stones on both sides of the way, so long rides are not bare.</summary>
        public static void Scatter(Transform root, float from, float to, float near, float far, Material tuft, Material stone, float perMetre = 1.1f)
        {
            var group = Group(root, "Scatter");
            for (float x = from; x < to; x += 1f / perMetre)
                foreach (float s in new[] { 1f, -1f })
                {
                    var at = new Vector3(x + R(-0.8f, 0.8f), 0f, R(near, far) * s);
                    if (R(0f, 1f) > 0.3f)
                        for (int i = 0; i < 3; i++) Shape(group, "Tuft", Keep("Tuft", LowPoly.Flame), at + new Vector3(R(-0.25f, 0.25f), -0.05f, R(-0.25f, 0.25f)), new Vector3(R(-18f, 18f), R(0f, 360f), R(-18f, 18f)), new Vector3(0.28f, R(0.35f, 0.8f), 0.28f), tuft);
                    else Shape(group, "Pebble", Mound(5), at, new Vector3(0f, R(0f, 360f), 0f), new Vector3(R(0.3f, 0.9f), R(0.15f, 0.45f), R(0.3f, 0.9f)), stone);
                }
        }

        /// <summary>A house on fire: tongues at the front wall and on the roof.</summary>
        public static void Burn(Transform house, Vector3 size)
        {
            Fire(house, new Vector3(R(-1.5f, 1.5f), 0.2f, size.z * 0.5f + 0.9f), 1.7f, 7, true, 0.6f);
            Fire(house, new Vector3(R(-1.5f, 1.5f), size.y * 1.2f, size.z * 0.5f), 1.9f, 9, false, 0.7f);
        }

        public static Material Paint(string name, string hex, float smooth = 0.1f, float metal = 0f, float glow = 0f)
        {
            string path = Art + "/" + name + ".mat";
            if (made.TryGetValue(path, out Object old) && old != null) return (Material)old;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
            ColorUtility.TryParseHtmlString(hex, out Color color);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smooth);
            material.SetFloat("_Metallic", metal);
            if (glow > 0f) { material.EnableKeyword("_EMISSION"); material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; material.SetColor("_EmissionColor", color * glow); }
            EditorUtility.SetDirty(material);
            made[path] = material;
            return material;
        }

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.magenta;

        public static WarMood Mood(string mist, float density, string sun, float power, float height, float turn, string sky, string side, string ground)
            => new WarMood { mist = Hex(mist), mistDensity = density, sun = Hex(sun), sunPower = power, sunHeight = height, sunTurn = turn, sky = Hex(sky), side = Hex(side), ground = Hex(ground) };
    }
}
