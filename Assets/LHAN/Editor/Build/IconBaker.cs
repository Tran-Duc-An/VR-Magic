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
                var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LHAN/Prefabs/Weapons/" + def.id + "_Held.prefab");
                if (source == null)
                {
                    missing++;
                    continue;
                }
                if (RenderIcon(def, source, Path.Combine(outputFolder, def.id + ".png"))) baked++;
                else failed++;
            }
            AssetDatabase.Refresh();
            if (baked == 0 && missing > 0)
                Debug.LogWarning("[LHAN] IconBaker: no weapon meshes in Assets/LHAN/Imported/Models yet (" +
                    missing + " weapon defs skipped). Import packs first (§4.1).");
            else
                Debug.Log($"[LHAN] IconBaker: baked {baked} weapon icons, skipped {missing} (mesh missing), failed {failed}.");
        }

        /// <summary>The whole held prefab, flat side to the camera, point to the upper right.</summary>
        private static bool RenderIcon(WeaponDef def, GameObject source, string outputPath)
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
                // Blades lie in the YZ plane: look along X. Books open towards Z.
                bool book = def.id == "w_spellbook";
                instance.transform.rotation = book ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.Euler(-45f, 0f, 0f);
                var bounds = new Bounds();
                bool first = true;
                foreach (var item in instance.GetComponentsInChildren<Renderer>())
                {
                    if (first) bounds = item.bounds; else bounds.Encapsulate(item.bounds);
                    first = false;
                }
                var camera = new GameObject("IconCamera").AddComponent<Camera>();
                SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
                camera.scene = scene;
                camera.orthographic = true;
                camera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.z) * 1.04f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                camera.transform.position = bounds.center + Vector3.right * 5f;
                camera.targetTexture = target;
                for (int i = 0; i < 3; i++)
                {
                    var light = new GameObject("Light").AddComponent<Light>();
                    SceneManager.MoveGameObjectToScene(light.gameObject, scene);
                    light.type = LightType.Directional;
                    light.intensity = i == 0 ? 2.2f : 1.1f;
                    light.transform.rotation = Quaternion.Euler(25f + i * 20f, -120f + i * 50f, 0f);
                }
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                int visible = 0;
                foreach (var pixel in texture.GetPixels32()) if (pixel.a > 10) visible++;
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
                RenderTexture.active = null;
                EditorSceneManager.ClosePreviewScene(scene);
                target.Release();
                Object.DestroyImmediate(texture);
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
