using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Shared IMGUI scale helper for HUDs and overlays. One factor based on view height (720 px reference)
    /// so a panel covers the same share of the screen on every display. Everything is scaled by size
    /// (font size, rect sizes, margins), never by GUI.matrix, so text stays sharp.
    /// </summary>
    public static class GuiScale
    {
        public const float ReferenceHeight = 720f;
        public const float MinFactor = 0.6f;
        public const float MaxFactor = 2.5f;

        private static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        public static float Factor => Mathf.Clamp(Screen.height / ReferenceHeight, MinFactor, MaxFactor);

        /// <summary>Scaled length in whole pixels.</summary>
        public static float Of(float v) => Mathf.Round(v * Factor);

        /// <summary>Scaled font size in whole pixels.</summary>
        public static int FontPx(float px) => Mathf.Max(8, Mathf.RoundToInt(px * Factor));

        /// <summary>Scaled rect from 720p reference values.</summary>
        public static Rect Rect(float x, float y, float w, float h) =>
            new Rect(Mathf.Round(x * Factor), Mathf.Round(y * Factor), Mathf.Round(w * Factor), Mathf.Round(h * Factor));

        /// <summary>Dynamic OS font from the first available family; cached per family + pixel size.</summary>
        public static Font OsFont(string family, int px)
        {
            string key = family + "#" + px;
            if (fonts.TryGetValue(key, out var f) && f != null) return f;
            string[] names;
            switch (family)
            {
                case "heavy": names = new[] { "Arial Rounded MT Bold", "Helvetica Neue", "Arial" }; break;
                default: names = new[] { "Helvetica Neue", "Arial" }; break;
            }
            f = Font.CreateDynamicFontFromOSFont(names, px);
            fonts[key] = f;
            return f;
        }
    }
}
