using System.IO;
using UnityEditor;
using UnityEngine;

namespace CyclingToWalking.HandSpells.EditorTools
{
    /// <summary>
    /// Sprout Lands pixel UI import settings: every PNG under Assets/LHAN/Resources/SproutUI is Point filtered,
    /// uncompressed, no mipmaps, clamped; the pixel TTF is imported as a dynamic font. Run automatically
    /// when the folder changes or from Tools/LHAN/Apply Sprout UI Import Settings.
    /// </summary>
    public static class SproutUIImport
    {
        private const string Folder = "Assets/LHAN/Resources/SproutUI";

        [MenuItem("Tools/LHAN/Apply Sprout UI Import Settings")]
        public static void Apply()
        {
            if (!Directory.Exists(Folder))
            {
                Debug.LogWarning("[LHAN] Sprout UI folder missing: " + Folder);
                return;
            }
            int changed = 0;
            foreach (string path in Directory.GetFiles(Folder))
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                string assetPath = path.Replace('\\', '/');
                if (ext == ".png")
                {
                    var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (ti == null) continue;
                    bool dirty = false;
                    if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                    if (ti.sRGBTexture != true) { ti.sRGBTexture = true; dirty = true; }
                    if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                    if (ti.filterMode != FilterMode.Point) { ti.filterMode = FilterMode.Point; dirty = true; }
                    if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                    if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                    if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                    if (ti.alphaIsTransparency != true) { ti.alphaIsTransparency = true; dirty = true; }
                    if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; }
                    if (dirty)
                    {
                        ti.SaveAndReimport();
                        changed++;
                    }
                }
                else if (ext == ".ttf" || ext == ".otf")
                {
                    var fi = AssetImporter.GetAtPath(assetPath) as TrueTypeFontImporter;
                    if (fi == null) continue;
                    bool dirty = false;
                    if (fi.fontTextureCase != FontTextureCase.Dynamic) { fi.fontTextureCase = FontTextureCase.Dynamic; dirty = true; }
                    if (fi.fontSize != 18) { fi.fontSize = 18; dirty = true; }
                    if (!fi.includeFontData) { fi.includeFontData = true; dirty = true; }
                    if (dirty)
                    {
                        fi.SaveAndReimport();
                        changed++;
                    }
                }
            }
            if (changed > 0)
            {
                AssetDatabase.Refresh();
                Debug.Log("[LHAN] Sprout UI import settings applied to " + changed + " asset(s).");
            }
        }

        public static void ApplyIfNeeded()
        {
            Apply();
        }
    }
}
