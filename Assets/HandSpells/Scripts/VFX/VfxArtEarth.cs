using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Realistic earth: broken rock (pooled), soil, gravel and lit dust. No glow anywhere.
    /// Used only with the realistic look (see <see cref="Terra"/>).
    /// </summary>
    public static partial class VfxArt
    {
        /// <summary>Plain stone in the realistic look. Fusions with heat, light, water etc. keep their own look.</summary>
        public static bool Terra(EnvFlags env) => Realistic && (env & EnvFlags.Solid) != 0 &&
            (env & (EnvFlags.Heat | EnvFlags.Shock | EnvFlags.Radiant | EnvFlags.Wet | EnvFlags.Cold | EnvFlags.Gust)) == 0;

        public static readonly Color DustLight = new Color(0.66f, 0.54f, 0.41f, 0.88f);
        public static readonly Color DustDark = new Color(0.38f, 0.32f, 0.26f, 0.75f);

        private static Material stoneMat, soilMat, gritMat;
        private static Texture2D gritTex;

        private static Material Tinted(string name, Color tint)
        {
            var m = new Material(RockMat) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);
            return m;
        }

        /// <summary>The scene's stone, a little darker and fully rough.</summary>
        public static Material StoneMat => stoneMat ? stoneMat : stoneMat = Tinted("HS_Stone", new Color(1.3f, 1.24f, 1.14f));
        /// <summary>Clods of dark earth.</summary>
        public static Material SoilMat => soilMat ? soilMat : soilMat = Tinted("HS_Soil", new Color(0.66f, 0.48f, 0.33f));

        private static Material earthDustMat;

        /// <summary>
        /// The smoke sheet as dry dust. Tinted above white: under this dim sky a plain lit puff comes out
        /// as dark as the floor and vanishes.
        /// </summary>
        public static Material EarthDustMat
        {
            get
            {
                if (earthDustMat) return earthDustMat;
                earthDustMat = MakeSmoke("HS_EarthDust");
                earthDustMat.SetColor("_BaseColor", new Color(1.6f, 1.45f, 1.27f, 1f));
                return earthDustMat;
            }
        }

        /// <summary>2x2 sheet of jagged pebbles, lit from the upper left: dense streams of gravel as billboards.</summary>
        public static Material GritMat
        {
            get
            {
                if (gritMat) return gritMat;
                gritMat = VfxKit.MakeLitParticle("HS_Grit", gritTex ? gritTex : gritTex = MakeGrit(128), 1f);
                return gritMat;
            }
        }

        private static Texture2D MakeGrit(int size)
        {
            int cell = size / 2;
            return Make(size, "HS_GritTex", (u, v) =>
            {
                int c = (u > 0.5f ? 1 : 0) + (v > 0.5f ? 2 : 0);
                float x = (u * 2f % 1f - 0.5f) * 2f, y = (v * 2f % 1f - 0.5f) * 2f;
                float a = Mathf.Atan2(y, x), r = Mathf.Sqrt(x * x + y * y);
                // A broken chip: straight sides between a few uneven corners, never a disc.
                int n = 3 + c % 3;
                float step = Mathf.PI * 2f / n;
                Vector2 Corner(int i)
                {
                    float ca = i * step + (Mathf.PerlinNoise(i * 2.3f + c * 4.1f, 0.7f) - 0.5f) * step * 1.1f;
                    float cr = 0.3f + Mathf.PerlinNoise(i * 3.7f + c * 5.3f, 0.3f) * 0.95f;
                    var p = new Vector2(Mathf.Cos(ca), Mathf.Sin(ca)) * Mathf.Min(0.95f, cr);
                    if (c % 2 == 0) p.y *= 0.55f; else p.x *= 0.65f;
                    return p;
                }
                var q = new Vector2(x, y);
                bool inside = false;
                float near = 2f;
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    Vector2 p0 = Corner(i), p1 = Corner(j);
                    if (p0.y > y != p1.y > y && x < (p1.x - p0.x) * (y - p0.y) / (p1.y - p0.y) + p0.x) inside = !inside;
                    Vector2 e = p1 - p0;
                    near = Mathf.Min(near, (q - p0 - e * Mathf.Clamp01(Vector2.Dot(q - p0, e) / e.sqrMagnitude)).magnitude);
                }
                float alpha = Mathf.Clamp01((inside ? near : -near) * cell * 0.5f + 0.5f);
                // Two flat faces, one catching the light and one not.
                float face = x * 0.6f - y * 0.8f > 0.05f ? -0.22f : 0.18f;
                float shade = Mathf.Clamp(0.62f + face + (Fbm(u * 24f, v * 24f, 3) - 0.5f) * 0.7f, 0.22f, 1f);
                return new Color(shade, shade, shade, alpha);
            }, TextureWrapMode.Clamp);
        }

        private static void PickFrame(ParticleSystem ps)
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
            col.color = Fade(0.01f, 0.85f);
            var sol = ps.sizeOverLifetime;
            sol.enabled = false;
        }

        private static readonly Color GritA = new Color(0.82f, 0.7f, 0.55f), GritB = new Color(0.46f, 0.39f, 0.31f);

        /// <summary>Fine gravel thrown as billboards (cheap, dense).</summary>
        public static ParticleSystem Grit(Vector3 pos, Vector3 dir, int count, Vector2 speed, Vector2 size, Vector2 life, float cone,
            float radius, float gravity = 1.4f)
        {
            if (count <= 0) return null;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.up), new BurstSpec
            {
                Count = count, ColorA = GritA, ColorB = GritB, Speed = speed, Size = size, Life = life, Gravity = gravity,
                ConeAngle = cone, Radius = radius, Drag = 0.3f, Material = GritMat
            });
            PickFrame(ps);
            return ps;
        }

        /// <summary>A looping source of falling gravel and soil.</summary>
        public static ParticleSystem GritEmitter(Transform parent, float rate, Vector2 life, Vector2 speed, Vector2 size, float radius,
            float gravity = 1.2f)
        {
            var ps = VfxKit.Emitter(parent, GritMat, rate, life, speed, size, GritA, GritB, false, radius);
            PickFrame(ps);
            var main = ps.main;
            main.gravityModifier = gravity;
            return ps;
        }

        private static readonly List<ParticleSystemVertexStream> SolidStreams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.Tangent
        };

        private static readonly Mesh[] chips = new Mesh[4];

        /// <summary>A flat-faced broken chip about one unit across: a few uneven corners, hard edges.</summary>
        private static Mesh ChipMesh(int variant)
        {
            if (chips[variant]) return chips[variant];
            var rnd = new System.Random(77 + variant * 31);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            // Two irregular points over and under an uneven ring of corners.
            int sides = 3 + variant % 3;
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i + R(-0.3f, 0.3f)) * Mathf.PI * 2f / sides;
                ring[i] = new Vector3(Mathf.Cos(a) * R(0.3f, 0.75f), R(-0.18f, 0.18f), Mathf.Sin(a) * R(0.3f, 0.75f));
            }
            Vector3 top = new Vector3(R(-0.2f, 0.2f), R(0.22f, 0.55f), R(-0.2f, 0.2f));
            Vector3 under = new Vector3(R(-0.2f, 0.2f), -R(0.2f, 0.5f), R(-0.2f, 0.2f));
            var v = new Vector3[sides * 6];
            var uv = new Vector2[v.Length];
            var colors = new Color[v.Length];
            var tris = new int[v.Length];
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % sides];
                int k = i * 6;
                v[k] = a; v[k + 1] = top; v[k + 2] = b;
                v[k + 3] = a; v[k + 4] = b; v[k + 5] = under;
            }
            for (int i = 0; i < v.Length; i++)
            {
                uv[i] = new Vector2(v[i].x + v[i].y * 0.5f, v[i].z + v[i].y * 0.5f);
                colors[i] = Color.white;
                tris[i] = i;
            }
            var mesh = new Mesh { name = "HS_Chip", vertices = v, uv = uv, colors = colors, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return chips[variant] = mesh;
        }

        /// <summary>Real little stones (3D, lit) that fly, bounce and come to rest.</summary>
        public static void Gravel(Vector3 pos, Vector3 dir, int count, Vector2 speed, Vector2 size, float cone = 60f, float radius = 0.2f,
            bool soil = false)
        {
            if (count <= 0) return;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.up), new BurstSpec
            {
                Count = count, ColorA = Color.white, ColorB = Color.white, Speed = speed, Size = size,
                Life = new Vector2(1.6f, 3.2f), Gravity = 1.6f, ConeAngle = cone, Radius = radius, Drag = 0.15f,
                Material = soil ? SoilMat : StoneMat
            });
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.SetMeshes(new[] { ChipMesh(0), ChipMesh(1), ChipMesh(2), ChipMesh(3) });
            r.alignment = ParticleSystemRenderSpace.World;
            r.enableGPUInstancing = false;
            r.SetActiveVertexStreams(SolidStreams);
            r.shadowCastingMode = ShadowCastingMode.On;
            var main = ps.main;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(size.x * 0.6f, size.y);
            main.startSizeY = new ParticleSystem.MinMaxCurve(size.x * 0.3f, size.y * 0.65f);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(size.x * 0.6f, size.y * 1.3f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
            var col = ps.colorOverLifetime;
            col.enabled = false;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)));
            VfxKit.Collide(ps, 0.22f, 0.5f);
        }

        /// <summary>Thick lit brown-grey dust: thrown, braked hard by the air, then hanging and drifting.</summary>
        public static ParticleSystem Dust(Vector3 pos, Vector3 dir, int count, Vector2 speed, Vector2 size, Vector2 life,
            float cone = 70f, float radius = 0.2f, float alpha = 1f)
        {
            if (count <= 0) return null;
            Color a = DustLight, b = DustDark;
            a.a *= alpha;
            b.a *= alpha;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.up), new BurstSpec
            {
                Count = count, ColorA = a, ColorB = b, Speed = speed, Size = size, Life = life, Gravity = 0.005f,
                ConeAngle = cone, Radius = radius, Drag = 2.6f, Noise = 0.18f, Material = EarthDustMat
            });
            Behind(ps);
            return ps;
        }

        public static ParticleSystem DustEmitter(Transform parent, float rate, Vector2 life, Vector2 speed, Vector2 size, float radius,
            float alpha = 0.8f)
        {
            Color a = DustLight, b = DustDark;
            a.a *= alpha;
            b.a *= alpha;
            var ps = VfxKit.Emitter(parent, EarthDustMat, rate, life, speed, size, a, b, false, radius);
            Behind(ps);
            return ps;
        }

        /// <summary>Soil pouring off rock that has just broken out of the ground.</summary>
        public static void SoilSpill(Vector3 at, float radius, float height, int count)
        {
            var ps = Grit(at + Vector3.up * height, Vector3.up, count, new Vector2(0.2f, 1.4f), new Vector2(0.025f, 0.075f),
                new Vector2(0.45f, 0.9f), 75f, radius, 1.1f);
            if (ps != null) ps.GetComponent<ParticleSystemRenderer>().sortingFudge = -1f;
            Dust(at + Vector3.up * height * 0.7f, Vector3.up, Mathf.Max(1, count / 8), new Vector2(0.1f, 0.7f), new Vector2(0.35f, 0.8f),
                new Vector2(1f, 2.2f), 80f, radius, 0.6f);
        }

        /// <summary>Cracked, turned-over ground.</summary>
        public static void CrackGround(Vector3 point, float radius, float life = 25f)
        {
            if (!WorldFx.FindGround(point, 2.5f, out var ground, out var normal)) return;
            var soil = GroundMark.Spawn(ground, normal, BurnTex, false, new Color(2.4f, 2f, 1.6f, 0.75f), radius * 2f, Random.Range(0f, 360f), life);
            soil.gameObject.AddComponent<GrowMark>().Init(0.3f, 0.25f);
            var crack = GroundMark.Spawn(ground + normal * 0.004f, normal, CrackTex, false, Color.white, radius * 2.3f, Random.Range(0f, 360f), life);
            crack.gameObject.AddComponent<GrowMark>().Init(0.2f, 0.3f);
        }

        /// <summary>A ring of broken slabs heaved up out of the floor, each tipped away from the center.</summary>
        public static void RaisedRing(Vector3 center, float radius, int count, float size, float delay, float hold, float spin = 0f,
            bool spill = true)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (spin + (i + Random.Range(-0.35f, 0.35f)) * 360f / count) * Mathf.Deg2Rad;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 at = center + outward * radius * Random.Range(0.85f, 1.15f);
                if (!WorldFx.FindGround(at + Vector3.up * 0.5f, 2.5f, out at, out _)) continue;
                float s = size * Random.Range(0.55f, 1.35f);
                var rot = Quaternion.LookRotation(outward) * Quaternion.Euler(Random.Range(15f, 45f), Random.Range(-30f, 30f), Random.Range(-20f, 20f));
                var rock = EarthRock.Raise(at, rot, new Vector3(s * Random.Range(0.8f, 1.2f), s * Random.Range(0.7f, 1.2f), s * Random.Range(0.35f, 0.6f)),
                    delay + Random.value * 0.05f, 0.14f, hold * Random.Range(0.8f, 1.15f));
                if (!spill) rock.Quiet();
            }
        }

        private static readonly RaycastHit[] StoneRays = new RaycastHit[8];
        private static float dustFallNext;

        /// <summary>The blow shakes dust loose from the stonework around it: thin falls from walls and arches.</summary>
        public static void StoneDustFall(Vector3 point, float reach = 9f)
        {
            if (Time.time < dustFallNext) return;
            dustFallNext = Time.time + 0.5f;
            int made = 0;
            for (int i = 0; i < 10 && made < 4; i++)
            {
                var d = Quaternion.Euler(0f, i * 36f + Random.Range(-15f, 15f), 0f) * Vector3.forward;
                Vector3 from = point + Vector3.up * Random.Range(1.8f, 3.6f);
                if (!Physics.Raycast(from, d, out var hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider.attachedRigidbody != null || hit.collider.GetComponentInParent<IDamageable>() != null) continue;
                made++;
                var ps = DustEmitter(null, 14f, new Vector2(1f, 1.8f), Vector2.zero, new Vector2(0.15f, 0.45f), 0.25f, 0.55f);
                var main = ps.main;
                main.gravityModifier = 0.16f;
                main.stopAction = ParticleSystemStopAction.Destroy;
                ps.gameObject.AddComponent<TimedStop>().Init(hit.point + hit.normal * 0.15f, Random.Range(0.35f, 0.8f));
                var grit = GritEmitter(ps.transform, 10f, new Vector2(0.5f, 0.9f), Vector2.zero, new Vector2(0.015f, 0.035f), 0.2f, 1f);
                grit.gameObject.AddComponent<TimedStop>().Init(ps.transform.position, 0.6f);
            }
        }

        /// <summary>Rock landing: chunks that break off and bounce, gravel, a thick dust cloud, cracked and heaved ground.</summary>
        public static void EarthImpact(Vector3 point, Vector3 normal, float radius, float w)
        {
            if (normal.sqrMagnitude < 1e-4f) normal = Vector3.up;
            float k = Mathf.Clamp(Mathf.Sqrt(w), 0.55f, 1.8f);
            float r = Mathf.Clamp(radius, 0.4f, 3f);
            int chunks = Mathf.RoundToInt(7 * k);
            for (int i = 0; i < chunks; i++)
            {
                Vector3 v = normal * Random.Range(2.5f, 6f) + Random.insideUnitSphere * 3.5f;
                EarthRock.Toss(point + normal * 0.2f + Random.insideUnitSphere * r * 0.25f, v * Mathf.Lerp(0.8f, 1.2f, k - 0.8f),
                    Random.Range(0.1f, 0.3f) * k, Random.Range(3f, 5f));
            }
            Gravel(point + normal * 0.1f, normal, Mathf.RoundToInt(34 * k), new Vector2(2f, 7f), new Vector2(0.03f, 0.1f) * k, 65f, r * 0.25f);
            Gravel(point + normal * 0.1f, normal, Mathf.RoundToInt(14 * k), new Vector2(1.5f, 4.5f), new Vector2(0.06f, 0.14f) * k, 55f, r * 0.25f, true);
            Grit(point + normal * 0.1f, normal, Mathf.RoundToInt(80 * k), new Vector2(2f, 9f), new Vector2(0.02f, 0.07f), new Vector2(0.4f, 1.1f), 75f, r * 0.2f);
            // Three bodies of dust: a fast throw upward, a skirt rolling along the ground, a cloud that stays.
            Dust(point + normal * 0.25f, normal, Mathf.RoundToInt(9 * k), new Vector2(3f, 7f), new Vector2(0.55f, 1.2f) * k,
                new Vector2(1.4f, 2.6f), 35f, r * 0.2f);
            var cloud = Dust(point + normal * 0.3f, normal, Mathf.RoundToInt(11 * k), new Vector2(0.4f, 1.8f), new Vector2(1f, 2f) * k,
                new Vector2(2.8f, 4.8f), 80f, r * 0.45f, 0.8f);
            if (cloud != null)
            {
                var v = cloud.velocityOverLifetime;
                v.enabled = true;
                v.space = ParticleSystemSimulationSpace.World;
                v.x = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
                v.y = new ParticleSystem.MinMaxCurve(0f, 0.12f);
                v.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.15f);
            }
            if (WorldFx.FindGround(point, 2f, out var ground, out var n))
            {
                DustRing(ground, n, r * 1.2f);
                RaisedRing(ground, r * 0.55f, Mathf.RoundToInt(5 * k), 0.34f * k, 0f, 3f, Random.value * 360f);
            }
            StoneDustFall(point);
        }
    }

    /// <summary>
    /// Pooled broken rock. Moves without colliders, so it never blocks spells or targets: thrown (falls,
    /// bounces, rests, sinks), raised out of the ground, or driven along a path and then dropped.
    /// </summary>
    public class EarthRock : MonoBehaviour
    {
        private const int Cap = 72;
        private static readonly List<EarthRock> All = new List<EarthRock>();
        private static Transform root;
        private static int stamp;

        private enum Mode { Toss, Raise, Driven }

        private Mode mode;
        private Transform mesh;
        private MeshFilter filter;
        private MeshRenderer body;
        private int born;
        private float t, delay, rise, hold, life, floorY, height;
        private Vector3 velocity, spin, home, last;
        private System.Func<float, Vector3> path;
        private bool resting, quiet;

        /// <summary>Breaks out without pouring soil (small rubble, where the particle count matters).</summary>
        public void Quiet() => quiet = true;

        public static int Live
        {
            get
            {
                int n = 0;
                foreach (var r in All) if (r != null && r.gameObject.activeSelf) n++;
                return n;
            }
        }

        private static EarthRock Get(Vector3 size)
        {
            All.RemoveAll(r => r == null);
            EarthRock pick = null;
            foreach (var r in All)
                if (!r.gameObject.activeSelf) { pick = r; break; }
            if (pick == null && All.Count < Cap)
            {
                if (root == null) root = new GameObject("HS_RockPool").transform;
                var go = new GameObject("EarthRock");
                go.transform.SetParent(root, false);
                pick = go.AddComponent<EarthRock>();
                var child = new GameObject("Mesh");
                child.transform.SetParent(go.transform, false);
                pick.mesh = child.transform;
                pick.filter = child.AddComponent<MeshFilter>();
                pick.body = child.AddComponent<MeshRenderer>();
                All.Add(pick);
            }
            if (pick == null)
            {
                foreach (var r in All)
                    if (pick == null || r.born < pick.born) pick = r;
            }

            var m = VfxArt.BigRock(out var offset, out var bounds);
            var scale = new Vector3(size.x / Mathf.Max(0.001f, bounds.x), size.y / Mathf.Max(0.001f, bounds.y), size.z / Mathf.Max(0.001f, bounds.z));
            pick.filter.sharedMesh = m;
            pick.body.sharedMaterial = VfxArt.StoneMat;
            pick.body.shadowCastingMode = size.x > 0.18f ? ShadowCastingMode.On : ShadowCastingMode.Off;
            pick.mesh.localScale = scale;
            pick.mesh.localPosition = Vector3.Scale(offset, scale);
            pick.born = ++stamp;
            pick.t = 0f;
            pick.resting = false;
            pick.quiet = false;
            pick.path = null;
            pick.height = size.y;
            pick.body.enabled = true;
            pick.gameObject.SetActive(true);
            return pick;
        }

        private static float Floor(Vector3 at) => WorldFx.FindGround(at, 12f, out var g, out _) ? g.y : 0f;

        public static EarthRock Toss(Vector3 pos, Vector3 velocity, float size, float life)
        {
            var r = Get(new Vector3(size, size * Random.Range(0.55f, 0.9f), size * Random.Range(0.7f, 1.3f)));
            r.transform.SetPositionAndRotation(pos, Random.rotation);
            r.Fall(velocity, life);
            return r;
        }

        private void Fall(Vector3 v, float seconds)
        {
            mode = Mode.Toss;
            velocity = v;
            spin = Random.insideUnitSphere * 540f;
            floorY = Floor(transform.position) + Mathf.Max(0.02f, height * 0.3f);
            life = seconds;
            t = 0f;
            resting = false;
        }

        /// <summary>Breaks out of the ground at <paramref name="ground"/>, accelerating, holds, then settles back.</summary>
        public static EarthRock Raise(Vector3 ground, Quaternion rot, Vector3 size, float delay, float rise, float hold)
        {
            var r = Get(size);
            r.mode = Mode.Raise;
            r.home = ground + Vector3.up * size.y * 0.33f;
            r.transform.SetPositionAndRotation(r.home + Vector3.down * size.y, rot);
            r.delay = delay;
            r.rise = Mathf.Max(0.03f, rise);
            r.hold = hold;
            r.body.enabled = false;
            return r;
        }

        /// <summary>Follows <paramref name="path"/> (world position over time), then falls with the speed it had.</summary>
        public static EarthRock Drive(System.Func<float, Vector3> path, float size, float seconds)
        {
            var r = Get(new Vector3(size * Random.Range(0.8f, 1.2f), size * Random.Range(0.65f, 1f), size * Random.Range(0.7f, 1.1f)));
            r.mode = Mode.Driven;
            r.path = path;
            r.life = seconds;
            r.spin = Random.insideUnitSphere * 90f;
            r.last = path(0f);
            r.velocity = Vector3.zero;
            r.transform.SetPositionAndRotation(r.last, Random.rotation);
            return r;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            t += dt;
            switch (mode)
            {
                case Mode.Driven:
                {
                    Vector3 p = path(t);
                    velocity = Vector3.Lerp(velocity, (p - last) / dt, 0.5f);
                    last = p;
                    transform.position = p;
                    transform.Rotate(spin * dt, Space.World);
                    if (t >= life) Fall(Vector3.ClampMagnitude(velocity, 7f), Random.Range(2f, 3.5f));
                    break;
                }
                case Mode.Raise:
                {
                    float u = (t - delay) / rise;
                    if (u <= 0f) return;
                    if (!body.enabled)
                    {
                        body.enabled = true;
                        if (!quiet) VfxArt.SoilSpill(new Vector3(home.x, home.y - height * 0.2f, home.z), height * 0.4f, height * 0.4f, 10);
                    }
                    float e = Mathf.Clamp01(u);
                    float y = -height * (1f - e * e);
                    // Lands: a short drop back onto its broken edge.
                    float after = t - delay - rise;
                    if (after > 0f && after < 0.22f) y = Mathf.Sin(after / 0.22f * Mathf.PI) * height * 0.07f;
                    float sink = Mathf.Clamp01((after - hold) / 0.9f);
                    transform.position = home + Vector3.up * (y - sink * sink * height * 1.1f);
                    if (sink >= 1f) gameObject.SetActive(false);
                    break;
                }
                default:
                {
                    if (!resting)
                    {
                        velocity += Physics.gravity * dt;
                        transform.position += velocity * dt;
                        transform.Rotate(spin * dt, Space.World);
                        if (transform.position.y <= floorY && velocity.y < 0f)
                        {
                            var p = transform.position;
                            p.y = floorY;
                            transform.position = p;
                            if (velocity.y < -3.5f && height > 0.12f)
                                VfxArt.Dust(p, Vector3.up, 1, new Vector2(0.2f, 0.8f), new Vector2(2f, 3.5f) * height, new Vector2(0.8f, 1.6f), 80f, 0.05f, 0.7f);
                            velocity = new Vector3(velocity.x * 0.5f, -velocity.y * 0.28f, velocity.z * 0.5f);
                            spin *= 0.45f;
                            if (velocity.magnitude < 0.7f) resting = true;
                        }
                    }
                    if (t > life)
                    {
                        transform.position += Vector3.down * dt * Mathf.Max(0.12f, height * 0.7f);
                        if (t > life + 1.4f) gameObject.SetActive(false);
                    }
                    break;
                }
            }
        }
    }
}
