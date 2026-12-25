using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Realistic water and ice: materials, procedural art, splash / spray / vapour presets, broken
    /// ice meshes and the small components built on them. Used only with the realistic look
    /// (see <see cref="Aqua"/> and <see cref="Frost"/>).
    /// </summary>
    public static partial class VfxArt
    {
        /// <summary>Clear water in the realistic look (not steam, mud or electrified water).</summary>
        public static bool Aqua(EnvFlags env) =>
            Realistic && (env & EnvFlags.Wet) != 0 && (env & (EnvFlags.Heat | EnvFlags.Shock | EnvFlags.Solid)) == 0;

        /// <summary>Natural ice in the realistic look.</summary>
        public static bool Frost(EnvFlags env) =>
            Realistic && (env & EnvFlags.Cold) != 0 && (env & (EnvFlags.Heat | EnvFlags.Shock | EnvFlags.Solid)) == 0;

        /// <summary>Pale neutral tint for magic circles and telegraphs of water and ice: no glowing blue.</summary>
        public static Color PaleSigil(float alpha) => new Color(0.42f, 0.5f, 0.56f, alpha);

        #region Materials

        private static Material dropMat, lumpMat, sheetMat, surfaceMat, filmMat, iceBodyMat, iceChipMat, sprayMat, vapourMat;

        private static Material Water(string name, float mode, float refract)
        {
            var shader = Resources.Load<Shader>("HS_Water");
            var m = new Material(shader) { name = name };
            m.SetFloat("_Mode", mode);
            m.SetFloat("_Refract", refract);
            m.SetFloat("_HasOpaque", VfxKit.OpaqueTextureAvailable ? 1f : 0f);
            return m;
        }

        /// <summary>Droplets and torn lumps (billboards). Vertex red = foam.</summary>
        public static Material WaterDropMat => dropMat ? dropMat : dropMat = Water("HS_WaterDrop", 1f, 0.035f);

        /// <summary>A solid moving mass of water (wobbling mesh).</summary>
        public static Material WaterLumpMat
        {
            get
            {
                if (lumpMat) return lumpMat;
                lumpMat = Water("HS_WaterLump", 0f, 0.07f);
                lumpMat.SetFloat("_Wobble", 0.2f);
                lumpMat.SetFloat("_WobbleScale", 4f);
                lumpMat.SetFloat("_Ripple", 0.45f);
                lumpMat.SetFloat("_RippleScale", 9f);
                lumpMat.SetFloat("_Foam", 0.08f);
                return lumpMat;
            }
        }

        /// <summary>Thrown sheets: torn borders, holes, streaks.</summary>
        public static Material WaterSheetMat
        {
            get
            {
                if (sheetMat) return sheetMat;
                sheetMat = Water("HS_WaterSheet", 2f, 0.06f);
                sheetMat.SetFloat("_Ripple", 0.55f);
                sheetMat.SetFloat("_RippleScale", 6f);
                return sheetMat;
            }
        }

        private static Material ringMat, bladeMat;

        private static Material Torn(string name, float tear, Vector4 streak)
        {
            var m = Water(name, 2f, 0.06f);
            m.SetFloat("_Ripple", 0.55f);
            m.SetFloat("_RippleScale", 6f);
            m.SetFloat("_Tear", tear);
            m.SetVector("_Streak", streak);
            return m;
        }

        /// <summary>A running ring of water: many breaks around its circumference.</summary>
        public static Material WaterRingMat => ringMat ? ringMat : ringMat = Torn("HS_WaterRing", 0.8f, new Vector4(2.5f, 60f, -2f, 0f));

        /// <summary>A long thrown blade of water, shredded into streaks.</summary>
        public static Material WaterBladeMat => bladeMat ? bladeMat : bladeMat = Torn("HS_WaterBlade", 0.95f, new Vector4(11f, 4f, -4f, 0f));

        /// <summary>Lying or standing water surfaces without torn holes.</summary>
        public static Material WaterSurfaceMat
        {
            get
            {
                if (surfaceMat) return surfaceMat;
                surfaceMat = Water("HS_WaterSurface", 0f, 0.05f);
                surfaceMat.SetFloat("_Ripple", 0.4f);
                surfaceMat.SetFloat("_RippleScale", 5f);
                return surfaceMat;
            }
        }

        /// <summary>Thin refracting film with running ripples (ward). Clear head-on, bright at the rim.</summary>
        public static Material WaterFilmMat
        {
            get
            {
                if (filmMat) return filmMat;
                filmMat = Water("HS_WaterFilm", 0f, 0.09f);
                filmMat.SetFloat("_Film", 1f);
                filmMat.SetFloat("_Ripple", 0.22f);
                filmMat.SetFloat("_RippleScale", 11f);
                filmMat.SetFloat("_Opacity", 0.9f);
                filmMat.SetVector("_Flow", new Vector4(0.1f, -0.9f, 0f, 0f));
                return filmMat;
            }
        }

        private static Material Ice(string name, float frost, float scale)
        {
            var m = new Material(Resources.Load<Shader>("HS_Ice")) { name = name };
            m.SetFloat("_Frost", frost);
            m.SetFloat("_Scale", scale);
            m.SetFloat("_HasOpaque", VfxKit.OpaqueTextureAvailable ? 1f : 0f);
            return m;
        }

        public static Material IceBodyMat => iceBodyMat ? iceBodyMat : iceBodyMat = Ice("HS_IceBody", 0.52f, 1.6f);
        public static Material IceChipMat => iceChipMat ? iceChipMat : iceChipMat = Ice("HS_IceChip", 0.5f, 2.2f);

        private static Texture2D sprayTex, foamTex;

        /// <summary>2x2 sheet of broken-water clusters: many small beads and wisps, never a round puff.</summary>
        public static Texture2D SprayTex => sprayTex ? sprayTex : sprayTex = MakeSpray(256);

        /// <summary>Lacy foam patch for the ground.</summary>
        public static Texture2D FoamTex => foamTex ? foamTex : foamTex = Make(256, "HS_Foam", (u, v) =>
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            float warp = Fbm(u * 5f + 3f, v * 5f + 11f, 4);
            float lace = 1f - Mathf.Abs(Fbm(u * 11f + warp * 2.5f, v * 11f - warp * 2.5f, 4) - 0.5f) * 7f;
            float a = Mathf.Clamp01(lace) * Smooth(0.95f, 0.45f, r + (warp - 0.5f) * 0.9f) * Smooth(1f, 0.85f, r);
            return new Color(1f, 1f, 1f, a);
        }, TextureWrapMode.Clamp);

        private static Texture2D rimeTex;

        /// <summary>Hoarfrost on stone: grainy, patchy, thinning into feathery tongues at the edge.</summary>
        public static Texture2D RimeTex => rimeTex ? rimeTex : rimeTex = Make(256, "HS_Rime", (u, v) =>
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            float warp = Fbm(u * 6f + 17f, v * 6f + 5f, 4);
            float grain = Fbm(u * 48f, v * 48f, 3);
            float patch = Fbm(u * 9f + warp * 2f, v * 9f - warp * 2f, 4);
            float edge = Smooth(1f, 0.35f, r + (warp - 0.5f) * 1.4f) * Smooth(1f, 0.85f, r);
            float a = Mathf.Clamp01(edge * (0.25f + Smooth(0.38f, 0.68f, patch)) * Smooth(0.25f, 0.72f, grain) * 1.5f);
            return new Color(1f, 1f, 1f, a);
        }, TextureWrapMode.Clamp);

        private static Texture2D MakeSpray(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "HS_Spray", wrapMode = TextureWrapMode.Clamp };
            var a = new float[size * size];
            var rnd = new System.Random(41);
            float R(float x, float y) => x + (float)rnd.NextDouble() * (y - x);
            int cell = size / 2;
            for (int c = 0; c < 4; c++)
            {
                int ox = (c % 2) * cell, oy = (c / 2) * cell;
                // Lopsided: a few off-centre knots of beads, all flying roughly one way (a round
                // starburst reads as a snowflake).
                float heading = R(0.9f, 2.2f);
                var knots = new Vector2[4];
                for (int k = 0; k < knots.Length; k++) knots[k] = new Vector2(R(-0.22f, 0.22f), R(-0.22f, 0.22f)) * cell;
                for (int i = 0; i < 260; i++)
                {
                    float ang = R(0f, Mathf.PI * 2f), dist = Mathf.Pow(R(0f, 1f), 0.75f) * cell * 0.22f;
                    Vector2 knot = knots[i % knots.Length];
                    float px = cell * 0.5f + knot.x + Mathf.Cos(ang) * dist, py = cell * 0.5f + knot.y + Mathf.Sin(ang) * dist;
                    float rad = Mathf.Pow(R(0f, 1f), 3f) * cell * 0.028f + 0.6f;
                    // Beads drawn out along the flight: water in the air.
                    float way = heading + R(-0.35f, 0.35f);
                    float stretch = R(1f, 3.2f), dx = Mathf.Cos(way), dy = Mathf.Sin(way);
                    float strength = R(0.45f, 1f);
                    int reach = Mathf.CeilToInt(rad * stretch) + 1;
                    for (int y = -reach; y <= reach; y++)
                    for (int x = -reach; x <= reach; x++)
                    {
                        int ix = (int)px + x, iy = (int)py + y;
                        if (ix < 1 || iy < 1 || ix >= cell - 1 || iy >= cell - 1) continue;
                        float along = (x * dx + y * dy) / stretch, side = -x * dy + y * dx;
                        float v = Mathf.Clamp01(rad + 0.5f - Mathf.Sqrt(along * along + side * side)) * strength;
                        int k = (oy + iy) * size + ox + ix;
                        a[k] = Mathf.Max(a[k], v);
                    }
                }
                // A thin veil between the beads.
                for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    float u = (x + 0.5f) / cell, v = (y + 0.5f) / cell;
                    float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                    float n = Fbm(u * 6f + c * 7f, v * 6f + c * 3f, 4);
                    int k = (oy + y) * size + ox + x;
                    a[k] = Mathf.Max(a[k], Smooth(0.9f, 0.2f, r) * Smooth(0.42f, 0.8f, n) * 0.55f);
                }
            }
            var px2 = new Color32[size * size];
            for (int i = 0; i < a.Length; i++) px2[i] = new Color32(255, 255, 255, (byte)(a[i] * 255f));
            tex.SetPixels32(px2);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Lit white spray: takes the dusk light, never glows.</summary>
        public static Material SprayMat
        {
            get
            {
                if (sprayMat) return sprayMat;
                sprayMat = VfxKit.MakeLitParticle("HS_Spray", SprayTex, 1f);
                VfxKit.EnableSoft(sprayMat, 0f, 0.35f);
                return sprayMat;
            }
        }

        /// <summary>Fine mist and cold vapour.</summary>
        private static Material VapourMat => vapourMat ? vapourMat : vapourMat = SmokeMat;

        private static readonly List<ParticleSystemVertexStream> WaterStreams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomX
        };

        private static readonly List<ParticleSystemVertexStream> MeshStreams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV
        };

        /// <summary>Vertex color of water: red = foam, alpha = opacity.</summary>
        public static Color Wet(float foam, float alpha = 1f) => new Color(foam, foam, foam, alpha);

        internal static void AsWater(ParticleSystem ps)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.SetActiveVertexStreams(WaterStreams);
            r.applyActiveColorSpace = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.6f));
        }

        #endregion

        #region Water presets

        /// <summary>A burst of water thrown into the air. Stretched ones read as ligaments.</summary>
        public static ParticleSystem Drops(Vector3 pos, Vector3 dir, int count, Vector2 speed, Vector2 size, Vector2 life,
            float cone, float radius, float foam, float stretch = 0f, float gravity = 1.1f, float drag = 0.2f)
        {
            if (count <= 0) return null;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.up), new BurstSpec
            {
                Count = count, ColorA = Wet(Mathf.Clamp01(foam - 0.2f)), ColorB = Wet(Mathf.Clamp01(foam + 0.25f)), Speed = speed,
                Size = size, Life = life, Gravity = gravity, ConeAngle = cone, Radius = radius, Drag = drag, Material = WaterDropMat
            });
            AsWater(ps);
            if (stretch > 0f) VfxKit.Stretch(ps, stretch, 1.1f);
            return ps;
        }

        /// <summary>A looping source of falling water.</summary>
        public static ParticleSystem DropEmitter(Transform parent, float rate, Vector2 life, Vector2 speed, Vector2 size,
            float foam, float radius, float gravity = 1f, float stretch = 0f)
        {
            var ps = VfxKit.Emitter(parent, WaterDropMat, rate, life, speed, size, Wet(Mathf.Clamp01(foam - 0.2f)),
                Wet(Mathf.Clamp01(foam + 0.2f)), false, radius);
            AsWater(ps);
            var main = ps.main;
            main.gravityModifier = gravity;
            if (stretch > 0f) VfxKit.Stretch(ps, stretch, 1.1f);
            return ps;
        }

        private static void SprayFrames(ParticleSystem ps)
        {
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = tsa.numTilesY = 2;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.35f, 0.85f), new Keyframe(1f, 1.2f)));
        }

        /// <summary>White aerated spray: clusters of beads that fly, slow and fall.</summary>
        public static ParticleSystem Spray(Vector3 pos, Vector3 dir, int count, Vector2 speed, Vector2 size, Vector2 life,
            float cone, float radius, float alpha = 0.85f, float gravity = 0.5f)
        {
            if (count <= 0) return null;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.up), new BurstSpec
            {
                Count = count, ColorA = new Color(0.93f, 0.97f, 1f, alpha), ColorB = new Color(0.78f, 0.85f, 0.9f, alpha * 0.7f),
                Speed = speed, Size = size, Life = life, Gravity = gravity, ConeAngle = cone, Radius = radius, Drag = 1.6f,
                Material = SprayMat
            });
            SprayFrames(ps);
            return ps;
        }

        public static ParticleSystem SprayEmitter(Transform parent, float rate, Vector2 life, Vector2 speed, Vector2 size,
            float radius, float alpha = 0.7f, float gravity = 0.3f)
        {
            var ps = VfxKit.Emitter(parent, SprayMat, rate, life, speed, size, new Color(0.93f, 0.97f, 1f, alpha),
                new Color(0.78f, 0.85f, 0.9f, alpha * 0.7f), false, radius);
            SprayFrames(ps);
            var main = ps.main;
            main.gravityModifier = gravity;
            return ps;
        }

        /// <summary>Drifting mist (water) or sinking cold vapour (ice, positive gravity).</summary>
        public static ParticleSystem Vapour(Vector3 pos, int count, float radius, Vector2 size, Vector2 speed, float alpha,
            float gravity = -0.01f, float cone = 80f)
        {
            if (count <= 0) return null;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(Vector3.up), new BurstSpec
            {
                Count = count, ColorA = new Color(0.82f, 0.87f, 0.92f, alpha), ColorB = new Color(0.6f, 0.67f, 0.74f, alpha * 0.6f),
                Speed = speed, Size = size, Life = new Vector2(1.6f, 3.2f), Gravity = gravity, ConeAngle = cone,
                Radius = radius, Drag = 1.8f, Noise = 0.25f, Material = VapourMat
            });
            Behind(ps);
            return ps;
        }

        public static ParticleSystem VapourEmitter(Transform parent, float rate, float size, float radius, float alpha,
            float gravity = 0.03f)
        {
            var ps = VfxKit.Emitter(parent, VapourMat, rate, new Vector2(1.2f, 2.4f), new Vector2(0f, 0.25f),
                new Vector2(size * 0.6f, size * 1.3f), new Color(0.82f, 0.88f, 0.93f, alpha), new Color(0.6f, 0.68f, 0.76f, alpha * 0.6f),
                false, radius);
            var main = ps.main;
            main.gravityModifier = gravity;
            Behind(ps);
            return ps;
        }

        /// <summary>Water landing: crown of ligaments, thrown drops, white spray, mist and a foam patch.</summary>
        public static void Splash(Vector3 point, Vector3 normal, float radius, float w, bool foamMark = true)
        {
            if (normal.sqrMagnitude < 1e-4f) normal = Vector3.up;
            float k = Mathf.Clamp(Mathf.Sqrt(w), 0.5f, 1.8f);
            float r = Mathf.Clamp(radius, 0.35f, 3f);
            // The crown: a ring of water standing up and leaning outward.
            var crown = Drops(point + normal * 0.05f, normal, Mathf.RoundToInt(42 * k), new Vector2(2.6f, 5f) * k,
                new Vector2(0.05f, 0.11f) * k, new Vector2(0.4f, 0.8f), 34f, r * 0.45f, 0.55f, 0.045f, 1.4f);
            var shape = crown.shape;
            shape.radiusThickness = 0.15f;
            // Heavy lumps and fine beads.
            Drops(point + normal * 0.15f, normal, Mathf.RoundToInt(10 * k), new Vector2(1.5f, 3.5f), new Vector2(0.14f, 0.3f) * k,
                new Vector2(0.35f, 0.7f), 45f, r * 0.2f, 0.25f, 0.02f, 1.2f);
            Drops(point + normal * 0.1f, normal, Mathf.RoundToInt(46 * k), new Vector2(2f, 7f) * k, new Vector2(0.018f, 0.045f),
                new Vector2(0.5f, 1.2f), 65f, r * 0.3f, 0.6f, 0.02f, 1.3f);
            Spray(point + normal * 0.15f, normal, Mathf.RoundToInt(9 * k), new Vector2(1.5f, 4f), new Vector2(0.55f, 1.2f) * k,
                new Vector2(0.45f, 0.9f), 40f, r * 0.3f);
            Vapour(point + normal * 0.2f, Mathf.RoundToInt(5 * k), r * 0.5f, new Vector2(0.7f, 1.5f) * k, new Vector2(0.3f, 1.3f), 0.2f);
            if (foamMark && WorldFx.FindGround(point, 1.5f, out var ground, out var n))
            {
                var mark = GroundMark.Spawn(ground + n * 0.01f, n, FoamTex, false, new Color(0.62f, 0.68f, 0.72f, 0.6f), r * 1.8f,
                    Random.Range(0f, 360f), 1.8f, fadeFast: true);
                mark.gameObject.AddComponent<GrowMark>().Init(0.5f, 0.35f);
            }
        }

        /// <summary>A shallow churning pool: rippled surface, bubbling water and drips (lingering zone).</summary>
        public static void WaterPool(Transform parent, float radius, float seconds)
        {
            var centre = parent.position;
            float seed = Random.value * 10f;
            WaterSurface.Spawn(parent, 48, 8, WaterSurfaceMat, seconds, (float u, float v, float t, out Vector3 p, out Color c) =>
            {
                float a = u * Mathf.PI * 2f;
                float grow = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.45f), 3f);
                float ragged = 1f + (Mathf.PerlinNoise(Mathf.Cos(a) * 1.7f + seed, Mathf.Sin(a) * 1.7f) - 0.5f) * 0.55f +
                               (Mathf.PerlinNoise(Mathf.Cos(a) * 6f, Mathf.Sin(a) * 6f + seed) - 0.5f) * 0.25f;
                float d = v * radius * grow * ragged;
                float swell = Mathf.Sin(d * 7f - t * 7f) * 0.04f * (1f - v) +
                              Mathf.Max(0f, Mathf.PerlinNoise(d * Mathf.Cos(a) * 2.2f + t * 1.3f, d * Mathf.Sin(a) * 2.2f - t) - 0.55f) * 0.35f;
                p = centre + new Vector3(Mathf.Cos(a) * d, 0.02f + swell * (1f - v * v), Mathf.Sin(a) * d);
                float fade = Mathf.Clamp01((seconds - t) / 0.6f);
                float foam = Mathf.Clamp01(swell * 4f - 0.25f) + Smooth(0.75f, 0.95f, v) * 0.3f;
                c = Wet(foam, fade * 0.6f * Mathf.Clamp01((1f - v) * 4f));
            });
            var bubbles = DropEmitter(parent, 45f * radius, new Vector2(0.25f, 0.55f), new Vector2(0.8f, 2.4f),
                new Vector2(0.025f, 0.07f), 0.6f, radius * 0.85f, 1.2f, 0.03f);
            var shape = bubbles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            SprayEmitter(parent, 5f * radius, new Vector2(0.4f, 0.8f), new Vector2(0f, 0.3f), new Vector2(0.3f, 0.7f), radius * 0.8f, 0.55f);
            VapourEmitter(parent, 3f * radius, 0.9f, radius * 0.7f, 0.12f, -0.005f);
        }

        #endregion

        #region Ice presets

        /// <summary>Broken pieces of ice that fly, bounce and scatter.</summary>
        public static void IceChips(Vector3 pos, Vector3 dir, int count, Vector2 speed, Vector2 size, float cone = 70f, float radius = 0.15f)
        {
            if (count <= 0) return;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.up), new BurstSpec
            {
                Count = count, ColorA = Color.white, ColorB = Color.white, Speed = speed, Size = size,
                Life = new Vector2(1.2f, 2.4f), Gravity = 1.4f, ConeAngle = cone, Radius = radius, Drag = 0.2f, Material = IceChipMat
            });
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.SetMeshes(new[] { RockMesh(0), RockMesh(1), RockMesh(2), RockMesh(3) });
            r.alignment = ParticleSystemRenderSpace.World;
            r.enableGPUInstancing = false;
            r.SetActiveVertexStreams(MeshStreams);
            var main = ps.main;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(size.x * 0.4f, size.y * 0.7f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(size.x, size.y * 1.6f);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(size.x * 0.4f, size.y * 0.7f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
            var col = ps.colorOverLifetime;
            col.enabled = false;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
            VfxKit.Collide(ps, 0.3f, 0.45f);
        }

        /// <summary>Ice grains: tiny hard specks of frozen water, blown and falling.</summary>
        public static ParticleSystem IceGrains(Vector3 pos, Vector3 dir, int count, Vector2 speed, float cone, float radius,
            float gravity = 0.6f, float stretch = 0.02f)
        {
            return Drops(pos, dir, count, speed, new Vector2(0.012f, 0.032f), new Vector2(0.35f, 1f), cone, radius, 0.95f, stretch,
                gravity, 0.8f);
        }

        /// <summary>A clump of irregular spikes standing out of the ground.</summary>
        public static void IceCluster(Vector3 ground, float radius, float height, int count, float hold, float delay = 0f,
            Vector3? lean = null)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 d = i == 0 ? Vector2.zero : Random.insideUnitCircle * radius;
                Vector3 at = ground + new Vector3(d.x, -0.04f, d.y);
                float k = i == 0 ? 1f : Random.Range(0.3f, 0.75f);
                Vector3 up = Vector3.up + new Vector3(d.x, 0f, d.y) / Mathf.Max(0.1f, radius) * 0.6f + Random.insideUnitSphere * 0.2f;
                if (lean.HasValue) up += lean.Value;
                IceSpike.Erupt(at, up.normalized, height * k, height * k * Random.Range(0.24f, 0.42f), hold * Random.Range(0.85f, 1.1f),
                    delay + Random.value * 0.07f);
            }
        }

        /// <summary>Ice landing: pieces that break and scatter, a few spikes left standing, cold vapour.</summary>
        public static void IceImpact(Vector3 point, Vector3 normal, float radius, float w)
        {
            if (normal.sqrMagnitude < 1e-4f) normal = Vector3.up;
            float k = Mathf.Clamp(Mathf.Sqrt(w), 0.5f, 1.8f);
            float r = Mathf.Clamp(radius, 0.35f, 3f);
            IceChips(point + normal * 0.15f, normal, Mathf.RoundToInt(22 * k), new Vector2(2f, 6f), new Vector2(0.05f, 0.14f) * k);
            IceGrains(point + normal * 0.15f, normal, Mathf.RoundToInt(70 * k), new Vector2(2f, 8f), 70f, r * 0.2f);
            Spray(point + normal * 0.2f, normal, Mathf.RoundToInt(6 * k), new Vector2(1f, 3.5f), new Vector2(0.5f, 1.1f) * k,
                new Vector2(0.4f, 0.8f), 60f, r * 0.3f, 0.7f);
            Vapour(point + normal * 0.35f, Mathf.RoundToInt(10 * k), r * 0.5f, new Vector2(0.7f, 1.6f) * k, new Vector2(0.4f, 1.8f), 0.34f,
                0.025f);
            if (WorldFx.FindGround(point, 2f, out var ground, out _))
                IceCluster(ground, r * 0.45f, 0.45f * k, Mathf.RoundToInt(6 * k), 3.5f);
        }

        /// <summary>Frost that creeps outward over the ground.</summary>
        public static void CreepingFrost(Vector3 point, float radius, float life)
        {
            if (!WorldFx.FindGround(point, 2.5f, out var ground, out var normal)) return;
            var mark = GroundMark.Spawn(ground, normal, RimeTex, false, new Color(0.56f, 0.63f, 0.69f, 0.8f), radius * 2.2f,
                Random.Range(0f, 360f), life);
            mark.gameObject.AddComponent<GrowMark>().Init(0.15f, 0.9f);
        }

        private static readonly Dictionary<IDamageable, float> Crusted = new Dictionary<IDamageable, float>();

        /// <summary>Small crystals growing over a frozen target, gone after a few seconds.</summary>
        public static void FrostCling(IDamageable target, float seconds)
        {
            if (!(target is Component body)) return;
            if (Crusted.TryGetValue(target, out float until) && Time.time < until) return;
            Crusted[target] = Time.time + seconds;
            var colliders = body.GetComponentsInChildren<Collider>();
            if (colliders.Length == 0) return;
            var cam = Camera.main;
            for (int i = 0; i < 26; i++)
            {
                var col = colliders[Random.Range(0, colliders.Length)];
                if (col.isTrigger) continue;
                var b = col.bounds;
                Vector3 aim = b.center + Vector3.Scale(Random.insideUnitSphere, b.extents);
                Vector3 eye = cam != null ? (cam.transform.position - b.center).normalized : Vector3.back;
                Vector3 from = aim + (eye + Random.insideUnitSphere).normalized * 2f;
                if (!col.Raycast(new Ray(from, (aim - from).normalized), out var hit, 4f)) continue;
                float h = Random.Range(0.06f, 0.2f);
                var spike = IceSpike.Erupt(hit.point - hit.normal * 0.02f, (hit.normal + Vector3.down * 0.5f * Random.value).normalized, h,
                    h * Random.Range(0.35f, 0.6f), seconds, Random.value * 0.5f, 0.35f, false);
                spike.transform.SetParent(col.transform, true);
            }
        }

        private static readonly Mesh[] spikes = new Mesh[9];

        /// <summary>An irregular broken spike, base at y=0, about one unit tall and wide at the foot.</summary>
        public static Mesh IceSpikeMesh(int variant)
        {
            variant = Mathf.Abs(variant) % spikes.Length;
            if (spikes[variant]) return spikes[variant];
            // One main shard with smaller broken ones crowding its foot: never a clean lone pyramid.
            var rnd = new System.Random(301 + variant * 29);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var parts = new List<CombineInstance> { new CombineInstance { mesh = Shard(variant), transform = Matrix4x4.identity } };
            for (int i = 0; i < 3; i++)
            {
                float a = (i * 2.1f + R(-0.5f, 0.5f)) + variant;
                var foot = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R(0.25f, 0.5f);
                var tilt = Quaternion.AngleAxis(R(18f, 50f), Vector3.Cross(Vector3.up, foot));
                var size = new Vector3(R(0.45f, 0.8f), R(0.22f, 0.55f), R(0.45f, 0.8f));
                parts.Add(new CombineInstance { mesh = Shard(variant + i + 1), transform = Matrix4x4.TRS(foot, tilt, size) });
            }
            var all = new Mesh { name = "HS_IceSpike" };
            all.CombineMeshes(parts.ToArray(), true, true);
            all.RecalculateBounds();
            foreach (var part in parts) Object.Destroy(part.mesh);
            return spikes[variant] = all;
        }

        private static Mesh Shard(int variant)
        {
            var rnd = new System.Random(101 + variant * 13);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            int sides = 4 + variant % 4;
            // Three kinds of break: a splinter, a blunt block snapped off flat, and a thin slanted plate.
            int kind = variant % 3;
            float[] heights = { 0f, R(0.18f, 0.32f), R(0.5f, 0.66f), R(0.76f, 0.9f) };
            float[] radii = kind == 0 ? new[] { 0.55f, 0.4f, 0.27f, 0.14f }
                : kind == 1 ? new[] { 0.58f, 0.62f, 0.55f, 0.42f }
                : new[] { 0.66f, 0.55f, 0.46f, 0.3f };
            float thin = kind == 2 ? 0.38f : 1f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var lean = new Vector2(R(-0.22f, 0.22f), R(-0.14f, 0.14f));
            var turn = new float[sides];
            for (int i = 0; i < sides; i++) turn[i] = i * Mathf.PI * 2f / sides + R(-0.3f, 0.3f);
            for (int k = 0; k < heights.Length; k++)
            for (int i = 0; i < sides; i++)
            {
                float rr = radii[k] * R(0.55f, 1.3f);
                float y = k == 0 ? 0f : heights[k] + R(-0.09f, 0.09f);
                Vector2 o = lean * heights[k];
                // The snapped end of a block or plate slants: one side stands higher than the other.
                if (kind != 0 && k == heights.Length - 1) y += Mathf.Cos(turn[i]) * 0.2f;
                verts.Add(new Vector3(Mathf.Cos(turn[i]) * rr + o.x, y, Mathf.Sin(turn[i]) * rr * thin + o.y));
            }
            int tip = verts.Count;
            verts.Add(new Vector3(lean.x + R(-0.12f, 0.12f), kind == 0 ? 1f : R(0.82f, 0.95f), lean.y + R(-0.06f, 0.06f)));
            int bottom = verts.Count;
            verts.Add(new Vector3(0f, 0.02f, 0f));
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                for (int k = 0; k < heights.Length - 1; k++)
                {
                    int a = k * sides + i, b = k * sides + j, c = a + sides, d = b + sides;
                    tris.AddRange(new[] { a, c, d, a, d, b });
                }
                int top = (heights.Length - 1) * sides;
                tris.AddRange(new[] { top + i, tip, top + j });
                tris.AddRange(new[] { i, j, bottom });
            }
            return Faceted(verts, tris);
        }

        /// <summary>Flat shading for a star-shaped mesh around the y axis (faces wound outward).</summary>
        private static Mesh Faceted(List<Vector3> verts, List<int> tris)
        {
            var v = new Vector3[tris.Count];
            var uv = new Vector2[tris.Count];
            var color = new Color[tris.Count];
            var idx = new int[tris.Count];
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                Vector3 mid = (a + b + c) / 3f;
                Vector3 outward = mid - new Vector3(0f, Mathf.Clamp(mid.y, 0.1f, 0.7f), 0f);
                if (Vector3.Dot(n, outward) < 0f) { var tmp = b; b = c; c = tmp; n = -n; }
                n.Normalize();
                v[i] = a; v[i + 1] = b; v[i + 2] = c;
                uv[i] = BoxUv(a, n); uv[i + 1] = BoxUv(b, n); uv[i + 2] = BoxUv(c, n);
                for (int k = 0; k < 3; k++) { idx[i + k] = i + k; color[i + k] = Color.white; }
            }
            var mesh = new Mesh { name = "HS_IceSpike", vertices = v, uv = uv, triangles = idx, colors = color };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A freezing patch: creeping frost, spikes breaking through, cold vapour that hugs the ground.</summary>
        public static void FrostField(Transform parent, float radius, float seconds)
        {
            Vector3 centre = parent.position;
            CreepingFrost(centre, radius * 0.95f, seconds + 6f);
            int n = Mathf.RoundToInt(radius * 9f);
            for (int i = 0; i < n; i++)
            {
                float a = i * 137f * Mathf.Deg2Rad, d = radius * Mathf.Sqrt((i + 0.5f) / n);
                var off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                if (!WorldFx.FindGround(centre + off * d, 2f, out var at, out _)) continue;
                IceCluster(at, 0.25f, Random.Range(0.3f, 0.85f), 3, seconds - 0.4f, d / radius * 0.6f, off * 0.3f);
            }
            VapourEmitter(parent, 9f * radius, 1f, radius * 0.75f, 0.24f, 0.05f);
            var grains = DropEmitter(parent, 14f * radius, new Vector2(0.6f, 1.2f), new Vector2(0f, 0.3f), new Vector2(0.01f, 0.024f),
                0.95f, radius * 0.8f, 0.05f);
            VfxKit.AddNoise(grains, 0.5f, 0.8f);
        }

        #endregion

        #region Water meshes

        private static Mesh blob;

        /// <summary>A lumpy sphere about one unit across, with water vertex colors.</summary>
        public static Mesh BlobMesh
        {
            get
            {
                if (blob) return blob;
                const int cols = 28, rows = 18;
                var v = new Vector3[(cols + 1) * (rows + 1)];
                var n = new Vector3[v.Length];
                var c = new Color[v.Length];
                var t = new List<int>();
                for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= cols; x++)
                {
                    float lat = Mathf.PI * y / rows, lon = Mathf.PI * 2f * x / cols;
                    var d = new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon));
                    float bump = Mathf.PerlinNoise(d.x * 1.8f + 5f, d.y * 1.8f + 2f) + Mathf.PerlinNoise(d.z * 1.8f, d.x * 1.8f + 9f) - 1f;
                    int i = y * (cols + 1) + x;
                    v[i] = d * 0.5f * (1f + bump * 0.35f);
                    n[i] = d;
                    c[i] = Wet(Mathf.Clamp01(bump * 0.8f), 1f);
                    if (x < cols && y < rows)
                    {
                        int b = i + cols + 1;
                        t.AddRange(new[] { i, i + 1, b, i + 1, b + 1, b });
                    }
                }
                blob = new Mesh { name = "HS_Blob", vertices = v, normals = n, colors = c };
                blob.SetTriangles(t, 0);
                blob.RecalculateBounds();
                return blob;
            }
        }

        #endregion
    }

    /// <summary>
    /// A grid of water rebuilt every frame from a shape function (waves, curtains, jets, pools).
    /// Vertex red = foam, alpha = opacity. Uv is (v, u): v runs along the flow, u across it.
    /// </summary>
    public class WaterSurface : MonoBehaviour
    {
        public delegate void Shape(float u, float v, float t, out Vector3 worldPoint, out Color color);

        private Mesh mesh;
        private Vector3[] points;
        private Color[] colors;
        private Shape shape;
        private int cols, rows;
        private float t, life;

        public static WaterSurface Spawn(Transform parent, int cols, int rows, Material material, float life, Shape shape,
            float uvAlong = 1f, float uvAcross = 1f)
        {
            var go = new GameObject("Water");
            var s = go.AddComponent<WaterSurface>();
            s.cols = cols;
            s.rows = rows;
            s.shape = shape;
            s.life = life;
            int count = (cols + 1) * (rows + 1);
            s.points = new Vector3[count];
            s.colors = new Color[count];
            var uv = new Vector2[count];
            var tris = new List<int>(cols * rows * 6);
            for (int y = 0; y <= rows; y++)
            for (int x = 0; x <= cols; x++)
            {
                int i = y * (cols + 1) + x;
                uv[i] = new Vector2(y / (float)rows * uvAlong, 0.5f + (x / (float)cols - 0.5f) * uvAcross);
                if (x == cols || y == rows) continue;
                int b = i + cols + 1;
                tris.AddRange(new[] { i, b, i + 1, i + 1, b, b + 1 });
            }
            s.mesh = new Mesh { name = "HS_WaterGrid" };
            s.mesh.MarkDynamic();
            s.Evaluate();
            s.mesh.uv = uv;
            s.mesh.SetTriangles(tris, 0);
            s.mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = s.mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            // Stays at the origin: the shape speaks world coordinates. Parented only so it dies with its owner.
            if (parent != null) go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            return s;
        }

        private void Evaluate()
        {
            for (int y = 0; y <= rows; y++)
            for (int x = 0; x <= cols; x++)
            {
                int i = y * (cols + 1) + x;
                shape(x / (float)cols, y / (float)rows, t, out points[i], out colors[i]);
            }
            mesh.vertices = points;
            mesh.colors = colors;
            mesh.RecalculateBounds();
        }

        private void LateUpdate()
        {
            t += Time.deltaTime;
            if (t >= life)
            {
                Destroy(gameObject);
                return;
            }
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;
            Evaluate();
            mesh.RecalculateNormals();
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }

    /// <summary>One broken ice spike: punches out, stands, then breaks into pieces.</summary>
    public class IceSpike : MonoBehaviour
    {
        private const int MaxSpikes = 160;
        private static int live;

        private Vector3 size;
        private float t, delay, hold, grow;
        private bool shatter;
        private MeshRenderer body;

        public static IceSpike Erupt(Vector3 foot, Vector3 up, float height, float width, float hold, float delay = 0f,
            float grow = 0.11f, bool shatter = true)
        {
            var go = new GameObject("IceSpike");
            go.transform.SetPositionAndRotation(foot, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.AddComponent<MeshFilter>().sharedMesh = VfxArt.IceSpikeMesh(Random.Range(0, 9));
            // No two the same size: a few stand tall and thin, many are stumps and blocks.
            float odd = Random.value;
            height *= Mathf.Lerp(0.45f, 1.35f, odd * odd);
            width *= Random.Range(0.75f, 1.5f);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = VfxArt.IceBodyMat;
            r.shadowCastingMode = height > 0.3f ? ShadowCastingMode.On : ShadowCastingMode.Off;
            var s = go.AddComponent<IceSpike>();
            s.body = r;
            s.size = new Vector3(width, height, width * Random.Range(0.65f, 1.1f));
            s.hold = live > MaxSpikes ? Mathf.Min(hold, 1f) : hold;
            s.delay = delay;
            s.grow = grow;
            s.shatter = shatter;
            go.transform.localScale = Vector3.zero;
            live++;
            return s;
        }

        private void Update()
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01((t - delay) / grow);
            float e = 1f - (1f - u) * (1f - u) * (1f - u);
            body.enabled = u > 0f;
            transform.localScale = new Vector3(size.x * Mathf.Lerp(0.4f, 1f, e), size.y * e, size.z * Mathf.Lerp(0.4f, 1f, e));
            if (t < delay + grow + hold) return;
            if (shatter)
            {
                Vector3 mid = transform.position + transform.up * size.y * 0.4f;
                int n = Mathf.Clamp(Mathf.RoundToInt(size.y * 3.5f), 1, 5);
                VfxArt.IceChips(mid, transform.up, n, new Vector2(0.4f, 2f), new Vector2(0.1f, 0.3f) * Mathf.Min(1.2f, size.y), 65f, size.x * 0.4f);
                if (size.y > 0.4f) VfxArt.Vapour(mid, 1, size.x, new Vector2(0.4f, 0.9f) * size.y, new Vector2(0f, 0.4f), 0.2f, 0.03f);
            }
            Destroy(gameObject);
        }

        private void OnDestroy() => live--;
    }

    /// <summary>Keeps a world rotation while its parent turns (a ribbon that must not roll).</summary>
    public class FixedFacing : MonoBehaviour
    {
        private Quaternion facing;
        private void Start() => facing = transform.rotation;
        private void LateUpdate() => transform.rotation = facing;
    }

    /// <summary>Places a looping emitter and stops it after a moment.</summary>
    public class TimedStop : MonoBehaviour
    {
        private float left;

        public void Init(Vector3 position, float seconds)
        {
            transform.position = position;
            left = seconds;
        }

        private void Update()
        {
            if ((left -= Time.deltaTime) > 0f) return;
            GetComponent<ParticleSystem>().Stop(false, ParticleSystemStopBehavior.StopEmitting);
            Destroy(this);
        }
    }

    /// <summary>Spreads a ground mark outward.</summary>
    public class GrowMark : MonoBehaviour
    {
        private Vector3 full;
        private float from, seconds, t;

        public void Init(float startFraction, float growSeconds)
        {
            full = transform.localScale;
            from = startFraction;
            seconds = Mathf.Max(0.05f, growSeconds);
            transform.localScale = full * from;
        }

        private void Update()
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / seconds);
            transform.localScale = full * Mathf.Lerp(from, 1f, 1f - (1f - u) * (1f - u));
            if (u >= 1f) Destroy(this);
        }
    }
}
