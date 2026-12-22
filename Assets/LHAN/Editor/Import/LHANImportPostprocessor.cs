using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace LHAN.EditorTools
{
    public sealed class LHANImportPostprocessor : AssetPostprocessor
    {
        private const string ModelRoot = "Assets/LHAN/Imported/Models/";
        private const string SproutRoot = "Assets/LHAN/Imported/Resources/LHAN/Sprout/";
        private const string IconRoot = "Assets/LHAN/Imported/Resources/LHAN/Icons/";
        private const string WeaponIconRoot = "Assets/LHAN/Art/Icons/Weapons/";
        private const string MusicRoot = "Assets/LHAN/Imported/Resources/LHAN/Music/";
        private const string KnightAvatarPath = ModelRoot + "Characters/Knight.fbx";

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelRoot, StringComparison.OrdinalIgnoreCase) ||
                !(assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) ||
                  assetPath.EndsWith(".obj", StringComparison.OrdinalIgnoreCase)))
                return;

            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileUnits = true;
            importer.isReadable = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

            bool isCharacter = assetPath.Contains("/Characters/") || assetPath.Contains("/Animations/");
            if (!isCharacter)
                return;

            bool isAnimation = assetPath.Contains("/Animations/");
            bool isKnight = string.Equals(assetPath, KnightAvatarPath, StringComparison.OrdinalIgnoreCase);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.motionNodeName = "root";
            importer.importAnimation = isAnimation;
            importer.avatarSetup = isKnight
                ? ModelImporterAvatarSetup.CreateFromThisModel
                : ModelImporterAvatarSetup.CopyFromOther;

            if (isAnimation)
            {
                ModelImporterClipAnimation[] clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0)
                    clips = importer.defaultClipAnimations;
                foreach (ModelImporterClipAnimation clip in clips)
                {
                    clip.loopTime = IsLoopingClip(clip.name);
                    clip.lockRootHeightY = true;
                    clip.lockRootPositionXZ = true;
                    clip.lockRootRotation = true;
                }
                importer.clipAnimations = clips;
            }
        }

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (assetPath.StartsWith(ModelRoot, StringComparison.OrdinalIgnoreCase) &&
                assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }

            if (assetPath.StartsWith(SproutRoot, StringComparison.OrdinalIgnoreCase))
            {
                ConfigureSprite(importer, 25f, FilterMode.Point, FindManifestItem(assetPath));
                importer.wrapMode = TextureWrapMode.Clamp;
                return;
            }

            if (assetPath.StartsWith(IconRoot, StringComparison.OrdinalIgnoreCase))
            {
                ConfigureSprite(importer, 64f, FilterMode.Bilinear, null);
                importer.spriteImportMode = SpriteImportMode.Single;
                return;
            }

            if (assetPath.StartsWith(WeaponIconRoot, StringComparison.OrdinalIgnoreCase))
            {
                ConfigureSprite(importer, 128f, FilterMode.Bilinear, null);
                importer.spriteImportMode = SpriteImportMode.Single;
            }
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(MusicRoot, StringComparison.OrdinalIgnoreCase) ||
                !assetPath.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
                return;

            var importer = (AudioImporter)assetImporter;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            importer.defaultSampleSettings = settings;
            importer.loadInBackground = true;
            importer.forceToMono = false;
        }

        private Material OnAssignMaterialModel(Material material, Renderer renderer)
        {
            ItchImporter.ImportItem item = FindManifestItem(assetPath);
            if (!string.IsNullOrWhiteSpace(item?.sharedMaterial))
            {
                Material mapped = AssetDatabase.LoadAssetAtPath<Material>(item.sharedMaterial);
                if (mapped != null)
                    return mapped;
            }

            string sharedPath = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(sharedPath))
                return material;

            string packName = Path.GetFileName(sharedPath);
            string materialPath = sharedPath + "/" + packName + "_Mat.mat";
            Material shared = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            return shared != null ? shared : material;
        }

        private void OnPostprocessMaterial(Material material)
        {
            if (!assetPath.StartsWith(ModelRoot, StringComparison.OrdinalIgnoreCase) || material == null)
                return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null && material.shader != lit)
                material.shader = lit;
        }

        private static void ConfigureSprite(TextureImporter importer, float pixelsPerUnit, FilterMode filter, ItchImporter.ImportItem item)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = filter;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;

            ItchImporter.SpriteSlice[] slices = ItchImporter.GetSpriteSlices(item);
            if (slices.Length == 0)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                if (item != null && item.hasSingleBorder)
                    importer.spriteBorder = new Vector4(item.singleBorderLeft, item.singleBorderBottom, item.singleBorderRight, item.singleBorderTop);
                return;
            }

            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.GetSourceTextureWidthAndHeight(out _, out int textureHeight);
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            if (provider == null)
                throw new InvalidOperationException("No sprite metadata provider is available for " + importer.assetPath);
            provider.InitSpriteEditorDataProvider();
            var existingIds = provider.GetSpriteRects().ToDictionary(rect => rect.name, rect => rect.spriteID, StringComparer.Ordinal);
            SpriteRect[] spriteRects = slices.Select(slice => new SpriteRect
            {
                name = slice.name,
                rect = new Rect(slice.x, textureHeight - slice.y - slice.height, slice.width, slice.height),
                alignment = (int)SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                border = new Vector4(slice.left, slice.bottom, slice.right, slice.top),
                spriteID = existingIds.TryGetValue(slice.name, out UnityEditor.GUID id) ? id : UnityEditor.GUID.Generate()
            }).ToArray();
            provider.SetSpriteRects(spriteRects);
            provider.Apply();
        }

        private static ItchImporter.ImportItem FindManifestItem(string assetPath)
        {
            try
            {
                return ItchImporter.FindManifestItem(assetPath);
            }
            catch
            {
                return null;
            }
        }

        public static void AssignSharedKnightAvatar()
        {
            UnityEngine.Object[] knightAssets = AssetDatabase.LoadAllAssetsAtPath(KnightAvatarPath);
            Avatar knightAvatar = knightAssets.OfType<Avatar>().FirstOrDefault();
            if (knightAvatar == null)
                return;

            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { ModelRoot });
            foreach (string guid in modelGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(path.Contains("/Characters/") || path.Contains("/Animations/")) ||
                    string.Equals(path, KnightAvatarPath, StringComparison.OrdinalIgnoreCase))
                    continue;

                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null)
                    continue;
                if (importer.animationType == ModelImporterAnimationType.Generic &&
                    importer.avatarSetup == ModelImporterAvatarSetup.CopyFromOther &&
                    importer.sourceAvatar == knightAvatar)
                    continue;
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = knightAvatar;
                importer.SaveAndReimport();
            }
        }

        private static bool IsLoopingClip(string name)
        {
            string[] loopTokens = { "Idle", "Walking", "Running", "Blocking", "Spellcasting", "Sneaking", "Crouching", "Aiming", "Shooting" };
            return loopTokens.Any(token => name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
}
