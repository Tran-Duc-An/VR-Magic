using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Realistic holy light: what shows is light in misty air (soft shafts, thin films), fine golden
    /// grains that sink and go out, luminous haze, and the light thrown on stone and mist. Used only
    /// with the realistic look (see <see cref="Holy"/>). All its point lights and the dimming of the
    /// surroundings go through <see cref="HolyLights"/>, which limits how fast they may change.
    /// </summary>
    public static partial class VfxArt
    {
        /// <summary>Plain Light in the realistic look. Fusions keep their own look.</summary>
        public static bool Holy(EnvFlags env) => Realistic && (env & EnvFlags.Radiant) != 0 &&
            (env & (EnvFlags.Heat | EnvFlags.Shock | EnvFlags.Wet | EnvFlags.Cold | EnvFlags.Solid | EnvFlags.Gust)) == 0;

        /// <summary>Muted old gold and warm white, taken from the element's colors.</summary>
        public static Color HolyGold { get; private set; } = new Color(1f, 0.78f, 0.45f);
        public static Color HolyPale { get; private set; } = new Color(1f, 0.91f, 0.74f);

        public static void TintHoly(ElementDef e)
        {
            if (e == null) return;
            Color gold = Color.Lerp(VfxKit.Ldr(e.glow), VfxKit.Ldr(e.core), 0.35f);
            HolyGold = new Color(gold.r, gold.g * 0.98f, gold.b, 1f);
            HolyPale = Color.Lerp(VfxKit.Ldr(e.core), new Color(1f, 0.95f, 0.86f), 0.5f);
        }

        public static Color Gold(float alpha) => new Color(HolyGold.r, HolyGold.g, HolyGold.b, alpha);
        public static Color Pale(float alpha) => new Color(HolyPale.r, HolyPale.g, HolyPale.b, alpha);

        /// <summary>Color of the worn thin circles of the Light element.</summary>
        public static Color HolySigil(float alpha) => new Color(0.55f, 0.43f, 0.24f, alpha);

        private static Material grainMat, hazeMat, shaftMat, rayMat, veilMat, wardMat;
        private static Texture2D puffTex, poolTex, filigreeTex;

        /// <summary>A small golden grain (additive).</summary>
        public static Material HolyGrainMat => grainMat ? grainMat : grainMat = VfxKit.MakeParticleMaterial("HS_HolyGrain", VfxKit.HotDot, true, 2.6f);

        /// <summary>Thin torn wisp of luminous haze.</summary>
        public static Material HolyHazeMat
        {
            get
            {
                if (hazeMat) return hazeMat;
                hazeMat = VfxKit.MakeParticleMaterial("HS_HolyHaze", puffTex ? puffTex : puffTex = Make(128, "HS_HolyPuff", (u, v) =>
                {
                    float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                    float warp = (Fbm(u * 4f + 3f, v * 4f, 4) - 0.5f) * 0.7f;
                    float n = Fbm(u * 6f + warp * 3f, v * 9f + warp * 4f + 11f, 4);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - (r + warp)), 1.5f) * Smooth(0.28f, 0.75f, n) * Smooth(1f, 0.7f, r);
                    return new Color(1f, 1f, 1f, a);
                }, TextureWrapMode.Clamp), true, 1f);
                VfxKit.EnableSoft(hazeMat, 0f, 0.6f);
                return hazeMat;
            }
        }

        private static Material LightMat(string name, float streaks, float stretch, float speed, float uneven, float fresnel,
            float edge, float start, float end, float soft)
        {
            var m = new Material(Resources.Load<Shader>("HS_HolyLight")) { name = name };
            m.SetFloat("_Streaks", streaks);
            m.SetFloat("_Stretch", stretch);
            m.SetFloat("_Speed", speed);
            m.SetFloat("_Uneven", uneven);
            m.SetFloat("_Fresnel", fresnel);
            m.SetFloat("_EdgeAcross", edge);
            m.SetFloat("_FadeStart", start);
            m.SetFloat("_FadeEnd", end);
            m.SetFloat("_Soft", soft);
            m.SetFloat("_HasDepth", VfxKit.SoftParticlesAvailable ? 1f : 0f);
            return m;
        }

        /// <summary>A volumetric shaft: faded at its silhouette and toward its far end.</summary>
        public static Material ShaftMat => shaftMat ? shaftMat : shaftMat = LightMat("HS_Shaft", 7f, 1.6f, 0.3f, 0.8f, 1.8f, 0f, 0.05f, 0.6f, 0.6f);

        /// <summary>A shaft seen nearly along its length (beam, fan): weaker view-angle fade.</summary>
        public static Material RayMat => rayMat ? rayMat : rayMat = LightMat("HS_Ray", 6f, 4f, 2.2f, 0.75f, 0.7f, 0f, 0.08f, 0.2f, 0.5f);

        /// <summary>A thin open sheet, faded on all four edges.</summary>
        public static Material VeilMat => veilMat ? veilMat : veilMat = LightMat("HS_Veil", 11f, 1.3f, 0.5f, 0.75f, 0f, 0.3f, 0.3f, 0.12f, 0.45f);

        private static Material fanMat, frontMat, slabMat;

        /// <summary>A standing slab of light (Crush): broad soft bands, dissolving upward, no torn crown.</summary>
        public static Material SlabMat => slabMat ? slabMat : slabMat = LightMat("HS_Slab", 4f, 0.5f, 0.3f, 0.35f, 0f, 0.32f, 0.04f, 0.8f, 0.5f);

        /// <summary>One of the soft shafts of a fan: no silhouette at all, fading far before its end.</summary>
        public static Material FanMat => fanMat ? fanMat : fanMat = LightMat("HS_Fan", 9f, 2.5f, 1.4f, 0.65f, 1.8f, 0f, 0.1f, 0.75f, 0.6f);

        /// <summary>The torn upper edge of a rolling front of lit haze.</summary>
        public static Material FrontMat => frontMat ? frontMat : frontMat = LightMat("HS_Front", 46f, 3f, 1.6f, 1f, 0f, 0f, 0.25f, 0.85f, 0.7f);

        /// <summary>The ward's film, patterned with faint worn filigree.</summary>
        public static Material WardMat
        {
            get
            {
                if (wardMat) return wardMat;
                wardMat = LightMat("HS_WardFilm", 5f, 2f, 0.15f, 0.35f, 0f, 0.14f, 0.12f, 0.12f, 0.3f);
                wardMat.SetTexture("_MainTex", FiligreeTex);
                wardMat.SetFloat("_Near", 0.3f);
                return wardMat;
            }
        }

        /// <summary>Interlaced thin arcs, rubbed away in places, over a faint even film (alpha). Tiles.</summary>
        private static Texture2D FiligreeTex => filigreeTex ? filigreeTex : filigreeTex = Make(256, "HS_Filigree", (u, v) =>
        {
            float line = 0f;
            // Arcs of several sizes and centres, warped, so it reads as old script, not a printed lattice.
            float wu = u + (Fbm(u * 5f, v * 5f + 3f, 3) - 0.5f) * 0.06f, wv = v + (Fbm(u * 5f + 8f, v * 5f, 3) - 0.5f) * 0.06f;
            var arcs = new[] { new Vector3(0.1f, 0.2f, 0.44f), new Vector3(0.62f, 0.05f, 0.31f), new Vector3(0.8f, 0.6f, 0.52f),
                new Vector3(0.3f, 0.78f, 0.27f), new Vector3(0.45f, 0.45f, 0.19f) };
            foreach (var arc in arcs)
                for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    float d = new Vector2(wu - arc.x - i, wv - arc.y - j).magnitude;
                    float ring = Mathf.Max(Smooth(0.007f, 0f, Mathf.Abs(d - arc.z)), 0.6f * Smooth(0.005f, 0f, Mathf.Abs(d - arc.z + 0.03f)));
                    // Short strokes between the two lines.
                    float ang = Mathf.Atan2(wv - arc.y - j, wu - arc.x - i);
                    if (d < arc.z && d > arc.z - 0.03f && Mathf.Sin(ang * Mathf.Round(arc.z * 90f)) > 0.82f) ring = Mathf.Max(ring, 0.5f);
                    line = Mathf.Max(line, ring);
                }
            float worn = Smooth(0.42f, 0.66f, Fbm(u * 7f + 2f, v * 7f + 5f, 4));
            return new Color(1f, 1f, 1f, Mathf.Clamp01(0.3f + line * worn * 0.7f));
        }, TextureWrapMode.Repeat);

        /// <summary>Uneven soft patch: the warm mark light leaves on stone.</summary>
        private static Texture2D PoolTex => poolTex ? poolTex : poolTex = Make(128, "HS_HolyPool", (u, v) =>
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            float warp = (Fbm(u * 4f + 9f, v * 4f + 1f, 4) - 0.5f) * 0.9f;
            float a = Mathf.Pow(Mathf.Clamp01(1f - (r + warp * 0.6f)), 1.4f) * Mathf.Lerp(0.55f, 1f, Fbm(u * 13f, v * 13f, 3)) * Smooth(1f, 0.7f, r);
            return new Color(1f, 1f, 1f, a);
        }, TextureWrapMode.Clamp);

        private static void GrainLife(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            // Goes out like an ember: dimmer and browner, no smoke.
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 0.5f), new GradientColorKey(new Color(0.75f, 0.45f, 0.22f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.55f));
        }

        private static void HazeLife(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(0.25f, 0.4f);
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.3f));
        }

        /// <summary>Grains thrown or drawn (negative speed); they drift, sink and go out.</summary>
        public static ParticleSystem HolyGrains(Vector3 pos, Vector3 dir, int count, Vector2 speed, Vector2 size, Vector2 life,
            float cone, float radius, float gravity = 0.25f, float drag = 1.6f)
        {
            if (count <= 0) return null;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.up), new BurstSpec
            {
                Count = count, ColorA = Gold(1f), ColorB = Pale(0.8f), Speed = speed, Size = size, Life = life, ConeAngle = cone,
                Radius = radius, Drag = drag, Gravity = gravity, Noise = 0.25f, Material = HolyGrainMat
            });
            GrainLife(ps);
            return ps;
        }

        public static ParticleSystem HolyGrainEmitter(Transform parent, float rate, Vector2 life, Vector2 speed, Vector2 size,
            float radius, float gravity = 0.06f, bool local = false)
        {
            var ps = VfxKit.Emitter(parent, HolyGrainMat, rate, life, speed, size, Gold(1f), Pale(0.75f), local, radius);
            var main = ps.main;
            main.gravityModifier = gravity;
            VfxKit.AddNoise(ps, 0.18f, 0.9f);
            GrainLife(ps);
            return ps;
        }

        public static ParticleSystem HolyHaze(Vector3 pos, Vector3 dir, int count, Vector2 speed, Vector2 size, Vector2 life,
            float cone, float radius, float alpha = 0.18f, float drag = 2f)
        {
            if (count <= 0) return null;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.up), new BurstSpec
            {
                Count = count, ColorA = Gold(alpha), ColorB = Pale(alpha * 0.7f), Speed = speed, Size = size, Life = life,
                ConeAngle = cone, Radius = radius, Drag = drag, Noise = 0.2f, Material = HolyHazeMat
            });
            HazeLife(ps);
            return ps;
        }

        public static ParticleSystem HolyHazeEmitter(Transform parent, float rate, Vector2 life, Vector2 speed, Vector2 size,
            float radius, float alpha = 0.14f, bool local = false)
        {
            var ps = VfxKit.Emitter(parent, HolyHazeMat, rate, life, speed, size, Gold(alpha), Pale(alpha * 0.7f), local, radius);
            HazeLife(ps);
            return ps;
        }

        /// <summary>Warm patch on the stone that fades.</summary>
        public static void HolyMark(Vector3 ground, Vector3 normal, float radius, float alpha = 0.22f, float life = 5f) =>
            GroundMark.Spawn(ground, normal, PoolTex, true, new Color(0.95f, 0.6f, 0.24f, alpha), Mathf.Max(0.3f, radius) * 2f,
                Random.Range(0f, 360f), life, fadeFast: true);

        /// <summary>Faint worn script where a sigil lies on the ground.</summary>
        public static void HolyScript(Vector3 ground, Vector3 normal, float size, float life, float alpha = 0.16f) =>
            GroundMark.Spawn(ground, normal, SigilTex, true, HolySigil(alpha), size, Random.Range(0f, 360f), life, rotate: 8f);

        private static float Envelope(float t, float rise, float hold, float fall)
        {
            if (t < rise) return Mathf.SmoothStep(0f, 1f, t / rise);
            float u = Mathf.Clamp01((t - rise - hold) / Mathf.Max(0.01f, fall));
            return Mathf.Pow(1f - u, 1.6f);
        }

        /// <summary>
        /// A soft, uneven shaft between two points that may move (<paramref name="ends"/> of time).
        /// <paramref name="r0"/> and <paramref name="r1"/> are its radii at the start and the end.
        /// </summary>
        public static WaterSurface HolyShaft(Transform parent, System.Func<float, (Vector3 a, Vector3 b)> ends, float r0, float r1,
            float alpha, float rise, float hold, float fall, Material mat = null, Color? color = null)
        {
            float seed = Random.value * 10f;
            Color tint = color ?? HolyGold;
            float cached = -1f;
            Vector3 a = default, axis = default, right = default, up = default;
            return WaterSurface.Spawn(parent, 20, 12, mat ? mat : ShaftMat, rise + hold + fall,
                (float u, float v, float t, out Vector3 p, out Color c) =>
                {
                    if (t != cached)
                    {
                        cached = t;
                        var e = ends(t);
                        a = e.a;
                        axis = e.b - e.a;
                        right = Vector3.Cross(Mathf.Abs(axis.normalized.y) > 0.9f ? Vector3.right : Vector3.up, axis).normalized;
                        up = Vector3.Cross(axis, right).normalized;
                    }
                    float ang = u * Mathf.PI * 2f;
                    float n = Mathf.PerlinNoise(Mathf.Cos(ang) * 1.3f + seed, Mathf.Sin(ang) * 1.3f + v * 2.5f - t * 0.6f);
                    float r = Mathf.Lerp(r0, r1, v) * (0.88f + n * 0.24f);
                    p = a + axis * v + (right * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * r;
                    c = new Color(tint.r, tint.g, tint.b, alpha * Envelope(t, rise, hold, fall));
                });
        }

        /// <summary>
        /// Holy light falling from above through the mist: a wide faint shaft around a narrower one,
        /// its leading end reaching the ground after <paramref name="fallTime"/>, dust lit inside it.
        /// </summary>
        public static void HolyPillar(Transform parent, Vector3 ground, float height, float radius, float alpha, float fallTime,
            float hold, float fade)
        {
            System.Func<float, (Vector3, Vector3)> ends = t =>
            {
                float u = fallTime > 0f ? Mathf.Clamp01(t / fallTime) : 1f;
                // Start = the foot (leading end), end = the sky.
                return (ground + Vector3.up * Mathf.Lerp(height * 0.75f, -0.15f, u), ground + Vector3.up * height);
            };
            HolyShaft(parent, ends, radius * 0.85f, radius * 0.5f, alpha * 0.5f, 0.17f, hold, fade);
            HolyShaft(parent, ends, radius * 0.3f, radius * 0.2f, alpha * 0.75f, 0.15f, hold * 0.7f, fade * 0.7f, null, HolyPale);
            HolyColumnDust(ground + Vector3.up * Mathf.Min(height, 4f) * 0.5f, radius * 0.55f, Mathf.Min(height, 4f), 50, 1f + hold);
        }

        /// <summary>A soft pointed spindle lying along the parent's Z, fading to nothing at its outline.</summary>
        public static void HolySpindle(Transform parent, float width, float length, float alpha, Color color)
        {
            if (spindle == null) spindle = SpindleMesh();
            var go = new GameObject("Spindle");
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(width, width, length);
            var mesh = Object.Instantiate(spindle);
            var colors = new Color[mesh.vertexCount];
            for (int i = 0; i < colors.Length; i++) colors[i] = new Color(color.r, color.g, color.b, alpha);
            mesh.colors = colors;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = SpindleMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.AddComponent<DestroyMeshOnDestroy>().Mesh = mesh;
        }

        private static Mesh spindle;
        private static Material spindleMat;

        private static Material SpindleMat => spindleMat ? spindleMat
            : spindleMat = LightMat("HS_Spindle", 5f, 3f, 3f, 0.35f, 1.4f, 0f, 0.2f, 0.2f, 0.1f);

        /// <summary>Unit spindle (width 1, length 1) along Z. uv: x along, y around.</summary>
        private static Mesh SpindleMesh()
        {
            const int Around = 14, Along = 12;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i <= Along; i++)
            {
                float s = i / (float)Along;
                // Point ahead is sharper than the tail behind.
                float r = 0.5f * Mathf.Sin(Mathf.PI * Mathf.Pow(s, 1.35f));
                for (int k = 0; k <= Around; k++)
                {
                    float a = k / (float)Around * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, s - 0.6f));
                    uv.Add(new Vector2(s, k / (float)Around));
                    if (i == Along || k == Around) continue;
                    int b = i * (Around + 1) + k, c = b + Around + 1;
                    t.AddRange(new[] { b, b + 1, c, b + 1, c + 1, c });
                }
            }
            var m = new Mesh { name = "HS_Spindle" };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Dust motes hanging in a shaft, slowly sinking.</summary>
        public static void HolyColumnDust(Vector3 center, float radius, float height, int count, float life)
        {
            var ps = HolyGrains(center, Vector3.up, count, new Vector2(0f, 0.08f), new Vector2(0.012f, 0.028f),
                new Vector2(life * 0.7f, life * 1.5f), 0f, 0.1f, 0.012f, 0.5f);
            if (ps == null) return;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.rotation = Vector3.zero;
            ps.transform.rotation = Quaternion.identity;
            shape.scale = new Vector3(radius * 1.6f, height, radius * 1.6f);
        }

        /// <summary>Light drawn inward to the hand before it leaves.</summary>
        public static void HolyGather(Vector3 pos, float power)
        {
            var ps = HolyGrains(pos, Vector3.up, Mathf.RoundToInt(16 * power), new Vector2(-1.3f, -0.7f), new Vector2(0.006f, 0.014f),
                new Vector2(0.18f, 0.3f), 0f, 0.26f, 0f, 0f);
            if (ps != null) { var n = ps.noise; n.enabled = false; }
            HolyLights.Flare(pos + Vector3.up * 0.15f, 1.2f * power, 4f, 0.15f, 0.05f, 0.35f);
        }

        /// <summary>
        /// Where the light lands: a soft pressure bloom that lights the ground and mist, grains thrown
        /// out, and a faint warm mark left on the stone.
        /// </summary>
        public static void HolyBloom(Vector3 point, Vector3 normal, float radius, float power, float weight = 1f)
        {
            if (normal.sqrMagnitude < 1e-4f) normal = Vector3.up;
            float r = Mathf.Clamp(radius, 0.4f, 5f);
            float k = Mathf.Clamp(Mathf.Sqrt(power * weight), 0.6f, 2f);
            HolyGrains(point + normal * 0.15f, normal, Mathf.RoundToInt(75 * k * weight), new Vector2(1f, 3.5f + r), new Vector2(0.018f, 0.048f),
                new Vector2(0.8f, 2.4f), 80f, 0.15f, 0.3f);
            HolyHaze(point + normal * 0.2f, normal, Mathf.RoundToInt(7 * k), new Vector2(0.2f, 0.9f), new Vector2(0.5f, 1.1f) * r,
                new Vector2(0.9f, 1.8f), 70f, r * 0.25f, 0.16f);
            var ring = HolyHaze(point + normal * 0.15f, normal, Mathf.RoundToInt(10 * k), new Vector2(r * 1.3f, r * 2.2f), new Vector2(0.5f, 1f) * Mathf.Clamp(r * 0.7f, 0.5f, 2f),
                new Vector2(0.7f, 1.3f), 0f, r * 0.15f, 0.15f, 2.6f);
            if (ring != null)
            {
                var shape = ring.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = Mathf.Max(0.05f, r * 0.15f);
                shape.radiusThickness = 0f;
            }
            HolyLights.Flare(point + normal * 0.9f, 4.5f * power * weight, 5f + r * 2.4f, 0.16f, 0.1f, 0.9f);
            if (WorldFx.FindGround(point, 2.5f, out var ground, out var gn)) HolyMark(ground, gn, r * 0.9f);
            DriftingMist.Disturb(point, r * 2f, 2f * k, 0.3f);
        }

        /// <summary>Lit ground with rising motes: the lasting patch of the Zone.</summary>
        public static void HolyField(Transform root, float radius, float duration)
        {
            Vector3 c = root.position;
            HolyMark(c, Vector3.up, radius * 1.15f, 0.42f, duration * 1.6f);
            HolyScript(c, Vector3.up, radius * 2f, duration + 0.8f, 0.2f);
            var motes = HolyGrainEmitter(root, 48f * radius, new Vector2(1f, 2.2f), Vector2.zero, new Vector2(0.02f, 0.045f), radius, -0.04f);
            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var haze = HolyHazeEmitter(root, 6f * radius, new Vector2(1.6f, 2.6f), new Vector2(0f, 0.1f), new Vector2(0.7f, 1.4f), radius * 0.8f, 0.1f);
            var hs = haze.shape;
            hs.shapeType = ParticleSystemShapeType.Circle;
            hs.rotation = new Vector3(-90f, 0f, 0f);
            for (int i = 0; i < 5; i++)
            {
                Vector2 d = Random.insideUnitCircle * radius * 0.75f;
                Vector3 foot = c + new Vector3(d.x, -0.1f, d.y);
                float h = Random.Range(1.2f, 2.4f);
                HolyShaft(root, t => (foot, foot + Vector3.up * h), Random.Range(0.16f, 0.34f), 0.08f, 0.16f, 0.5f + i * 0.1f,
                    Mathf.Max(0f, duration - 1.2f), 0.7f);
            }
            HolyLights.Flare(c + Vector3.up * 1f, 5f, radius * 2.6f, 0.4f, duration - 0.4f, 0.8f);
        }
    }

    /// <summary>
    /// All holy light, made safe to look at in a headset (nothing may swing between light and dark
    /// more than three times a second). Callers ask for light each frame; one shared level rises
    /// over at least 0.15 s, falls smoothly, starts at most one new rise every
    /// <see cref="FlashGap"/> seconds and is split over at most <see cref="Slots"/> point lights,
    /// whose summed intensity is that level. It also dims the sun a little, gently, while asked.
    /// </summary>
    [DefaultExecutionOrder(210)]
    public class HolyLights : MonoBehaviour
    {
        private const int Slots = 4, MaxRequests = 64;
        private const float FlashGap = 0.4f, DecayTau = 0.45f, MergeDistance = 3f, Ceiling = 24f, MinRise = 0.15f;
        private const float DimDepth = 0.16f;

        private struct Request
        {
            public Vector3 Position;
            public float Intensity, Range, Attack;
        }

        private static HolyLights instance;
        private static readonly Request[] Requests = new Request[MaxRequests];
        private static int requestCount;
        private static float dimUntil;

        private readonly Light[] lights = new Light[Slots];
        private readonly float[] share = new float[Slots], wanted = new float[Slots], range = new float[Slots];
        private readonly Vector3[] position = new Vector3[Slots];
        private float level, lastRise = -10f, peak, dim, sunIntensity;
        private Light sun;

        private static void Ensure()
        {
            if (instance == null) instance = new GameObject("HolyLights").AddComponent<HolyLights>();
        }

        /// <summary>Asks for light this frame. Call every frame for as long as it should stay lit.</summary>
        public static void Add(Vector3 at, float intensity, float lightRange, float attack = MinRise)
        {
            if (intensity <= 0f || !Application.isPlaying) return;
            Ensure();
            if (requestCount >= MaxRequests) return;
            // Pulled toward the viewer: a light buried in a struck body would blow it out to white.
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 to = cam.transform.position - at;
                at += to.normalized * Mathf.Min(1f, to.magnitude * 0.25f);
            }
            Requests[requestCount++] = new Request { Position = at, Intensity = intensity, Range = lightRange, Attack = Mathf.Max(MinRise, attack) };
        }

        /// <summary>The surroundings dim a little for about this long.</summary>
        public static void Dim(float seconds)
        {
            if (!Application.isPlaying) return;
            Ensure();
            dimUntil = Mathf.Max(dimUntil, Time.time + seconds);
        }

        /// <summary>A light with a rise, a hold and a long fall, that needs no owner.</summary>
        public static void Flare(Vector3 at, float intensity, float lightRange, float rise, float hold, float fall)
        {
            if (!Application.isPlaying) return;
            var f = new GameObject("HolyFlare").AddComponent<HolyFlare>();
            f.transform.position = at;
            f.Init(intensity, lightRange, rise, hold, fall);
        }

        private void Awake()
        {
            for (int i = 0; i < Slots; i++)
            {
                var go = new GameObject("HolyLight");
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.color = Color.Lerp(VfxArt.HolyGold, VfxArt.HolyPale, 0.35f);
                l.enabled = false;
                lights[i] = l;
            }
            sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.enabled) { sun = l; break; }
            if (sun != null) sunIntensity = sun.intensity;
        }

        private void LateUpdate()
        {
            float max = 0f, sum = 0f, attack = MinRise;
            for (int i = 0; i < requestCount; i++)
            {
                sum += Requests[i].Intensity;
                if (Requests[i].Intensity <= max) continue;
                max = Requests[i].Intensity;
                attack = Requests[i].Attack;
            }
            float demand = Mathf.Min(Ceiling, max + Mathf.Min(max * 0.4f, (sum - max) * 0.2f));

            float now = Time.time, dt = Time.deltaTime;
            bool rising = now - lastRise < attack;
            if (demand > level + Mathf.Max(0.3f, level * 0.06f) && !rising && now - lastRise >= FlashGap)
            {
                lastRise = now;
                rising = true;
                peak = 0f;
            }
            if (rising && demand > level)
            {
                peak = Mathf.Max(peak, demand);
                level = Mathf.MoveTowards(level, demand, peak * dt / attack);
            }
            else if (demand < level) level = Mathf.Max(demand, level * Mathf.Exp(-dt / DecayTau));
            // Otherwise: over the flash limit, the light simply holds.
            if (level < 0.02f) level = 0f;

            Place(dt);
            requestCount = 0;

            if (sun == null) return;
            bool on = now < dimUntil;
            // Left alone while there is nothing to do, so other changes to the sun stand.
            if (!on && dim <= 0f) return;
            if (dim <= 0f) sunIntensity = sun.intensity;
            // Down over a quarter second, back over a full one.
            dim = Mathf.MoveTowards(dim, on ? 1f : 0f, dt / (on ? 0.25f : 1.1f));
            sun.intensity = sunIntensity * (1f - DimDepth * Mathf.SmoothStep(0f, 1f, dim));
        }

        private void Place(float dt)
        {
            for (int i = 0; i < Slots; i++) wanted[i] = 0f;
            for (int i = 0; i < requestCount; i++)
            {
                var r = Requests[i];
                int near = -1, free = 0;
                float best = MergeDistance * MergeDistance;
                for (int s = 0; s < Slots; s++)
                {
                    float d = (position[s] - r.Position).sqrMagnitude;
                    if ((share[s] > 0.01f || wanted[s] > 0f) && d < best)
                    {
                        best = d;
                        near = s;
                    }
                    if (share[s] + wanted[s] * 0.01f < share[free] + wanted[free] * 0.01f) free = s;
                }
                if (near < 0)
                {
                    near = free;
                    // A dark slot jumps to the new place; a busy one only takes the extra weight.
                    if (share[near] < 0.08f && wanted[near] <= 0f)
                    {
                        position[near] = r.Position;
                        range[near] = r.Range;
                    }
                }
                wanted[near] += r.Intensity;
                float blend = r.Intensity / wanted[near] * (1f - Mathf.Exp(-dt / 0.1f));
                position[near] = Vector3.Lerp(position[near], r.Position, blend);
                range[near] = Mathf.Lerp(range[near], r.Range, blend);
            }

            float total = 0f, asked = 0f;
            for (int i = 0; i < Slots; i++) asked += wanted[i];
            for (int i = 0; i < Slots; i++)
            {
                // With nothing asking, the shares freeze and the light dies where it was.
                if (asked > 0f) share[i] = Mathf.Lerp(share[i], wanted[i] / asked, 1f - Mathf.Exp(-dt / 0.15f));
                total += share[i];
            }
            for (int i = 0; i < Slots; i++)
            {
                var l = lights[i];
                float intensity = total > 0f ? level * share[i] / total : 0f;
                l.enabled = intensity > 0.01f;
                if (!l.enabled) continue;
                l.intensity = intensity;
                l.range = range[i];
                l.transform.position = position[i];
            }
        }

        private void OnDisable()
        {
            if (sun != null && dim > 0f) sun.intensity = sunIntensity;
            dim = 0f;
            requestCount = 0;
            dimUntil = 0f;
        }
    }

    /// <summary>Destroys a per-instance mesh with its owner.</summary>
    public class DestroyMeshOnDestroy : MonoBehaviour
    {
        public Mesh Mesh;
        private void OnDestroy() { if (Mesh != null) Destroy(Mesh); }
    }

    /// <summary>One timed request to <see cref="HolyLights"/>.</summary>
    public class HolyFlare : MonoBehaviour
    {
        private float intensity, range, rise, hold, fall, t;

        public void Init(float intensity, float range, float rise, float hold, float fall)
        {
            this.intensity = intensity;
            this.range = range;
            this.rise = Mathf.Max(0.15f, rise);
            this.hold = Mathf.Max(0f, hold);
            this.fall = Mathf.Max(0.1f, fall);
        }

        private void Update()
        {
            t += Time.deltaTime;
            // Asks for the full level during the rise; the shared level shapes the climb.
            float k = t < rise + hold ? 1f : Mathf.Pow(Mathf.Clamp01(1f - (t - rise - hold) / fall), 1.5f);
            HolyLights.Add(transform.position, intensity * k, range, rise);
            if (t >= rise + hold + fall) Destroy(gameObject);
        }
    }

    /// <summary>
    /// Turns a form's own point light into requests to <see cref="HolyLights"/>. The component it
    /// reads stays off; whatever the form writes each frame is low-passed.
    /// </summary>
    public class HolyFeed : MonoBehaviour
    {
        private Light source;
        private float smooth = -1f;

        private void Awake()
        {
            source = GetComponent<Light>();
            source.enabled = false;
        }

        private void LateUpdate()
        {
            source.enabled = false;
            smooth = smooth < 0f ? source.intensity : Mathf.Lerp(smooth, source.intensity, 1f - Mathf.Exp(-Time.deltaTime / 0.2f));
            HolyLights.Add(transform.position, smooth * 0.55f, source.range);
        }
    }
}
