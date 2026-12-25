using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace LHAN.EditorTools
{
    /// <summary>Imports the dark-fantasy UI art: sprites with the kit's own nine-slice borders, and the two SDF fonts.</summary>
    public static class UiKitImporter
    {
        public const string SpriteFolder = "Assets/LHAN/Resources/LHAN/UI";
        private const string FontFolder = "Assets/LHAN/Resources/LHAN/UIFonts";
        private const string MarginsPath = "Assets/LHAN/Art/UI/nine_slice_margins.json";
        public const string BodyFontPath = FontFolder + "/LHAN_Body SDF.asset";
        public const string TitleFontPath = FontFolder + "/LHAN_Title SDF.asset";

        [MenuItem("LHAN/Build/Import UI Kit")]
        public static void ImportAll()
        {
            var margins = ReadMargins(File.ReadAllText(MarginsPath));
            foreach (var file in Directory.GetFiles(SpriteFolder, "*.png"))
            {
                var path = file.Replace('\\', '/');
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                margins.TryGetValue(Path.GetFileName(path), out var border);
                if (importer.textureType == TextureImporterType.Sprite && importer.spriteBorder == border &&
                    importer.spriteImportMode == SpriteImportMode.Single && !importer.mipmapEnabled) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.spriteBorder = border;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
            Directory.CreateDirectory(FontFolder);
            AssetDatabase.Refresh();
            BuildFont("Assets/LHAN/Art/UI/Fonts/CrimsonText-SemiBold.ttf", BodyFontPath);
            BuildFont("Assets/LHAN/Art/UI/Fonts/Cinzel.ttf", TitleFontPath);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Kit order is left, top, right, bottom; Unity's border is left, bottom, right, top.</summary>
        public static Dictionary<string, Vector4> ReadMargins(string json)
        {
            var result = new Dictionary<string, Vector4>();
            var entry = new Regex("\"[^\"]*?/([^\"/]+\\.png)\":\\s*\\{[^{}]*\"margins\":\\s*\\{\\s*\"left\":\\s*(\\d+),\\s*\"top\":\\s*(\\d+),\\s*\"right\":\\s*(\\d+),\\s*\"bottom\":\\s*(\\d+)");
            foreach (Match m in entry.Matches(json))
                result[m.Groups[1].Value] = new Vector4(int.Parse(m.Groups[2].Value), int.Parse(m.Groups[5].Value),
                    int.Parse(m.Groups[4].Value), int.Parse(m.Groups[3].Value));
            return result;
        }

        private static void BuildFont(string source, string target)
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(target) != null) return;
            var font = AssetDatabase.LoadAssetAtPath<Font>(source);
            var asset = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            var characters = new System.Text.StringBuilder();
            for (char c = ' '; c <= '~'; c++) characters.Append(c);
            asset.TryAddCharacters(characters + "·…–—×’‘“”•°");
            // Static after this, so playing the game never rewrites the asset; rare symbols use the fallback font.
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            asset.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
            AssetDatabase.CreateAsset(asset, target);
            asset.material.name = Path.GetFileNameWithoutExtension(target) + " Material";
            asset.atlasTexture.name = Path.GetFileNameWithoutExtension(target) + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
        }
    }
}
