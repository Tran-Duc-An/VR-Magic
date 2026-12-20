using LHAN.Audio;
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
            DataAssetFactory.Rebuild();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var gameRoot = new GameObject("GameRoot");
            gameRoot.AddComponent<GameRoot>();
            var audioManager = gameRoot.AddComponent<AudioManager>();
            var trackingHub = gameRoot.AddComponent<TrackingInputHub>();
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

            var camera = Camera.main;
            if (camera == null)
            {
                var cameraGo = new GameObject("Main Camera");
                cameraGo.tag = "MainCamera";
                camera = cameraGo.AddComponent<Camera>();
            }
            camera.transform.position = new Vector3(0f, 3.6f, -5.8f);
            camera.fieldOfView = 55f;
            camera.nearClipPlane = ThirdPersonCameraRig.NearClip;
            camera.farClipPlane = ThirdPersonCameraRig.FarClip;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.043f, 0.051f, 0.071f);
            if (camera.GetComponent<AudioListener>() == null)
                camera.gameObject.AddComponent<AudioListener>();
            var cameraData = camera.GetComponent<UniversalAdditionalCameraData>();
            if (cameraData == null) cameraData = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;

            var playerGo = new GameObject("Player");
            var character = playerGo.AddComponent<CharacterController>();
            character.height = 1.8f;
            character.radius = 0.35f;
            character.center = new Vector3(0f, 0.9f, 0f);
            character.stepOffset = 0.3f;
            character.slopeLimit = 35f;
            character.skinWidth = 0.05f;
            var player = playerGo.AddComponent<PlayerController>();
            var cameraRig = camera.GetComponent<ThirdPersonCameraRig>();
            if (cameraRig == null) cameraRig = camera.gameObject.AddComponent<ThirdPersonCameraRig>();
            cameraRig.Target = player.transform;

            var sun = new GameObject("Directional Light");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.65f, 0.74f, 1f);
            light.intensity = 0.9f;
            sun.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

            UiPrefabBuilder.BuildAndAttachToCurrentScene();

            var pools = new GameObject("Pools");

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
            AnimatorFactory.RebuildAll();
            BuildGameScene();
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
