using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Rise: a row of pillars erupts from the ground, staggered from the center out. What a pillar
    /// is comes from the element's world flags: stone spires (solid), ice crystals (cold), fire
    /// columns (heat), water spouts (wet), whirlwinds (gust), else glowing energy crystals.
    /// Stone and ice block; at the end stone crumbles and ice shatters.
    /// </summary>
    public class WallEffect : SpellEffect
    {
        private enum Kind { Stone, Ice, Fire, Water, Wind, Energy }

        private class Pillar
        {
            public Transform T;
            public float Height;
            public Vector3 Base;
        }

        private readonly List<Pillar> pillars = new List<Pillar>();
        private readonly List<Object> owned = new List<Object>();
        private Material material;
        private Kind kind;

        protected override IEnumerator Run()
        {
            Vector3 fwd = Caster.BodyForward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 center = GroundPoint(Caster.Head.position + fwd * (T.range + 0.5f * Spec.HandCount));

            int count = Mathf.Max(3, T.count) + (Spec.Tier == 2 ? 2 : 0) + (Spec.HandCount == 2 ? 2 : 0);
            float spacing = 0.62f * S;
            float baseHeight = (1.3f + 0.25f * P) * Mathf.Sqrt(S);

            var env = Env;
            kind = Tr.Solid || (env & EnvFlags.Solid) != 0 ? Kind.Stone
                : (env & EnvFlags.Cold) != 0 ? Kind.Ice
                : (env & EnvFlags.Heat) != 0 ? Kind.Fire
                : (env & EnvFlags.Wet) != 0 ? Kind.Water
                : (env & EnvFlags.Gust) != 0 ? Kind.Wind
                : Kind.Energy;

            if (kind == Kind.Stone && (env & (EnvFlags.Heat | EnvFlags.Shock | EnvFlags.Radiant)) != 0)
                material = VfxArt.HotRock(Glow * 0.6f);
            else if (kind == Kind.Energy && !Volt)
                material = VfxKit.MakeLit(VfxKit.Ldr(Glow) * 0.35f, Glow * 1.6f, 0.9f);
            if (material != null) owned.Add(material);

            ReleaseBurst(Spec.Origin, Vector3.up, 0.6f); GroundCircle(center, spacing * count * 0.35f);
            Sound(SfxKind.Rumble, center, 0.9f, 1.1f - 0.1f * P);
            Sound(ProceduralAudio.FromElement(El.sound), center, 0.6f, El.soundPitch);
            Caster.Hitstop(0.03f);

            float mid = (count - 1) * 0.5f;
            float lastDelay = 0f;
            bool arcs = kind == Kind.Energy && Volt;
            bool curtain = kind == Kind.Water && Aqua;
            bool shafts = kind == Kind.Energy && Holy;
            var nodes = new Vector3[count];
            var heights = new float[count];
            for (int i = 0; i < count; i++)
            {
                float k = i - mid;
                Vector3 basePos = GroundPoint(center + right * (k * spacing) + fwd * (Mathf.Abs(k) * 0.12f * spacing));
                float h = baseHeight * (1f - 0.22f * Mathf.Abs(k) / Mathf.Max(1f, mid)) * Random.Range(0.9f, 1.1f);
                float delay = Mathf.Abs(k) * 0.045f;
                lastDelay = Mathf.Max(lastDelay, delay);
                nodes[i] = basePos;
                heights[i] = h;
                if (!arcs && !curtain && !shafts && !Gale) StartCoroutine(Rise(basePos, h, delay, fwd));
            }
            float hold = T.duration > 0f ? T.duration : 3f;
            if (shafts) StartCoroutine(LightCurtain(nodes, baseHeight * 1.5f, fwd, lastDelay + 0.3f + hold));
            if (Gale) StartCoroutine(AirCurtain(nodes, baseHeight * 1.2f, fwd, lastDelay + 0.3f + hold));
            if (arcs) StartCoroutine(Fence(nodes, heights, lastDelay + 0.3f + hold));
            if (curtain) StartCoroutine(Curtain(nodes, baseHeight * 1.15f, fwd, lastDelay + 0.3f + hold));

            yield return new WaitForSeconds(lastDelay + 0.3f);

            var hit = new HashSet<IDamageable>();
            foreach (var p in nodes)
                Damage(p + Vector3.up * 0.8f, T.radius * S, T.damage * P, T.knockback + 2f * P, hit);
            WorldFx.Impact(center, spacing * count * 0.5f, El, P);

            yield return new WaitForSeconds(hold);
            yield return End(center);
            foreach (var o in owned) if (o != null) Destroy(o);
        }

        /// <summary>Realistic light: a curtain of upward shafts along the line, motes rising through it.</summary>
        private IEnumerator LightCurtain(Vector3[] nodes, float height, Vector3 fwd, float seconds)
        {
            int n = nodes.Length;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 mid = (nodes[0] + nodes[n - 1]) * 0.5f;
            float width = Vector3.Distance(nodes[0], nodes[n - 1]) + 0.6f * S;
            HolyLights.Dim(seconds + 0.5f);
            // One shaft per point and one between, from the middle out.
            for (int i = 0; i < n * 2 - 1; i++)
            {
                Vector3 foot = i % 2 == 0 ? nodes[i / 2] : (nodes[i / 2] + nodes[i / 2 + 1]) * 0.5f;
                foot += Vector3.down * 0.1f + fwd * Random.Range(-0.12f, 0.12f);
                float delay = Mathf.Abs(i - (n - 1)) * 0.025f;
                float h = height * Random.Range(0.75f, 1.6f) * (i % 2 == 0 ? 1f : 0.7f);
                Vector3 lean = right * Random.Range(-0.08f, 0.08f);
                VfxArt.HolyShaft(transform, t => (foot, foot + (Vector3.up + lean) * h * EaseOutCubic(Mathf.Clamp01((t - delay) / 0.3f))),
                    0.42f * S * Random.Range(0.8f, 1.3f), 0.3f * S, (i % 2 == 0 ? 0.28f : 0.18f) * Random.Range(0.7f, 1.3f), 0.2f, seconds - 0.2f, 0.8f, null,
                    i % 2 == 0 ? VfxArt.HolyGold : VfxArt.HolyPale);
            }
            var motes = VfxArt.HolyGrainEmitter(transform, 55f * width, new Vector2(0.8f, 1.6f), Vector2.zero, new Vector2(0.01f, 0.028f), 0.1f, -0.14f);
            var haze = VfxArt.HolyHazeEmitter(transform, 7f * width, new Vector2(1f, 2f), new Vector2(0f, 0.1f), new Vector2(0.6f, 1.2f), 0.1f, 0.13f);
            foreach (var ps in new[] { motes, haze })
            {
                ps.transform.SetPositionAndRotation(mid + Vector3.up * 0.3f, Quaternion.LookRotation(fwd));
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(width, 0.4f, 0.35f);
            }
            foreach (var p in nodes) VfxArt.HolyMark(p, Vector3.up, 0.8f * S, 0.2f, seconds + 1.5f);
            HolyLights.Flare(mid - right * width * 0.25f + Vector3.up * 0.9f, 2f * P, 7f, 0.25f, seconds - 0.4f, 0.9f);
            HolyLights.Flare(mid + right * width * 0.25f + Vector3.up * 0.9f, 2f * P, 7f, 0.25f, seconds - 0.4f, 0.9f);
            DriftingMist.Disturb(mid, width, 2f, 0.3f);
            yield return new WaitForSeconds(seconds);
            VfxKit.StopEmitting(motes);
            VfxKit.StopEmitting(haze);
        }

        /// <summary>Realistic water: one standing curtain, water driven up in front and falling behind.</summary>
        private IEnumerator Curtain(Vector3[] nodes, float height, Vector3 fwd, float seconds)
        {
            int n = nodes.Length;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 Line(float u)
            {
                float x = Mathf.Clamp01(u) * (n - 1);
                int i = Mathf.Min(n - 2, (int)x);
                return Vector3.Lerp(nodes[i], nodes[i + 1], x - i) + right * ((u - 0.5f) * 0.6f * S);
            }

            var rising = new Material(VfxArt.WaterSheetMat) { name = "HS_WaterRising" };
            rising.SetVector("_Streak", new Vector4(2.2f, 26f, -2.8f, 0f));
            rising.SetVector("_Flow", new Vector4(0f, -2f, 0f, 0f));
            rising.SetFloat("_Tear", 0.8f);
            rising.SetFloat("_Curtain", 1f);
            var falling = new Material(rising) { name = "HS_WaterFalling" };
            falling.SetVector("_Streak", new Vector4(1.6f, 19f, 2.4f, 0f));
            falling.SetVector("_Flow", new Vector4(0f, 2f, 0f, 0f));
            owned.Add(rising);
            owned.Add(falling);

            void Sheet(Material mat, float back, float tall, float foam, float seed)
            {
                WaterSurface.Spawn(transform, 70, 18, mat, seconds + 0.5f, (float u, float v, float t, out Vector3 p, out Color c) =>
                {
                    float fromMid = Mathf.Abs(u - 0.5f) * 2f;
                    float up = EaseOutCubic(Mathf.Clamp01((t - fromMid * 0.18f) / 0.25f));
                    float drop = Mathf.Clamp01((t - seconds) / 0.5f);
                    float crown = 0.65f + Mathf.PerlinNoise(u * 9f + seed, t * 2.6f) * 0.6f + (Mathf.PerlinNoise(u * 27f + seed, t * 5f) - 0.5f) * 0.4f;
                    float h = height * tall * crown * (1f - fromMid * fromMid * 0.25f) * up * (1f - drop * drop);
                    // Folds run top to bottom, like cloth, not crumpled both ways.
                    float ripple = Mathf.Sin(u * 30f - t * 3f + seed) * 0.06f + (Mathf.PerlinNoise(u * 12f, v * 0.8f - t * 1.5f + seed) - 0.5f) * 0.2f;
                    // Thick foot, crest curling back.
                    float depth = back + ripple + v * v * v * 0.35f - (1f - v) * (1f - v) * 0.15f;
                    p = Line(u) + fwd * depth + Vector3.up * (v * h);
                    // White only where it churns at the foot; the shader tears and whitens the crest itself.
                    float white = Mathf.Clamp01((0.22f - v) * 4.5f) + foam * 0.3f;
                    c = VfxArt.Wet(white, (1f - drop) * (1f - 0.3f * VfxArt.Smooth(0.7f, 1f, v)));
                }, 1f, 1f);
            }
            Sheet(falling, 0.14f, 1f, 0.18f, 2.3f);
            Sheet(rising, -0.04f, 0.82f, 0.28f, 7.1f);

            var emitters = new List<ParticleSystem>();
            Vector3 mid = Line(0.5f);
            float width = Vector3.Distance(Line(0f), Line(1f));
            ParticleSystem Along(ParticleSystem ps, float y, float thick)
            {
                ps.transform.SetPositionAndRotation(mid + Vector3.up * y, Quaternion.LookRotation(fwd));
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(width, 0.05f, thick);
                emitters.Add(ps);
                return ps;
            }
            // Water thrown off the crown and falling back.
            var crownDrops = Along(VfxArt.DropEmitter(transform, 130f, new Vector2(0.45f, 0.9f), new Vector2(0f, 0.3f),
                new Vector2(0.025f, 0.08f), 0.6f, 0.1f, 0.9f, 0.04f), height * 0.95f, 0.3f);
            var vel = crownDrops.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            vel.y = new ParticleSystem.MinMaxCurve(0.6f, 2.4f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            Along(VfxArt.SprayEmitter(transform, 48f, new Vector2(0.4f, 1f), new Vector2(0f, 0.3f), new Vector2(0.45f, 1.1f), 0.1f, 0.75f),
                0.15f, 0.55f);
            Along(VfxArt.VapourEmitter(transform, 16f, 1.2f, 0.1f, 0.26f, -0.01f), 0.25f, 0.9f);
            Along(VfxArt.VapourEmitter(transform, 7f, 1.1f, 0.1f, 0.13f, -0.01f), height * 0.6f, 0.4f);
            // Splashing back up off the ground where the sheet lands.
            var foot = Along(VfxArt.DropEmitter(transform, 110f, new Vector2(0.25f, 0.6f), new Vector2(0f, 0.3f),
                new Vector2(0.02f, 0.06f), 0.75f, 0.1f, 1.4f, 0.04f), 0.08f, 0.6f);
            var kick = foot.velocityOverLifetime;
            kick.enabled = true;
            kick.space = ParticleSystemSimulationSpace.World;
            kick.x = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            kick.y = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
            kick.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);

            yield return new WaitForSeconds(seconds);
            foreach (var ps in emitters) VfxKit.StopEmitting(ps);
            VfxArt.Splash(mid, Vector3.up, width * 0.35f, 0.8f);
        }

        /// <summary>Realistic wind: a sheet of air tearing upward along the line, carrying the floor with it.</summary>
        private IEnumerator AirCurtain(Vector3[] nodes, float height, Vector3 fwd, float seconds)
        {
            int n = nodes.Length;
            Vector3 mid = (nodes[0] + nodes[n - 1]) * 0.5f;
            float width = Vector3.Distance(nodes[0], nodes[n - 1]) + 0.6f * S;
            var emitters = new List<ParticleSystem>();
            void Along(ParticleSystem ps, float y, float thick, float up)
            {
                if (ps == null) return;
                ps.transform.SetPositionAndRotation(mid + Vector3.up * y, Quaternion.LookRotation(fwd));
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(width, 0.1f, thick);
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                vel.y = new ParticleSystem.MinMaxCurve(up * 0.6f, up);
                vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                emitters.Add(ps);
            }
            float speed = height / 0.4f;
            Along(VfxArt.AirEmitter(transform, 16f * width, new Vector2(0.3f, 0.45f), Vector2.zero, new Vector2(0.55f, 1.1f) * S, 0.1f), 0.3f, 0.3f,
                speed);
            Along(VfxArt.WispEmitter(transform, 34f * width, new Vector2(0.28f, 0.55f), Vector2.zero, new Vector2(0.1f, 0.34f) * S, 0.1f, 0.55f,
                2.6f, 0.7f), 0.2f, 0.45f, speed);
            Along(VfxArt.DustEmitter(transform, 11f * width, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0.3f, 0.75f) * S, 0.1f, 0.5f), 0.15f,
                0.5f, speed * 0.6f);
            foreach (var p in nodes)
            {
                VfxArt.BlownDust(p, -fwd, 3, 4f, 0.8f * S, 0.4f, 60f);
                VfxArt.Litter(p + Vector3.up * 0.1f, Vector3.up, Mathf.RoundToInt(16 * S), new Vector2(3f, 8f), 20f, 0.3f);
                VfxArt.Scour(p, Vector3.up, 0.7f * S);
            }
            DriftingMist.Disturb(mid, width, 4f, 0.4f);
            float next = 0.15f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (t >= next)
                {
                    next = t + 0.09f;
                    int i = Random.Range(0, n);
                    VfxArt.Litter(nodes[i] + Vector3.up * 0.1f + Random.insideUnitSphere.Flat() * 0.3f, Vector3.up, 7,
                        new Vector2(height * 1.5f, height * 3f), 12f, 0.2f);
                }
                yield return null;
            }
            foreach (var ps in emitters) VfxKit.StopEmitting(ps);
        }

        /// <summary>A slab of broken rock: a heavy foot, a leaning body and a jagged crown, never twice the same.</summary>
        private Transform StoneSlab(float height, float w)
        {
            var root = new GameObject("StonePillar").transform;
            void Stone(Vector3 size, Vector3 at, float yaw, float pitch, float roll)
            {
                var t = VfxArt.MeshObject("Stone", root, VfxArt.BigRock(out _, out _), VfxArt.StoneMat, size, true);
                t.localPosition = at;
                t.localRotation = Quaternion.Euler(pitch, yaw, roll);
            }
            float lean = Random.value < 0.5f ? -1f : 1f;
            Stone(new Vector3(w * 1.7f, height * 0.5f, w * 1.2f), Vector3.down * height * 0.08f, Random.Range(-40f, 40f), Random.Range(-8f, 8f),
                Random.Range(-8f, 8f));
            Stone(new Vector3(w * 1.25f, height * Random.Range(0.6f, 0.8f), w * 0.7f), new Vector3(0.12f * w * lean, height * 0.2f, 0f),
                Random.Range(-30f, 30f), Random.Range(-10f, 14f), lean * Random.Range(4f, 15f));
            Stone(new Vector3(w * 0.7f, height * Random.Range(0.45f, 0.65f), w * 0.55f), new Vector3(-0.38f * w * lean, height * 0.36f, 0.1f * w),
                Random.Range(-60f, 60f), Random.Range(-14f, 14f), -lean * Random.Range(10f, 24f));
            Stone(new Vector3(w * 1f, height * 0.26f, w * 0.7f), new Vector3(0.45f * w * lean, -0.05f, -0.45f * w), Random.Range(0f, 360f),
                Random.Range(-30f, -10f), Random.Range(-20f, 20f));
            return root;
        }

        /// <summary>Realistic lightning: no pillars, arcs jumping between points along the wall line.</summary>
        private IEnumerator Fence(Vector3[] nodes, float[] heights, float seconds)
        {
            int n = nodes.Length;
            var spec = BoltSpec.Default(GlowLdr);
            float width = 0.017f * Mathf.Sqrt(S);
            float nextJump = 0f, nextPost = 0f;
            // Opening: every point throws a stroke upward, from the middle out.
            for (int step = 0; step <= n / 2; step++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    int i = n / 2 + side * step;
                    if (i < 0 || i >= n || (step == 0 && side > 0)) continue;
                    spec.Width = width * 1.6f;
                    spec.Branches = 3;
                    spec.Afterglow = 0.15f;
                    spec.Light = step % 2 == 0 ? 4f * P : 0f;
                    spec.LightRange = 5f;
                    spec.LightAt = nodes[i] + Vector3.up * 0.6f;
                    LightningBolt.Fire(nodes[i], nodes[i] + Vector3.up * heights[i] * 1.2f, spec);
                    VfxArt.SparkSpray(nodes[i], Vector3.up, Mathf.RoundToInt(6 * P), 4f);
                    VfxArt.Puff(nodes[i], 0.8f);
                    VfxArt.LichtenbergMark(nodes[i], Vector3.up, 0.55f * S, true);
                }
                yield return new WaitForSeconds(0.045f);
            }
            spec.Afterglow = 0.09f;
            spec.Roughness = 0.3f;
            var run = new Vector3[n];
            float nextRun = 0f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                LightningLights.Add((nodes[0] + nodes[n - 1]) * 0.5f + Vector3.up * 0.9f, 5f * P, 6f);
                // Arcs between neighbouring (now and then farther) points at any height.
                if (t >= nextJump)
                {
                    nextJump = t + Random.Range(0.08f, 0.14f);
                    int a = Random.Range(0, n - 1);
                    int b = Mathf.Min(n - 1, a + (Random.value < 0.2f ? 2 : 1));
                    float ha = Random.value, hb = Random.value;
                    spec.Width = width * Random.Range(0.3f, 0.8f);
                    spec.Branches = 2;
                    spec.Strikes = Random.Range(1, 4);
                    spec.Lift = Random.Range(-0.1f, 0.25f);
                    spec.Light = 0f;
                    LightningBolt.Fire(nodes[a] + Vector3.up * (0.05f + ha * ha * heights[a]),
                        nodes[b] + Vector3.up * (0.05f + hb * hb * heights[b]), spec);
                }
                // One channel running the whole length, so the wall always reads as a line.
                if (t >= nextRun)
                {
                    nextRun = t + Random.Range(0.12f, 0.17f);
                    for (int i = 0; i < n; i++) run[i] = nodes[i] + Vector3.up * (0.15f + Random.value * heights[i] * 0.75f);
                    spec.Width = width * 1.15f;
                    spec.Branches = 3;
                    spec.Strikes = 2;
                    spec.Lift = 0f;
                    spec.Light = 0f;
                    LightningBolt.Fire(run, n, spec);
                }
                if (t >= nextPost)
                {
                    nextPost = t + Random.Range(0.16f, 0.24f);
                    int i = Random.Range(0, n);
                    spec.Width = width * Random.Range(0.8f, 1.6f);
                    spec.Branches = 2;
                    spec.Strikes = 2;
                    spec.Lift = 0f;
                    spec.Light = 0f;
                    Vector3 top = nodes[i] + Vector3.up * heights[i] * Random.Range(0.8f, 1.15f) + Random.insideUnitSphere * 0.25f;
                    LightningBolt.Fire(nodes[i], top, spec);
                    VfxArt.SparkSpray(nodes[i], Vector3.up, 3, 2.5f);
                }
                yield return null;
            }
        }

        private IEnumerator End(Vector3 center)
        {
            switch (kind)
            {
                case Kind.Stone:
                {
                    // Crack, shudder, crumble into the ground.
                    Sound(SfxKind.Rumble, center, 0.6f, 1.4f);
                    for (float t = 0f; t < 0.3f; t += Time.deltaTime)
                    {
                        foreach (var p in pillars) p.T.position = p.Base + Random.insideUnitSphere.Flat() * 0.03f;
                        yield return null;
                    }
                    foreach (var p in pillars)
                    {
                        Debris(p.Base + Vector3.up * p.Height * 0.6f, Vector3.up, Mathf.RoundToInt(5 * S), 2.5f);
                        Smoke(p.Base, 3, 0.9f * S);
                        if (Terra)
                            for (int i = 0; i < 3; i++)
                                EarthRock.Toss(p.Base + Vector3.up * p.Height * Random.Range(0.45f, 1f) + Random.insideUnitSphere * 0.2f,
                                    Random.insideUnitSphere * 2f, Random.Range(0.16f, 0.36f) * Mathf.Sqrt(S), Random.Range(1.8f, 3f));
                    }
                    for (float t = 0f; t < 0.7f; t += Time.deltaTime)
                    {
                        float u = t / 0.7f;
                        foreach (var p in pillars)
                            p.T.position = p.Base + Vector3.down * (p.Height * 1.05f * u * u) + Random.insideUnitSphere.Flat() * 0.02f;
                        yield return null;
                    }
                    break;
                }
                case Kind.Ice:
                {
                    Sound(SfxKind.Chime, center, 0.9f, 0.7f);
                    foreach (var p in pillars)
                    {
                        if (Frost)
                        {
                            Vector3 mid = p.Base + Vector3.up * p.Height * 0.45f;
                            VfxArt.IceChips(mid, Vector3.up, Mathf.RoundToInt(16 * S), new Vector2(0.8f, 3.5f), new Vector2(0.07f, 0.28f) * S, 80f,
                                p.Height * 0.25f);
                            VfxArt.IceGrains(mid, Vector3.up, 12, new Vector2(1f, 3f), 80f, 0.2f);
                            VfxArt.Vapour(mid, 3, 0.3f, new Vector2(0.6f, 1.2f), new Vector2(0.2f, 0.8f), 0.28f, 0.03f);
                            Destroy(p.T.gameObject);
                            continue;
                        }
                        var ps = VfxKit.Burst(p.Base + Vector3.up * p.Height * 0.5f, Quaternion.identity, new BurstSpec
                        {
                            Count = Mathf.RoundToInt(10 * S), ColorA = Color.white, ColorB = Color.white, Speed = new Vector2(1.5f, 4.5f),
                            Size = new Vector2(0.08f, 0.22f) * S, Life = new Vector2(1.2f, 2f), Gravity = 1.3f, Radius = p.Height * 0.3f,
                            Drag = 0.2f, Material = VfxArt.IceMat
                        });
                        MeshParticles(ps, VfxArt.ShardMesh, VfxArt.IceMat);
                        Sparks(p.Base + Vector3.up * p.Height * 0.5f, Vector3.up, 15, 4f, Color.white);
                        Destroy(p.T.gameObject);
                    }
                    yield return new WaitForSeconds(0.2f);
                    break;
                }
                case Kind.Energy:
                {
                    for (float t = 0f; t < 0.4f; t += Time.deltaTime)
                    {
                        float u = t / 0.4f;
                        foreach (var p in pillars) p.T.localScale = new Vector3(1f - u, 1f + u * 0.4f, 1f - u);
                        yield return null;
                    }
                    break;
                }
                default:
                {
                    // Particle columns: stop and let them fall and fade.
                    foreach (var p in pillars) VfxKit.StopEmitting(p.T);
                    yield return new WaitForSeconds(1.2f);
                    break;
                }
            }
        }

        private IEnumerator Rise(Vector3 basePos, float height, float delay, Vector3 fwd)
        {
            yield return new WaitForSeconds(delay);

            float w = 0.5f * S * Random.Range(0.85f, 1.15f);
            Quaternion rot = Quaternion.LookRotation(fwd) * Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(0f, 360f), Random.Range(-8f, 8f));
            Transform root = Build(height, w, rot);
            root.SetParent(transform, true);
            var p = new Pillar { T = root, Height = height, Base = basePos };
            pillars.Add(p);

            // Ground eruption at the base.
            Shockwave(basePos + Vector3.up * 0.03f, Vector3.up, Glow, 0.9f * S, 0.35f);
            Debris(basePos, Vector3.up, Mathf.RoundToInt(8 * S), 4f);
            Smoke(basePos, 4, 0.8f * S);
            bool terra = Terra;
            if (terra)
            {
                VfxArt.CrackGround(basePos, 0.8f * S);
                VfxArt.SoilSpill(basePos, 0.3f * S, height * 0.6f, 26);
                VfxArt.Dust(basePos + Vector3.up * 0.2f, Vector3.up, 2, new Vector2(2f, 5f), new Vector2(0.6f, 1.3f) * S, new Vector2(1.4f, 2.8f),
                    30f, 0.3f);
                Vector3 front = basePos - fwd * 0.45f * S;
                VfxArt.RaisedRing(front, 0.25f * S, 2, 0.28f * S, 0.05f, 2.6f);
            }
            else if (Frost) VfxArt.IceChips(basePos + Vector3.up * 0.15f, Vector3.up, 6, new Vector2(1.5f, 4f), new Vector2(0.05f, 0.14f), 60f, w * 0.4f);
            else ElementFlourish(basePos, Vector3.up, w, 0.35f);

            bool mesh = kind == Kind.Stone || kind == Kind.Ice || kind == Kind.Energy;
            float riseTime = kind == Kind.Ice ? 0.14f : 0.22f;
            for (float t = 0f; t < riseTime; t += Time.deltaTime)
            {
                float u = t / riseTime;
                if (mesh)
                {
                    // Rock accelerates out of the ground and stops dead.
                    float y = Mathf.LerpUnclamped(-height * 1.05f, 0f, terra ? u * u : EaseOutBack(u));
                    root.position = basePos + Vector3.up * y + Random.insideUnitSphere.Flat() * 0.04f * (1f - u);
                }
                else
                {
                    root.position = basePos;
                    root.localScale = new Vector3(1f, Mathf.Max(0.05f, EaseOutBack(u)), 1f);
                }
                yield return null;
            }
            root.position = basePos;
            root.localScale = Vector3.one;
        }

        /// <summary>Builds one pillar with its pivot at the base (y = 0).</summary>
        private Transform Build(float height, float w, Quaternion rot)
        {
            Transform root;
            switch (kind)
            {
                case Kind.Stone when Terra:
                {
                    root = StoneSlab(height * 1.08f, w);
                    AddBlocker(root, new Vector3(w, height, w));
                    rot = Quaternion.LookRotation(Caster.BodyForward);
                    break;
                }
                case Kind.Stone:
                {
                    var mesh = VfxArt.BigRock(out _, out _);
                    var mat = material != null ? material : VfxArt.RockMat;
                    root = VfxArt.MeshObject("StonePillar", null, mesh, mat, new Vector3(w * 1.4f, height * 1.08f, w * 1.2f), true);
                    // Sits a little into the ground.
                    root.GetChild(0).localPosition += Vector3.down * height * 0.06f;
                    AddBlocker(root, new Vector3(w, height, w));
                    break;
                }
                case Kind.Ice when Frost:
                {
                    // A jagged bank of broken ice, wide enough to close up with its neighbours.
                    root = new GameObject("IcePillar").transform;
                    // No two banks alike: some rise to a point, some are only a heap of blocks.
                    float peak = Random.Range(0.4f, 1.3f);
                    for (int i = 0; i < 7; i++)
                    {
                        float hs = i == 0 ? peak : Random.Range(0.18f, 0.7f);
                        var shard = VfxArt.MeshObject("Shard", root, VfxArt.IceSpikeMesh(Random.Range(0, 9)), VfxArt.IceBodyMat,
                            new Vector3(w * Random.Range(0.6f, 1.5f), height * hs, w * Random.Range(0.5f, 1f)), true);
                        if (i == 0)
                        {
                            shard.localPosition = new Vector3(Random.Range(-0.45f, 0.45f) * w, 0f, Random.Range(-0.35f, 0.35f) * w);
                            shard.localRotation = Quaternion.Euler(Random.Range(-16f, 16f), Random.Range(0f, 360f), Random.Range(-28f, 28f));
                            continue;
                        }
                        float side = i % 2 == 0 ? 1f : -1f;
                        shard.localPosition = new Vector3(side * Random.Range(0.1f, 0.65f) * w, 0f, Random.Range(-0.4f, 0.4f) * w);
                        shard.localRotation = Quaternion.Euler(Random.Range(-20f, 20f), Random.Range(0f, 360f), -side * Random.Range(5f, 32f));
                    }
                    var cold = VfxArt.VapourEmitter(root, 3f, 0.8f, w * 0.6f, 0.22f, 0.04f);
                    cold.transform.localPosition = Vector3.up * height * 0.35f;
                    AddBlocker(root, new Vector3(w, height, w));
                    rot = Quaternion.LookRotation(Caster.BodyForward);
                    break;
                }
                case Kind.Ice:
                {
                    root = new GameObject("IcePillar").transform;
                    // A main crystal plus two smaller ones leaning out.
                    for (int i = 0; i < 3; i++)
                    {
                        float hs = i == 0 ? 1f : Random.Range(0.45f, 0.65f);
                        float ws = i == 0 ? 1f : 0.6f;
                        var shard = VfxArt.MeshObject("Shard", root, VfxArt.ShardMesh, VfxArt.IceMat,
                            new Vector3(w * ws, height * hs, w * ws), true, false);
                        if (i > 0)
                        {
                            float a = i * 150f + Random.Range(-30f, 30f);
                            shard.localPosition = Quaternion.Euler(0f, a, 0f) * Vector3.forward * w * 0.35f;
                            shard.localRotation = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(Random.Range(18f, 30f), 0f, 0f);
                        }
                    }
                    var l = AttachLight(root, 1.2f * P, 2.5f * S);
                    l.transform.localPosition = Vector3.up * height * 0.5f;
                    AddBlocker(root, new Vector3(w, height, w));
                    break;
                }
                case Kind.Energy:
                {
                    root = VfxArt.MeshObject("EnergyPillar", null, VfxArt.ShardMesh, material, new Vector3(w * 0.8f, height, w * 0.8f), true, false);
                    var stream = Embers(root, 25f * P, 0.07f * S);
                    var shape = stream.shape;
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.scale = new Vector3(w, height, w);
                    stream.transform.localPosition = Vector3.up * height * 0.5f;
                    var l = AttachLight(root, 1.5f * P, 3f * S);
                    l.transform.localPosition = Vector3.up * height * 0.6f;
                    break;
                }
                default:
                {
                    root = new GameObject("Column").transform;
                    Column(root, height, w);
                    break;
                }
            }
            root.rotation = kind == Kind.Stone || kind == Kind.Ice ? rot : Quaternion.identity;
            return root;
        }

        private static void AddBlocker(Transform root, Vector3 size)
        {
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.size = size;
            box.center = Vector3.up * size.y * 0.5f;
        }

        /// <summary>A rising particle column: fire, a water spout or a whirlwind.</summary>
        private void Column(Transform root, float height, float w)
        {
            Material mat = kind == Kind.Fire ? VfxArt.FlameMat : kind == Kind.Water ? VfxArt.DropletMat : VfxArt.StreakMat;
            var ps = VfxKit.NewSystem("Column", mat, root);
            ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            float life = kind == Kind.Water ? 0.7f : 0.55f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life * 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(height / life * 0.9f, height / life * 1.3f);
            main.startColor = kind == Kind.Fire
                ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.5f), new Color(1f, 0.4f, 0.1f))
                : kind == Kind.Water
                    ? new ParticleSystem.MinMaxGradient(VfxKit.Ldr(Color.Lerp(El.core, Color.white, 0.4f), 0.9f), GlowLdr)
                    : new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.97f, 1f, 0.8f), GlowLdr);
            main.startSize = kind == Kind.Fire
                ? new ParticleSystem.MinMaxCurve(w * 0.8f, w * 1.6f)
                : kind == Kind.Water ? new ParticleSystem.MinMaxCurve(0.05f, 0.14f) : new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.gravityModifier = kind == Kind.Water ? 0.6f : 0f;
            var em = ps.emission;
            em.rateOverTime = (kind == Kind.Fire ? 45f : 90f) * P;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = kind == Kind.Water ? 6f : 3f;
            shape.radius = w * 0.4f;
            if (kind == Kind.Wind)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(8f, 12f);
                vel.radial = new ParticleSystem.MinMaxCurve(0.4f);
                VfxKit.Stretch(ps, 0.04f, 1f);
            }
            if (kind == Kind.Water) VfxKit.Stretch(ps, 0.03f, 1f);
            VfxKit.FadeOut(ps);
            if (kind == Kind.Fire)
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.25f));
                VfxKit.AddNoise(ps, 0.5f, 1.2f);
            }
            ps.Play();

            if (kind == Kind.Fire)
                VfxArt.ChurnEmitter(root, 9f * P, new Vector2(0.45f, 0.8f), new Vector2(0f, 0.2f),
                    new Vector2(w * 1.6f, w * 2.8f), true, w * 0.35f);
            if (kind == Kind.Fire && VfxArt.Realistic)
                for (int i = 1; i < 3; i++)
                {
                    // Churn at mid and upper height too, so the column is torn all the way up.
                    var c = VfxArt.ChurnEmitter(root, 4f * P, new Vector2(0.4f, 0.8f), new Vector2(0f, 0.2f),
                        new Vector2(w * 1.2f, w * 2.4f), true, w * 0.4f);
                    if (c != null) c.transform.localPosition = Vector3.up * height * 0.3f * i;
                }

            if (kind == Kind.Fire || kind == Kind.Water)
            {
                // A dark smoke or bright mist plume on top.
                var plume = VfxKit.Emitter(root, VfxArt.SmokeMat, 6f * P, new Vector2(1.2f, 2.2f), new Vector2(0.4f, 1f),
                    new Vector2(w * 1.5f, w * 3f),
                    kind == Kind.Fire ? new Color(0.12f, 0.11f, 0.1f, 0.5f) : new Color(0.9f, 0.95f, 1f, 0.3f),
                    kind == Kind.Fire ? new Color(0.25f, 0.23f, 0.22f, 0.35f) : new Color(0.75f, 0.85f, 0.95f, 0.2f), false, w * 0.4f);
                plume.transform.localPosition = Vector3.up * height * 0.9f;
                var pm = plume.main;
                pm.gravityModifier = kind == Kind.Fire ? -0.05f : 0.02f;
            }
            // Realistic lights are doubled by AttachLight and a wall stacks five or more: keep the floor below white.
            float share = VfxArt.Realistic && kind == Kind.Fire ? 0.5f : 1f;
            var light = AttachLight(root, (kind == Kind.Fire ? 2.5f * P : 0.8f * P) * share, 3f * S);
            light.transform.localPosition = Vector3.up * height * 0.5f;
        }
    }
}
