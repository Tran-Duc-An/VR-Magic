using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Sprout Lands pixel UI helper (Assets/LHAN/Resources/SproutUI): 9-slice dialog panels and chips,
    /// pixel buttons, sprites from the pack sheets, and the pack's pixel font. One integer pixel scale
    /// from the view height (720 px reference) so every pixel stays crisp at any window size. No GUI.matrix.
    /// </summary>
    public static class SproutUI
    {
        // ---------- Palette (matched to the Sprout Lands UI pack) ----------
        public static readonly Color Ink = new Color32(59, 42, 42, 255);
        public static readonly Color Muted = new Color32(122, 94, 88, 255);
        public static readonly Color Cream = new Color32(255, 244, 220, 255);
        public static readonly Color MutedCream = new Color32(241, 221, 184, 255);
        public static readonly Color Wood = new Color32(122, 74, 46, 255);
        public static readonly Color WoodDark = new Color32(74, 42, 31, 255);
        public static readonly Color Night = new Color32(42, 32, 56, 255);
        public static readonly Color Dim = new Color(26f / 255f, 18f / 255f, 38f / 255f, 0.78f);
        public static readonly Color Mint = new Color32(147, 230, 182, 255);
        public static readonly Color MintText = new Color32(31, 107, 69, 255);
        public static readonly Color Butter = new Color32(255, 214, 107, 255);
        public static readonly Color ButterText = new Color32(122, 82, 0, 255);
        public static readonly Color Coral = new Color32(255, 111, 145, 255);
        public static readonly Color CoralDeep = new Color32(214, 61, 99, 255);
        public static readonly Color CoralText = new Color32(163, 32, 63, 255);
        public static readonly Color Sky = new Color32(143, 214, 255, 255);
        public static readonly Color SkyText = new Color32(31, 92, 138, 255);
        public static readonly Color Peach = new Color32(255, 179, 122, 255);
        public static readonly Color PeachText = new Color32(163, 82, 26, 255);
        public static readonly Color StripTint = new Color(0.36f, 0.30f, 0.36f, 1f);

        // 9-slice sources in texture pixels (top-left origin): rect + margins.
        private struct SliceSpec
        {
            public string tex;
            public Rect src;
            public float l, r, t, b;
            public SliceSpec(string tex, float x, float y, float w, float h, float l, float r, float t, float b)
            {
                this.tex = tex; src = new Rect(x, y, w, h);
                this.l = l; this.r = r; this.t = t; this.b = b;
            }
        }

        private static readonly SliceSpec MediumSpec = new SliceSpec("dialog_medium", 2f, 7f, 124f, 35f, 10f, 10f, 10f, 10f);
        private static readonly SliceSpec SmallSpec = new SliceSpec("dialog_small", 2f, 7f, 108f, 35f, 10f, 10f, 10f, 10f);
        private static readonly SliceSpec BigSpec = new SliceSpec("dialog_big", 2f, 7f, 172f, 35f, 10f, 10f, 10f, 10f);
        private static readonly SliceSpec ChipSpec = new SliceSpec("dialog_box", 7f, 11f, 30f, 28f, 7f, 7f, 8f, 8f);

        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();
        private static Font pixelFont;
        private static Texture2D white;
        private static int cachedScale = -1;

        public static int Scale
        {
            get
            {
                int s = Mathf.RoundToInt(Screen.height / 720f);
                return Mathf.Clamp(s, 1, 4);
            }
        }

        /// <summary>Scaled length in whole pixels.</summary>
        public static float S(float v) => Mathf.Round(v * Scale);

        public static Rect R(float x, float y, float w, float h) =>
            new Rect(Mathf.Round(x * Scale), Mathf.Round(y * Scale), Mathf.Round(w * Scale), Mathf.Round(h * Scale));

        private static Texture2D Tex(string name)
        {
            if (textures.TryGetValue(name, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>("SproutUI/" + name);
            if (t == null) Debug.LogWarning("[LHAN] Missing Sprout UI texture: Resources/SproutUI/" + name);
            textures[name] = t;
            return t;
        }

        private static Texture2D White
        {
            get
            {
                if (white == null)
                {
                    white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                    white.SetPixel(0, 0, Color.white);
                    white.Apply();
                    white.hideFlags = HideFlags.HideAndDontSave;
                }
                return white;
            }
        }

        private static Font PixelFont
        {
            get
            {
                if (pixelFont == null)
                {
                    pixelFont = Resources.Load<Font>("SproutUI/pixelFont");
                    if (pixelFont == null)
                    {
                        Debug.LogWarning("[LHAN] Missing Sprout UI font: Resources/SproutUI/pixelFont");
                        pixelFont = Font.CreateDynamicFontFromOSFont(new[] { "Courier New", "Menlo" }, 18);
                    }
                }
                return pixelFont;
            }
        }

        public static void Reset()
        {
            styles.Clear();
            textures.Clear();
            cachedScale = -1;
            DestroyWhite();
        }

        private static void DestroyWhite()
        {
            if (white != null)
            {
                UnityEngine.Object.Destroy(white);
                white = null;
            }
        }

        // ---------- Text ----------

        /// <summary>Pixel font size: sizeMul 1 = 18 px at 720p (native 8x14 glyph grid).</summary>
        public static GUIStyle Text(int sizeMul, TextAnchor anchor, bool wrap = false)
        {
            int s = Scale;
            if (s != cachedScale) { styles.Clear(); cachedScale = s; }
            string key = sizeMul + "|" + (int)anchor + "|" + (wrap ? 1 : 0);
            if (styles.TryGetValue(key, out var st) && st != null) return st;
            int px = 18 * Mathf.Max(1, sizeMul) * s;
            st = new GUIStyle
            {
                font = PixelFont,
                fontSize = px,
                alignment = anchor,
                wordWrap = wrap,
                richText = false,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            st.normal.textColor = Color.white;
            styles[key] = st;
            return st;
        }

        public static Vector2 Measure(string text, int sizeMul = 1)
        {
            return Text(sizeMul, TextAnchor.MiddleLeft).CalcSize(new GUIContent(text ?? ""));
        }

        public static void Label(Rect r, string text, int sizeMul, TextAnchor anchor, Color color, bool wrap = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            Color prev = GUI.contentColor;
            GUI.contentColor = color;
            var rr = new Rect(Mathf.Round(r.x), Mathf.Round(r.y), Mathf.Round(r.width), Mathf.Round(r.height));
            GUI.Label(rr, text, Text(sizeMul, anchor, wrap));
            GUI.contentColor = prev;
        }

        public static void LabelShadow(Rect r, string text, int sizeMul, Color color, Color shadow, float offset = 3f)
        {
            float o = S(offset);
            Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, sizeMul, TextAnchor.MiddleCenter, shadow);
            Label(r, text, sizeMul, TextAnchor.MiddleCenter, color);
        }

        // ---------- Primitive drawing ----------

        public static void Fill(Rect r, Color color)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(Mathf.Round(r.x), Mathf.Round(r.y), Mathf.Round(r.width), Mathf.Round(r.height)), White);
            GUI.color = prev;
        }

        public static void Border(Rect r, Color color, float thick)
        {
            float t = S(thick);
            if (t <= 0f) return;
            Fill(new Rect(r.x, r.y, r.width, t), color);
            Fill(new Rect(r.x, r.y + r.height - t, r.width, t), color);
            Fill(new Rect(r.x, r.y + t, t, r.height - t * 2f), color);
            Fill(new Rect(r.x + r.width - t, r.y + t, t, r.height - t * 2f), color);
        }

        /// <summary>Generic 9-slice from the pack sheet (src in texture pixels, margins scaled by the pixel scale).</summary>
        private static void DrawSliced(Rect r, SliceSpec spec, Color tint)
        {
            Texture2D tex = Tex(spec.tex);
            if (tex == null)
            {
                Fill(r, tint);
                return;
            }
            float dl = Mathf.Min(Mathf.Round(spec.l * Scale), r.width * 0.5f);
            float dr = Mathf.Min(Mathf.Round(spec.r * Scale), r.width * 0.5f);
            float dt = Mathf.Min(Mathf.Round(spec.t * Scale), r.height * 0.5f);
            float db = Mathf.Min(Mathf.Round(spec.b * Scale), r.height * 0.5f);

            float sx0 = spec.src.x, sy0 = spec.src.y, sx1 = spec.src.x + spec.src.width, sy1 = spec.src.y + spec.src.height;
            float srcL = sx0 + spec.l, srcR = sx1 - spec.r, srcT = sy0 + spec.t, srcB = sy1 - spec.b;

            float[] dx = { r.x, r.x + dl, r.x + r.width - dr, r.x + r.width };
            float[] dy = { r.y, r.y + dt, r.y + r.height - db, r.y + r.height };
            float[] ux = { sx0, srcL, srcR, sx1 };
            float[] vy = { sy0, srcT, srcB, sy1 };

            Color prev = GUI.color;
            GUI.color = tint;
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    float x0 = Mathf.Round(dx[col]), x1 = Mathf.Round(dx[col + 1]);
                    float y0 = Mathf.Round(dy[row]), y1 = Mathf.Round(dy[row + 1]);
                    if (x1 <= x0 || y1 <= y0) continue;
                    float px0 = ux[col], px1 = ux[col + 1], py0 = vy[row], py1 = vy[row + 1];
                    if (px1 <= px0 || py1 <= py0) continue;
                    // Texture pixel rect (top-left origin) to IMGUI uv (bottom-left origin).
                    float u0 = px0 / tex.width, u1 = px1 / tex.width;
                    float v0 = 1f - py1 / tex.height, v1 = 1f - py0 / tex.height;
                    var dst = Rect.MinMaxRect(x0, y0, x1, y1);
                    var uv = Rect.MinMaxRect(u0, v0, u1, v1);
                    GUI.DrawTextureWithTexCoords(dst, tex, uv, true);
                }
            }
            GUI.color = prev;
        }

        /// <summary>Draw a pixel-exact sprite region from a sheet (no scaling blur: point-filtered, integer scale).</summary>
        public static void DrawCell(Rect r, string texName, Rect cellPx, Color tint)
        {
            Texture2D tex = Tex(texName);
            if (tex == null) return;
            float u0 = cellPx.x / tex.width, u1 = (cellPx.x + cellPx.width) / tex.width;
            float v0 = 1f - (cellPx.y + cellPx.height) / tex.height, v1 = 1f - cellPx.y / tex.height;
            Color prev = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(new Rect(Mathf.Round(r.x), Mathf.Round(r.y), Mathf.Round(r.width), Mathf.Round(r.height)), tex, Rect.MinMaxRect(u0, v0, u1, v1), true);
            GUI.color = prev;
        }

        // ---------- Pack components ----------

        public static void Panel(Rect r, bool big = false)
        {
            DrawSliced(r, big ? BigSpec : MediumSpec, Color.white);
        }

        public static void SmallPanel(Rect r, Color tint)
        {
            DrawSliced(r, SmallSpec, tint);
        }

        public static void Chip(Rect r, Color fill, bool selected = false)
        {
            Color tint = selected ? Color.Lerp(fill, Color.white, 0.45f) : Color.Lerp(fill, Cream, 0.72f);
            DrawSliced(r, ChipSpec, tint);
            if (selected) Border(r, Butter, 2f);
        }

        public static void WoodStrip(Rect r)
        {
            DrawSliced(r, SmallSpec, StripTint);
        }

        /// <summary>Pixel push button from the pack. Active toggles are mint; hover brightens; press sinks 2 px.</summary>
        public static bool Button(Rect r, string label, bool active = false, int sizeMul = 1)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            bool down = hover && Input.GetMouseButton(0);
            Rect draw = down ? new Rect(r.x, r.y + S(2), r.width, r.height - S(2)) : r;
            Color tint = active ? Color.Lerp(Mint, Color.white, 0.25f)
                : hover ? new Color(1f, 0.95f, 0.78f, 1f)
                : Color.white;
            DrawSliced(draw, ChipSpec, tint);
            Color ink = active ? MintText : Ink;
            if (!string.IsNullOrEmpty(label))
                Label(draw, label, sizeMul, TextAnchor.MiddleCenter, ink);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// <summary>The pack's big play button (90x27 cell scaled by whole pixels). Pass blank + label for other actions.</summary>
        public static bool PlayButton(Rect r, string label = null, bool blank = false)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            bool down = hover && Input.GetMouseButton(0);
            int col = down ? 1 : 0;
            int row = blank ? 0 : 1;
            var cell = new Rect(col == 0 ? 3f : 99f, row == 0 ? 2f : 34f, 90f, 27f);
            Color tint = hover && !down ? Color.Lerp(Color.white, Butter, 0.18f) : Color.white;
            Rect draw = new Rect(r.x, r.y + (down ? S(2) : 0f), r.width, r.height);
            DrawCell(draw, "play_button", cell, tint);
            if (blank && !string.IsNullOrEmpty(label))
                Label(draw, label, 2, TextAnchor.MiddleCenter, Ink);
            bool clicked = GUI.Button(r, GUIContent.none, GUIStyle.none);
            return clicked;
        }

        /// <summary>Pixel health/progress bar: dark wood groove, coloured fill, light top highlight.</summary>
        public static void Bar(Rect r, float frac, Color fill)
        {
            float t = S(2);
            Rect outer = new Rect(Mathf.Round(r.x), Mathf.Round(r.y), Mathf.Round(r.width), Mathf.Round(r.height));
            Fill(outer, WoodDark);
            Rect inner = new Rect(outer.x + t, outer.y + t, outer.width - t * 2f, outer.height - t * 2f);
            Fill(inner, MutedCream);
            float f = Mathf.Clamp01(frac);
            float fw = Mathf.Round(inner.width * f);
            if (fw > 0f)
            {
                var fr = new Rect(inner.x, inner.y, fw, inner.height);
                Fill(fr, fill);
                if (inner.height > S(8))
                    Fill(new Rect(fr.x, fr.y, fr.width, t), Color.Lerp(fill, Color.white, 0.35f));
            }
        }

        /// <summary>Rounded-ish chip tint helper for element/stat chips.</summary>
        public static Color ChipTint(Color c, float towardCream)
        {
            return Color.Lerp(c, Cream, towardCream);
        }
    }
}
