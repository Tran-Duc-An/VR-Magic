using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Claymorphism drawing helper for IMGUI HUDs. Generates soft "clay" rounded blocks on the fly:
    /// puffy pastel fill with a top-left rim light and bottom-right rim shade, plus a soft drop shadow.
    /// <see cref="Block"/> draws a raised clay block; pressed = true draws a recessed groove (bars, dividers).
    /// Textures are cached by their pixel parameters and cleared with <see cref="Reset"/>.
    /// </summary>
    public static class ClayGui
    {
        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        private static readonly Color ShadowTint = new Color(0.23f, 0.19f, 0.36f); // soft indigo shadow

        public static void Reset()
        {
            foreach (var t in cache.Values) if (t != null) Object.Destroy(t);
            cache.Clear();
        }

        /// <summary>Draws a clay block at box (screen pixels). radius, blur, dy are in pixels too.</summary>
        public static void Block(Rect box, Color fill, float radius = 20f, float blur = 9f, float dy = 5f,
            float shadow = 0.30f, bool pressed = false)
        {
            int w = Mathf.Max(2, Mathf.RoundToInt(box.width));
            int h = Mathf.Max(2, Mathf.RoundToInt(box.height));
            float r = Mathf.Clamp(radius, 0f, Mathf.Min(w, h) * 0.5f);
            float bl = Mathf.Max(0f, blur);
            float d = Mathf.Max(0f, dy);
            float sh = Mathf.Clamp01(shadow);
            int pad = sh > 0.001f ? Mathf.CeilToInt(bl * 1.8f + d) + 2 : 2;

            Color32 c = fill;
            string key = w + "|" + h + "|" + Mathf.RoundToInt(r) + "|" + Mathf.RoundToInt(bl) + "|" + Mathf.RoundToInt(d) + "|" +
                         Mathf.RoundToInt(sh * 100f) + "|" + (pressed ? 1 : 0) + "|" + c.r + "," + c.g + "," + c.b;
            if (!cache.TryGetValue(key, out Texture2D tex) || tex == null)
            {
                if (cache.Count > 180) Reset();
                tex = Build(w, h, r, fill, bl, d, sh, pressed, pad);
                cache[key] = tex;
            }
            GUI.DrawTexture(new Rect(Mathf.Round(box.x) - pad, Mathf.Round(box.y) - pad, w + pad * 2, h + pad * 2),
                tex, ScaleMode.StretchToFill, true);
        }

        private static Texture2D Build(int w, int h, float r, Color fill, float blur, float dy, float shadow, bool pressed, int pad)
        {
            int tw = w + pad * 2, th = h + pad * 2;
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[tw * th];
            var clear = new Color32(0, 0, 0, 0);

            float cx = pad + w * 0.5f, cy = pad + h * 0.5f;
            float hx = Mathf.Max(0f, w * 0.5f - r), hy = Mathf.Max(0f, h * 0.5f - r);
            float sigma = Mathf.Max(0.5f, blur * 0.5f);
            float bandW = Mathf.Max(3f, Mathf.Min(w, h) * 0.22f + blur * 0.25f);
            Color top = Color.Lerp(fill, Color.white, 0.18f);
            Color bottom = Color.Lerp(fill, new Color(0.35f, 0.30f, 0.48f), 0.10f);
            Color rimLight = Color.white;
            Color rimShade = new Color(0.32f, 0.26f, 0.46f);
            float inv2s2 = 1f / (2f * sigma * sigma);

            for (int y = 0; y < th; y++)
            {
                float fy = y + 0.5f - cy;
                float ay = Mathf.Abs(fy) - hy;
                float ay2 = Mathf.Abs(fy - dy) - hy;
                float gy = Mathf.Clamp01((fy + h * 0.5f) / h);
                float ly = Mathf.Clamp01(fy / h + 0.5f);
                for (int x = 0; x < tw; x++)
                {
                    float fx = x + 0.5f - cx;
                    float ax = Mathf.Abs(fx) - hx;
                    float axp = ax > 0f ? ax : 0f;
                    // Rounded-box distance for the block.
                    float qy = ay > 0f ? ay : 0f;
                    float d = Mathf.Sqrt(axp * axp + qy * qy) + Mathf.Min(Mathf.Max(ax, ay), 0f) - r;
                    float boxA = Mathf.Clamp01(0.5f - d);

                    float shadowA = 0f;
                    if (shadow > 0f)
                    {
                        float qy2 = ay2 > 0f ? ay2 : 0f;
                        float sd = Mathf.Sqrt(axp * axp + qy2 * qy2) + Mathf.Min(Mathf.Max(ax, ay2), 0f) - r;
                        if (sd < sigma * 2.8f)
                            shadowA = shadow * (sd > 0f ? Mathf.Exp(-(sd * sd) * inv2s2) : 1f);
                    }

                    float outA = boxA + shadowA * (1f - boxA);
                    if (outA <= 0.002f) { px[y * tw + x] = clear; continue; }

                    Color col = fill;
                    if (boxA > 0.002f)
                    {
                        col = Color.Lerp(top, bottom, gy);
                        float band = Mathf.Clamp01(1f + d / bandW);
                        band *= band; // soft bevel edge
                        float lx = Mathf.Clamp01(fx / w + 0.5f);
                        float diag = lx * 0.5f + ly * 0.5f; // 0 top-left .. 1 bottom-right
                        if (!pressed)
                        {
                            float hi = band * Mathf.Clamp01(1f - diag * 1.35f);
                            col = Color.Lerp(col, rimLight, hi * 0.60f);
                            float shd = band * Mathf.Clamp01(diag * 1.35f - 0.35f);
                            col = Color.Lerp(col, rimShade, shd * 0.30f);
                        }
                        else
                        {
                            float shd = band * Mathf.Clamp01(1f - diag * 1.25f);
                            col = Color.Lerp(col, rimShade, shd * 0.32f);
                            float hi = band * Mathf.Clamp01(diag * 1.40f - 0.40f);
                            col = Color.Lerp(col, rimLight, hi * 0.50f);
                        }
                    }

                    float wr = boxA, ws = shadowA * (1f - boxA);
                    px[y * tw + x] = new Color(
                        (col.r * wr + ShadowTint.r * ws) / outA,
                        (col.g * wr + ShadowTint.g * ws) / outA,
                        (col.b * wr + ShadowTint.b * ws) / outA,
                        outA);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }
    }
}
