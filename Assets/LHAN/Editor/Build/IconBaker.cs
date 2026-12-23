using System.Collections.Generic;
using System.IO;
using LHAN.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LHAN.EditorTools
{
    /// <summary>LHAN ▸ Assets ▸ Bake Weapon Icons (§4.8): 256x256 PNGs into Art/Icons/Weapons.</summary>
    public static class IconBaker
    {
        private const int Size = 256;
        private const string ModelRoot = "Assets/LHAN/Imported/Models/";

        [MenuItem("LHAN/Assets/Bake Weapon Icons")]
        public static void Bake()
        {
            const string weaponFolder = "Assets/LHAN/ScriptableObjects/Weapons";
            const string outputFolder = "Assets/LHAN/Resources/LHAN/WeaponIcons";
            if (!AssetDatabase.IsValidFolder(outputFolder))
                Directory.CreateDirectory(outputFolder);

            var guids = AssetDatabase.FindAssets("t:WeaponDef", new[] { weaponFolder });
            int baked = 0, missing = 0, failed = 0;
            foreach (var guid in guids)
            {
                var def = AssetDatabase.LoadAssetAtPath<WeaponDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (def == null || string.IsNullOrEmpty(def.id)) continue;
                if (!FindWeaponSource(def, out Mesh mesh, out Material material))
                {
                    missing++;
                    continue;
                }
                if (RenderIcon(def, mesh, material, Path.Combine(outputFolder, def.id + ".png"))) baked++;
                else failed++;
            }
            AssetDatabase.Refresh();
            if (baked == 0 && missing > 0)
                Debug.LogWarning("[LHAN] IconBaker: no weapon meshes in Assets/LHAN/Imported/Models yet (" +
                    missing + " weapon defs skipped). Import packs first (§4.1).");
            else
                Debug.Log($"[LHAN] IconBaker: baked {baked} weapon icons, skipped {missing} (mesh missing), failed {failed}.");
        }

        private static bool FindWeaponSource(WeaponDef def, out Mesh mesh, out Material material)
        {
            mesh = null;
            material = null;
            var modelKey = def.modelKey ?? string.Empty;
            if (string.IsNullOrEmpty(modelKey)) return false;
            string path = modelKey.StartsWith("Characters/") ? CharacterFactory.WeaponFolder + modelKey.Substring("Characters".Length) + ".fbx" : ModelRoot + modelKey + ".fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return false;
            var filter = prefab.GetComponentInChildren<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
            {
                mesh = filter.sharedMesh;
                var meshRenderer = filter.GetComponent<MeshRenderer>();
                if (meshRenderer != null) material = meshRenderer.sharedMaterial;
                return true;
            }
            var skinned = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skinned == null || skinned.sharedMesh == null) return false;
            mesh = skinned.sharedMesh;
            material = skinned.sharedMaterial;
            return true;
        }

        private static bool RenderIcon(WeaponDef def, Mesh mesh, Material sourceMaterial, string outputPath)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            RenderTexture target = null;
            Texture2D texture = null;
            Material fallbackMaterial = null;
            var previous = RenderTexture.active;
            try
            {
                var instance = new GameObject("Bake_" + def.id, typeof(MeshFilter), typeof(MeshRenderer));
                EditorSceneManager.MoveGameObjectToScene(instance, scene);
                instance.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = instance.GetComponent<MeshRenderer>();
                if (sourceMaterial != null)
                {
                    renderer.sharedMaterial = sourceMaterial;
                }
                else
                {
                    var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    fallbackMaterial = new Material(shader) { color = new Color(0.85f, 0.78f, 0.62f) };
                    renderer.sharedMaterial = fallbackMaterial;
                }

                var cameraGo = new GameObject("IconCamera", typeof(Camera));
                EditorSceneManager.MoveGameObjectToScene(cameraGo, scene);
                var cameraDataType = System.Type.GetType(
                    "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
                if (cameraDataType != null) cameraGo.AddComponent(cameraDataType);
                var camera = cameraGo.GetComponent<Camera>();
                camera.orthographic = true;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                camera.transform.rotation = Quaternion.Euler(30f, 180f, 0f);

                var bounds = renderer.bounds;
                float radius = Mathf.Max(0.1f, Mathf.Max(bounds.extents.x, Mathf.Max(bounds.extents.y, bounds.extents.z)));
                camera.transform.position = bounds.center - camera.transform.forward * radius * 4f;
                camera.orthographicSize = radius * 1.2f;
                camera.nearClipPlane = 0.01f;
                camera.farClipPlane = radius * 10f;

                for (int i = 0; i < 3; i++)
                {
                    var lightGo = new GameObject("Light" + i, typeof(Light));
                    EditorSceneManager.MoveGameObjectToScene(lightGo, scene);
                    var light = lightGo.GetComponent<Light>();
                    light.type = LightType.Directional;
                    light.intensity = i == 0 ? 1.1f : 0.5f;
                    lightGo.transform.rotation = Quaternion.Euler(35f, -40f + i * 70f, 0f);
                }

                target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                texture.Apply();

                Color32[] pixels = texture.GetPixels32();
                int visible = 0;
                for (int i = 0; i < pixels.Length; i++)
                    if (pixels[i].a > 10) visible++;
                if (visible == 0)
                {
                    Debug.LogWarning("[LHAN] IconBaker: render of " + def.id + " was empty.");
                    return false;
                }

                File.WriteAllBytes(outputPath, texture.EncodeToPNG());
                return true;
            }
            finally
            {
                RenderTexture.active = previous;
                EditorSceneManager.CloseScene(scene, true);
                if (target != null) target.Release();
                if (texture != null) Object.DestroyImmediate(texture);
                if (fallbackMaterial != null) Object.DestroyImmediate(fallbackMaterial);
            }
        }
    }

    /// <summary>LHAN ▸ Help ▸ Open Design Doc (§7.4).</summary>
    public static class HelpMenu
    {
        private const string DesignDocPath = "Assets/LHAN/Docs/GAME_DESIGN_AND_ARCHITECTURE.md";

        [MenuItem("LHAN/Help/Open Design Doc")]
        public static void OpenDesignDoc()
        {
            var fullPath = Path.GetFullPath(DesignDocPath);
            if (!File.Exists(fullPath))
            {
                Debug.LogWarning("[LHAN] Design doc not found at " + DesignDocPath);
                return;
            }
            EditorUtility.OpenWithDefaultApp(fullPath);
        }
    }
}
