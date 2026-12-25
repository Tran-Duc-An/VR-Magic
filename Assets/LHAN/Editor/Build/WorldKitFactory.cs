using System.Collections.Generic;
using LHAN.Core;
using LHAN.Dungeon;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LHAN.EditorTools
{
    /// <summary>Builds the two assets the sunny world runs on: the model kit for rooms and the daylight looks (GDD §3.9, §4.2).</summary>
    public static class WorldKitFactory
    {
        private const string Models = "Assets/LHAN/Imported/Models/", Art = "Assets/LHAN/Art/World", Data = "Assets/LHAN/Resources/LHAN";
        private static readonly List<KitSet> sets = new List<KitSet>();

        [MenuItem("LHAN/Build/World Kit and Daylight")]
        public static void Build()
        {
            SceneBuilder.EnsureFolder(Art);
            BuildDaylight();
            BuildKit();
            AssetDatabase.SaveAssets();
            Debug.Log("[LHAN] Built the world kit and daylight.");
        }

        // ---- Models

        private static KitPiece Piece(string model, float y = 0f, float size = 1f, float yaw = 0f, float z = 0f, Vector3? stretch = null)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx");
            var filter = go != null ? go.GetComponentInChildren<MeshFilter>() : null;
            if (filter == null) { Debug.LogError("[LHAN] Missing model " + model); return default; }
            return new KitPiece
            {
                mesh = filter.sharedMesh, material = filter.GetComponent<MeshRenderer>().sharedMaterial,
                offset = new Vector3(0f, y, z), scale = (stretch ?? Vector3.one) * size, yaw = yaw
            };
        }

        private static void Set(string id, params KitPiece[] pieces) => sets.Add(new KitSet { id = id, pieces = pieces });

        private static void BuildKit()
        {
            sets.Clear();
            var floor = Piece("Dungeon/floor_tile_large", -0.05f);
            Set("Floor", floor, floor, floor, floor, floor, floor, Piece("Dungeon/floor_tile_large", -0.05f, 1f, 90f), Piece("Dungeon/floor_tile_large", -0.05f, 1f, 180f));
            Set("FloorEdge", floor, floor, floor, Piece("Dungeon/floor_tile_large_rocks", -0.05f));
            var wall = Piece("Dungeon/wall");
            Set("Wall", wall, wall, wall, wall, wall, wall, Piece("Dungeon/wall_cracked"), Piece("Dungeon/wall_broken"));
            Set("Post", Piece("Dungeon/pillar"));
            Set("DoorPost", Piece("Dungeon/pillar", 0f, 1f, 0f, 0f, new Vector3(0.55f, 1.04f, 0.8f)));
            Set("Banner", Piece("Dungeon/banner_shield_red"), Piece("Dungeon/banner_patternA_red"), Piece("Dungeon/banner_patternB_blue"), Piece("Dungeon/banner_triple_yellow"));
            Set("WallArms", Piece("Dungeon/sword_shield", 2.1f, 1f, 0f, 0.55f));
            Set("WallTorch", Piece("Dungeon/torch_mounted", 2.2f, 1f, 0f, 0.5f));
            Set("Pillar", Piece("Dungeon/pillar"));
            Set("DecoratedPillar", Piece("Dungeon/pillar_decorated"));
            Set("BarrelCluster", Piece("Dungeon/barrel_large"), Piece("Dungeon/barrel_large_decorated"), Piece("Dungeon/barrel_small_stack"));
            Set("ExplosiveKeg", Piece("Dungeon/keg_decorated", 0f, 0.62f));
            Set("Crates", Piece("Dungeon/crates_stacked"));
            Set("SmallCrate", Piece("Dungeon/box_small_decorated", 0f, 0.72f));
            Set("LongTable", Piece("Dungeon/table_long_broken", 0f, 0.8f, 90f));
            Set("Rubble", Piece("Dungeon/rubble_half", 0f, 1f, 0f, 0f, new Vector3(0.62f, 0.3f, 0.8f)));
            Set("LowWall", Piece("Dungeon/wall", 0f, 1f, 0f, 0f, new Vector3(1f, 0.5f, 1f)));
            Set("FloorTorch", Piece("Halloween/lantern_standing", 0f, 1.25f));
            Set("ShopPedestal", Piece("Dungeon/table_small", 0f, 1.1f));
            Set("Bones", Piece("Halloween/bone_A", 0.12f), Piece("Halloween/bone_A", 0.12f, 1f, 70f), Piece("Halloween/ribcage", 0.3f, 0.8f));
            Set("SpikeTile", Piece("Dungeon/floor_tile_big_spikes", 0.02f));
            Set("GrateTile", Piece("Dungeon/floor_tile_big_grate", 0.03f));
            Set("Table", Piece("Dungeon/table_medium"));
            Set("Shelves", Piece("Dungeon/shelves"));
            Set("Tree", Piece("Forest/Tree_1_A_Color1", 0f, 1.7f), Piece("Forest/Tree_1_B_Color1", 0f, 1.7f), Piece("Forest/Tree_2_A_Color1", 0f, 1.7f),
                Piece("Forest/Tree_2_B_Color1", 0f, 1.6f), Piece("Forest/Tree_2_C_Color1", 0f, 1.6f), Piece("Forest/Tree_4_A_Color1", 0f, 1.7f), Piece("Forest/Tree_4_B_Color1", 0f, 1.6f));
            Set("Bush", Piece("Forest/Bush_1_E_Color1", 0f, 1.4f), Piece("Forest/Bush_2_A_Color1", 0f, 2.2f), Piece("Forest/Bush_3_A_Color1", 0f, 1.8f), Piece("Forest/Bush_4_A_Color1", 0f, 2.2f));
            Set("Rock", Piece("Forest/Rock_2_E_Color1", 0f, 0.9f), Piece("Forest/Rock_3_G_Color1", 0.3f, 1.2f), Piece("Forest/Rock_1_J_Color1", 0f, 0.8f));
            Set("Grass", Piece("Forest/Grass_1_C_Singlesided_Color1", 0f, 1.3f), Piece("Forest/Grass_2_C_Singlesided_Color1", 0f, 1.1f));
            var iron = Paint("GateIron", new Color(0.23f, 0.22f, 0.22f), 0.45f, 0.5f);
            Set("Portcullis", new KitPiece { mesh = Portcullis(), material = iron, scale = Vector3.one });

            var kit = Asset<DungeonKit>(Data + "/DungeonKit.asset");
            kit.sets = sets.ToArray();
            kit.grass = Paint("Grass", new Color(0.39f, 0.56f, 0.25f), 0f, 0.05f);
            kit.exitGate = BuildGate();
            EditorUtility.SetDirty(kit);
        }

        /// <summary>Iron bars, 4 by 4 metres, centred on the origin and lying along X.</summary>
        private static Mesh Portcullis()
        {
            var m = new LowPoly();
            for (int i = 0; i < 9; i++) Bar(m, new Vector3(-1.8f + i * 0.45f, 0f, 0f), new Vector3(0.11f, 3.9f, 0.11f));
            for (int i = 0; i < 5; i++) Bar(m, new Vector3(0f, -1.55f + i * 0.8f, 0f), new Vector3(3.9f, 0.1f, 0.17f));
            return Store(m.Build("Portcullis"));
        }

        private static void Bar(LowPoly m, Vector3 at, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => at + new Vector3(x * h.x, y * h.y, z * h.z);
            m.Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1));
            m.Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1));
            m.Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1));
            m.Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));
            m.Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
            m.Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1));
        }

        private static GameObject BuildGate()
        {
            const float ahead = 2.2f;
            var root = new GameObject("ExitGate");
            Model(root.transform, "Dungeon/wall_doorway", new Vector3(0f, 0f, ahead), 0f, new Vector3(1.05f, 1.12f, 1.2f));
            foreach (int side in new[] { -1, 1 })
            {
                Model(root.transform, "Dungeon/pillar_decorated", new Vector3(side * 2.6f, 0f, ahead - 0.1f), 180f, new Vector3(0.9f, 1.18f, 0.9f));
                Model(root.transform, "Dungeon/torch_mounted", new Vector3(side * 1.45f, 2.2f, ahead - 0.55f), 180f, Vector3.one * 1.1f);
            }
            Model(root.transform, "Dungeon/sword_shield", new Vector3(0f, 3.65f, ahead - 0.68f), 180f, Vector3.one * 0.9f);
            // A trodden slab says "stand here".
            Model(root.transform, "Dungeon/floor_tile_large", new Vector3(0f, 0.03f, 0.2f), 0f, new Vector3(0.62f, 1f, 0.62f));
            var stop = new GameObject("Stop") { layer = LhanLayers.Wall };
            stop.transform.SetParent(root.transform, false);
            var box = stop.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 2f, ahead);
            box.size = new Vector3(6.4f, 4f, 1.2f);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, "Assets/LHAN/Prefabs/Interactables/ExitGate.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void Model(Transform parent, string model, Vector3 at, float yaw, Vector3 scale)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
        }

        // ---- Daylight

        private static void BuildDaylight()
        {
            var def = Asset<DaylightDef>(Data + "/Daylight.asset");
            def.looks = new[]
            {
                Look(Daylight.Courtyard, "#FFF1D6", 1.75f, 46f, -38f, "#A9C8EE", "#C9D3CF", "#8C8468", "#C7DDEE", 60f, 260f, 0.85f, 1.25f),
                Look("floor_1", "#FFEFD2", 1.7f, 42f, -48f, "#A9C8EE", "#C6D0CC", "#8A8268", "#C7DDEE", 55f, 230f, 0.85f, 1.25f),
                Look("floor_2", "#FFF9EC", 1.85f, 62f, 25f, "#B4CEEF", "#CCD4D2", "#8E8872", "#CFE1F0", 55f, 230f, 0.75f, 1.35f),
                Look("floor_3", "#FFDDA8", 1.8f, 34f, 118f, "#B3C4E4", "#D6CDB8", "#93805E", "#EBDCC0", 55f, 230f, 1.05f, 1.2f),
                Look(Daylight.Battle, "#FFF2D8", 1.7f, 48f, 215f, "#A9C8EE", "#C6CFC6", "#86805F", "#CBDDE6", 70f, 330f, 0.85f, 1.25f)
            };
            def.grade = Grade();
            EditorUtility.SetDirty(def);
        }

        private static DayLook Look(string id, string sun, float power, float height, float turn, string above, string side, string below, string haze,
            float from, float to, float thickness, float exposure)
        {
            string path = Art + "/Sky_" + id + ".mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null) AssetDatabase.CreateAsset(sky = new Material(Shader.Find("Skybox/Procedural")), path);
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_AtmosphereThickness", thickness);
            sky.SetFloat("_Exposure", exposure);
            sky.SetColor("_SkyTint", new Color(0.46f, 0.52f, 0.58f));
            sky.SetColor("_GroundColor", Hex(haze));
            EditorUtility.SetDirty(sky);
            return new DayLook
            {
                id = id, sky = sky, sun = Hex(sun), sunPower = power, sunHeight = height, sunTurn = turn, above = Hex(above), side = Hex(side),
                below = Hex(below), haze = Hex(haze), hazeFrom = from, hazeTo = to
            };
        }

        /// <summary>Clear and warm: no grain, hardly any vignette, colours as painted.</summary>
        private static VolumeProfile Grade()
        {
            var profile = Asset<VolumeProfile>("Assets/LHAN/Settings/LHAN_Volume_Day.asset");
            Part<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
            var bloom = Part<Bloom>(profile);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.25f);
            Part<Vignette>(profile).intensity.Override(0.14f);
            var color = Part<ColorAdjustments>(profile);
            color.postExposure.Override(0f);
            color.contrast.Override(8f);
            color.saturation.Override(8f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T Part<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T part)) return part;
            part = profile.Add<T>(true);
            AssetDatabase.AddObjectToAsset(part, profile);
            return part;
        }

        // ---- Assets

        private static Color Hex(string value) { ColorUtility.TryParseHtmlString(value, out var color); return color; }

        private static T Asset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) AssetDatabase.CreateAsset(asset = ScriptableObject.CreateInstance<T>(), path);
            return asset;
        }

        private static Material Paint(string name, Color color, float metal, float smooth)
        {
            string path = Art + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metal);
            material.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Mesh Store(Mesh mesh)
        {
            string path = Art + "/" + mesh.name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, old);
            Object.DestroyImmediate(mesh);
            return old;
        }
    }
}
