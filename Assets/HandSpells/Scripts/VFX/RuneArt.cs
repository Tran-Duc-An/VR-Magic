using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Procedural arcane-circle textures: thin anti-aliased white linework (alpha only) so it is tinted by
    /// element color. Runes are seeded stroke glyphs (angular futhark-like). Generated once and cached.
    /// Layers are separate textures so <see cref="MagicCircle"/> can rotate them independently.
    /// </summary>
    public static class RuneArt
    {
        public const int GlyphCount = 24;

        private static Texture2D outer, middle, inner, fragments, halo;
        private static List<float[]> glyphs;

        /// <summary>Outer band: double circle with a band of runes and tick marks.</summary>
        public static Texture2D OuterTex => outer ? outer : outer = BuildOuter(1024);
        /// <summary>Middle: heptagram, arcs, ticks, vertex circles, small runes.</summary>
        public static Texture2D MiddleTex => middle ? middle : middle = BuildMiddle(1024);
        /// <summary>Inner: fine concentric rings, second rune band, central sigil.</summary>
        public static Texture2D InnerTex => inner ? inner : inner = BuildInner(1024);
        /// <summary>Sparse broken arcs and dots for depth (drawn slightly larger than the circle).</summary>
        public static Texture2D FragmentTex => fragments ? fragments : fragments = BuildFragments(512);
        /// <summary>Soft radial underglow that sells bloom without thick lines.</summary>
        public static Texture2D HaloTex => halo ? halo : halo = BuildHalo(256);

        private static float lineScale = 1f;

        /// <summary>Stroke width multiplier for the glyph linework; textures are redrawn when it changes.</summary>
        public static void SetLineScale(float scale)
        {
            if (Mathf.Approximately(scale, lineScale)) return;
            lineScale = scale;
            outer = middle = inner = fragments = null;
        }

        public static void Warmup()
        {
            _ = OuterTex; _ = MiddleTex; _ = InnerTex; _ = FragmentTex; _ = HaloTex;
        }

        #region Canvas

        private sealed class Canvas
        {
            public readonly int N;
            public readonly float[] A;
            private readonly float half, k;

            public Canvas(int n) { N = n; A = new float[n * n]; half = n * 0.5f; k = n / 1024f; }

            // Normalized coords: (0,0) center, radius 1 = texture edge. Widths in pixels at 1024.
            private float PX(float x) => half + x * half;
            private float Wpx(float w) => Mathf.Max(0.8f, w * k * lineScale);

            public void Line(float x0, float y0, float x1, float y1, float w, float intensity = 1f)
            {
                LinePx(PX(x0), PX(y0), PX(x1), PX(y1), Wpx(w), intensity);
            }

            private void LinePx(float x0, float y0, float x1, float y1, float w, float I)
            {
                float dx = x1 - x0, dy = y1 - y0;
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                if (len > 40f)
                {
                    int parts = Mathf.CeilToInt(len / 32f);
                    for (int i = 0; i < parts; i++)
                    {
                        float a = (float)i / parts, b = (float)(i + 1) / parts;
                        LinePx(x0 + dx * a, y0 + dy * a, x0 + dx * b, y0 + dy * b, w, I);
                    }
                    return;
                }
                float pad = w * 0.5f + 1.5f;
                int minx = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - pad));
                int maxx = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + pad));
                int miny = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - pad));
                int maxy = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + pad));
                float l2 = Mathf.Max(1e-4f, dx * dx + dy * dy);
                float hw = w * 0.5f;
                for (int y = miny; y <= maxy; y++)
                for (int x = minx; x <= maxx; x++)
                {
                    float px = x + 0.5f - x0, py = y + 0.5f - y0;
                    float t = Mathf.Clamp01((px * dx + py * dy) / l2);
                    float ex = px - dx * t, ey = py - dy * t;
                    float d = Mathf.Sqrt(ex * ex + ey * ey);
                    float cov = Mathf.Clamp01(hw + 0.5f - d) * I;
                    int idx = y * N + x;
                    if (cov > A[idx]) A[idx] = cov;
                }
            }

            public void Arc(float r, float a0, float a1, float w, float intensity = 1f)
            {
                float rp = r * half;
                float arcLen = Mathf.Abs(a1 - a0) * rp;
                int steps = Mathf.Max(2, Mathf.CeilToInt(arcLen / 3f));
                float px = 0f, py = 0f;
                for (int i = 0; i <= steps; i++)
                {
                    float a = Mathf.Lerp(a0, a1, (float)i / steps);
                    float x = half + Mathf.Cos(a) * rp, y = half + Mathf.Sin(a) * rp;
                    if (i > 0) LinePx(px, py, x, y, Wpx(w), intensity);
                    px = x; py = y;
                }
            }

            public void Circle(float r, float w, float intensity = 1f) => Arc(r, 0f, Mathf.PI * 2f, w, intensity);

            public void CircleAt(float cx, float cy, float r, float w, float intensity = 1f)
            {
                float rp = r * half;
                int steps = Mathf.Max(8, Mathf.CeilToInt(Mathf.PI * 2f * rp / 3f));
                float px = 0f, py = 0f;
                for (int i = 0; i <= steps; i++)
                {
                    float a = Mathf.PI * 2f * i / steps;
                    float x = PX(cx) + Mathf.Cos(a) * rp, y = PX(cy) + Mathf.Sin(a) * rp;
                    if (i > 0) LinePx(px, py, x, y, Wpx(w), intensity);
                    px = x; py = y;
                }
            }

            public void Dot(float cx, float cy, float rNorm, float intensity = 1f)
            {
                float rp = Mathf.Max(1.2f, rNorm * half), X = PX(cx), Y = PX(cy);
                int minx = Mathf.Max(0, Mathf.FloorToInt(X - rp - 1)), maxx = Mathf.Min(N - 1, Mathf.CeilToInt(X + rp + 1));
                int miny = Mathf.Max(0, Mathf.FloorToInt(Y - rp - 1)), maxy = Mathf.Min(N - 1, Mathf.CeilToInt(Y + rp + 1));
                for (int y = miny; y <= maxy; y++)
                for (int x = minx; x <= maxx; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - X) * (x + 0.5f - X) + (y + 0.5f - Y) * (y + 0.5f - Y));
                    float cov = Mathf.Clamp01(rp + 0.5f - d) * intensity;
                    int idx = y * N + x;
                    if (cov > A[idx]) A[idx] = cov;
                }
            }

            public void Polar(float r, float ang, out float x, out float y)
            {
                x = Mathf.Cos(ang) * r; y = Mathf.Sin(ang) * r;
            }

            public void RadialTicks(float r0, float r1, int count, float w, float intensity = 1f, int majorEvery = 0, float majorExtra = 0f, float phase = 0f)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = phase + Mathf.PI * 2f * i / count;
                    float ext = (majorEvery > 0 && i % majorEvery == 0) ? majorExtra : 0f;
                    Line(Mathf.Cos(a) * (r0 - ext), Mathf.Sin(a) * (r0 - ext), Mathf.Cos(a) * r1, Mathf.Sin(a) * r1, w, intensity);
                }
            }

            /// <summary>Glyph centered at polar position, "up" = radial outward (or inward when flip).</summary>
            public void Glyph(int index, float r, float ang, float h, float w, float lineW, float intensity = 1f)
            {
                var g = Glyphs[((index % GlyphCount) + GlyphCount) % GlyphCount];
                float cx = Mathf.Cos(ang) * r, cy = Mathf.Sin(ang) * r;
                float rx = Mathf.Cos(ang), ry = Mathf.Sin(ang);       // radial (up)
                float tx = -Mathf.Sin(ang), ty = Mathf.Cos(ang);      // tangent
                float gw = h * 0.5f;
                for (int i = 0; i + 3 < g.Length; i += 4)
                {
                    float u0 = (g[i] - 0.5f) * gw, v0 = (g[i + 1] - 0.5f) * h;
                    float u1 = (g[i + 2] - 0.5f) * gw, v1 = (g[i + 3] - 0.5f) * h;
                    Line(cx + tx * u0 + rx * v0, cy + ty * u0 + ry * v0, cx + tx * u1 + rx * v1, cy + ty * u1 + ry * v1, lineW, intensity);
                }
            }

            /// <summary>Band of runes around a ring, with dot separators between "words".</summary>
            public void RuneBand(float r, float h, float lineW, int seed, float intensity = 1f, float phase = 0f)
            {
                float circ = Mathf.PI * 2f * r;
                float cell = h * 0.5f + h * 0.28f;
                int count = Mathf.Max(6, Mathf.FloorToInt(circ / cell));
                var rng = new System.Random(seed);
                int untilSep = rng.Next(3, 7);
                for (int i = 0; i < count; i++)
                {
                    float a = phase + Mathf.PI * 2f * (i + 0.5f) / count;
                    if (untilSep-- <= 0)
                    {
                        Polar(r, a, out float dx, out float dy);
                        Dot(dx, dy, h * 0.06f, intensity);
                        untilSep = rng.Next(3, 8);
                        continue;
                    }
                    Glyph(rng.Next(GlyphCount), r, a, h, h * 0.5f, lineW, intensity);
                }
            }

            public Texture2D ToTexture(string name)
            {
                var bytes = new Color32[N * N];
                for (int i = 0; i < bytes.Length; i++) bytes[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(A[i]) * 255f));
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, true)
                {
                    name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8
                };
                tex.SetPixelData(bytes, 0);
                tex.Apply(true, true);
                return tex;
            }
        }

        #endregion

        #region Glyphs

        // Glyph = flat list of segments (u0,v0,u1,v1) on a 3x5 lattice, u in 0..1 (width = half height), v in 0..1.
        private static List<float[]> Glyphs
        {
            get
            {
                if (glyphs != null) return glyphs;
                glyphs = new List<float[]>(GlyphCount);
                var seen = new HashSet<string>();
                int seed = 7;
                while (glyphs.Count < GlyphCount)
                {
                    var g = MakeGlyph(new System.Random(seed++), glyphs.Count % 4);
                    string key = GlyphKey(g);
                    if (g.Length < 8 || !seen.Add(key)) continue;
                    glyphs.Add(g);
                }
                return glyphs;
            }
        }

        private static string GlyphKey(float[] g)
        {
            var parts = new List<string>();
            for (int i = 0; i + 3 < g.Length; i += 4)
            {
                string a = g[i].ToString("0.00") + "," + g[i + 1].ToString("0.00");
                string b = g[i + 2].ToString("0.00") + "," + g[i + 3].ToString("0.00");
                parts.Add(string.CompareOrdinal(a, b) < 0 ? a + ">" + b : b + ">" + a);
            }
            parts.Sort(string.CompareOrdinal);
            return string.Join("|", parts);
        }

        private static readonly float[] LatU = { 0f, 0.5f, 1f };
        private static readonly float[] LatV = { 0f, 0.25f, 0.5f, 0.75f, 1f };

        private static float[] MakeGlyph(System.Random r, int style)
        {
            var s = new List<float>();
            void Seg(float a, float b, float c, float d) { s.Add(a); s.Add(b); s.Add(c); s.Add(d); }
            switch (style)
            {
                case 0: // stem with diagonal branches (futhark-like)
                {
                    Seg(0.5f, 0f, 0.5f, 1f);
                    int n = r.Next(1, 4);
                    for (int i = 0; i < n; i++)
                    {
                        float v = LatV[r.Next(1, 5)];
                        float side = r.Next(2) == 0 ? 0f : 1f;
                        float dv = (r.Next(2) == 0 ? 1 : -1) * (r.Next(2) == 0 ? 0.25f : 0.5f);
                        float v1 = Mathf.Clamp01(v + dv);
                        Seg(0.5f, v, side, v1);
                    }
                    break;
                }
                case 1: // zigzag
                {
                    int n = r.Next(3, 5);
                    float u = r.Next(2) == 0 ? 0f : 1f;
                    float v = 0f;
                    for (int i = 0; i < n; i++)
                    {
                        float nu = 1f - u;
                        float nv = Mathf.Min(1f, v + (r.Next(2) == 0 ? 0.25f : 0.5f));
                        Seg(u, v, nu == 0f || nu == 1f ? nu : 0.5f, nv);
                        u = nu; v = nv;
                        if (v >= 1f) break;
                    }
                    if (r.Next(2) == 0) Seg(0.5f, 0f, 0.5f, 1f);
                    break;
                }
                case 2: // two verticals with cross diagonals
                {
                    Seg(0f, 0f, 0f, 1f);
                    if (r.Next(2) == 0) Seg(1f, 0f, 1f, r.Next(2) == 0 ? 1f : 0.5f);
                    float v = LatV[r.Next(0, 3)];
                    Seg(0f, v, 1f, Mathf.Min(1f, v + 0.5f));
                    if (r.Next(2) == 0) Seg(1f, v + 0.25f > 1f ? 1f : v + 0.25f, 0f, Mathf.Min(1f, v + 0.75f));
                    break;
                }
                default: // diamond / chevron with tail
                {
                    float v0 = LatV[r.Next(0, 2)] * 0.5f + 0.25f;
                    float v1 = v0 + 0.5f;
                    Seg(0.5f, v0, 0f, (v0 + v1) * 0.5f);
                    Seg(0f, (v0 + v1) * 0.5f, 0.5f, v1);
                    if (r.Next(2) == 0) { Seg(0.5f, v1, 1f, (v0 + v1) * 0.5f); Seg(1f, (v0 + v1) * 0.5f, 0.5f, v0); }
                    if (r.Next(2) == 0) Seg(0.5f, 0f, 0.5f, v0);
                    if (r.Next(2) == 0) Seg(0.5f, v1, 0.5f, 1f);
                    break;
                }
            }
            return s.ToArray();
        }

        #endregion

        #region Layers

        private const float TwoPi = Mathf.PI * 2f;

        private static Texture2D BuildOuter(int n)
        {
            var c = new Canvas(n);
            c.Circle(0.985f, 2.4f, 1f);
            c.Circle(0.968f, 1.3f, 0.75f);
            c.Circle(0.80f, 2.0f, 1f);
            c.Circle(0.785f, 1.2f, 0.7f);
            c.RuneBand(0.883f, 0.105f, 1.7f, 101, 1f);
            c.RadialTicks(0.968f, 0.952f, 120, 1.1f, 0.7f, 5, 0.012f);
            c.RadialTicks(0.80f, 0.815f, 60, 1.1f, 0.6f, 5, 0.0f);
            // four small cardinal diamonds on the outer ring
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * 0.5f * i;
                c.Polar(0.985f, a, out float x, out float y);
                c.CircleAt(x, y, 0.014f, 1.4f, 1f);
                c.Dot(x, y, 0.005f, 1f);
            }
            return c.ToTexture("HS_Rune_Outer");
        }

        private static Texture2D BuildMiddle(int n)
        {
            var c = new Canvas(n);
            const int V = 7;
            float R = 0.70f;
            c.Circle(0.76f, 1.8f, 1f);
            c.Circle(0.742f, 1.1f, 0.6f);
            c.RadialTicks(0.742f, 0.728f, 84, 1.0f, 0.65f, 6, 0.01f);
            c.Circle(R, 1.1f, 0.55f);
            float p0 = Mathf.PI * 0.5f;
            for (int i = 0; i < V; i++)
            {
                float a0 = p0 + TwoPi * i / V, a1 = p0 + TwoPi * ((i + 3) % V) / V;
                c.Polar(R, a0, out float x0, out float y0);
                c.Polar(R, a1, out float x1, out float y1);
                c.Line(x0, y0, x1, y1, 1.7f, 1f);
            }
            for (int i = 0; i < V; i++)
            {
                float a0 = p0 + TwoPi * i / V;
                c.Polar(R, a0, out float x0, out float y0);
                c.CircleAt(x0, y0, 0.034f, 1.5f, 1f);
                c.Dot(x0, y0, 0.009f, 1f);
            }
            // inner {7/2} star and circle
            float R2 = 0.47f;
            c.Circle(R2, 1.3f, 0.8f);
            for (int i = 0; i < V; i++)
            {
                float a0 = p0 + Mathf.PI + TwoPi * i / V, a1 = p0 + Mathf.PI + TwoPi * ((i + 2) % V) / V;
                c.Polar(R2, a0, out float x0, out float y0);
                c.Polar(R2, a1, out float x1, out float y1);
                c.Line(x0, y0, x1, y1, 1.3f, 0.85f);
                c.Dot(x0, y0, 0.008f, 1f);
            }
            // arcs between star points and small runes in the gaps
            for (int i = 0; i < V; i++)
            {
                float aMid = p0 + TwoPi * (i + 0.5f) / V;
                c.Arc(0.60f, aMid - 0.17f, aMid + 0.17f, 1.4f, 0.8f);
                c.Glyph(i * 3 + 2, 0.60f, aMid, 0.06f, 0.03f, 1.3f, 0.95f);
            }
            return c.ToTexture("HS_Rune_Middle");
        }

        private static Texture2D BuildInner(int n)
        {
            var c = new Canvas(n);
            c.Circle(0.46f, 1.8f, 1f);
            c.Circle(0.445f, 1.0f, 0.55f);
            c.RuneBand(0.375f, 0.058f, 1.4f, 303, 0.95f);
            c.Circle(0.305f, 1.3f, 0.8f);
            c.Circle(0.292f, 1.0f, 0.5f);
            c.Circle(0.22f, 1.0f, 0.4f);
            c.Circle(0.20f, 1.0f, 0.35f);
            c.Circle(0.18f, 1.0f, 0.3f);
            c.RadialTicks(0.20f, 0.22f, 48, 0.9f, 0.4f, 4, 0.0f);
            // central sigil: hexagram, lens eye, radial spokes
            float rr = 0.125f;
            c.Circle(rr, 1.5f, 1f);
            for (int t = 0; t < 2; t++)
            for (int i = 0; i < 3; i++)
            {
                float a0 = Mathf.PI * 0.5f + t * Mathf.PI / 3f + TwoPi * i / 3f;
                float a1 = Mathf.PI * 0.5f + t * Mathf.PI / 3f + TwoPi * (i + 1) / 3f;
                c.Polar(rr, a0, out float x0, out float y0);
                c.Polar(rr, a1, out float x1, out float y1);
                c.Line(x0, y0, x1, y1, 1.3f, 0.9f);
            }
            c.Circle(0.045f, 1.3f, 1f);
            c.Dot(0f, 0f, 0.014f, 1f);
            for (int i = 0; i < 8; i++)
            {
                float a = TwoPi * i / 8f + Mathf.PI / 8f;
                c.Line(Mathf.Cos(a) * 0.135f, Mathf.Sin(a) * 0.135f, Mathf.Cos(a) * 0.17f, Mathf.Sin(a) * 0.17f, 1.1f, 0.8f);
            }
            return c.ToTexture("HS_Rune_Inner");
        }

        private static Texture2D BuildFragments(int n)
        {
            var c = new Canvas(n);
            var rng = new System.Random(909);
            float[] radii = { 0.90f, 0.935f, 0.975f };
            float[] widths = { 1.8f, 1.2f, 1.4f };
            float[] ints = { 0.8f, 0.6f, 0.7f };
            for (int ring = 0; ring < radii.Length; ring++)
            {
                float a = (float)rng.NextDouble() * TwoPi;
                float end = a + TwoPi;
                while (a < end)
                {
                    float len = Mathf.Lerp(0.15f, 0.7f, (float)rng.NextDouble());
                    float gap = Mathf.Lerp(0.08f, 0.35f, (float)rng.NextDouble());
                    c.Arc(radii[ring], a, Mathf.Min(a + len, end), widths[ring], ints[ring]);
                    a += len + gap * 0.5f;
                    if (rng.Next(3) == 0)
                    {
                        c.Polar(radii[ring], a + gap * 0.25f, out float x, out float y);
                        c.Dot(x, y, 0.007f, 0.9f);
                    }
                    a += gap * 0.5f;
                }
            }
            for (int i = 0; i < 28; i++)
            {
                float a = TwoPi * i / 28f + (float)rng.NextDouble() * 0.05f;
                float r0 = 0.855f, r1 = r0 + (i % 4 == 0 ? 0.04f : 0.02f);
                c.Line(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0, Mathf.Cos(a) * r1, Mathf.Sin(a) * r1, 1.1f, 0.6f);
            }
            for (int i = 0; i < 3; i++)
            {
                float a = TwoPi * i / 3f + 0.4f;
                c.Polar(0.865f, a, out float x, out float y);
                c.CircleAt(x, y, 0.016f, 1.3f, 0.9f);
            }
            return c.ToTexture("HS_Rune_Fragments");
        }

        private static Texture2D BuildHalo(int n)
        {
            var bytes = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = 0.9f * Mathf.Exp(-Mathf.Pow((r - 0.9f) / 0.05f, 2f))
                        + 0.45f * Mathf.Exp(-Mathf.Pow((r - 0.8f) / 0.06f, 2f))
                        + 0.35f * Mathf.Exp(-Mathf.Pow((r - 0.46f) / 0.05f, 2f))
                        + 0.25f * Mathf.Exp(-r * r * 8f);
                a *= Mathf.Clamp01((1f - r) / 0.08f);
                bytes[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "HS_Rune_Halo", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            tex.SetPixelData(bytes, 0);
            tex.Apply(true, true);
            return tex;
        }

        #endregion
    }
}
