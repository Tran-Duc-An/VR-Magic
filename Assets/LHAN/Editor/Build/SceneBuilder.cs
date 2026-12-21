using LHAN.Audio;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon;
using LHAN.Player;
using LHAN.Tracking;
using LHAN.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LHAN.EditorTools
{
    public static class SceneBuilder
    {
        public const string ScenePath = "Assets/LHAN/Scenes/RelicRun.unity";
        public const string PlayerPrefabPath = "Assets/LHAN/Prefabs/Player/CrankKnight.prefab";

        [MenuItem("LHAN/Build/Build Game Scene")]
        public static void BuildGameScene()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogError("[LHAN] Save or discard open scene changes before rebuilding RelicRun.");
                    return;
                }
            }

            EnsureFolder("Assets/LHAN/Scenes");
            EnsureFolder("Assets/LHAN/Settings");
            EnsureLhanLayers();
            DataAssetFactory.Rebuild();
            if (AssetDatabase.IsValidFolder("Assets/LHAN/Prefabs")) PrefabFactory.AssignPrefabReferences();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var gameRoot = new GameObject("GameRoot");
            gameRoot.AddComponent<GameRoot>();
            var audioManager = gameRoot.AddComponent<AudioManager>();
            var audioMixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(
                "Assets/LHAN/Settings/LHAN_Mixer.mixer");
            if (audioMixer != null) SetSerialized(audioManager, "mixer", audioMixer);
            var trackingHub = gameRoot.AddComponent<TrackingInputHub>();
            trackingHub.Profile = AssetDatabase.LoadAssetAtPath<TrackingProfile>(
                "Assets/LHAN/ScriptableObjects/Tracking/Profile_LiveRig.asset");
            var dungeonBuilder = gameRoot.AddComponent<DungeonBuilder>();
            var runManager = gameRoot.AddComponent<RunManager>();

            var floorRecipes = new FloorRecipe[3];
            for (int i = 0; i < 3; i++)
                floorRecipes[i] = AssetDatabase.LoadAssetAtPath<FloorRecipe>(
                    "Assets/LHAN/ScriptableObjects/Floors/floor_" + (i + 1) + ".asset");
            runManager.ConfigureFloorRecipes(floorRecipes);
            SetSerialized(runManager, "floorRecipes", floorRecipes);
            SetSerialized(runManager, "audioManager", audioManager);
            SetSerialized(runManager, "dungeonBuilder", dungeonBuilder);

            // §3.9 atmosphere: solid colour clear, fog, directional light, global Volume.
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0x0B / 255f, 0x0D / 255f, 0x12 / 255f);
            RenderSettings.fogDensity = 0.030f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0x1A / 255f, 0x1E / 255f, 0x2A / 255f);
            RenderSettings.ambientEquatorColor = new Color(0x12 / 255f, 0x14 / 255f, 0x18 / 255f);
            RenderSettings.ambientGroundColor = new Color(0x08 / 255f, 0x09 / 255f, 0x0B / 255f);

            var lighting = new GameObject("Lighting");
            var sun = new GameObject("Directional Light");
            sun.transform.SetParent(lighting.transform, false);
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0x5A / 255f, 0x6B / 255f, 0x8C / 255f);
            light.intensity = 0.25f;
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            QualitySettings.shadowDistance = 45f;

            var volumeGo = new GameObject("Global Volume");
            volumeGo.transform.SetParent(lighting.transform, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DataAssetFactory.VolumeProfilePath);

            var camera = Camera.main;
            if (camera == null)
            {
                var cameraGo = new GameObject("Main Camera");
                cameraGo.tag = "MainCamera";
                camera = cameraGo.AddComponent<Camera>();
            }
            camera.transform.position = new Vector3(0f, 3.6f, -5.8f);
            camera.fieldOfView = ThirdPersonCameraRig.BaseFov;
            camera.nearClipPlane = ThirdPersonCameraRig.NearClip;
            camera.farClipPlane = ThirdPersonCameraRig.FarClip;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0x05 / 255f, 0x06 / 255f, 0x0A / 255f);
            if (camera.GetComponent<AudioListener>() == null)
                camera.gameObject.AddComponent<AudioListener>();
            var cameraData = camera.GetComponent<UniversalAdditionalCameraData>();
            if (cameraData == null) cameraData = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;

            var cameraRig = camera.GetComponent<ThirdPersonCameraRig>();
            if (cameraRig == null) cameraRig = camera.gameObject.AddComponent<ThirdPersonCameraRig>();

            GameObject playerGo;
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (playerPrefab == null) playerPrefab = PrefabFactory.BuildPlayerPrefab();
            if (playerPrefab != null)
            {
                playerGo = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                playerGo.name = "Player";
            }
            else
            {
                playerGo = new GameObject("Player");
                var character = playerGo.AddComponent<CharacterController>();
                character.height = 1.8f;
                character.radius = 0.35f;
                character.center = new Vector3(0f, 0.9f, 0f);
                character.stepOffset = 0.3f;
                character.slopeLimit = 35f;
                character.skinWidth = 0.05f;
                playerGo.AddComponent<PlayerController>();
            }
            LhanLayers.SetRecursive(playerGo, LhanLayers.Player);
            cameraRig.Target = playerGo.transform;

            UiPrefabBuilder.BuildAndAttachToCurrentScene();

            new GameObject("DungeonRoot");
            new GameObject("HubRoot");
            new GameObject("Pools");

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LHAN] Built clean scene: " + ScenePath);
        }

        [MenuItem("LHAN/Build/Rebuild Data + Scene")]
        public static void RebuildAll()
        {
            DataAssetFactory.Rebuild();
            PrefabFactory.RebuildAll();
            BuildGameScene();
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

        private static void SetSerialized(Object target, string fieldName, object value)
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

        private static void EnsureFolder(string path)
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
