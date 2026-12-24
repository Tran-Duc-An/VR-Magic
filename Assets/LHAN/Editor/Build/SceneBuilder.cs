using LHAN.Audio;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon;
using LHAN.Player;
using LHAN.Tracking;
using LHAN.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LHAN.EditorTools
{
    public static class SceneBuilder
    {
        private const string SceneFolder = "Assets/LHAN/Scenes";
        public const string PlayerPrefabPath = "Assets/LHAN/Prefabs/Player/CrankKnight.prefab";
        private const string UiPrefabPath = "Assets/LHAN/Prefabs/UI/RelicRun_UI.prefab";
        private static readonly string[] SceneNames = { SceneFlow.BootScene, "Title", "Hub", "Dungeon" };

        public static string PathOf(string name) => SceneFolder + "/" + name + ".unity";

        [MenuItem("LHAN/Build/Build All Scenes")]
        public static void BuildAllScenes()
        {
            if (!Prepare()) return;
            BuildBoot();
            BuildTitle();
            BuildHub();
            BuildDungeon();
            AddToBuildSettings();
            EditorSceneManager.OpenScene(PathOf(SceneFlow.BootScene));
            Debug.Log("[LHAN] Built Boot, Title, Hub and Dungeon.");
        }

        [MenuItem("LHAN/Build/Scenes/Boot")] public static void BuildBootOnly() { if (Prepare()) { BuildBoot(); AddToBuildSettings(); } }
        [MenuItem("LHAN/Build/Scenes/Title")] public static void BuildTitleOnly() { if (Prepare()) { BuildTitle(); AddToBuildSettings(); } }
        [MenuItem("LHAN/Build/Scenes/Hub")] public static void BuildHubOnly() { if (Prepare()) { BuildHub(); AddToBuildSettings(); } }
        [MenuItem("LHAN/Build/Scenes/Dungeon")] public static void BuildDungeonOnly() { if (Prepare()) { BuildDungeon(); AddToBuildSettings(); } }

        [MenuItem("LHAN/Build/Rebuild Data + Scenes")]
        public static void RebuildAll()
        {
            DataAssetFactory.Rebuild();
            PrefabFactory.RebuildAll();
            BuildAllScenes();
        }

        internal static bool Prepare()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogError("[LHAN] Save or discard open scene changes before rebuilding the scenes.");
                    return false;
                }
            EnsureFolder(SceneFolder);
            EnsureFolder("Assets/LHAN/Settings");
            EnsureLhanLayers();
            return true;
        }

        private static void BuildBoot()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var gameRoot = new GameObject("GameRoot");
            gameRoot.AddComponent<GameRoot>();
            var audioManager = gameRoot.AddComponent<AudioManager>();
            var mixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>("Assets/LHAN/Settings/LHAN_Mixer.mixer");
            if (mixer != null) SetSerialized(audioManager, "mixer", mixer);
            var tracking = gameRoot.AddComponent<TrackingInputHub>();
            tracking.Profile = AssetDatabase.LoadAssetAtPath<TrackingProfile>(
                "Assets/LHAN/ScriptableObjects/Tracking/Profile_LiveRig.asset");
            var flow = gameRoot.AddComponent<SceneFlow>();
            var runManager = gameRoot.AddComponent<RunManager>();
            var recipes = new FloorRecipe[3];
            for (int i = 0; i < 3; i++)
                recipes[i] = AssetDatabase.LoadAssetAtPath<FloorRecipe>(
                    "Assets/LHAN/ScriptableObjects/Floors/floor_" + (i + 1) + ".asset");
            runManager.ConfigureFloorRecipes(recipes);
            SetSerialized(runManager, "floorRecipes", recipes);
            SetSerialized(runManager, "audioManager", audioManager);

            new GameObject("AudioListener", typeof(AudioListener), typeof(ListenerFollow));

            var bootCamera = new GameObject("BootCamera").AddComponent<Camera>();
            bootCamera.depth = -100;
            bootCamera.cullingMask = 0;
            bootCamera.clearFlags = CameraClearFlags.SolidColor;
            bootCamera.backgroundColor = Color.black;

            var ui = new GameObject("UI");
            var toasts = UiFactory.CanvasLayer(ui.transform, "Toasts", 20);
            toasts.AddComponent<Toasts>();
            var fader = UiFactory.CanvasLayer(ui.transform, "Fader", 100);
            var group = fader.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            var black = UiFactory.Image(fader.transform, "Black", Vector2.zero, Vector2.zero, null, Color.black, true);
            black.rectTransform.anchorMin = Vector2.zero;
            black.rectTransform.anchorMax = Vector2.one;
            black.raycastTarget = true;
            flow.fader = group;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule))
                .transform.SetParent(ui.transform, false);
            new GameObject("UiPoseNavigator", typeof(UiPoseNavigator)).transform.SetParent(ui.transform, false);

            EditorSceneManager.SaveScene(scene, PathOf(SceneFlow.BootScene));
        }

        private static void BuildTitle()
        {
            var scene = NewContentScene(SceneId.Title, out Transform content);
            BuildLighting(content);
            var camera = BuildCamera(content, "Main Camera");
            camera.transform.SetPositionAndRotation(new Vector3(0f, 2.6f, -6.5f), Quaternion.Euler(10f, 0f, 0f));

            var backdrop = new GameObject("Backdrop").transform;
            backdrop.SetParent(content, false);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.SetParent(backdrop, false);
            floor.transform.localScale = Vector3.one * 3f;
            var heroes = new[] { "h_rogue", "h_mage", "h_knight", "h_barbarian", "h_ranger" };
            for (int i = 0; i < heroes.Length; i++)
            {
                var hero = AssetDatabase.LoadAssetAtPath<HeroDef>("Assets/LHAN/ScriptableObjects/Heroes/" + heroes[i] + ".asset");
                if (hero == null || hero.modelPrefab == null) continue;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(hero.modelPrefab, backdrop);
                model.transform.SetPositionAndRotation(new Vector3(2.6f + (i - 2) * 1.15f, 0f, Mathf.Abs(i - 2) * 0.45f),
                    Quaternion.Euler(0f, 180f, 0f));
                var animator = model.GetComponentInChildren<Animator>();
                if (animator != null) animator.runtimeAnimatorController = hero.hubController;
            }
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(backdrop, false);
            lamp.transform.position = new Vector3(2.4f, 3f, -2.4f);
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.75f, 0.45f);
            lamp.range = 12f;
            lamp.intensity = 6f;

            BuildSceneUi(content, "HUD", "WorldOverlay", "Toasts", "Fader", "EventSystem",
                "Screens/UiPoseNavigator", "Screens/HubScreen", "Screens/BoonChoiceScreen", "Screens/PauseMenu",
                "Screens/RunEndScreen");
            EditorSceneManager.SaveScene(scene, PathOf("Title"));
        }

        private static void BuildHub()
        {
            var scene = NewContentScene(SceneId.Hub, out Transform content);
            BuildLighting(content);
            BuildPlayerAndRig(content);
            var hubRoot = new GameObject("HubRoot", typeof(DungeonBuilder));
            hubRoot.transform.SetParent(content, false);
            BuildSceneUi(content, "Toasts", "Fader", "EventSystem", "Screens/UiPoseNavigator",
                "Screens/BoonChoiceScreen", "Screens/PauseMenu", "Screens/RunEndScreen", "HUD/HUD_Vitals",
                "HUD/HUD_Gold", "HUD/HUD_FloorLabel", "HUD/HUD_Minimap", "HUD/HUD_Loadout", "HUD/HUD_BossBar");
            EditorSceneManager.SaveScene(scene, PathOf("Hub"));
        }

        private static void BuildDungeon()
        {
            var scene = NewContentScene(SceneId.Dungeon, out Transform content);
            BuildLighting(content);
            BuildPlayerAndRig(content);
            var dungeonRoot = new GameObject("DungeonRoot", typeof(DungeonBuilder), typeof(WaveDirector));
            dungeonRoot.transform.SetParent(content, false);
            new GameObject("Pools").transform.SetParent(content, false);
            var ui = BuildSceneUi(content, "Fader", "EventSystem", "Screens/UiPoseNavigator", "Screens/HubScreen");
            var toasts = ui != null ? ui.transform.Find("Toasts") : null;
            if (toasts != null) Object.DestroyImmediate(toasts.GetComponent<Toasts>());
            EditorSceneManager.SaveScene(scene, PathOf("Dungeon"));
        }

        internal static UnityEngine.SceneManagement.Scene NewContentScene(SceneId id, out Transform content)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var context = new GameObject("SceneContext").AddComponent<SceneContext>();
            var root = new GameObject("Content");
            context.id = id;
            context.content = root;
            root.SetActive(false);
            content = root.transform;

            // §3.9 atmosphere, saved per content scene.
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0x0B / 255f, 0x0D / 255f, 0x12 / 255f);
            RenderSettings.fogDensity = 0.030f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0x3A / 255f, 0x40 / 255f, 0x50 / 255f);
            RenderSettings.ambientEquatorColor = new Color(0x2C / 255f, 0x2E / 255f, 0x34 / 255f);
            RenderSettings.ambientGroundColor = new Color(0x1C / 255f, 0x1A / 255f, 0x18 / 255f);
            return scene;
        }

        internal static void BuildLighting(Transform content)
        {
            var lighting = new GameObject("Lighting").transform;
            lighting.SetParent(content, false);
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.transform.SetParent(lighting, false);
            light.type = LightType.Directional;
            light.color = new Color(0x5A / 255f, 0x6B / 255f, 0x8C / 255f);
            light.intensity = 0.8f; // §3.9: dark, but a raised weapon must be readable across a room
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            QualitySettings.shadowDistance = 45f;
            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.transform.SetParent(lighting, false);
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DataAssetFactory.VolumeProfilePath);
        }

        private static Camera BuildCamera(Transform parent, string name)
        {
            var go = new GameObject(name) { tag = "MainCamera" };
            go.transform.SetParent(parent, false);
            var camera = go.AddComponent<Camera>();
            camera.transform.position = new Vector3(0f, 3.6f, -5.8f);
            camera.fieldOfView = ThirdPersonCameraRig.BaseFov;
            camera.nearClipPlane = ThirdPersonCameraRig.NearClip;
            camera.farClipPlane = ThirdPersonCameraRig.FarClip;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0x05 / 255f, 0x06 / 255f, 0x0A / 255f);
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            return camera;
        }

        internal static void BuildPlayerAndRig(Transform content)
        {
            var camera = BuildCamera(content, "CameraRig");
            var rig = camera.gameObject.AddComponent<ThirdPersonCameraRig>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (prefab == null) prefab = PrefabFactory.BuildPlayerPrefab();
            var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, content);
            player.name = "Player";
            LhanLayers.SetRecursive(player, LhanLayers.Player);
            rig.Target = player.transform;
            SetSerialized(rig, "target", player.transform);
        }

        /// <summary>One UI prefab, pruned to what the scene owns.</summary>
        internal static GameObject BuildSceneUi(Transform content, params string[] remove)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabPath);
            if (prefab == null)
            {
                Debug.LogError("[LHAN] Missing " + UiPrefabPath + "; run Build UI Prefabs first.");
                return null;
            }
            var ui = (GameObject)PrefabUtility.InstantiatePrefab(prefab, content);
            PrefabUtility.UnpackPrefabInstance(ui, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            ui.name = "UI";
            foreach (var path in remove)
            {
                var child = ui.transform.Find(path);
                if (child != null) Object.DestroyImmediate(child.gameObject);
            }
            return ui;
        }

        private static void AddToBuildSettings()
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            foreach (var name in SceneNames)
                if (System.IO.File.Exists(PathOf(name))) scenes.Add(new EditorBuildSettingsScene(PathOf(name), true));
            foreach (var existing in EditorBuildSettings.scenes)
                if (System.IO.File.Exists(existing.path) && !existing.path.EndsWith("RelicRun.unity") &&
                    !scenes.Exists(scene => scene.path == existing.path))
                    scenes.Add(existing);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureLhanLayers()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return;
            var tagManager = new SerializedObject(assets[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            if (layers == null || !layers.isArray) return;
            for (int i = 0; i < LhanLayers.Names.Length; i++)
            {
                int index = LhanLayers.PlayerIndex + i;
                if (index >= layers.arraySize) break;
                SerializedProperty layer = layers.GetArrayElementAtIndex(index);
                if (string.IsNullOrEmpty(layer.stringValue)) layer.stringValue = LhanLayers.Names[i];
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        internal static void SetSerialized(Object target, string fieldName, object value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(fieldName);
            if (property == null) return;
            if (value is Object unityObject) property.objectReferenceValue = unityObject;
            else if (value is FloorRecipe[] recipes)
            {
                property.arraySize = recipes.Length;
                for (int i = 0; i < recipes.Length; i++)
                    property.GetArrayElementAtIndex(i).objectReferenceValue = recipes[i];
            }
            serialized.ApplyModifiedProperties();
        }

        private static void AddToBuildSettings(string path)
        {
            var scenes = new EditorBuildSettingsScene[1];
            scenes[0] = new EditorBuildSettingsScene(path, true);
            EditorBuildSettings.scenes = scenes;
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
