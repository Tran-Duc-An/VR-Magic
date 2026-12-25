using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Realistic wind. Air is invisible: it shows through what it bends (refraction) and what it
    /// carries (torn mist, dust, leaves, grass, grit). Used only with the realistic look
    /// (see <see cref="Gale"/>).
    /// </summary>
    public static partial class VfxArt
    {
        /// <summary>Plain wind in the realistic look. Fusions keep their own look.</summary>
        public static bool Gale(EnvFlags env) => Realistic && (env & EnvFlags.Gust) != 0 &&
            (env & (EnvFlags.Heat | EnvFlags.Shock | EnvFlags.Radiant | EnvFlags.Wet | EnvFlags.Cold | EnvFlags.Solid)) == 0;

        private static Material airMat, wispMat, leafMat, dryLeafMat, grassMat;
        private static Texture2D wispTex;
        private static Mesh leafMesh, grassMesh;

        /// <summary>Stronger copy of the heat haze: a pressure front bending what is behind it. Null without it.</summary>
        public static Material AirMat
        {
            get
            {
                if (airMat) return airMat;
                var haze = HazeMaterial(VfxKit.OpaqueTextureAvailable);
                if (haze == null) return null;
                airMat = new Material(haze) { name = "HS_Air" };
                airMat.SetFloat("_Strength", 0.085f);
                airMat.SetFloat("_Scale", 3.2f);
                airMat.SetFloat("_Speed", 5f);
                return airMat;
            }
        }

        /// <summary>Thin torn threads of mist and fine dust, lit by the scene.</summary>
        public static Material WispMat
        {
            get
            {
                if (wispMat) return wispMat;
                wispMat = VfxKit.MakeLitParticle("HS_Wisp", wispTex ? wispTex : wispTex = MakeWisp(256, 64), 1f);
                wispMat.SetColor("_BaseColor", new Color(1.02f, 1.02f, 1f, 1f));
                VfxKit.EnableSoft(wispMat, 0f, 0.4f);
                return wispMat;
            }
        }

        private const int WispShapes = 8;

        /// <summary>
        /// A column of <see cref="WispShapes"/> unlike shapes: long hair-fine threads, short clumps, hooks,
        /// S curls, loose veils and streams of grain. Each row has its own length, offset and curl.
        /// </summary>
        private static Texture2D MakeWisp(int w, int h)
        {
            var tex = new Texture2D(w, h * WispShapes, TextureFormat.RGBA32, true) { name = "HS_WispTex", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h * WispShapes];
            //                length, start, hook,   wave,  threads, veil,  grain
            float[,] shapes =
            {
                { 0.95f, 0.02f,  0.10f,  0.00f, 3, 0.25f, 0.2f },
                { 0.45f, 0.30f, -0.34f,  0.00f, 2, 0.45f, 0.4f },
                { 0.70f, 0.10f,  0.00f,  0.16f, 3, 0.15f, 0.3f },
                { 0.55f, 0.40f,  0.36f,  0.00f, 1, 0.55f, 0.5f },
                { 0.85f, 0.08f, -0.12f, -0.10f, 5, 0.10f, 0.2f },
                { 0.35f, 0.15f,  0.20f,  0.14f, 2, 0.60f, 0.6f },
                { 0.90f, 0.05f,  0.00f,  0.05f, 0, 0.55f, 0.8f },
                { 0.60f, 0.20f, -0.25f,  0.12f, 1, 0.30f, 1.0f },
            };
            for (int s = 0; s < WispShapes; s++)
            {
                float length = shapes[s, 0], start = shapes[s, 1], hook = shapes[s, 2], wave = shapes[s, 3];
                float threads = shapes[s, 4], veilAmount = shapes[s, 5], grainAmount = shapes[s, 6];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    float l = (u - start) / length;
                    if (l <= 0f || l >= 1f) { px[(s * h + y) * w + x] = new Color(1f, 1f, 1f, 0f); continue; }
                    float bend = hook * (l * l - 0.33f) + wave * Mathf.Sin(l * Mathf.PI * 2f + s) +
                                 (Fbm(u * 3f + 4f + s * 7f, 2f, 3) - 0.5f) * 0.25f;
                    float strands = 0f;
                    for (int i = 0; i < threads; i++)
                    {
                        float c = 0.5f + ((i + 0.5f) / threads - 0.5f) * 0.42f + bend + (Fbm(u * 6f + i * 9f + s * 3f, i * 3f, 3) - 0.5f) * 0.28f;
                        float torn = Smooth(0.4f, 0.7f, Fbm(u * 8f + i * 13f + s * 5f, v * 3f + i, 4));
                        float d = (v - c) / (0.009f + 0.022f * Fbm(u * 9f + s, i * 5f + v * 4f, 3));
                        strands = Mathf.Max(strands, Mathf.Exp(-d * d) * torn * 0.8f);
                    }
                    float spread = Mathf.Clamp01(1f - Mathf.Abs(v - 0.5f - bend) * 3f);
                    float veil = Smooth(0.4f, 0.82f, Fbm(u * 6f + s * 11f, v * 7f - bend * 6f, 5)) * veilAmount * spread;
                    float grain = Smooth(0.66f, 0.86f, Fbm(u * 70f + s * 17f, v * 20f, 2)) * grainAmount * spread;
                    float ends = Smooth(0f, 0.3f, l) * Smooth(1f, 0.45f, l) * Smooth(0f, 0.14f, v) * Smooth(1f, 0.86f, v);
                    px[(s * h + y) * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(strands + veil + grain) * ends);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Gives every particle one of the wisp shapes, mirrored at random so curls go both ways.</summary>
        private static void WispFrames(ParticleSystem ps)
        {
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = 1;
            tsa.numTilesY = WispShapes;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            ps.GetComponent<ParticleSystemRenderer>().flip = new Vector3(0.5f, 0.5f, 0f);
        }

        private static readonly Color MistA = new Color(0.66f, 0.67f, 0.67f), MistB = new Color(0.44f, 0.42f, 0.38f);

        private static void QuickFade(ParticleSystem ps, float inBy, float outFrom, float from, float to)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(inBy, outFrom);
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, from, 1f, to));
        }

        private static void Curl(ParticleSystem ps, float strength, float frequency = 1.3f)
        {
            VfxKit.AddNoise(ps, strength, frequency);
            if (strength <= 0f) return;
            var n = ps.noise;
            n.scrollSpeed = 1.6f;
        }

        /// <summary>A pocket of compressed air thrown along <paramref name="dir"/> (refraction only).</summary>
        public static ParticleSystem Air(Vector3 pos, Vector3 dir, int count, Vector2 speed, Vector2 size, Vector2 life,
            float cone, float radius, float alpha = 1f, float drag = 1.5f)
        {
            if (count <= 0 || AirMat == null) return null;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.up), new BurstSpec
            {
                Count = count, ColorA = new Color(1f, 1f, 1f, alpha), ColorB = new Color(1f, 1f, 1f, alpha * 0.7f), Speed = speed,
                Size = size, Life = life, ConeAngle = cone, Radius = radius, Drag = drag, Material = AirMat
            });
            QuickFade(ps, 0.08f, 0.45f, 0.55f, 1.35f);
            return ps;
        }

        public static ParticleSystem AirEmitter(Transform parent, float rate, Vector2 life, Vector2 speed, Vector2 size, float radius,
            float alpha = 1f, bool local = false)
        {
            if (AirMat == null) return null;
            var ps = VfxKit.Emitter(parent, AirMat, rate, life, speed, size, new Color(1f, 1f, 1f, alpha), new Color(1f, 1f, 1f, alpha * 0.7f),
                local, radius);
            QuickFade(ps, 0.15f, 0.5f, 0.7f, 1.2f);
            return ps;
        }

        /// <summary>Torn streaks of mist and dust drawn out along their flight, curling.</summary>
        public static ParticleSystem Wisps(Vector3 pos, Vector3 dir, int count, Vector2 speed, Vector2 size, Vector2 life,
            float cone, float radius, float alpha = 0.55f, float stretch = 2.2f, float curl = 0.9f)
        {
            if (count <= 0) return null;
            alpha = Mathf.Min(1f, alpha * 1.55f);
            // Fewer threads than asked for: what carries the gust is bent air, grit and dust.
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.up), new BurstSpec
            {
                Count = Mathf.CeilToInt(count * 0.7f), ColorA = new Color(MistA.r, MistA.g, MistA.b, alpha),
                ColorB = new Color(MistB.r, MistB.g, MistB.b, alpha * 0.55f),
                Speed = speed, Size = new Vector2(size.x * 0.8f, size.y * 1.35f), Life = life, ConeAngle = cone, Radius = radius,
                Drag = 1.8f, Material = WispMat
            });
            QuickFade(ps, 0.1f, 0.4f, 0.6f, 1.3f);
            VfxKit.Stretch(ps, 0.02f, stretch * 0.85f);
            WispFrames(ps);
            Curl(ps, curl * 0.85f);
            Grit(pos, dir, count / 2, speed, new Vector2(0.008f, 0.03f), new Vector2(life.x, life.y * 1.3f), cone, radius + 0.1f, 0.6f);
            Air(pos, dir, count / 8, new Vector2(speed.x * 0.5f, speed.y * 0.8f), new Vector2(size.y * 1.2f, size.y * 2.4f), life,
                cone, radius);
            if (count >= 8)
            {
                var dust = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.up), new BurstSpec
                {
                    Count = count / 7, ColorA = new Color(0.5f, 0.47f, 0.42f, alpha * 0.55f), ColorB = new Color(0.34f, 0.31f, 0.27f, alpha * 0.4f),
                    Speed = new Vector2(speed.x * 0.3f, speed.y * 0.6f), Size = new Vector2(size.y, size.y * 2.2f),
                    Life = new Vector2(life.x * 1.3f, life.y * 1.6f), ConeAngle = cone, Radius = radius, Drag = 2.2f, Material = EarthDustMat
                });
                QuickFade(dust, 0.1f, 0.35f, 0.5f, 1.6f);
                Curl(dust, 0.7f);
            }
            return ps;
        }

        public static ParticleSystem WispEmitter(Transform parent, float rate, Vector2 life, Vector2 speed, Vector2 size, float radius,
            float alpha = 0.5f, float stretch = 2.2f, float curl = 0.8f, bool local = false)
        {
            alpha = Mathf.Min(1f, alpha * 1.5f);
            var ps = VfxKit.Emitter(parent, WispMat, rate * 0.8f, life, speed, new Vector2(size.x * 0.8f, size.y * 1.35f),
                new Color(MistA.r, MistA.g, MistA.b, alpha), new Color(MistB.r, MistB.g, MistB.b, alpha * 0.55f), local, radius);
            QuickFade(ps, 0.15f, 0.45f, 0.65f, 1.25f);
            var main = ps.main;
            main.startRotation = 0f;
            VfxKit.Stretch(ps, 0.02f, stretch * 0.85f);
            WispFrames(ps);
            Curl(ps, curl * 1.3f);
            return ps;
        }

        /// <summary>A pointed leaf, folded along its rib, two-sided. About one unit long.</summary>
        private static Mesh Flat2(string name, Vector3[] points, int[] tris)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                int n = v.Count;
                v.Add(points[tris[i]]); v.Add(points[tris[i + 1]]); v.Add(points[tris[i + 2]]);
                v.Add(points[tris[i]]); v.Add(points[tris[i + 2]]); v.Add(points[tris[i + 1]]);
                t.Add(n); t.Add(n + 1); t.Add(n + 2); t.Add(n + 3); t.Add(n + 4); t.Add(n + 5);
            }
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh LeafMesh => leafMesh ? leafMesh : leafMesh = Flat2("HS_Leaf", new[]
        {
            new Vector3(0f, 0f, -0.5f), new Vector3(0f, -0.04f, 0f), new Vector3(0f, 0.02f, 0.5f),
            new Vector3(-0.26f, 0.09f, -0.16f), new Vector3(-0.19f, 0.07f, 0.2f), new Vector3(0.25f, 0.06f, -0.12f), new Vector3(0.17f, 0.1f, 0.22f)
        }, new[] { 0, 3, 1, 1, 3, 4, 1, 4, 2, 0, 1, 5, 1, 6, 5, 1, 2, 6 });

        private static Mesh GrassMesh => grassMesh ? grassMesh : grassMesh = Flat2("HS_GrassBit", new[]
        {
            new Vector3(-0.04f, 0f, -0.5f), new Vector3(0.04f, 0f, -0.5f), new Vector3(-0.03f, 0.08f, 0f), new Vector3(0.035f, 0.08f, 0f),
            new Vector3(0.01f, 0.02f, 0.5f)
        }, new[] { 0, 1, 2, 1, 3, 2, 2, 3, 4 });

        private static Material LeafMat => leafMat ? leafMat : leafMat = VfxKit.MakeLit(new Color(0.22f, 0.24f, 0.11f), Color.black, 0.12f);
        private static Material DryLeafMat => dryLeafMat ? dryLeafMat : dryLeafMat = VfxKit.MakeLit(new Color(0.36f, 0.22f, 0.09f), Color.black, 0.12f);
        private static Material GrassMat => grassMat ? grassMat : grassMat = VfxKit.MakeLit(new Color(0.42f, 0.37f, 0.19f), Color.black, 0.1f);

        private static void Flying(Vector3 pos, Vector3 dir, int count, Vector2 speed, Vector2 size, float cone, float radius,
            Mesh mesh, Material mat)
        {
            if (count <= 0) return;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.up), new BurstSpec
            {
                Count = count, ColorA = Color.white, ColorB = Color.white, Speed = speed, Size = size,
                Life = new Vector2(1.2f, 2.8f), Gravity = 0.3f, ConeAngle = cone, Radius = radius, Drag = 1.1f, Material = mat
            });
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = mesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.enableGPUInstancing = false;
            var main = ps.main;
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-12f, 12f);
            var col = ps.colorOverLifetime;
            col.enabled = false;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
            Curl(ps, 1.6f, 0.8f);
            VfxKit.Collide(ps, 0.2f, 0.6f);
        }

        /// <summary>What the wind tears off the ground: leaves, grass bits and grit.</summary>
        public static void Litter(Vector3 pos, Vector3 dir, int count, Vector2 speed, float cone, float radius)
        {
            Flying(pos, dir, count / 4, speed, new Vector2(0.06f, 0.11f), cone, radius, LeafMesh, LeafMat);
            Flying(pos, dir, count / 4, speed, new Vector2(0.05f, 0.1f), cone, radius, LeafMesh, DryLeafMat);
            Flying(pos, dir, count / 2, speed, new Vector2(0.09f, 0.2f), cone, radius, GrassMesh, GrassMat);
            Grit(pos, dir, count / 2, speed, new Vector2(0.012f, 0.035f), new Vector2(0.4f, 1f), cone, radius, 0.9f);
        }

        /// <summary>Low dust flattened and driven along the ground.</summary>
        public static void BlownDust(Vector3 ground, Vector3 dir, int count, float speed, float size, float radius, float cone = 20f)
        {
            Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            if (count <= 0) return;
            // Road dust, paler and greyer than the soil that Earth throws.
            var ps = VfxKit.Burst(ground + Vector3.up * 0.15f, Quaternion.LookRotation(flat.normalized + Vector3.up * 0.12f), new BurstSpec
            {
                Count = count, ColorA = new Color(0.66f, 0.63f, 0.57f, 0.8f), ColorB = new Color(0.45f, 0.42f, 0.37f, 0.65f),
                Speed = new Vector2(speed * 0.4f, speed), Size = new Vector2(size * 0.8f, size * 1.7f), Life = new Vector2(0.7f, 1.6f),
                ConeAngle = cone, Radius = radius, Drag = 2.2f, Material = EarthDustMat
            });
            QuickFade(ps, 0.08f, 0.35f, 0.5f, 1.6f);
            Curl(ps, 0.6f);
        }

        /// <summary>
        /// A heavy sweep of ground dust: a low driven skirt, a taller slower cloud behind it and grit. What
        /// makes a gust seen at a distance, without a single white line.
        /// </summary>
        public static void GustDust(Vector3 ground, Vector3 dir, float size, int puffs)
        {
            BlownDust(ground, dir, puffs, 8f, 1.1f * size, 0.35f * size, 28f);
            var rise = VfxKit.Burst(ground + Vector3.up * 0.35f * size, Quaternion.LookRotation(Vector3.up + dir * 0.6f), new BurstSpec
            {
                Count = puffs, ColorA = new Color(0.6f, 0.57f, 0.52f, 0.7f), ColorB = new Color(0.4f, 0.37f, 0.33f, 0.55f),
                Speed = new Vector2(0.6f, 2.8f), Size = new Vector2(0.8f, 1.7f) * size, Life = new Vector2(1.1f, 2.3f), ConeAngle = 45f,
                Radius = 0.3f * size, Drag = 1.8f, Material = EarthDustMat
            });
            QuickFade(rise, 0.12f, 0.4f, 0.55f, 1.5f);
            Curl(rise, 0.7f);
            Grit(ground + Vector3.up * 0.1f, dir + Vector3.up * 0.8f, puffs * 3,new Vector2(2f, 7f), new Vector2(0.012f, 0.04f),
                new Vector2(0.4f, 1.1f), 45f, 0.3f * size, 0.9f);
        }

        /// <summary>
        /// A gust bursting against something: the air bends, dust is flattened outward, debris is torn up
        /// and curls, the scene's mist is shoved aside, and it all clears quickly.
        /// </summary>
        public static void WindImpact(Vector3 point, Vector3 normal, float radius, float w)
        {
            if (normal.sqrMagnitude < 1e-4f) normal = Vector3.up;
            float k = Mathf.Clamp(Mathf.Sqrt(w), 0.55f, 1.8f);
            float r = Mathf.Clamp(radius, 0.4f, 3f);
            Air(point + normal * 0.4f, normal, Mathf.RoundToInt(9 * k), new Vector2(2f, 9f), new Vector2(0.8f, 1.8f) * k,
                new Vector2(0.25f, 0.55f), 80f, r * 0.2f, 1f, 3f);
            Wisps(point + normal * 0.3f, normal, Mathf.RoundToInt(36 * k), new Vector2(5f, 13f), new Vector2(0.25f, 0.7f) * k,
                new Vector2(0.35f, 0.85f), 88f, r * 0.2f, 0.6f, 2.6f, 1.4f);
            if (WorldFx.FindGround(point, 2.5f, out var ground, out var n))
            {
                DustRing(ground, n, r * 1.3f, true);
                Litter(ground + n * 0.1f, n, Mathf.RoundToInt(32 * k), new Vector2(2f, 7f), 65f, r * 0.5f);
                Scour(ground, n, r);
            }
            else Litter(point, normal, Mathf.RoundToInt(20 * k), new Vector2(2f, 7f), 70f, r * 0.3f);
            DriftingMist.Disturb(point, r * 3f, 5f * k, 0.6f);
        }

        /// <summary>Ground swept bare: a faint pale scuff.</summary>
        public static void Scour(Vector3 ground, Vector3 normal, float radius)
        {
            var mark = GroundMark.Spawn(ground, normal, BurnTex, false, new Color(9f, 7.5f, 5.6f, 0.2f), radius * 2f, Random.Range(0f, 360f), 6f);
            mark.gameObject.AddComponent<GrowMark>().Init(0.3f, 0.3f);
        }
    }
}
