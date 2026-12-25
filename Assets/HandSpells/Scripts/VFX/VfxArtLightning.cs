using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Realistic electricity: materials, scorch art and the presets built on <see cref="LightningBolt"/>.
    /// Everything here is used only with the realistic look (see <see cref="Volt"/>).
    /// </summary>
    public static partial class VfxArt
    {
        /// <summary>True for an electric element in the realistic look. Fire keeps its own look in fusions.</summary>
        public static bool Volt(EnvFlags env) => Realistic && (env & EnvFlags.Shock) != 0 && (env & EnvFlags.Heat) == 0;

        private static Material boltCore, boltHalo, sparkMat;
        private static Texture2D boltCoreTex, boltHaloTex, ionTex;
        private static Material ionMat;

        /// <summary>Faint wisps of ionised air (the lightning ward's shell).</summary>
        public static Material IonMat => ionMat ? ionMat : ionMat = VfxKit.MakeParticleMaterial("HS_Ion",
            ionTex ? ionTex : ionTex = IonTexture(), true, 1f);

        private static Texture2D IonTexture()
        {
            var tex = new Texture2D(128, 128, TextureFormat.RGBA32, true) { name = "HS_IonTex", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[128 * 128];
            for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                float r = new Vector2(x - 63.5f, y - 63.5f).magnitude / 63.5f;
                float n = Mathf.PerlinNoise(x * 0.045f + 7f, y * 0.045f) * 0.65f + Mathf.PerlinNoise(x * 0.13f, y * 0.13f + 3f) * 0.35f;
                // Ridged noise: threads, not a round blob.
                float thread = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(n - 0.5f) * 4f), 2f);
                float a = Mathf.Clamp01(1f - r) * Mathf.Clamp01(0.25f * n + thread);
                px[y * 128 + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Thin hot channel: hard edge, uneven brightness along its length.</summary>
        public static Material BoltCoreMat => boltCore ? boltCore : boltCore = VfxKit.MakeParticleMaterial("HS_BoltCore",
            boltCoreTex ? boltCoreTex : boltCoreTex = BoltTexture("HS_BoltCoreTex", 3.5f, 0.35f), true, 3.2f);

        /// <summary>Narrow falloff of ionised air around the channel.</summary>
        public static Material BoltHaloMat => boltHalo ? boltHalo : boltHalo = VfxKit.MakeParticleMaterial("HS_BoltHalo",
            boltHaloTex ? boltHaloTex : boltHaloTex = BoltTexture("HS_BoltHaloTex", 8f, 0f), true, 1.7f);

        private static Texture2D BoltTexture(string name, float sharp, float grain)
        {
            var tex = new Texture2D(128, 32, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[128 * 32];
            for (int y = 0; y < 32; y++)
            {
                float v = Mathf.Abs(y / 31f - 0.5f) * 2f;
                for (int x = 0; x < 128; x++)
                {
                    float n = 1f - grain + 2f * grain * Mathf.PerlinNoise(x * 0.11f, 3.7f);
                    float a = sharp < 5f
                        ? Mathf.Clamp01(Mathf.Exp(-v * v * sharp) * n * 1.15f)
                        : Mathf.Exp(-v * sharp * 0.55f) * (1f - v);
                    px[y * 128 + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Hot metal-like speck: white, cooling to orange and dull red.</summary>
        public static Material SparkMat
        {
            get
            {
                Sync();
                if (sparkMat) return sparkMat;
                sparkMat = VfxKit.MakeParticleMaterial("HS_Spark", VfxKit.HotDot, true, 4f);
                VfxKit.Register(sparkMat, VfxKit.Kind.Ember);
                return sparkMat;
            }
        }

        /// <summary>A spray of hot sparks that fall, bounce and cool.</summary>
        public static void SparkSpray(Vector3 pos, Vector3 dir, int count, float speed)
        {
            if (count <= 0) return;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 0f ? dir : Vector3.up), new BurstSpec
            {
                Count = count, ColorA = new Color(1f, 0.97f, 0.9f), ColorB = new Color(1f, 0.82f, 0.55f),
                Speed = new Vector2(speed * 0.25f, speed), Size = new Vector2(0.012f, 0.03f), Life = new Vector2(0.35f, 1.3f),
                Gravity = 1.6f, ConeAngle = 75f, Radius = 0.05f, Drag = 0.6f, Collide = true, Material = SparkMat
            });
            Stretch(ps, 0.018f);
        }

        private static void Stretch(ParticleSystem ps, float velocityScale) => VfxKit.Stretch(ps, velocityScale, 1.2f);

        /// <summary>A small puff of grey-brown smoke and dust where a discharge grounds.</summary>
        public static void Puff(Vector3 point, float size)
        {
            Behind(VfxKit.Burst(point + Vector3.up * 0.1f, Quaternion.LookRotation(Vector3.up), new BurstSpec
            {
                Count = 5, ColorA = new Color(0.33f, 0.29f, 0.26f, 0.6f), ColorB = new Color(0.2f, 0.18f, 0.17f, 0.45f),
                Speed = new Vector2(0.2f, 1f), Size = new Vector2(0.3f, 0.7f) * size, Life = new Vector2(1.2f, 2.4f),
                Gravity = -0.04f, ConeAngle = 65f, Radius = 0.1f * size, Drag = 1.8f, Noise = 0.25f, Material = SmokeMat
            }));
        }

        /// <summary>A discharge between two points: chains, reactions, puddles.</summary>
        public static LightningBolt Zap(Vector3 from, Vector3 to, Color color, float duration, float light = 3f)
        {
            float len = Vector3.Distance(from, to);
            var spec = BoltSpec.Default(color);
            spec.Width = Mathf.Clamp(0.008f + len * 0.004f, 0.006f, 0.03f);
            spec.Branches = len > 1f ? 3 : len > 0.3f ? 1 : 0;
            spec.Afterglow = Mathf.Max(0.06f, duration);
            spec.Light = light;
            spec.LightRange = 2f + len;
            return LightningBolt.Fire(from, to, spec);
        }

        private static readonly Vector3[] GroundSteps = new Vector3[6];

        /// <summary>A discharge running along the floor: it follows the ground, so paving never swallows it.</summary>
        public static void GroundBolt(Vector3 from, Vector3 to, in BoltSpec spec)
        {
            for (int i = 0; i < GroundSteps.Length; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / (GroundSteps.Length - 1f));
                if (WorldFx.FindGround(p, 1.5f, out var floor, out _)) p.y = floor.y + 0.09f;
                GroundSteps[i] = p;
            }
            // A wandering path: ground current follows cracks and damp, never a ruled line with a ripple on it.
            Vector3 side = Vector3.Cross(Vector3.up, to - from).normalized;
            float wander = 0f, span = Vector3.Distance(from, to);
            for (int i = 1; i < GroundSteps.Length - 1; i++)
            {
                wander = wander * 0.55f + Random.Range(-0.13f, 0.13f) * Mathf.Min(span, 4f);
                GroundSteps[i] += side * wander;
            }
            // The first end may hang in the air (the point of contact).
            GroundSteps[0] = from;
            LightningBolt.Fire(GroundSteps, GroundSteps.Length, spec);
        }

        /// <summary>Ground strike spreading from an impact: forked channels, sparks, smoke and crawling leftovers.</summary>
        public static void ShockImpact(Vector3 point, Vector3 normal, float radius, float w, float power, Color color)
        {
            if (normal.sqrMagnitude < 1e-4f) normal = Vector3.up;
            Vector3 from = point + normal * 0.12f;
            float floor = WorldFx.FindGround(point, 2.5f, out var ground, out _) ? ground.y : point.y;
            int n = Mathf.Clamp(Mathf.RoundToInt(2.5f + 1.6f * w), 3, 7);
            float spin = Random.Range(0f, 360f);
            for (int i = 0; i < n; i++)
            {
                float a = spin + i * 360f / n + Random.Range(-35f, 35f);
                Vector3 end = point + Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius * Random.Range(0.5f, 1.3f);
                end.y = floor + 0.03f;
                var spec = BoltSpec.Default(color);
                spec.Width = 0.02f * Mathf.Sqrt(w) * Random.Range(0.6f, 1.2f);
                spec.Branches = 2;
                spec.Roughness = 0.3f;
                spec.Lift = 0.12f * radius;
                if (i == 0)
                {
                    spec.Light = 5f * power * w;
                    spec.LightRange = 4f + radius * 3f;
                    spec.LightAt = point + normal * 0.9f;
                }
                GroundBolt(from, end, spec);
            }
            SparkSpray(from, normal, Mathf.RoundToInt(16 * power * w), 6f);
            Puff(point, Mathf.Clamp(radius * 0.8f, 0.6f, 2f));
            ArcCrawler.Ground(new Vector3(point.x, floor, point.z), radius * 0.9f, 0.5f + 0.2f * w, color);
        }

        /// <summary>Short arcs crawling over a struck target.</summary>
        public static void CrawlTarget(IDamageable target, float seconds, Color color) => ArcCrawler.Target(target, seconds, color);

        #region Scorch (Lichtenberg figure)

        private static Texture2D[] licht, lichtGlow;

        /// <summary>Branching burn mark and its thin ember core. Two variants each.</summary>
        public static void LichtenbergMark(Vector3 ground, Vector3 normal, float radius, bool strong)
        {
            WarmLightning();
            int k = Random.Range(0, 2);
            float spin = Random.Range(0f, 360f);
            float size = Mathf.Clamp(radius * (strong ? 2.2f : 1.3f), 0.5f, 7f);
            GroundMark.Spawn(ground, normal, licht[k], false, new Color(1f, 1f, 1f, strong ? 0.95f : 0.7f), size, spin, strong ? 30f : 12f);
            if (strong)
                GroundMark.Spawn(ground, normal, lichtGlow[k], true, new Color(2.4f, 1.1f, 0.3f, 0.95f), size, spin, 2.6f,
                    fadeFast: true, coolTo: new Color(0.7f, 0.08f, 0.02f, 0.9f));
        }

        /// <summary>Draws the scorch textures ahead of the first strike, so it does not hitch.</summary>
        private static void WarmLightning()
        {
            if (licht != null && licht[0]) return;
            licht = new Texture2D[2];
            lichtGlow = new Texture2D[2];
            for (int i = 0; i < 2; i++) MakeLichtenberg(512, 11 + i * 17, out licht[i], out lichtGlow[i]);
        }

        private static void MakeLichtenberg(int size, int seed, out Texture2D burnt, out Texture2D glow)
        {
            var rnd = new System.Random(seed);
            var mask = new float[size * size];
            var hot = new float[size * size];
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            void Dot(float[] buf, float x, float y, float r, float v)
            {
                int x0 = Mathf.Max(0, (int)(x - r - 1)), x1 = Mathf.Min(size - 1, (int)(x + r + 1));
                int y0 = Mathf.Max(0, (int)(y - r - 1)), y1 = Mathf.Min(size - 1, (int)(y + r + 1));
                for (int py = y0; py <= y1; py++)
                for (int px = x0; px <= x1; px++)
                {
                    float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                    float a = Mathf.Clamp01(r + 0.5f - d) * v;
                    if (a > buf[py * size + px]) buf[py * size + px] = a;
                }
            }

            void Grow(Vector2 p, float angle, float length, float width, int depth)
            {
                float done = 0f, home = angle;
                while (done < length)
                {
                    float u = done / length;
                    angle = Mathf.LerpAngle(angle + R(-42f, 42f), home, 0.25f);
                    p += new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * 2.2f;
                    done += 2.2f;
                    float w = width * (1f - u * 0.8f);
                    float fade = Mathf.Clamp01((size * 0.49f - (p - new Vector2(size, size) * 0.5f).magnitude) / (size * 0.1f));
                    if (fade <= 0f) return;
                    Dot(mask, p.x, p.y, w * 0.6f, fade);
                    Dot(mask, p.x, p.y, w * 2.2f, fade * 0.22f); // browned halo
                    if (depth < 2) Dot(hot, p.x, p.y, Mathf.Max(0.3f, w * 0.22f), fade * (1f - u));
                    if (depth < 3 && rnd.NextDouble() < 0.09)
                        Grow(p, angle + R(25f, 60f) * (rnd.Next(2) == 0 ? -1f : 1f), length * (1f - u) * R(0.35f, 0.7f), w * 0.6f, depth + 1);
                }
            }

            var mid = new Vector2(size, size) * 0.5f;
            int trunks = 6;
            float start = R(0f, 360f);
            for (int i = 0; i < trunks; i++)
                Grow(mid, start + i * 360f / trunks + R(-25f, 25f), size * R(0.3f, 0.52f), size * R(0.012f, 0.018f), 0);
            Dot(mask, mid.x, mid.y, size * 0.025f, 0.95f);

            var a0 = new Color[size * size];
            var a1 = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                float r = (new Vector2(x, y) - mid).magnitude / size;
                float soot = Mathf.Clamp01(1f - r / 0.14f) * 0.55f * Mathf.PerlinNoise(x * 0.05f + seed, y * 0.05f);
                float c = 0.015f + 0.03f * Mathf.PerlinNoise(x * 0.11f, y * 0.11f);
                a0[i] = new Color(c, c * 0.85f, c * 0.75f, Mathf.Max(mask[i], soot));
                a1[i] = new Color(1f, 1f, 1f, hot[i] * Mathf.Clamp01(1.3f - r * 3f) * Mathf.Clamp01(Mathf.PerlinNoise(x * 0.04f, y * 0.04f) * 2.4f - 0.6f));
            }
            burnt = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "HS_Lichtenberg", wrapMode = TextureWrapMode.Clamp };
            burnt.SetPixels(a0);
            burnt.Apply(true);
            glow = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "HS_LichtenbergGlow", wrapMode = TextureWrapMode.Clamp };
            glow.SetPixels(a1);
            glow.Apply(true);
        }

        #endregion
    }

    /// <summary>Parameters of one discharge.</summary>
    public struct BoltSpec
    {
        public Color Color;
        public float Width;      // core width of the main channel
        public float Roughness;  // sideways kink as a fraction of segment length
        public int Branches;
        public int Strikes;      // 0 = 2 to 4
        public float Afterglow;
        public float Light, LightRange;
        public Vector3? LightAt;  // default: the far end
        public float Seek;       // > 0: some side branches reach for the ground or objects this far away
        public float Lift;       // arches the channel upward (arcs leaving a ground strike)
        public float Alpha;
        public Transform Owner;  // sustained bolts release themselves when it is destroyed
        public float MaxKink;    // largest sideways jump in meters, so long channels stay channels
        public bool ThinStart;   // pinched at the first end (channels leaving the hand, close to the eyes)
        public float FadeIn;     // seconds; arcs that keep coming fade over one another instead of popping
        public float LightAttack; // 0 = a hard flash; larger = a soft swell

        public static BoltSpec Default(Color color) => new BoltSpec
        {
            Color = color, Width = 0.02f, Roughness = 0.24f, Branches = 2, Afterglow = 0.12f, Alpha = 1f, MaxKink = 0.65f
        };
    }

    /// <summary>
    /// A jagged, branching discharge. It is at full brightness on its first frame, re-strikes along
    /// slightly different paths, then dims. <see cref="Hold"/> keeps one re-forming until released.
    /// Pooled: line renderers and buffers are reused, nothing is allocated while it runs.
    /// </summary>
    public class LightningBolt : MonoBehaviour
    {
        private const int MaxControls = 12, MaxSkeleton = 49, MaxMain = 129, MaxBranches = 7, BranchPoints = 17;
        // Line renderers alive over all bolts: past the soft mark bolts lose branches, past the hard one small arcs are skipped.
        private const int SoftLines = 70, HardLines = 110, Fades = 8;

        private static readonly Stack<LightningBolt> Pool = new Stack<LightningBolt>();
        private static AnimationCurve[] mainShapes, branchShapes, thinShapes;
        private static int liveLines;
        private static Camera eye;
        private static Gradient gradient;
        private static readonly GradientColorKey[] ColorKeys = new GradientColorKey[2];
        private static readonly GradientAlphaKey[] AlphaKeys = new GradientAlphaKey[Fades];
        private static readonly RaycastHit[] Rays = new RaycastHit[4];

        private readonly Vector3[] controls = new Vector3[MaxControls];
        private readonly Vector3[] skeleton = new Vector3[MaxSkeleton];
        private readonly Vector3[] main = new Vector3[MaxMain];
        private readonly Vector3[][] branch = new Vector3[MaxBranches][];
        private readonly int[] branchCount = new int[MaxBranches];
        private readonly LineRenderer[] branchLines = new LineRenderer[MaxBranches];
        private LineRenderer core, halo;
        private readonly float[] near = new float[Fades];
        private readonly float[] branchNear = new float[MaxBranches];

        private BoltSpec spec;
        private int controlCount, skeletonCount, mainCount, strikesLeft, strikeIndex, lines;
        private float t, next, endAt, level, age, nearest;
        private bool held, fresh, owned, active;

        /// <summary>Too many lines already: a small unlit arc is not worth two more.</summary>
        private static bool Crowded(in BoltSpec s) => liveLines >= HardLines && s.Light <= 0f && s.Width < 0.013f;

        public static LightningBolt Fire(Vector3 a, Vector3 b, in BoltSpec spec)
        {
            if (Crowded(spec)) return null;
            var bolt = Get();
            bolt.controls[0] = a;
            bolt.controls[1] = b;
            bolt.controlCount = 2;
            bolt.Begin(spec, false);
            return bolt;
        }

        public static LightningBolt Fire(Vector3[] points, int count, in BoltSpec spec)
        {
            if (Crowded(spec)) return null;
            var bolt = Get();
            bolt.Copy(points, count);
            bolt.Begin(spec, false);
            return bolt;
        }

        /// <summary>A sustained, constantly re-forming channel. Move it with <see cref="SetEnds"/>; end it with <see cref="Release"/>.</summary>
        public static LightningBolt Hold(Vector3 a, Vector3 b, in BoltSpec spec)
        {
            var bolt = Get();
            bolt.controls[0] = a;
            bolt.controls[1] = b;
            bolt.controlCount = 2;
            bolt.Begin(spec, true);
            return bolt;
        }

        public void SetEnds(Vector3 a, Vector3 b)
        {
            Vector3 da = a - controls[0], db = b - controls[controlCount - 1];
            controls[0] = a;
            controls[controlCount - 1] = b;
            // The shape follows at once; it is re-formed on the next beat.
            if (mainCount < 2 || (da.sqrMagnitude < 1e-6f && db.sqrMagnitude < 1e-6f)) return;
            for (int i = 0; i < mainCount; i++) main[i] += Vector3.Lerp(da, db, i / (float)(mainCount - 1));
            core.SetPositions(main);
            halo.SetPositions(main);
        }

        public void Release()
        {
            if (!active || !held) return;
            held = false;
            strikesLeft = 0;
            endAt = t;
        }

        private void Copy(Vector3[] points, int count)
        {
            controlCount = Mathf.Clamp(count, 2, MaxControls);
            for (int i = 0; i < controlCount; i++)
                controls[i] = points[Mathf.RoundToInt(i * (count - 1) / (float)(controlCount - 1))];
        }

        private static LightningBolt Get()
        {
            while (Pool.Count > 0)
            {
                var pooled = Pool.Pop();
                if (pooled == null) continue;
                pooled.gameObject.SetActive(true);
                return pooled;
            }
            var go = new GameObject("Bolt");
            var bolt = go.AddComponent<LightningBolt>();
            bolt.Build();
            return bolt;
        }

        private void Build()
        {
            if (mainShapes == null)
            {
                mainShapes = new AnimationCurve[8];
                for (int i = 0; i < mainShapes.Length; i++) mainShapes[i] = Shape(1f, 0.45f);
                branchShapes = new AnimationCurve[6];
                for (int i = 0; i < branchShapes.Length; i++) branchShapes[i] = Shape(0.85f, 0.04f);
                thinShapes = new AnimationCurve[4];
                for (int i = 0; i < thinShapes.Length; i++)
                {
                    var c = Shape(1f, 0.6f);
                    var keys = c.keys;
                    keys[0].value = 0.12f;
                    keys[1].value *= 0.45f;
                    thinShapes[i] = new AnimationCurve(keys);
                }
            }
            halo = Line("Halo");
            core = Line("Core");
            for (int i = 0; i < MaxBranches; i++)
            {
                branch[i] = new Vector3[BranchPoints];
                branchLines[i] = Line("Branch");
            }
        }

        /// <summary>Uneven thickness from one end to the other.</summary>
        private static AnimationCurve Shape(float head, float tail)
        {
            var keys = new Keyframe[11];
            for (int i = 0; i < keys.Length; i++)
            {
                float u = i / (keys.Length - 1f);
                keys[i] = new Keyframe(u, Mathf.Lerp(head, tail, u * u) * Random.Range(0.3f, 1.55f));
            }
            return new AnimationCurve(keys);
        }

        private LineRenderer Line(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.enabled = false;
            return lr;
        }

        private void Begin(in BoltSpec s, bool sustain)
        {
            spec = s;
            held = sustain;
            owned = s.Owner != null;
            active = true;
            fresh = true;
            t = 0f;
            strikeIndex = 0;
            strikesLeft = (s.Strikes > 0 ? s.Strikes : Random.Range(2, 5)) - 1;
            next = Random.Range(0.032f, 0.055f);
            endAt = 0f;
            level = 1f;
            var coreMat = VfxArt.BoltCoreMat;
            core.sharedMaterial = coreMat;
            halo.sharedMaterial = VfxArt.BoltHaloMat;
            foreach (var b in branchLines) b.sharedMaterial = coreMat;
            age = 0f;
            Skeleton();
            Strike();
            Paint(First, 1f);
            Glow();
        }

        /// <summary>Brightness of the first frame: full, unless the arc fades in.</summary>
        private float First => spec.FadeIn > 0f ? 0.4f : 1f;

        private void Glow()
        {
            if (spec.Light <= 0f) return;
            LightningLights.Add(spec.LightAt ?? controls[controlCount - 1] + Vector3.up * 0.35f,
                spec.Light, spec.LightRange, spec.LightAttack > 0f ? spec.LightAttack : 0.04f);
        }

        private static void Split(Vector3 a, Vector3 b, int depth, float rough, float max, Vector3[] buffer, ref int count,
            float least = 0.15f, float teeth = 1f)
        {
            if (depth <= 0)
            {
                buffer[count++] = b;
                return;
            }
            Vector3 d = b - a;
            Vector3 side = Vector3.ProjectOnPlane(Random.onUnitSphere, d).normalized;
            // Uneven split and kink, so no two teeth match.
            float kink = Random.value;
            // The finest levels kink harder, so no run between two corners stays a ruled line.
            float local = depth <= 2 ? rough * teeth : rough;
            Vector3 m = a + d * Random.Range(0.3f, 0.7f) + side * (Mathf.Min(d.magnitude * local, max) * Mathf.Lerp(least, 1.3f, kink * kink));
            Split(a, m, depth - 1, rough, max, buffer, ref count, least, teeth);
            Split(m, b, depth - 1, rough, max, buffer, ref count, least, teeth);
        }

        private void Skeleton()
        {
            skeletonCount = 1;
            skeleton[0] = controls[0];
            for (int i = 0; i < controlCount - 1; i++)
            {
                int depth = controlCount > 4 ? 1 : 2;
                int before = skeletonCount;
                // Gentle at large scale, ragged at small scale.
                Split(controls[i], controls[i + 1], depth, spec.Roughness * 0.7f, spec.MaxKink, skeleton, ref skeletonCount);
                if (spec.Lift == 0f) continue;
                for (int k = before; k < skeletonCount - 1; k++)
                    skeleton[k] += Vector3.up * (spec.Lift * Mathf.Sin(Mathf.PI * k / (skeletonCount - 1f)));
            }
        }

        private void Strike()
        {
            float total = 0f;
            for (int i = 1; i < skeletonCount; i++) total += Vector3.Distance(skeleton[i - 1], skeleton[i]);
            float step = Mathf.Max(0.02f, total / 110f);
            float jitter = strikeIndex > 0 ? Mathf.Min(total * 0.018f, spec.MaxKink * 0.25f) : 0f;
            mainCount = 1;
            Vector3 prev = skeleton[0];
            main[0] = prev;
            for (int i = 1; i < skeletonCount; i++)
            {
                Vector3 p = skeleton[i];
                if (i < skeletonCount - 1) p += Random.insideUnitSphere * jitter;
                int depth = Mathf.Clamp(Mathf.RoundToInt(Mathf.Log(Mathf.Max(1f, Vector3.Distance(prev, p) / step), 2f)), 1, 5);
                // The point budget is shared out over the runs still to come: spent first come first
                // served, the last ones get none and are drawn as ruled lines.
                int share = (MaxMain - mainCount) / (skeletonCount - i);
                while (depth > 0 && (1 << depth) > share) depth--;
                Split(prev, p, depth, spec.Roughness * 1.05f, spec.MaxKink * 0.45f, main, ref mainCount, 0.25f, 1.4f);
                prev = p;
            }

            float width = spec.Width;
            var shapes = spec.ThinStart ? thinShapes : mainShapes;
            var shape = shapes[Random.Range(0, shapes.Length)];
            core.positionCount = halo.positionCount = mainCount;
            core.SetPositions(main);
            halo.SetPositions(main);
            core.widthCurve = halo.widthCurve = shape;

            // Fade the parts that pass close to the eyes (not the hair-thin arcs on the hand itself).
            if (eye == null) eye = Camera.main;
            nearest = 1f;
            for (int i = 0; i < Fades; i++)
            {
                near[i] = Near(main[i * (mainCount - 1) / (Fades - 1)]);
                nearest = Mathf.Min(nearest, near[i]);
            }

            liveLines -= lines;
            int wanted = Mathf.Min(spec.Branches, MaxBranches);
            wanted = Mathf.Min(wanted, liveLines < SoftLines ? MaxBranches : liveLines < HardLines - 15 ? 2 : 0);
            lines = 2;
            Vector3 end = main[mainCount - 1];
            for (int i = 0; i < MaxBranches; i++)
            {
                branchCount[i] = 0;
                if (i >= wanted) continue;
                // Later branches often fork off an earlier one.
                bool fork = i >= 2 && Random.value < 0.5f && branchCount[i - 1] > 4;
                Vector3[] from = fork ? branch[i - 1] : main;
                int count = fork ? branchCount[i - 1] : mainCount;
                int at = Mathf.Clamp((int)(Random.Range(0.08f, 0.85f) * count), 1, count - 2);
                if (count < 3) continue;
                Vector3 origin = from[at];
                Vector3 ahead = fork ? from[count - 1] - origin : end - origin;
                if (ahead.sqrMagnitude < 1e-5f) ahead = Vector3.down;
                Vector3 axis = Vector3.Cross(ahead, Random.onUnitSphere).normalized;
                Vector3 dir = Quaternion.AngleAxis(Random.Range(28f, 70f), axis) * ahead.normalized;
                // Kept short: a long fork drawn with a few points can only be a ruled zigzag.
                float length = Mathf.Min(total * Random.Range(0.08f, fork ? 0.18f : 0.36f), Random.Range(0.5f, 1.3f));
                Vector3 tip = origin + dir * length;
                if (spec.Seek > 0f && i < 3)
                {
                    Vector3 seek = (Vector3.down * 1.2f + Random.insideUnitSphere).normalized;
                    int n = Physics.RaycastNonAlloc(origin, seek, Rays, spec.Seek, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    if (n > 0) tip = Rays[0].point;
                }
                branch[i][0] = origin;
                int c = 1;
                // A side branch is crooked all the way out: its kinks grow with its length and none is near straight.
                float reach = Vector3.Distance(origin, tip);
                Split(origin, tip, 4, Mathf.Max(0.3f, spec.Roughness * 1.25f), Mathf.Min(spec.MaxKink * 0.6f, reach * 0.18f),
                    branch[i], ref c, 0.45f, 1.3f);
                branchCount[i] = c;
                lines++;
                branchNear[i] = Near(branch[i][c / 2]);
                var line = branchLines[i];
                line.positionCount = c;
                line.SetPositions(branch[i]);
                line.widthCurve = branchShapes[Random.Range(0, branchShapes.Length)];
                line.widthMultiplier = width * (fork ? 0.22f : 0.4f) * Random.Range(0.6f, 1.3f);
            }
            liveLines += lines;
        }

        private float Near(Vector3 p)
        {
            if (eye == null || spec.Width < 0.004f) return 1f;
            return Mathf.Lerp(0.3f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 2.6f, Vector3.Distance(eye.transform.position, p))));
        }

        private void Tint(LineRenderer line, Color color, float alpha)
        {
            ColorKeys[0] = new GradientColorKey(color, 0f);
            ColorKeys[1] = new GradientColorKey(color, 1f);
            for (int i = 0; i < Fades; i++) AlphaKeys[i] = new GradientAlphaKey(alpha * near[i], i / (Fades - 1f));
            if (gradient == null) gradient = new Gradient();
            gradient.SetKeys(ColorKeys, AlphaKeys);
            line.colorGradient = gradient;
        }

        private void Paint(float brightness, float widthScale)
        {
            float a = brightness * spec.Alpha;
            Color tint = VfxKit.Ldr(spec.Color);
            Color hot = Color.Lerp(Color.white, tint, 0.14f);
            hot.a = a;
            // The afterglow drifts to violet.
            // The air around it is a deeper blue-violet than the element's pale glow.
            Color deep = new Color(tint.r * 0.55f, tint.g * 0.5f, tint.b, 1f);
            Color air = Color.Lerp(new Color(0.42f, 0.18f, 1f), deep, Mathf.Clamp01(brightness * 1.3f));
            core.enabled = halo.enabled = a > 0.01f;
            Tint(core, hot, a);
            Tint(halo, air, a * 0.45f);
            // Channels near the face are also drawn narrower, so they do not read as flat ribbons.
            float w = spec.Width * widthScale * Mathf.Lerp(0.5f, 1f, nearest);
            core.widthMultiplier = w;
            halo.widthMultiplier = w * 8f;
            Color side = Color.Lerp(Color.white, tint, 0.6f);
            for (int i = 0; i < MaxBranches; i++)
            {
                var line = branchLines[i];
                line.enabled = branchCount[i] > 1 && a > 0.01f;
                if (!line.enabled) continue;
                side.a = a * 0.5f * branchNear[i];
                line.startColor = line.endColor = side;
            }
        }

        private void Update()
        {
            if (!active) return;
            // The first frame stays at full brightness.
            if (fresh) { fresh = false; return; }
            t += Time.deltaTime;
            // The shape keeps re-forming; the brightness does not blink (it only fades in, then only falls).
            float fade = spec.FadeIn > 0f ? Mathf.Lerp(First, 1f, t / spec.FadeIn) : 1f;
            if (held)
            {
                if (owned && spec.Owner == null) { Release(); return; }
                if (t >= next)
                {
                    next = t + Random.Range(0.05f, 0.085f);
                    if (strikeIndex++ % 3 == 0) Skeleton();
                    Strike();
                    Paint(fade, 1f);
                }
                else if (fade < 1f) Paint(fade, 1f);
                Glow();
                return;
            }
            // One peak of light, asked for only at the start; the shared level does the decay.
            if (t < 0.05f) Glow();
            if (strikesLeft > 0)
            {
                if (t >= next)
                {
                    strikesLeft--;
                    strikeIndex++;
                    next = t + Random.Range(0.035f, 0.065f);
                    Strike();
                    level *= Random.Range(0.86f, 0.96f);
                    Paint(level * fade, 1f);
                    endAt = t + 0.025f;
                }
                else if (fade < 1f) Paint(level * fade, 1f);
                return;
            }
            if (t < endAt)
            {
                Paint(level * fade, 1f);
                return;
            }
            if (endAt <= 0f) endAt = t;
            float u = (t - endAt) / Mathf.Max(0.16f, spec.Afterglow);
            if (u >= 1f)
            {
                Recycle();
                return;
            }
            Paint(level * fade * (1f - u) * (1f - u * u), Mathf.Lerp(1f, 0.45f, u));
        }

        private void Recycle()
        {
            active = false;
            core.enabled = halo.enabled = false;
            foreach (var b in branchLines) b.enabled = false;
            liveLines -= lines;
            lines = 0;
            gameObject.SetActive(false);
            Pool.Push(this);
        }

        private void OnDestroy() => liveLines -= lines;
    }

    /// <summary>Keeps spitting short arcs over a struck target or a patch of ground for a moment.</summary>
    public class ArcCrawler : MonoBehaviour
    {
        private static readonly Dictionary<IDamageable, ArcCrawler> OnTargets = new Dictionary<IDamageable, ArcCrawler>();

        private IDamageable target;
        private Collider[] colliders;
        private Vector3 center;
        private float radius, until, next;
        private Color color;

        public static void Ground(Vector3 center, float radius, float seconds, Color color)
        {
            var c = new GameObject("ArcCrawl").AddComponent<ArcCrawler>();
            c.center = center;
            c.radius = radius;
            c.color = color;
            c.until = Time.time + seconds;
            c.next = Time.time + 0.08f;
        }

        public static void Target(IDamageable target, float seconds, Color color)
        {
            if (!(target is Component body)) return;
            if (OnTargets.TryGetValue(target, out var running) && running != null)
            {
                running.until = Mathf.Max(running.until, Time.time + seconds);
                return;
            }
            var c = new GameObject("ArcCrawl").AddComponent<ArcCrawler>();
            c.target = target;
            c.colliders = body.GetComponentsInChildren<Collider>();
            c.color = color;
            c.until = Time.time + seconds;
            OnTargets[target] = c;
        }

        private void Update()
        {
            if (Time.time > until || (target != null && (target as Object) == null))
            {
                if (target != null) OnTargets.Remove(target);
                Destroy(gameObject);
                return;
            }
            if (Time.time < next) return;
            next = Time.time + Random.Range(0.07f, 0.13f);
            var spec = BoltSpec.Default(color);
            spec.Strikes = 1;
            spec.Branches = 1;
            spec.Afterglow = 0.16f;
            spec.FadeIn = 0.05f;
            spec.Roughness = 0.34f;
            if (target != null)
            {
                spec.Width = 0.008f;
                if (Surface(out var a) && Surface(out var b, a)) LightningBolt.Fire(a, b, spec);
                return;
            }
            Vector2 d = Random.insideUnitCircle * radius;
            Vector2 e = Random.insideUnitCircle.normalized * Random.Range(0.2f, 0.7f);
            Vector3 p = center + new Vector3(d.x, 0.08f, d.y);
            spec.Width = 0.009f;
            spec.Lift = 0.08f;
            LightningBolt.Fire(p, p + new Vector3(e.x, 0f, e.y), spec);
        }

        private bool Surface(out Vector3 point, Vector3? near = null)
        {
            point = default;
            if (colliders == null || colliders.Length == 0) return false;
            var col = colliders[Random.Range(0, colliders.Length)];
            if (col == null || !col.enabled) return false;
            var bounds = col.bounds;
            Vector3 aim = near ?? bounds.center + Vector3.Scale(Random.insideUnitSphere, bounds.extents);
            if (near.HasValue) aim += Random.insideUnitSphere * 0.4f;
            var cam = Camera.main;
            // Seen side of the body, so the arcs are not hidden inside it.
            Vector3 eye = cam != null ? (cam.transform.position - bounds.center).normalized : Vector3.back;
            Vector3 from = aim + (eye + Random.insideUnitSphere * 0.9f).normalized * 2f;
            if (!col.Raycast(new Ray(from, (aim - from).normalized), out var hit, 4f)) return false;
            point = hit.point + hit.normal * 0.025f;
            return true;
        }
    }

    /// <summary>
    /// A small ragged discharge around a moving point with a short jagged arc trailing behind it
    /// (bolt projectiles, sweeping blades). <see cref="Ground"/> makes it strike the floor as it goes.
    /// </summary>
    public class ArcWake : MonoBehaviour
    {
        private const int History = 7;
        private readonly Vector3[] path = new Vector3[History];
        private readonly Vector3[] points = new Vector3[History];
        private int count, head;
        private float radius, width, next, nextGround;
        private Color color;

        public float Ground;

        public static ArcWake Attach(GameObject go, float radius, float width, Color color)
        {
            var w = go.AddComponent<ArcWake>();
            w.radius = radius;
            w.width = width;
            w.color = color;
            return w;
        }

        private void LateUpdate()
        {
            Vector3 p = transform.position;
            LightningLights.Add(p, 4f, 4f); // steady: the arcs themselves cast none
            path[head] = p;
            head = (head + 1) % History;
            count = Mathf.Min(count + 1, History);
            if (Time.time < next) return;
            next = Time.time + Random.Range(0.04f, 0.065f);

            var spec = BoltSpec.Default(color);
            spec.Strikes = 1;
            spec.Afterglow = 0.14f;
            spec.FadeIn = 0.03f;
            spec.Roughness = 0.36f;
            spec.Branches = 1;
            spec.Width = width * 0.7f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 out1 = Random.onUnitSphere * radius * Random.Range(0.5f, 1.4f);
                LightningBolt.Fire(p - out1 * 0.25f, p + out1, spec);
            }
            if (count > 3)
            {
                for (int i = 0; i < count; i++) points[i] = path[(head - count + i + History) % History];
                if ((points[0] - p).sqrMagnitude > radius * radius)
                {
                    spec.Width = width;
                    spec.Branches = 6;
                    spec.Roughness = 0.42f;
                    spec.Afterglow = 0.08f;
                    LightningBolt.Fire(points, count, spec);
                    // A second, thinner path beside it: a torn sheet of discharge, not one drawn line.
                    for (int i = 0; i < count; i++) points[i] += Random.insideUnitSphere * radius * 0.8f;
                    spec.Width = width * 0.45f;
                    spec.Branches = 3;
                    LightningBolt.Fire(points, count, spec);
                }
            }
            if (Ground > 0f && Time.time >= nextGround && WorldFx.FindGround(p, Ground, out var floor, out _))
            {
                nextGround = Time.time + Random.Range(0.05f, 0.09f);
                Vector2 d = Random.insideUnitCircle * 0.6f;
                Vector3 end = floor + new Vector3(d.x, 0.02f, d.y);
                spec.Width = width * 0.8f;
                spec.Branches = 2;
                spec.Strikes = 2;
                LightningBolt.Fire(p, end, spec);
                VfxArt.SparkSpray(end, Vector3.up, 5, 3f);
                if (Random.value < 0.4f) VfxArt.LichtenbergMark(floor, Vector3.up, 0.4f, false);
            }
        }
    }

    /// <summary>Arcs crawling over an otherwise barely visible ellipsoid (the lightning ward).</summary>
    public class SurfaceArcs : MonoBehaviour
    {
        private const int Steps = 6;
        private readonly Vector3[] points = new Vector3[Steps];
        private Vector3 half;
        private Color color;
        private float next, until, grow, haze;
        private bool closed;
        private ParticleSystem ion;

        /// <param name="half">Half size of the surface along the transform's axes.</param>
        public static SurfaceArcs Attach(GameObject go, Vector3 half, float seconds, Color color, bool dome)
        {
            var s = go.AddComponent<SurfaceArcs>();
            s.half = half;
            s.color = color;
            s.closed = dome;
            s.until = Time.time + seconds;
            return s;
        }

        private Vector3 OnSurface(Vector3 dir)
        {
            dir.Normalize();
            if (!closed) dir.z = -Mathf.Abs(dir.z); // the face the caster looks at
            return transform.TransformPoint(Vector3.Scale(dir, half) * grow);
        }

        private void Update()
        {
            if (Time.time > until) return;
            grow = Mathf.MoveTowards(grow, 1f, Time.deltaTime / 0.2f);
            LightningLights.Add(transform.position, 2.5f, 4f);
            for (haze += Time.deltaTime * 45f; haze >= 1f; haze -= 1f) Haze();
            if (Time.time < next) return;
            next = Time.time + Random.Range(0.06f, 0.11f);
            Crawl();
            Crawl();
            Earth();
        }

        /// <summary>One faint, ragged patch of ionised air lying on the shell.</summary>
        private void Haze()
        {
            if (ion == null)
            {
                ion = VfxKit.NewSystem("Ion", VfxArt.IonMat, transform);
                var main = ion.main;
                main.loop = true;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var emission = ion.emission;
                emission.enabled = false;
                var shape = ion.shape;
                shape.enabled = false;
                var life = ion.colorOverLifetime;
                life.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
                life.color = g;
                ion.Play();
            }
            Vector3 p = OnSurface(Random.onUnitSphere);
            var cam = Camera.main;
            // Never a veil right in front of the eyes, nor behind the head.
            if (cam != null)
            {
                Vector3 to = p - cam.transform.position;
                if (to.sqrMagnitude < 1f || (closed && Vector3.Dot(to.normalized, cam.transform.forward) < 0.35f)) return;
                if (VfxArt.Realistic && VfxArt.ViewClear(p) < 0.6f) return;
            }
            // Uneven: most patches faint, some denser.
            float k = Random.value;
            var emit = new ParticleSystem.EmitParams
            {
                position = ion.transform.InverseTransformPoint(p),
                velocity = Vector3.zero,
                startSize = Random.Range(0.35f, 0.95f) * Mathf.Min(1.4f, half.magnitude),
                startLifetime = Random.Range(0.7f, 1.4f),
                rotation = Random.Range(0f, 360f),
                startColor = new Color(0.36f, 0.42f, 1f, 0.05f + 0.2f * k * k * k)
            };
            ion.Emit(emit, 1);
        }

        private void Crawl()
        {
            Vector3 dir = Random.onUnitSphere;
            if (!closed) dir.z = -Mathf.Abs(dir.z) * 0.6f;
            // A dome sits around the head: keep the arcs off the eyes.
            else dir.y = dir.y * 0.7f - 0.2f;
            Vector3 heading = Vector3.ProjectOnPlane(Random.onUnitSphere, dir).normalized;
            for (int i = 0; i < Steps; i++)
            {
                points[i] = OnSurface(dir);
                dir = (dir.normalized + (heading + Random.insideUnitSphere * 0.6f) * 0.17f).normalized;
            }
            // Never an arc across the middle of the view.
            if (VfxArt.Realistic)
                for (int i = 0; i < Steps; i++)
                    if (VfxArt.ViewClear(points[i]) < 0.35f) return;
            var spec = BoltSpec.Default(color);
            spec.Width = Random.Range(0.004f, 0.008f);
            spec.Branches = 3;
            spec.Strikes = Random.Range(1, 3);
            spec.Afterglow = 0.18f;
            spec.FadeIn = 0.05f;
            spec.Roughness = 0.26f;
            LightningBolt.Fire(points, Steps, spec);
        }

        /// <summary>Now and then the surface earths itself into the floor.</summary>
        private void Earth()
        {
            if (Random.value > 0.2f) return;
            Vector3 rim = OnSurface(new Vector3(Random.Range(-1f, 1f), -0.55f, Random.Range(-1f, 1f)));
            if (!WorldFx.FindGround(rim, 3f, out var floor, out _)) return;
            var spec = BoltSpec.Default(color);
            spec.Width = 0.012f;
            spec.FadeIn = 0.04f;
            LightningBolt.Fire(rim, floor, spec);
            VfxArt.SparkSpray(floor, Vector3.up, 4, 3f);
        }
    }

    /// <summary>
    /// All lightning light, made safe to look at in a headset (photosensitive seizures: nothing may
    /// swing between light and dark more than three times a second). Every discharge asks for light each
    /// frame; one shared level rises fast, falls smoothly (0.6 s to a tenth), starts at most one new
    /// flash every <see cref="FlashGap"/> seconds and is split over at most <see cref="Slots"/> point
    /// lights. The summed intensity of those lights always equals the shared level.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class LightningLights : MonoBehaviour
    {
        private const int Slots = 4, MaxRequests = 96;
        private const float FlashGap = 0.36f, DecayTau = 0.26f, MergeDistance = 3f, Ceiling = 40f;

        private struct Request
        {
            public Vector3 Position;
            public float Intensity, Range, Attack;
        }

        private static LightningLights instance;
        private static readonly Request[] Requests = new Request[MaxRequests];
        private static int requestCount;

        private readonly Light[] lights = new Light[Slots];
        private readonly float[] share = new float[Slots], wanted = new float[Slots], range = new float[Slots];
        private readonly Vector3[] position = new Vector3[Slots];
        private float level, lastFlash = -10f;

        /// <summary>Asks for light this frame. Call every frame for as long as it should stay lit.</summary>
        public static void Add(Vector3 at, float intensity, float lightRange, float attack = 0.04f)
        {
            if (intensity <= 0f || !Application.isPlaying) return;
            if (instance == null) instance = new GameObject("LightningLights").AddComponent<LightningLights>();
            if (requestCount >= MaxRequests) return;
            // Pulled toward the viewer: a light buried in a struck body would blow it out to white.
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 to = cam.transform.position - at;
                at += to.normalized * Mathf.Min(1.2f, to.magnitude * 0.3f);
            }
            Requests[requestCount++] = new Request { Position = at, Intensity = intensity, Range = lightRange, Attack = attack };
        }

        /// <summary>One flash that holds for a few frames, for things that are not alive long enough to ask.</summary>
        public static void Pulse(Vector3 at, float intensity, float lightRange) => Add(at, intensity, lightRange);

        private void Awake()
        {
            for (int i = 0; i < Slots; i++)
            {
                var go = new GameObject("LightningLight");
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.color = new Color(0.68f, 0.72f, 1f);
                l.enabled = false;
                lights[i] = l;
            }
        }

        private void LateUpdate()
        {
            float max = 0f, sum = 0f, attack = 0.04f;
            for (int i = 0; i < requestCount; i++)
            {
                sum += Requests[i].Intensity;
                if (Requests[i].Intensity <= max) continue;
                max = Requests[i].Intensity;
                attack = Requests[i].Attack;
            }
            // Many small arcs add a little, never a multiple of the biggest.
            float demand = Mathf.Min(Ceiling, max + Mathf.Min(max * 0.4f, (sum - max) * 0.15f));
            // A slow, shallow wander (under a tenth), so held light is not dead still.
            demand *= 0.96f + 0.08f * Mathf.PerlinNoise(Time.time * 1.7f, 0.3f);

            float now = Time.time;
            bool rising = now - lastFlash < Mathf.Max(0.1f, attack * 1.5f);
            if (demand > level * 1.04f && !rising && now - lastFlash >= FlashGap)
            {
                lastFlash = now;
                rising = true;
            }
            if (rising && demand > level) level = Mathf.MoveTowards(level, demand, demand * Time.deltaTime / attack);
            else if (demand < level) level = Mathf.Max(demand, level * Mathf.Exp(-Time.deltaTime / DecayTau));
            // Otherwise: over the flash limit, the light simply holds.
            if (level < 0.02f) level = 0f;

            Place();
            requestCount = 0;
        }

        private void Place()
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
                float blend = r.Intensity / wanted[near] * (1f - Mathf.Exp(-Time.deltaTime / 0.12f));
                position[near] = Vector3.Lerp(position[near], r.Position, blend);
                range[near] = Mathf.Max(range[near] * (1f - blend) + r.Range * blend, Mathf.Min(r.Range, range[near]));
            }

            float total = 0f, asked = 0f;
            for (int i = 0; i < Slots; i++) asked += wanted[i];
            for (int i = 0; i < Slots; i++)
            {
                // With nothing asking, the shares freeze and the light dies where it was.
                if (asked > 0f) share[i] = Mathf.Lerp(share[i], wanted[i] / asked, 1f - Mathf.Exp(-Time.deltaTime / 0.15f));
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

        private void OnDestroy() => requestCount = 0;
    }

    /// <summary>
    /// Turns a form's own point light into requests to <see cref="LightningLights"/>. The component it
    /// reads stays off; whatever the form writes each frame is low-passed, so no flutter gets through.
    /// </summary>
    public class LightningFeed : MonoBehaviour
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
            smooth = smooth < 0f ? source.intensity : Mathf.Lerp(smooth, source.intensity, 1f - Mathf.Exp(-Time.deltaTime / 0.25f));
            LightningLights.Add(transform.position, smooth, source.range);
        }
    }
}
