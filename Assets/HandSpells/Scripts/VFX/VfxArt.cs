using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Second tier of procedural art on top of <see cref="VfxKit"/>: noisy smoke and flame sprites,
    /// ground-mark textures (scorch, cracks, wet, frost, sigil), faceted rock and ice meshes, and
    /// lit materials for solid spell bodies. Scanned rocks from <see cref="Lib"/> are used when present.
    /// </summary>
    public static partial class VfxArt
    {
        private const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";
        private const string LitShader = "Universal Render Pipeline/Lit";

        private static Texture2D smoke, flame, streak, scorch, crack, splat, frost, sigil, droplet;
        private static Material smokeMat, dustMat, flameMat, streakMat, dropletMat, sigilMat, iceMat, rockMat, waterMat;
        private static readonly List<Mesh> rocks = new List<Mesh>();
        private static Mesh shard;

        #region Textures

        private const int SheetGrid = 4, SheetCell = 112;
        private static Texture2D smokeSheet, flameSheet;

        public static Texture2D SmokeTex => smoke ? smoke : smoke = Make(128, "HS_Smoke", SmokePixel, TextureWrapMode.Clamp);
        public static Texture2D FlameTex => flame ? flame : flame = Make(128, "HS_Flame", FlamePixel, TextureWrapMode.Clamp);
        /// <summary>4x4 flipbook of billowing smoke, shaded from the upper left.</summary>
        public static Texture2D SmokeSheet => smokeSheet ? smokeSheet : smokeSheet = MakeSheet("HS_SmokeSheet", SmokeSheetPixel);
        /// <summary>4x4 flipbook of a roiling flame blob that rises and narrows.</summary>
        public static Texture2D FlameSheet => flameSheet ? flameSheet : flameSheet = MakeSheet("HS_FlameSheet", FlameSheetPixel);
        public static Texture2D StreakTex => streak ? streak : streak = Make(64, "HS_Streak", StreakPixel, TextureWrapMode.Clamp);
        public static Texture2D DropletTex => droplet ? droplet : droplet = Make(32, "HS_Droplet", DropletPixel, TextureWrapMode.Clamp);
        public static Texture2D ScorchTex => scorch ? scorch : scorch = Make(256, "HS_Scorch", ScorchPixel, TextureWrapMode.Clamp);
        public static Texture2D CrackTex => crack ? crack : crack = MakeCracks(256, 16, 0.022f, 7);
        public static Texture2D SplatTex => splat ? splat : splat = Make(256, "HS_Splat", SplatPixel, TextureWrapMode.Clamp);
        public static Texture2D FrostTex => frost ? frost : frost = MakeFrost(256);
        public static Texture2D SigilTex => sigil ? sigil : sigil = Make(256, "HS_Sigil", SigilPixel, TextureWrapMode.Clamp);

        /// <summary>Generates every texture now (avoids a hitch on the first cast).</summary>
        public static void Warmup()
        {
            _ = SmokeTex; _ = FlameTex; _ = StreakTex; _ = DropletTex; _ = ScorchTex; _ = CrackTex; _ = SplatTex;
            _ = FrostTex; _ = SigilTex; _ = RockMesh(0); _ = ShardMesh;
            _ = SmokeMat; _ = DustMat; _ = FlameMat; _ = ExplosionMat; _ = VfxKit.Hot; _ = VfxKit.Soft; _ = VfxKit.Smoke; _ = VfxKit.RingMat;
            if (Realistic) WarmLightning();
        }

        private static Texture2D MakeSheet(string name, System.Func<float, float, float, Color> pixel)
        {
            int size = SheetGrid * SheetCell;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            int frames = SheetGrid * SheetGrid;
            for (int f = 0; f < frames; f++)
            {
                // Unity reads frames from the top-left, row by row.
                int cx = f % SheetGrid, cy = SheetGrid - 1 - f / SheetGrid;
                float t = f / (float)(frames - 1);
                for (int y = 0; y < SheetCell; y++)
                for (int x = 0; x < SheetCell; x++)
                {
                    float u = (x + 0.5f) / SheetCell, v = (y + 0.5f) / SheetCell;
                    Color c = pixel(u, v, t);
                    // Hard zero at the cell border so frames never bleed into each other.
                    float edge = Smooth(0.5f, 0.4f, Mathf.Abs(u - 0.5f)) * Smooth(0.5f, 0.4f, Mathf.Abs(v - 0.5f));
                    c.a *= edge;
                    px[(cy * SheetCell + y) * size + cx * SheetCell + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        private static float SmokeDensity(float u, float v, float t)
        {
            float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) / 0.42f;
            float n = Fbm(u * 3.2f + 2f + t * 0.9f, v * 3.2f + 7f - t * 0.6f, 5);
            return (1f - r) + (n - 0.5f) * 1.25f;
        }

        private static Color SmokeSheetPixel(float u, float v, float t)
        {
            float d = SmokeDensity(u, v, t);
            const float e = 0.035f;
            float lit = SmokeDensity(u - e, v + e, t) - SmokeDensity(u + e, v - e, t);
            float shade = Mathf.Clamp(0.62f + lit * 1.6f, 0.3f, 1f);
            return new Color(shade, shade, shade, Mathf.Clamp01(Smooth(0.02f, 0.55f, d)) * 0.92f);
        }

        private static Color FlameSheetPixel(float u, float v, float t)
        {
            // A licking tongue: bulb at the bottom, ragged pointed tip that sways, shrinking as it dies.
            float y0 = 0.1f, ytip = Mathf.Lerp(0.95f, 0.7f, t * t);
            float h = (v - y0) / (ytip - y0);
            if (h < 0f || h > 1f) return new Color(0f, 0f, 0f, 0f);
            float rx = Mathf.Lerp(0.27f, 0.12f, t);
            float w = rx * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(h, 0.55f)), 0.85f) + 0.004f;
            float sway = (Fbm(h * 2.2f + t * 1.7f + 4f, 9f + t * 0.5f, 3) - 0.5f) * 0.42f * h;
            float dx = (u - 0.5f) - sway;
            // Edge breakup stretched along the flame direction.
            float n2 = Fbm(u * 9f + 3f, v * 3.2f - t * 5f, 3);
            float d = 1f - Mathf.Abs(dx) / w + (n2 - 0.5f) * 0.9f * Mathf.Lerp(0.4f, 1f, h);
            float a = Smooth(0.0f, 0.4f, d);
            float c = Mathf.Clamp01(0.35f + 0.85f * Smooth(0.3f, 1.0f, d) * (1f - 0.5f * h));
            return new Color(c, c, c, a);
        }

        private static Texture2D hex;
        /// <summary>Tileable hexagon lattice (energy barriers). Alpha only, bright cell edges.</summary>
        public static Texture2D HexTex => hex ? hex : hex = MakeHex(128);

        private static Texture2D MakeHex(int size)
        {
            var tex = Make(size, "HS_Hex", (u, v) =>
            {
                float x = u * 2f, y = v * 3.4641f;
                Vector2 a = new Vector2(Mathf.Repeat(x, 1f) - 0.5f, Mathf.Repeat(y, 1.7321f) - 0.866f);
                Vector2 b = new Vector2(Mathf.Repeat(x - 0.5f, 1f) - 0.5f, Mathf.Repeat(y - 0.866f, 1.7321f) - 0.866f);
                Vector2 g = a.sqrMagnitude < b.sqrMagnitude ? a : b;
                float d = Mathf.Max(Mathf.Abs(g.y), Mathf.Abs(g.x) * 0.866f + Mathf.Abs(g.y) * 0.5f);
                float edge = Smooth(0.43f, 0.5f, d);
                return new Color(1f, 1f, 1f, Mathf.Clamp01(edge + 0.05f));
            }, TextureWrapMode.Repeat);
            return tex;
        }

        private static Texture2D Make(int size, string name, System.Func<float, float, Color> pixel, TextureWrapMode wrap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, wrapMode = wrap, filterMode = FilterMode.Trilinear };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = pixel((x + 0.5f) / size, (y + 0.5f) / size);
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        private static float Fbm(float x, float y, int octaves = 4)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Mathf.PerlinNoise(x, y);
                norm += amp;
                x = x * 2.03f + 17.1f;
                y = y * 2.03f + 9.7f;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        internal static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static Color SmokePixel(float u, float v)
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            float n = Fbm(u * 4f + 3.1f, v * 4f + 1.7f, 5);
            float a = Mathf.Clamp01((1f - r) * 1.5f + (n - 0.55f) * 1.6f);
            a = Mathf.Pow(a, 1.6f) * Smooth(1f, 0.6f, r);
            float shade = Mathf.Lerp(0.6f, 1f, n) * Mathf.Lerp(1f, 0.85f, v);
            return new Color(shade, shade, shade, a);
        }

        private static Color FlamePixel(float u, float v)
        {
            // Teardrop: wide soft base, wavy tip.
            float n = Fbm(u * 5f + 11f, v * 3f + 5f);
            float x = (u - 0.5f) + (n - 0.5f) * 0.25f * v;
            float width = 0.38f * Mathf.Pow(Mathf.Clamp01(1f - v), 0.7f) * Smooth(0f, 0.18f, v) + 0.01f;
            float body = Mathf.Clamp01(1f - Mathf.Abs(x) / width);
            float a = Mathf.Pow(body, 0.8f) * Smooth(1f, 0.55f, v + (n - 0.5f) * 0.3f);
            float core = Mathf.Pow(body, 3f) * Smooth(0.75f, 0.1f, v);
            float c = Mathf.Clamp01(0.55f + 0.45f * core);
            return new Color(c, c, c, a);
        }

        private static Color StreakPixel(float u, float v)
        {
            float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
            float a = Mathf.Exp(-dy * dy * 30f) * Mathf.Clamp01(1f - dx * dx);
            return new Color(1f, 1f, 1f, a);
        }

        private static Color DropletPixel(float u, float v)
        {
            float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Smooth(1f, 0.55f, r);
            float hi = Mathf.Exp(-((dx + 0.3f) * (dx + 0.3f) + (dy - 0.3f) * (dy - 0.3f)) * 20f);
            float c = Mathf.Clamp01(0.7f + hi);
            return new Color(c, c, c, a);
        }

        private static Color ScorchPixel(float u, float v)
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            float ang = Mathf.Atan2(dy, dx);
            float edge = 0.62f + 0.22f * (Fbm(Mathf.Cos(ang) * 1.5f + 4f, Mathf.Sin(ang) * 1.5f + 4f) - 0.5f) * 2f;
            float rays = 0.5f + 0.5f * Mathf.Sin(ang * 13f + Fbm(u * 6f, v * 6f) * 9f);
            float a = Smooth(edge + 0.25f * rays, edge * 0.4f, r);
            float n = Fbm(u * 9f + 2f, v * 9f + 7f);
            a *= Mathf.Lerp(0.55f, 1f, n);
            float c = Mathf.Lerp(0.02f, 0.12f, n) * Smooth(0f, 0.9f, r);
            return new Color(c, c * 0.85f, c * 0.7f, a);
        }

        private static Color SplatPixel(float u, float v)
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            float n = Fbm(u * 3.5f + 8f, v * 3.5f + 3f, 5);
            float a = Smooth(0.08f, -0.12f, r - 0.55f - (n - 0.5f) * 0.9f);
            // Scattered drips outside the main blot.
            float drops = Smooth(0.82f, 0.88f, Fbm(u * 18f, v * 18f, 2)) * Smooth(1f, 0.7f, r);
            a = Mathf.Clamp01(a + drops);
            return new Color(1f, 1f, 1f, a);
        }

        private static Color SigilPixel(float u, float v)
        {
            float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float ang = Mathf.Atan2(dy, dx);
            float a = 0f;
            a = Mathf.Max(a, Line(r - 0.93f, 0.012f));
            a = Mathf.Max(a, Line(r - 0.83f, 0.008f));
            a = Mathf.Max(a, Line(r - 0.45f, 0.008f));
            // Ticks between the outer rings.
            float tick = Mathf.Abs(Mathf.Repeat(ang / (Mathf.PI * 2f) * 36f, 1f) - 0.5f);
            if (r > 0.84f && r < 0.92f) a = Mathf.Max(a, Line(tick - 0.5f + 0.06f, 0.04f) * 0.8f);
            // Hexagram.
            for (int k = 0; k < 6; k++)
            {
                float a0 = k * Mathf.PI / 3f, a1 = a0 + 2f * Mathf.PI / 3f;
                var p0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * 0.8f;
                var p1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 0.8f;
                a = Mathf.Max(a, Line(SegmentDistance(new Vector2(dx, dy), p0, p1), 0.009f));
            }
            float glow = 0.25f * Mathf.Exp(-r * r * 3f) * Smooth(1f, 0.9f, r);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(a + glow));
        }

        private static float Line(float d, float w) => Mathf.Exp(-(d * d) / (w * w));

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        /// <summary>Voronoi-edge cracks radiating from the center.</summary>
        private static Texture2D MakeCracks(int size, int cells, float width, int seed)
        {
            var rnd = new System.Random(seed);
            var pts = new Vector2[cells];
            for (int i = 0; i < cells; i++)
            {
                float ang = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float rr = Mathf.Sqrt((float)rnd.NextDouble()) * 0.48f;
                pts[i] = new Vector2(0.5f + Mathf.Cos(ang) * rr, 0.5f + Mathf.Sin(ang) * rr);
            }
            return Make(size, "HS_Crack", (u, v) =>
            {
                var p = new Vector2(u + (Fbm(u * 8f, v * 8f) - 0.5f) * 0.04f, v + (Fbm(u * 8f + 5f, v * 8f + 5f) - 0.5f) * 0.04f);
                float d1 = 9f, d2 = 9f;
                foreach (var c in pts)
                {
                    float d = (p - c).magnitude;
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                float r = (new Vector2(u, v) - new Vector2(0.5f, 0.5f)).magnitude * 2f;
                float line = Smooth(width, 0f, d2 - d1);
                // Radial fissures from the impact point.
                float ang = Mathf.Atan2(v - 0.5f, u - 0.5f);
                float fiss = Smooth(0.06f, 0f, Mathf.Abs(Mathf.Sin(ang * 4.5f + Fbm(u * 4f, v * 4f) * 3f))) * Smooth(0.9f, 0.2f, r);
                float a = Mathf.Clamp01(Mathf.Max(line, fiss)) * Smooth(1f, 0.55f, r);
                a = Mathf.Max(a, 0.45f * Smooth(0.35f, 0f, r)); // crushed center
                return new Color(0.05f, 0.045f, 0.04f, a);
            }, TextureWrapMode.Clamp);
        }

        private static Texture2D MakeFrost(int size)
        {
            var cracks = MakeCracks(size, 40, 0.012f, 21);
            var px = cracks.GetPixels();
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                float r = (new Vector2(u, v) - new Vector2(0.5f, 0.5f)).magnitude * 2f;
                float n = Fbm(u * 6f + 30f, v * 6f + 30f, 5);
                float body = Smooth(0.1f, -0.1f, r - 0.7f - (n - 0.5f) * 0.6f) * Mathf.Lerp(0.35f, 0.7f, n);
                int i = y * size + x;
                float a = Mathf.Clamp01(body + px[i].a * 0.9f);
                float c = Mathf.Lerp(0.8f, 1f, px[i].a);
                px[i] = new Color(c, c, c, a);
            }
            cracks.SetPixels(px);
            cracks.name = "HS_Frost";
            cracks.Apply(true);
            return cracks;
        }

        #endregion

        #region Materials

        /// <summary>Alpha-blended noisy smoke (tint with particle color).</summary>
        public static Material SmokeMat
        {
            get
            {
                Sync();
                if (smokeMat) return smokeMat;
                smokeMat = MakeSmoke("HS_SmokeNoise");
                return smokeMat;
            }
        }
        /// <summary>Alpha-blended dust (same sheet, tinted warm by callers).</summary>
        public static Material DustMat
        {
            get
            {
                Sync();
                if (dustMat) return dustMat;
                dustMat = MakeSmoke("HS_Dust");
                return dustMat;
            }
        }

        /// <summary>Authored flipbook textures from <see cref="Lib"/> (null when missing: procedural sheets are used).</summary>
        public static bool HasRealSmoke => Lib != null && Lib.smokeFlipbook != null;
        public static bool HasRealFire => Lib != null && Lib.fireFlipbook != null;
        public static bool HasRealExplosion => Lib != null && Lib.explosionFlipbook != null;
        private static int LibGrid => Lib != null && Lib.flipbookGrid > 1 ? Lib.flipbookGrid : 8;

        private static Material MakeSmoke(string name)
        {
            bool real = HasRealSmoke;
            var m = VfxKit.MakeLitParticle(name, real ? Lib.smokeFlipbook : SmokeSheet, 1f);
            if (real) VfxKit.EnableFrameBlend(m);
            VfxKit.Register(m, VfxKit.Kind.Smoke, real ? LibGrid : SheetGrid, real);
            VfxKit.EnableSoft(m, 0f, 0.8f);
            return m;
        }

        /// <summary>Additive flipbook flame. Rendered fire when available, else white-hot to dark red procedural.</summary>
        public static Material FlameMat
        {
            get
            {
                Sync();
                if (flameMat) return flameMat;
                bool real = HasRealFire;
                float gain = real ? 1.3f : 1.9f;
                if (Realistic) gain *= 0.8f;
                flameMat = VfxKit.MakeParticleMaterial("HS_Flame", real ? Lib.fireFlipbook : FlameSheet, true, gain);
                if (real) VfxKit.EnableFrameBlend(flameMat);
                VfxKit.Register(flameMat, VfxKit.Kind.Flame, real ? LibGrid : SheetGrid, real);
                VfxKit.EnableSoft(flameMat, 0f, 0.4f);
                return flameMat;
            }
        }

        private static Material explosionMat;
        /// <summary>
        /// Alpha-blended one-shot fireball (not additive, so the dark soot in the sheet shows).
        /// Tint above 1 pushes the hot pockets past the bloom threshold. Null when the flipbook is missing.
        /// </summary>
        public static Material ExplosionMat
        {
            get
            {
                Sync();
                if (explosionMat) return explosionMat;
                if (!HasRealExplosion) return null;
                explosionMat = VfxKit.MakeParticleMaterial("HS_Explosion", Lib.explosionFlipbook, false, Realistic ? 2.2f : 1.8f);
                VfxKit.EnableFrameBlend(explosionMat);
                VfxKit.Register(explosionMat, VfxKit.Kind.Blast, LibGrid, true);
                VfxKit.EnableSoft(explosionMat, 0f, 0.5f);
                return explosionMat;
            }
        }
        /// <summary>Additive thin streak (rays, wind lines).</summary>
        public static Material StreakMat { get { Sync(); return streakMat ? streakMat : streakMat = VfxKit.MakeParticleMaterial("HS_Streak", StreakTex, true, 2f); } }
        /// <summary>Alpha-blended water droplets.</summary>
        public static Material DropletMat { get { Sync(); return dropletMat ? dropletMat : dropletMat = VfxKit.MakeParticleMaterial("HS_Droplet", DropletTex, false, 1f); } }
        /// <summary>Additive sigil (telegraphs, light marks).</summary>
        public static Material SigilMat { get { Sync(); return sigilMat ? sigilMat : sigilMat = VfxKit.MakeParticleMaterial("HS_Sigil", SigilTex, true, 2.5f); } }

        /// <summary>Translucent glossy ice.</summary>
        public static Material IceMat => iceMat ? iceMat : iceMat = MakeLitTransparent("HS_Ice",
            new Color(0.62f, 0.85f, 1f, 0.62f), 0.95f, new Color(0.08f, 0.25f, 0.4f));

        /// <summary>Dark, glossy water for puddles and wet ground.</summary>
        public static Material WaterMat
        {
            get
            {
                Sync();
                // Under an overcast sky a mirror-smooth puddle reads as a white patch: duller in the realistic look.
                return waterMat ? waterMat : waterMat = MakeLitTransparent("HS_Water",
                    new Color(0.04f, 0.06f, 0.08f, Realistic ? 0.4f : 0.55f), Realistic ? 0.86f : 0.97f, Color.black, SplatTex);
            }
        }

        /// <summary>Rock: scanned material if available, else a plain lit grey.</summary>
        public static Material RockMat
        {
            get
            {
                if (Lib != null && Lib.rockMaterial != null) return Lib.rockMaterial;
                return rockMat ? rockMat : rockMat = VfxKit.MakeLit(new Color(0.36f, 0.33f, 0.3f), Color.black, 0.15f);
            }
        }

        /// <summary>Rock that glows from inside (magma, charged stone). Caller destroys it.</summary>
        public static Material HotRock(Color glow)
        {
            var m = new Material(RockMat) { name = "HS_HotRock" };
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", glow);
            m.SetColor("_BaseColor", new Color(0.35f, 0.3f, 0.28f));
            return m;
        }

        /// <summary>Unlit alpha-blended decal material for ground marks (per-mark instance).</summary>
        public static Material Mark(Texture tex, bool additive)
        {
            var m = VfxKit.MakeParticleMaterial("HS_Mark", tex, additive, 1f);
            m.renderQueue = (int)RenderQueue.Transparent - 50; // under spell particles
            return m;
        }

        public static Material MakeLitTransparent(string name, Color baseColor, float smoothness, Color emission, Texture alphaMap = null)
        {
            var m = new Material(Shader.Find(LitShader)) { name = name };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            if (alphaMap != null) m.SetTexture("_BaseMap", alphaMap);
            if (emission.maxColorComponent > 0.001f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
            return m;
        }

        #endregion

        #region Meshes

        /// <summary>Faceted low-poly rock, unit size (fits a 1 m sphere). Cheap enough for particles.</summary>
        public static Mesh RockMesh(int variant)
        {
            variant = Mathf.Abs(variant) % 4;
            while (rocks.Count <= variant) rocks.Add(MakeRock(rocks.Count * 7.3f + 1.1f));
            return rocks[variant];
        }

        /// <summary>
        /// A big rock for a spell body: a scanned rock if the library has some, else procedural.
        /// <paramref name="pivotOffset"/> recenters the mesh on its bounds; <paramref name="size"/> is its bounds size.
        /// </summary>
        public static Mesh BigRock(out Vector3 pivotOffset, out Vector3 size)
        {
            Mesh m = Lib != null && Lib.rockMeshes != null && Lib.rockMeshes.Length > 0
                ? Lib.rockMeshes[Random.Range(0, Lib.rockMeshes.Length)]
                : RockMesh(Random.Range(0, 4));
            if (m == null) m = RockMesh(0);
            pivotOffset = -m.bounds.center;
            size = m.bounds.size;
            return m;
        }

        /// <summary>Hexagonal ice crystal, base at y=0, tip at y=1, radius 0.5.</summary>
        public static Mesh ShardMesh => shard ? shard : shard = MakeShard();

        private static Mesh MakeRock(float seed)
        {
            // Icosphere (2 subdivisions), displaced by 3D-ish noise, then flat shaded.
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            Vector3[] ico =
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            foreach (var v in ico) verts.Add(v.normalized);
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            tris.AddRange(f);
            for (int s = 0; s < 2; s++)
            {
                var cache = new Dictionary<long, int>();
                var next = new List<int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int idx)) return idx;
                    verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
                    cache[key] = verts.Count - 1;
                    return verts.Count - 1;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 d = verts[i];
                float n = (Mathf.PerlinNoise(d.x * 1.6f + seed, d.y * 1.6f + seed * 0.7f)
                           + Mathf.PerlinNoise(d.y * 1.6f + seed * 1.3f, d.z * 1.6f + seed)
                           + Mathf.PerlinNoise(d.z * 1.6f + seed * 0.4f, d.x * 1.6f + seed * 1.9f)) / 3f;
                float r = 0.78f + 0.5f * (n - 0.5f) * 2f;
                Vector3 p = d * r;
                p.y *= 0.75f;
                // Chop a few faces flat for a broken-stone look.
                if (p.y < -0.45f) p.y = -0.45f;
                if (p.x > 0.62f) p.x = 0.62f;
                verts[i] = p * 0.62f;
            }
            return FlatShaded(verts, tris, "HS_Rock");
        }

        private static Mesh MakeShard()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int sides = 6;
            float[] heights = { 0f, 0.72f };
            for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float r = ring == 0 ? 0.5f : 0.42f;
                verts.Add(new Vector3(Mathf.Cos(a) * r, heights[ring], Mathf.Sin(a) * r));
            }
            verts.Add(new Vector3(0.05f, 1f, -0.04f)); // tip
            verts.Add(new Vector3(0f, 0f, 0f));        // base center
            int tip = sides * 2, bottom = sides * 2 + 1;
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                tris.AddRange(new[] { i, sides + i, sides + j, i, sides + j, j });
                tris.AddRange(new[] { sides + i, tip, sides + j });
                tris.AddRange(new[] { i, j, bottom });
            }
            return FlatShaded(verts, tris, "HS_Shard");
        }

        private static Mesh FlatShaded(List<Vector3> verts, List<int> tris, string name)
        {
            var v = new Vector3[tris.Count];
            var uv = new Vector2[tris.Count];
            var idx = new int[tris.Count];
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                // Keep faces pointing outward.
                if (Vector3.Dot(n, (a + b + c) / 3f) < 0f) { var tmp = b; b = c; c = tmp; n = -n; }
                n.Normalize();
                v[i] = a; v[i + 1] = b; v[i + 2] = c;
                // Box-projected UVs from the dominant normal axis.
                uv[i] = BoxUv(a, n); uv[i + 1] = BoxUv(b, n); uv[i + 2] = BoxUv(c, n);
                idx[i] = i; idx[i + 1] = i + 1; idx[i + 2] = i + 2;
            }
            var mesh = new Mesh { name = name, vertices = v, uv = uv, triangles = idx };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector2 BoxUv(Vector3 p, Vector3 n)
        {
            Vector3 a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            if (a.x >= a.y && a.x >= a.z) return new Vector2(p.z, p.y) * 0.9f;
            if (a.y >= a.z) return new Vector2(p.x, p.z) * 0.9f;
            return new Vector2(p.x, p.y) * 0.9f;
        }

        #endregion

        #region Spawning

        /// <summary>A mesh object with no collider. Pivot at the mesh's bounds center unless <paramref name="basePivot"/>.</summary>
        public static Transform MeshObject(string name, Transform parent, Mesh mesh, Material mat, Vector3 size, bool basePivot = false,
            bool castShadows = true)
        {
            var root = new GameObject(name).transform;
            if (parent != null) root.SetParent(parent, false);
            var child = new GameObject("Mesh");
            child.transform.SetParent(root, false);
            var b = mesh.bounds;
            Vector3 scale = new Vector3(size.x / Mathf.Max(0.001f, b.size.x), size.y / Mathf.Max(0.001f, b.size.y),
                size.z / Mathf.Max(0.001f, b.size.z));
            child.transform.localScale = scale;
            Vector3 offset = -b.center;
            if (basePivot) offset.y = -b.min.y;
            child.transform.localPosition = Vector3.Scale(offset, scale);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = child.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return root;
        }

        #endregion
    }
}
