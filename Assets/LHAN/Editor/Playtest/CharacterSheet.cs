using System.Collections.Generic;
using System.IO;
using LHAN.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LHAN.EditorTools
{
    /// <summary>Renders prefabs in given animator states to one PNG, to check rigs, sockets and materials by eye.</summary>
    public static class CharacterSheet
    {
        /// <summary>Each pose is "state@normalisedTime" or "Guard_1H@0.2:0:3.6" with MoveX and MoveZ.</summary>
        public static string Render(string[] prefabs, string[] poses, string file, int cell = 220, float yaw = 205f, float size = 1.25f, float pitch = 8f)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var target = new RenderTexture(cell, Mathf.RoundToInt(cell * 1.3f), 24) { antiAliasing = 4 };
            var sheet = new Texture2D(target.width * poses.Length, target.height * prefabs.Length, TextureFormat.RGB24, false);
            var log = new List<string>();
            try
            {
                var camera = new GameObject("Camera").AddComponent<Camera>();
                SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
                camera.scene = scene;
                camera.orthographic = true;
                camera.orthographicSize = size;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.34f, 0.35f, 0.38f);
                camera.targetTexture = target;
                for (int i = 0; i < 3; i++)
                {
                    var light = new GameObject("Light").AddComponent<Light>();
                    SceneManager.MoveGameObjectToScene(light.gameObject, scene);
                    light.type = LightType.Directional;
                    light.intensity = i == 0 ? 1.5f : 0.7f;
                    light.transform.rotation = Quaternion.Euler(35f, yaw - 40f + i * 110f, 0f);
                }
                camera.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, 0f);
                camera.transform.position = Vector3.up * 0.95f - camera.transform.forward * 6f;
                for (int row = 0; row < prefabs.Length; row++)
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabs[row]);
                    if (asset == null) { log.Add("missing " + prefabs[row]); continue; }
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
                    var animator = instance.GetComponentInChildren<Animator>();
                    var fighter = instance.GetComponentInChildren<FighterAnimator>();
                    for (int column = 0; column < poses.Length; column++)
                    {
                        var parts = poses[column].Split('@');
                        var numbers = parts[1].Split(':');
                        string state = parts[0].Replace("#", fighter != null && fighter.TwoHanded ? "_2H" : "_1H");
                        animator.Rebind();
                        if (numbers.Length > 1)
                        {
                            animator.SetFloat("MoveX", Number(numbers[1]));
                            animator.SetFloat("MoveZ", Number(numbers[2]));
                        }
                        animator.Play(state, 0, Number(numbers[0]));
                        animator.Update(0.0001f);
                        foreach (var mount in instance.GetComponentsInChildren<ShieldMount>()) mount.Place();
                        foreach (var cloth in instance.GetComponentsInChildren<LHAN.Player.ClothChains>()) cloth.HangFor(90);
                        var baked = Bake(instance, scene);
                        camera.Render();
                        foreach (var copy in baked) { Object.DestroyImmediate(copy.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(copy); }
                        RenderTexture.active = target;
                        sheet.ReadPixels(new Rect(0, 0, target.width, target.height), column * target.width, (prefabs.Length - 1 - row) * target.height);
                    }
                    var head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
                    log.Add($"{asset.name} human={animator.isHuman} avatar={animator.avatar != null && animator.avatar.isValid} head={(head != null ? head.position.y : 0f):0.00}");
                    Object.DestroyImmediate(instance);
                }
                sheet.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(file, sheet.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = null;
                EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(sheet);
                target.Release();
            }
            return string.Join("\n", log);
        }

        /// <summary>
        /// Percent of a figure's pixels that show the inside of a surface, so you look through it, as the worst of the poses seen
        /// from six sides and from above behind, as in the game. Hair cards count as solid.
        /// </summary>
        public static Dictionary<string, float> Holes(string[] prefabs, string[] poses, int width = 200, string saveWorstTo = null)
        {
            var result = new Dictionary<string, float>();
            var scene = EditorSceneManager.NewPreviewScene();
            var target = new RenderTexture(width, Mathf.RoundToInt(width * 1.3f), 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true);
            var check = new Material(Shader.Find("Hidden/LHAN/HoleCheck"));
            var solid = new Material(check);
            solid.SetFloat("_Solid", 1f);
            Color[] Shoot(Camera from, float cull)
            {
                check.SetFloat("_Cull", cull);
                from.Render();
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                return picture.GetPixels();
            }
            try
            {
                var camera = new GameObject("Camera").AddComponent<Camera>();
                SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
                camera.scene = scene;
                camera.orthographic = true;
                camera.orthographicSize = 1.1f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.targetTexture = target;
                foreach (var path in prefabs)
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
                    var animator = instance.GetComponentInChildren<Animator>();
                    float worst = 0f;
                    foreach (var pose in poses)
                    {
                        var parts = pose.Split('@');
                        var numbers = parts[1].Split(':');
                        animator.Rebind();
                        if (numbers.Length > 1)
                        {
                            animator.SetFloat("MoveX", Number(numbers[1]));
                            animator.SetFloat("MoveZ", Number(numbers[2]));
                        }
                        animator.Play(parts[0], 0, Number(numbers[0]));
                        animator.Update(0.0001f);
                        foreach (var cloth in instance.GetComponentsInChildren<LHAN.Player.ClothChains>()) cloth.HangFor(60);
                        var baked = Bake(instance, scene);
                        foreach (var copy in baked)
                        {
                            var drawn = copy.GetComponent<MeshRenderer>();
                            drawn.sharedMaterials = System.Array.ConvertAll(drawn.sharedMaterials, m => m != null && (m.name.StartsWith("T_Hair") || m.name.StartsWith("T_Eye")) ? solid : check);
                        }
                        foreach (var rigid in instance.GetComponentsInChildren<MeshRenderer>()) rigid.enabled = false; // weapons
                        for (int view = 0; view < 6; view++)
                        {
                            camera.transform.rotation = Quaternion.Euler(view % 2 == 0 ? 28f : 10f, view * 60f, 0f);
                            camera.transform.position = Vector3.up * 0.95f - camera.transform.forward * 6f;
                            var any = Shoot(camera, 0f);
                            var outsides = Shoot(camera, 2f);
                            int holes = 0, all = 0;
                            var shown = saveWorstTo != null ? new Color[any.Length] : null;
                            for (int p = 0; p < any.Length; p++)
                            {
                                if (any[p].b < 0.5f) continue;
                                all++;
                                // A fold with cloth right behind it is not a hole.
                                bool hole = any[p].r > 0.5f && (outsides[p].b < 0.5f || outsides[p].g - any[p].g > 0.003f);
                                if (hole) holes++;
                                if (shown != null) shown[p] = hole ? Color.magenta : Color.grey;
                            }
                            float share = 100f * holes / Mathf.Max(1, all);
                            if (share <= worst) continue;
                            worst = share;
                            if (shown == null) continue;
                            var saved = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                            saved.SetPixels(shown);
                            File.WriteAllBytes(saveWorstTo + "/" + asset.name + ".png", saved.EncodeToPNG());
                            Object.DestroyImmediate(saved);
                        }
                        foreach (var copy in baked) { Object.DestroyImmediate(copy.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(copy); }
                    }
                    result[asset.name] = worst;
                    Object.DestroyImmediate(instance);
                }
            }
            finally
            {
                RenderTexture.active = null;
                EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(picture);
                Object.DestroyImmediate(check);
                Object.DestroyImmediate(solid);
                target.Release();
            }
            return result;
        }

        /// <summary>Skinning runs once per frame; a sheet needs a fresh mesh per pose.</summary>
        private static List<GameObject> Bake(GameObject instance, Scene scene)
        {
            var copies = new List<GameObject>();
            foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.enabled = false;
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                var copy = new GameObject("Baked", typeof(MeshFilter), typeof(MeshRenderer));
                SceneManager.MoveGameObjectToScene(copy, scene);
                copy.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                copy.transform.localScale = skin.transform.lossyScale;
                copy.GetComponent<MeshFilter>().sharedMesh = mesh;
                copy.GetComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                copies.Add(copy);
            }
            return copies;
        }

        private static float Number(string value) => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
    }
}
