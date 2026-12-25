using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using LHAN.Combat;
using LHAN.Player;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools
{
    /// <summary>
    /// Turns the FBX from ArtSource/Characters into game models (GDD §4.3): humanoid avatars, URP materials decoded from the
    /// material names, and weapon sockets in both hands.
    /// </summary>
    public static class CharacterFactory
    {
        public const string Root = "Assets/LHAN/Art/Characters";
        public const string ModelFolder = Root + "/Models", WeaponFolder = Root + "/Weapons";
        private const string TextureFolder = Root + "/Textures", MaterialFolder = Root + "/Materials";

        private static readonly (string human, string bone)[] Bones =
        {
            ("Hips", "pelvis"), ("Spine", "spine_01"), ("Chest", "spine_02"), ("UpperChest", "spine_03"), ("Neck", "neck_01"), ("Head", "Head"),
            ("LeftShoulder", "clavicle_l"), ("LeftUpperArm", "upperarm_l"), ("LeftLowerArm", "lowerarm_l"), ("LeftHand", "hand_l"),
            ("RightShoulder", "clavicle_r"), ("RightUpperArm", "upperarm_r"), ("RightLowerArm", "lowerarm_r"), ("RightHand", "hand_r"),
            ("LeftUpperLeg", "thigh_l"), ("LeftLowerLeg", "calf_l"), ("LeftFoot", "foot_l"), ("LeftToes", "ball_l"),
            ("RightUpperLeg", "thigh_r"), ("RightLowerLeg", "calf_r"), ("RightFoot", "foot_r"), ("RightToes", "ball_r")
        };

        [MenuItem("LHAN/Build/Import Characters")]
        public static void ImportAll()
        {
            foreach (var path in Files(TextureFolder, "*.png")) ImportTexture(path);
            Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();
            foreach (var path in Files(ModelFolder, "*.fbx")) ImportModel(path, true);
            foreach (var path in Files(WeaponFolder, "*.fbx")) ImportModel(path, false);
            HumanAnimatorFactory.Rebuild();
            AssetDatabase.SaveAssets();
            Debug.Log("[LHAN] Imported characters, weapons and human animations.");
        }

        public static IEnumerable<string> Files(string folder, string pattern)
            => Directory.Exists(folder) ? Directory.GetFiles(folder, pattern).Select(p => p.Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal) : Enumerable.Empty<string>();

        private static void ImportTexture(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var type = path.EndsWith("_N.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool hair = path.Contains("T_Hair") && type == TextureImporterType.Default;
            int size = path.Contains("T_Body") && type == TextureImporterType.Default ? 2048 : 1024; // faces are seen from close by
            if (importer.textureType == type && importer.maxTextureSize == size && importer.alphaIsTransparency == hair) return;
            importer.textureType = type;
            importer.maxTextureSize = size;
            importer.alphaIsTransparency = hair;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
        }

        public static void SetHumanoid(ModelImporter importer)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(importer.assetPath);
            var description = importer.humanDescription;
            description.human = Bones.Concat(FingerBones()).Select(pair => new HumanBone
            {
                humanName = pair.human, boneName = pair.bone, limit = new HumanLimit { useDefaultValues = true }
            }).ToArray();
            // The rest pose is a T-pose, which is what the avatar needs.
            description.skeleton = root.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone
            {
                name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale
            }).ToArray();
            description.upperArmTwist = description.lowerArmTwist = description.upperLegTwist = description.lowerLegTwist = 0.5f;
            description.armStretch = description.legStretch = 0.02f;
            description.hasTranslationDoF = false;
            importer.humanDescription = description;
        }

        private static IEnumerable<(string human, string bone)> FingerBones()
        {
            foreach (var side in new[] { "Left", "Right" })
                foreach (var finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                    for (int i = 0; i < 3; i++)
                        yield return ($"{side} {finger} {new[] { "Proximal", "Intermediate", "Distal" }[i]}",
                            $"{(finger == "Little" ? "pinky" : finger.ToLowerInvariant())}_0{i + 1}_{(side == "Left" ? "l" : "r")}");
        }

        private static void ImportModel(string path, bool human)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.importAnimation = false;
            importer.importCameras = importer.importLights = false;
            importer.importBlendShapes = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Low;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            if (human) SetHumanoid(importer);
            else importer.animationType = ModelImporterAnimationType.None;
            importer.SaveAndReimport();
            var known = importer.GetExternalObjectMap();
            bool changed = false;
            foreach (var material in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToArray())
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), material.name);
                if (known.ContainsKey(id)) continue;
                importer.AddRemap(id, MaterialFor(material.name));
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }

        /// <summary>T_texture_tint, or P_pattern_colour_metal_smooth (see charlib.py).</summary>
        public static Material MaterialFor(string name)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, enableInstancing = true };
            var part = name.Split('_');
            string texture, normal;
            string colour;
            float metal = 0f, smooth = 0.2f;
            if (part[0] == "P")
            {
                texture = "P_" + part[1];
                normal = texture + "_N";
                colour = part[2];
                metal = Digit(part[3]);
                smooth = Digit(part[4]);
                if (part[1] == "plain" && smooth > 0.8f)
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", Hex(colour) * 1.6f);
                }
            }
            else
            {
                string key = string.Join("_", part.Skip(1).Take(part.Length - 2));
                texture = "T_" + key;
                normal = "T_" + (key.StartsWith("Body") ? key.Substring(0, 6) : key.TrimEnd('1', '2', '3')) + "_N";
                if (key == "Hair1") normal = "T_Hair1_N";
                colour = part[part.Length - 1];
                if (key.StartsWith("Hair"))
                {
                    material.SetFloat("_AlphaClip", 1f);
                    material.SetFloat("_Cutoff", 0.35f);
                    material.EnableKeyword("_ALPHATEST_ON");
                    material.SetFloat("_Cull", 0f);
                }
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + texture + ".png"));
            var bump = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + normal + ".png");
            if (bump != null)
            {
                material.SetTexture("_BumpMap", bump);
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetColor("_BaseColor", Hex(colour));
            // Dungeons are dark: full metal would only mirror blackness.
            material.SetFloat("_Metallic", metal * 0.65f);
            material.SetFloat("_Smoothness", smooth * 0.8f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static float Digit(string value) => int.Parse(value, CultureInfo.InvariantCulture) / 9f;
        private static Color Hex(string value) => ColorUtility.TryParseHtmlString("#" + value, out var colour) ? colour : Color.magenta;

        public static bool HasModel(string key) => File.Exists(ModelFolder + "/" + key + ".fbx");

        /// <summary>A model with animator and sockets, ready to be a prefab child. Null when the FBX is missing.</summary>
        public static GameObject Create(string key, Transform parent, string controllerPath)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/" + key + ".fbx");
            if (source == null) return null;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
            model.name = "Rig";
            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            ClothRigBuilder.Apply(model, key);
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.updateWhenOffscreen = false;
                skin.localBounds = new Bounds(skin.localBounds.center, skin.localBounds.size * 1.4f);
            }
            AddSocket(model.transform, "r", HeroRig.RightSlot);
            AddSocket(model.transform, "l", HeroRig.LeftSlot);
            return model;
        }

        /// <summary>+Y along the blade (little finger to thumb side), +Z along the knuckles.</summary>
        private static void AddSocket(Transform model, string side, string name)
        {
            var hand = HeroRig.Find(model, "hand_" + side);
            Vector3 index = HeroRig.Find(model, "index_01_" + side).position, little = HeroRig.Find(model, "pinky_01_" + side).position,
                middle = HeroRig.Find(model, "middle_01_" + side).position;
            Vector3 blade = (index - little).normalized;
            Vector3 knuckles = Vector3.ProjectOnPlane(middle - hand.position, blade).normalized;
            var socket = new GameObject(name).transform;
            socket.SetParent(hand, false);
            // T-pose palms face down, so the grip sits just below the knuckles.
            socket.position = Vector3.Lerp(hand.position, (index + little) * 0.5f, 0.92f) + Vector3.down * 0.028f;
            socket.rotation = Quaternion.LookRotation(knuckles, blade);
            Vector3 scale = hand.lossyScale;
            socket.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        }

        /// <summary>Puts a weapon or shield in a hand; key is an FBX name in the weapon folder.</summary>
        public static GameObject Hold(string key, Transform model, bool right, Transform body)
        {
            if (string.IsNullOrEmpty(key)) return null;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponFolder + "/" + key + ".fbx");
            if (source == null) { Debug.LogWarning("[LHAN] Missing weapon model " + key); return null; }
            bool shield = key == "p_shield" || key == "p_khien_may";
            var slot = HeroRig.Find(model, right ? HeroRig.RightSlot : HeroRig.LeftSlot);
            var held = (GameObject)PrefabUtility.InstantiatePrefab(source, shield ? body : slot);
            held.name = key;
            if (!shield) return held;
            var mount = held.AddComponent<ShieldMount>();
            mount.hand = slot;
            mount.body = body;
            return held;
        }
    }
}
