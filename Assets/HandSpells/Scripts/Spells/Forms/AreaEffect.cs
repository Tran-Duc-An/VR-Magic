using System.Collections;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Ground-targeted techniques. Style decides the shape:
    ///   Burst (Impact, Detonate) · Pillar (Pillar, Geyser) · Nova · SkyStrike (Strike, Cataclysm) ·
    ///   Ring · Zone · Quake.
    /// </summary>
    public class AreaEffect : SpellEffect
    {
        protected override IEnumerator Run()
        {
            Vector3 point = TargetPoint();
            float radius = T.radius * S * Tr.RadiusMul;
            ReleaseBurst(Spec.Origin, Spec.Direction.sqrMagnitude > 0f ? Spec.Direction : Vector3.down, 0.7f);
            Telegraph(point, radius);
            if (T.delay > 0f) yield return new WaitForSeconds(T.delay);

            switch (T.areaStyle)
            {
                case AreaStyle.Pillar: yield return Pillar(point, radius); break;
                case AreaStyle.Nova: yield return Nova(point, radius); break;
                case AreaStyle.SkyStrike:
                    if (T.count > 1)
                    {
                        for (int i = 0; i < T.count; i++)
                        {
                            Vector3 p = i == 0 ? point : GroundPoint(point + Random.insideUnitSphere.Flat() * radius * 1.2f);
                            StartCoroutine(SkyStrike(p, radius * (i == 0 ? 1.2f : 0.7f), i == 0 ? 1.6f : 0.8f));
                            yield return new WaitForSeconds(0.09f);
                        }
                        yield return new WaitForSeconds(0.3f);
                    }
                    else yield return SkyStrike(point, radius, 1.4f);
                    break;
                case AreaStyle.Ring: yield return Ring(point, radius); break;
                case AreaStyle.Zone: yield return Zone(point, radius); break;
                case AreaStyle.Quake: yield return Quake(point, radius); break;
                default:
                    Impact(point + Vector3.up * 0.4f, Vector3.up, radius, T.damage * P, T.knockback + 2f * P, 1.3f);
                    DustRing(point, radius);
                    break;
            }
            yield return new WaitForSeconds(1.2f);
        }

        private void Telegraph(Vector3 point, float radius)
        {
            if (T.delay <= 0f) return;
            // A turning sigil on the ground marks where it will land.
            Vector3 g = GroundPoint(point);
            GroundCircle(g, radius * 1.15f, T.delay + 0.3f);
            if (Holy)
            {
                // Motes lifting off the spot inside the thin circle.
                var motes = VfxArt.HolyGrainEmitter(transform, 70f, new Vector2(0.3f, 0.6f), Vector2.zero, new Vector2(0.01f, 0.024f),
                    radius * 0.7f, -0.12f);
                motes.gameObject.AddComponent<TimedStop>().Init(g + Vector3.up * 0.1f, T.delay);
                return;
            }
            if (Volt)
            {
                // Static gathering on the floor instead of a glowing disc.
                ArcCrawler.Ground(g, radius, T.delay, GlowLdr);
                return;
            }
            if (Liquid)
            {
                // The ground itself gives warning: water welling up, or frost gathering.
                if (Aqua) VfxArt.DropEmitter(transform, 60f, new Vector2(0.2f, 0.45f), new Vector2(0f, 0.2f), new Vector2(0.03f, 0.09f),
                    0.55f, radius * 0.5f, -0.25f).gameObject.AddComponent<TimedStop>().Init(g + Vector3.up * 0.04f, T.delay);
                else VfxArt.CreepingFrost(g, radius * 0.7f, 10f);
                return;
            }
            if (Inert)
            {
                // Grit jumping on the floor, or dust starting to circle.
                var ps = Terra
                    ? VfxArt.GritEmitter(transform, 70f, new Vector2(0.2f, 0.4f), new Vector2(0.4f, 1.4f), new Vector2(0.015f, 0.04f), radius * 0.5f)
                    : VfxArt.DustEmitter(transform, 20f, new Vector2(0.4f, 0.8f), new Vector2(0.2f, 0.8f), new Vector2(0.3f, 0.7f), radius * 0.5f, 0.5f);
                ps.gameObject.AddComponent<TimedStop>().Init(g + Vector3.up * 0.05f, T.delay);
                return;
            }
            GroundMark.Spawn(g, Vector3.up, VfxArt.SigilTex, true, VfxKit.Ldr(Glow, 0.9f), radius * 2.2f, Random.Range(0f, 360f),
                T.delay + 0.15f, fadeFast: false, rotate: 90f);
            FadingQuad.Spawn(g + Vector3.up * 0.03f, Vector3.up, VfxKit.RingMat, GlowLdr, radius * 2f, radius * 1.6f, T.delay + 0.1f, false);
        }

        /// <summary>A faint leader feels its way down, then the return stroke lights the whole spot.</summary>
        private IEnumerator Thunderbolt(Vector3 point, float radius, float weight)
        {
            Vector3 sky = point + new Vector3(Random.Range(-1.6f, 1.6f), 9f, Random.Range(-1f, 1.6f));
            var leader = BoltSpec.Default(GlowLdr);
            leader.Width = 0.012f;
            leader.Alpha = 0.4f;
            leader.Branches = 4;
            leader.Strikes = 1;
            leader.Afterglow = 0.08f;
            const float fall = 0.13f;
            float nextStep = 0f;
            for (float t = 0f; t < fall; t += Time.deltaTime)
            {
                if (t >= nextStep)
                {
                    nextStep = t + 0.04f;
                    LightningBolt.Fire(sky, Vector3.Lerp(sky, point, 0.35f + 0.55f * t / fall), leader);
                }
                yield return null;
            }
            var stroke = BoltSpec.Default(GlowLdr);
            stroke.Width = 0.075f * Mathf.Sqrt(weight * S);
            stroke.Roughness = 0.2f;
            stroke.Branches = 5;
            stroke.Strikes = Random.Range(3, 5);
            stroke.Afterglow = 0.22f;
            stroke.Seek = 3f;
            stroke.Light = 9f * P * weight;
            stroke.LightRange = 7f + radius * 3f;
            stroke.LightAt = point + Vector3.up * 1.4f;
            LightningBolt.Fire(sky, point, stroke);
            Impact(point, Vector3.up, radius, T.damage * P * weight / 1.4f, T.knockback + 2f * P, weight);
            DustRing(point, radius * 0.5f);
            Sound(SfxKind.Rumble, point, 0.9f, 0.9f);
        }

        private IEnumerator SkyStrike(Vector3 point, float radius, float weight)
        {
            if (Volt)
            {
                yield return Thunderbolt(point, radius, weight);
                yield break;
            }
            if (Holy)
            {
                // A shaft comes down through the mist; the hit lands as its leading end reaches the ground.
                HolyLights.Dim(2f);
                VfxArt.HolyPillar(transform, point, 9f, radius * 0.75f * Mathf.Lerp(0.8f, 1.1f, Mathf.InverseLerp(0.8f, 1.6f, weight)),
                    0.85f, 0.13f, 0.3f, 1.5f);
                HolyLights.Flare(point + Vector3.up * 2.4f, 2f * P * weight, 6f + radius * 2f, 0.15f, 0.3f, 1.1f);
                yield return new WaitForSeconds(0.13f);
                Impact(point, Vector3.up, radius, T.damage * P * weight / 1.4f, T.knockback + 2f * P, weight);
                Sound(SfxKind.Rumble, point, 0.9f, 0.9f);
                yield return new WaitForSeconds(1.2f);
                yield break;
            }
            var streak = new GameObject("Streak");
            streak.transform.SetParent(transform, false);
            streak.transform.position = point + Vector3.up * 7f;
            Trail(streak, 0.5f * S, 0.15f, CoreLdr, GlowLdr);
            AttachLight(streak.transform, 3f * P, 5f);
            const float fall = 0.13f;
            for (float t = 0f; t < fall; t += Time.deltaTime)
            {
                float u = t / fall;
                streak.transform.position = Vector3.Lerp(point + Vector3.up * 7f, point, u * u)
                                            + (El.jitter > 0f ? Random.insideUnitSphere * El.jitter * 0.3f : Vector3.zero);
                yield return null;
            }
            Destroy(streak);
            Impact(point, Vector3.up, radius, T.damage * P * weight / 1.4f, T.knockback + 2f * P, weight);
            Shockwave(point + Vector3.up * 0.06f, Vector3.up, AccentGlow, radius, 0.3f);
            DustRing(point, radius);
            Sound(SfxKind.Rumble, point, 0.9f, 0.9f);
        }

        private IEnumerator Pillar(Vector3 point, float radius)
        {
            float height = (2.2f + 0.4f * P) * S;
            Sound(SfxKind.Rumble, point, 0.8f, 1.2f);
            Sound(ProceduralAudio.FromElement(El.sound), point, 0.7f, El.soundPitch);

            var env = Env;
            if (Holy)
            {
                // A tall shaft from above that stands on the spot; same hit and lift at once.
                HolyLights.Dim(2.5f);
                VfxArt.HolyPillar(transform, point, 8f, radius * 0.9f, 0.95f, 0.13f, 0.9f, 1.3f);
                HolyLights.Flare(point + Vector3.up * 1.8f, 3f * P, 4f + radius * 3f, 0.16f, 0.7f, 1.1f);
                VfxArt.HolyScript(point, Vector3.up, radius * 2.4f, 3f);
                Impact(point, Vector3.up, radius, T.damage * P, 0f, 1.2f);
                ForEachTarget(point + Vector3.up, radius + 0.3f, d => d.Push(Vector3.up * (5f + 1.5f * P) * Mathf.Max(0.3f, Tr.KnockbackMul)));
                var rising = VfxArt.HolyGrainEmitter(transform, 90f, new Vector2(0.7f, 1.4f), Vector2.zero, new Vector2(0.012f, 0.03f),
                    radius * 0.6f, -0.3f);
                rising.transform.position = point + Vector3.up * 0.2f;
                yield return new WaitForSeconds(0.9f);
                VfxKit.StopEmitting(rising);
                yield return new WaitForSeconds(0.6f);
                yield break;
            }
            if (Liquid)
            {
                yield return Aqua ? WaterColumn(point, radius, height) : IceEruption(point, radius, height);
                yield break;
            }
            if (Inert)
            {
                yield return Terra ? StoneSpire(point, radius, height) : Updraft(point, radius, height);
                yield break;
            }
            GameObject column = null;
            Material mat = null;
            if (Tr.Solid)
            {
                // A stone spire punching out of the ground.
                if ((env & (EnvFlags.Heat | EnvFlags.Shock | EnvFlags.Radiant)) != 0) mat = VfxArt.HotRock(Glow * 0.22f);
                var spire = VfxArt.MeshObject("Spire", transform, VfxArt.BigRock(out _, out _), mat != null ? mat : VfxArt.RockMat,
                    new Vector3(radius * 1.2f, height, radius * 1.1f), true);
                spire.rotation = Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(0f, 360f), Random.Range(-6f, 6f));
                spire.position = point + Vector3.down * height;
                column = spire.gameObject;
            }
            bool wet = (env & EnvFlags.Wet) != 0, hot = (env & EnvFlags.Heat) != 0, cold = (env & EnvFlags.Cold) != 0;
            Material jetMat = Tr.Solid ? VfxArt.DustMat : wet || cold ? VfxArt.DropletMat : hot ? VfxArt.FlameMat : VfxKit.Hot;
            var jet = VfxKit.NewSystem("Jet", jetMat, transform);
            jet.transform.SetPositionAndRotation(point, Quaternion.LookRotation(Vector3.up));
            var main = jet.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(height * 2.5f, height * 3.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f * S, 0.4f * S);
            main.startColor = new ParticleSystem.MinMaxGradient(Tr.Solid ? El.debrisColor : CoreLdr, Tr.Solid ? El.debrisColor * 0.7f : GlowLdr);
            main.gravityModifier = 1.2f;
            var em = jet.emission;
            em.rateOverTime = 260f * S;
            var shape = jet.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = radius * 0.4f;
            if (wet || cold) { main.startSize = new ParticleSystem.MinMaxCurve(0.05f * S, 0.14f * S); VfxKit.Stretch(jet, 0.03f, 1f); }
            if (hot && !Tr.Solid) main.gravityModifier = 0.2f;
            if (Tr.Solid) main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 0.45f, 0.38f, 0.6f), new Color(0.35f, 0.31f, 0.26f, 0.45f));
            VfxKit.OverLife(jet, jetMat);
            VfxKit.AddNoise(jet, El.turbulence * 0.5f);
            jet.Play();

            Impact(point, Vector3.up, radius, T.damage * P, 0f, 1.2f);
            ForEachTarget(point + Vector3.up, radius + 0.3f, d => d.Push(Vector3.up * (5f + 1.5f * P) * Mathf.Max(0.3f, Tr.KnockbackMul)));
            const float rise = 0.18f;
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                if (column != null)
                {
                    float h = height * EaseOutBack(Mathf.Clamp01(t / rise));
                    column.transform.position = point + Vector3.up * (h - height) + Random.insideUnitSphere.Flat() * 0.03f * (1f - Mathf.Clamp01(t / 0.4f));
                }
                yield return null;
            }
            VfxKit.StopEmitting(transform);
            if (column != null)
            {
                for (float t = 0f; t < 0.5f; t += Time.deltaTime)
                {
                    column.transform.position += Vector3.down * height * 2f * Time.deltaTime;
                    yield return null;
                }
                Destroy(column);
                if (mat != null) Destroy(mat);
            }
        }

        /// <summary>One massive jagged spire with broken blades crowding its foot, punched up through the floor.</summary>
        private IEnumerator StoneSpire(Vector3 point, float radius, float height)
        {
            var spire = new GameObject("Spire").transform;
            spire.SetParent(transform, false);
            Transform Blade(Vector3 size, Vector3 at, Quaternion rot)
            {
                var t = VfxArt.MeshObject("Blade", spire, VfxArt.BigRock(out _, out _), VfxArt.StoneMat, size, true);
                t.localPosition = at;
                t.localRotation = rot;
                return t;
            }
            height *= 1.3f;
            float wide = radius * 1.25f; // looks only: damage keeps the technique's radius
            float turn = Random.Range(0f, 360f);
            // Three courses, each narrower and set askew, so the outline is jagged and never a cone.
            Blade(new Vector3(wide * 1.25f, height * 0.55f, wide * 1.1f), Vector3.down * height * 0.05f, Quaternion.Euler(-5f, turn, 4f));
            Blade(new Vector3(wide * 0.8f, height * 0.58f, wide * 0.7f), new Vector3(0.1f * wide, height * 0.28f, 0f),
                Quaternion.Euler(8f, turn + 115f, -7f));
            Blade(new Vector3(wide * 0.42f, height * 0.5f, wide * 0.36f), new Vector3(-0.08f * wide, height * 0.6f, 0.05f * wide),
                Quaternion.Euler(-9f, turn + 240f, 9f));
            for (int i = 0; i < 4; i++)
            {
                var out_ = Quaternion.Euler(0f, turn + i * 90f + Random.Range(-30f, 30f), 0f) * Vector3.forward;
                Blade(new Vector3(wide * Random.Range(0.35f, 0.6f), height * Random.Range(0.22f, 0.55f), wide * Random.Range(0.25f, 0.45f)),
                    out_ * wide * 0.5f + Vector3.down * 0.1f,
                    Quaternion.LookRotation(out_) * Quaternion.Euler(Random.Range(16f, 38f), 0f, Random.Range(-12f, 12f)));
            }
            spire.position = point + Vector3.down * height;

            VfxArt.RaisedRing(point, radius * 1.05f, 9, 0.55f * S, 0f, 1.1f, turn);
            VfxArt.CrackGround(point, radius * 1.6f);
            Impact(point, Vector3.up, radius, T.damage * P, 0f, 1.2f);
            ForEachTarget(point + Vector3.up, radius + 0.3f, d => d.Push(Vector3.up * (5f + 1.5f * P) * Mathf.Max(0.3f, Tr.KnockbackMul)));
            VfxArt.Gravel(point, Vector3.up, Mathf.RoundToInt(40 * S), new Vector2(3f, 9f), new Vector2(0.04f, 0.13f), 30f, radius * 0.6f);
            VfxArt.Dust(point + Vector3.up * 0.2f, Vector3.up, Mathf.RoundToInt(10 * S), new Vector2(2f, 8f), new Vector2(0.6f, 1.5f) * S,
                new Vector2(1.4f, 2.8f), 22f, radius * 0.5f);

            const float rise = 0.18f;
            float next = 0f;
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / rise);
                float h = height * u * u;
                spire.position = point + Vector3.up * (h - height) + Random.insideUnitSphere.Flat() * 0.035f * (1f - Mathf.Clamp01(t / 0.4f));
                if (t >= next && t < 0.55f)
                {
                    next = t + 0.07f;
                    Vector2 d = Random.insideUnitCircle.normalized * radius * 0.45f;
                    VfxArt.SoilSpill(point + new Vector3(d.x, 0f, d.y), radius * 0.2f, h * Random.Range(0.25f, 0.85f), 12);
                }
                yield return null;
            }
            // It breaks up as it goes down.
            for (int i = 0; i < 12; i++)
            {
                Vector3 v = Random.insideUnitSphere * 2.5f + Vector3.up;
                EarthRock.Toss(point + Vector3.up * height * Random.Range(0.3f, 0.95f) + Random.insideUnitSphere * radius * 0.25f, v,
                    Random.Range(0.14f, 0.4f) * S, Random.Range(3f, 4.5f));
            }
            VfxArt.Dust(point + Vector3.up * height * 0.4f, Vector3.up, 9, new Vector2(0.2f, 1.2f), new Vector2(0.9f, 1.9f) * S,
                new Vector2(1.8f, 3.4f), 85f, radius * 0.6f, 0.8f);
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                spire.position += Vector3.down * height * 2f * Time.deltaTime;
                yield return null;
            }
            Destroy(spire.gameObject);
        }

        /// <summary>A violent column of air tearing up out of the ground.</summary>
        private IEnumerator Updraft(Vector3 point, float radius, float height)
        {
            var root = new GameObject("Updraft").transform;
            root.SetParent(transform, false);
            root.position = point + Vector3.up * 0.15f;
            root.rotation = Quaternion.LookRotation(Vector3.up);
            void Cone(ParticleSystem ps, float angle, float width)
            {
                if (ps == null) return;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = angle;
                shape.radius = width;
            }
            float speed = height * 3f;
            Cone(VfxArt.AirEmitter(root, 40f * S, new Vector2(0.25f, 0.45f), new Vector2(speed * 0.6f, speed),
                new Vector2(0.6f, 1.3f) * S, 0.1f, 1f), 7f, radius * 0.4f);
            var mist = VfxArt.WispEmitter(root, 110f * S, new Vector2(0.3f, 0.6f), new Vector2(speed * 0.5f, speed * 1.1f),
                new Vector2(0.14f, 0.4f) * S, 0.1f, 0.6f, 2.4f, 1.2f);
            Cone(mist, 9f, radius * 0.6f);
            var dust = VfxArt.DustEmitter(root, 26f * S, new Vector2(0.6f, 1.3f), new Vector2(speed * 0.3f, speed * 0.7f),
                new Vector2(0.4f, 1f) * S, 0.1f, 0.55f);
            Cone(dust, 12f, radius * 0.5f);

            Impact(point, Vector3.up, radius, T.damage * P, 0f, 1.2f);
            ForEachTarget(point + Vector3.up, radius + 0.3f, d => d.Push(Vector3.up * (5f + 1.5f * P) * Mathf.Max(0.3f, Tr.KnockbackMul)));
            float next = 0f;
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                if (t >= next)
                {
                    next = t + 0.12f;
                    Vector2 d = Random.insideUnitCircle * radius * 0.6f;
                    VfxArt.Litter(point + new Vector3(d.x, 0.1f, d.y), Vector3.up, 14, new Vector2(height * 1.5f, height * 3f), 14f, 0.2f);
                }
                yield return null;
            }
            VfxKit.StopEmitting(root);
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>A white geyser: a solid churning column that bursts into falling water.</summary>
        private IEnumerator WaterColumn(Vector3 point, float radius, float height)
        {
            const float life = 1.25f;
            height *= 1.15f;
            float seed = Random.value * 10f;
            void Jet(float width, float tall, float foam, float spin, Material mat)
            {
                WaterSurface.Spawn(transform, 20, 26, mat, life, (float u, float v, float t, out Vector3 p, out Color c) =>
                {
                    float up = EaseOutCubic(Mathf.Clamp01(t / 0.2f));
                    float fall = Mathf.Clamp01((t - 0.7f) / (life - 0.7f));
                    float a = u * Mathf.PI * 2f + v * spin;
                    float h = v * height * tall * up * (1f - fall * fall * 0.75f);
                    float n = Mathf.PerlinNoise(Mathf.Cos(a) * 2f + seed, v * 7f - t * 9f);
                    float m = Mathf.PerlinNoise(Mathf.Sin(a) * 3f + seed, v * 13f - t * 15f);
                    // Broad foot, tight throat, bursting head.
                    float shape = Mathf.Lerp(1.3f, 0.6f, Mathf.Clamp01(v * 4f)) + Mathf.Pow(v, 4f) * 1.1f;
                    float r = radius * width * shape * (0.55f + n * 0.9f + (m - 0.5f) * 0.5f) * (1f + fall * 0.8f);
                    if (v > 0.999f) r *= 0.2f;
                    p = point + new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
                    c = VfxArt.Wet(foam * (0.6f + m * 0.8f), 1f - fall);
                }, 1f, 0.6f);
            }
            Jet(0.3f, 1f, 0.95f, 2f, VfxArt.WaterSheetMat);
            Jet(0.42f, 0.78f, 0.6f, -3f, VfxArt.WaterSheetMat);

            var up1 = VfxArt.DropEmitter(transform, 170f, new Vector2(0.5f, 0.9f), new Vector2(height * 2.2f, height * 3.6f),
                new Vector2(0.035f, 0.11f), 0.8f, radius * 0.25f, 2.2f, 0.035f);
            var shape1 = up1.shape;
            shape1.shapeType = ParticleSystemShapeType.Cone;
            shape1.angle = 9f;
            up1.transform.SetPositionAndRotation(point, Quaternion.LookRotation(Vector3.up));
            var head = VfxArt.SprayEmitter(transform, 34f, new Vector2(0.5f, 1.1f), new Vector2(0.4f, 1.6f),
                new Vector2(0.6f, 1.3f) * S, radius * 0.25f, 0.75f, 0.45f);
            var rain = VfxArt.DropEmitter(transform, 90f, new Vector2(0.6f, 1.2f), new Vector2(0.5f, 2.5f),
                new Vector2(0.025f, 0.07f), 0.55f, radius * 0.3f, 1.3f, 0.04f);

            Impact(point, Vector3.up, radius, T.damage * P, 0f, 1.2f);
            ForEachTarget(point + Vector3.up, radius + 0.3f, d => d.Push(Vector3.up * (5f + 1.5f * P) * Mathf.Max(0.3f, Tr.KnockbackMul)));
            bool crowned = false;
            for (float t = 0f; t < life; t += Time.deltaTime)
            {
                float top = height * EaseOutCubic(Mathf.Clamp01(t / 0.2f)) * (1f - Mathf.Clamp01((t - 0.7f) / 0.55f) * 0.7f);
                head.transform.position = point + Vector3.up * top * 0.95f;
                rain.transform.position = point + Vector3.up * top;
                if (t > 0.75f) VfxKit.StopEmitting(up1);
                if (!crowned && t > 0.9f)
                {
                    crowned = true;
                    VfxArt.Splash(point, Vector3.up, radius * 0.8f, 0.7f, false);
                }
                yield return null;
            }
            VfxKit.StopEmitting(transform);
        }

        /// <summary>A burst of broken ice out of the ground that stands, then shatters.</summary>
        private IEnumerator IceEruption(Vector3 point, float radius, float height)
        {
            const float hold = 1.3f;
            IceSpike.Erupt(point + Vector3.down * 0.05f, new Vector3(0.05f, 1f, -0.04f).normalized, height, height * 0.34f, hold);
            for (int i = 0; i < 13; i++)
            {
                float a = i * 137f * Mathf.Deg2Rad, d = radius * Mathf.Sqrt((i + 1) / 14f) * 0.75f;
                Vector3 off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float h = height * Mathf.Lerp(0.75f, 0.2f, d / radius) * Random.Range(0.7f, 1.2f);
                IceSpike.Erupt(point + off * d + Vector3.down * 0.05f, (Vector3.up + off * 0.45f).normalized, h,
                    h * Random.Range(0.25f, 0.4f), hold * Random.Range(0.85f, 1.1f), 0.01f + d * 0.04f);
            }
            Impact(point, Vector3.up, radius, T.damage * P, 0f, 1.2f);
            ForEachTarget(point + Vector3.up, radius + 0.3f, d => d.Push(Vector3.up * (5f + 1.5f * P) * Mathf.Max(0.3f, Tr.KnockbackMul)));
            VfxArt.Vapour(point + Vector3.up * height * 0.5f, 8, radius * 0.4f, new Vector2(0.8f, 1.6f), new Vector2(0.3f, 1.2f), 0.3f, 0.03f);
            yield return new WaitForSeconds(hold + 0.3f);
        }

        /// <summary>A low ring of water with a foaming crest racing outward from around the feet.</summary>
        private void WaterRing(Vector3 floor, float maxR, float time)
        {
            float seed = Random.value * 10f;
            float life = time * 2.6f;
            WaterSurface.Spawn(transform, 120, 7, VfxArt.WaterRingMat, life, (float u, float v, float t, out Vector3 p, out Color c) =>
            {
                float a = u * Mathf.PI * 2f;
                float run = t < time ? EaseOutCubic(t / time) : 1f + (t - time) * 0.12f;
                float r = Mathf.Max(0.9f, maxR * run);
                float fade = 1f - Mathf.Clamp01((t - time) / (life - time));
                float n = Mathf.PerlinNoise(Mathf.Cos(a) * 5f + seed, Mathf.Sin(a) * 5f + t * 5f);
                float lift = Mathf.Sin(Mathf.Pow(v, 1.6f) * Mathf.PI);
                float height = (0.06f + n * n * 0.75f) * Mathf.Sqrt(S) * fade * Mathf.Lerp(0.6f, 1f, run);
                float d = r - (1f - v) * 0.85f + Mathf.Max(0f, v - 0.7f) * 0.9f * n;
                p = floor + new Vector3(Mathf.Cos(a) * d, 0.03f + lift * height, Mathf.Sin(a) * d);
                c = VfxArt.Wet(Mathf.Clamp01((v - 0.6f) * 2.5f * n * 1.6f), fade * 0.9f * Mathf.Clamp01(v * 2f));
            }, 1f, 0.5f);
        }

        private IEnumerator Nova(Vector3 center, float radius)
        {
            center = GroundPoint(Caster.Head.position) + Vector3.up * 0.8f;
            Caster.Hitstop(0.04f);
            bool volt = Volt, liquid = Liquid, aqua = Aqua, frost = Frost, terra = Terra, gale = Gale, holy = Holy;
            if (!volt && !liquid && !Inert && !holy) FlashLight.Spawn(center, Glow, 6f * P, 8f, 0.35f);
            Sound(SfxKind.Thump, center, 0.9f, 0.8f);
            Sound(ProceduralAudio.FromElement(El.sound), center, 0.8f, El.soundPitch);
            var hit = new System.Collections.Generic.HashSet<IDamageable>();
            const float time = 0.35f;
            float maxR = radius;
            bool real = VfxArt.Realistic, warm = real && (Env & EnvFlags.Heat) != 0;
            // Realistic: no additive ring (the ground dust below carries the wave) and fewer, cooling embers.
            if (!real) FadingQuad.Spawn(center - Vector3.up * 0.75f, Vector3.up, VfxKit.RingMat, GlowLdr, 0.5f, maxR * 2.2f, time * 1.4f);
            if (!volt && !liquid && !Inert && !holy) VfxKit.Burst(center, Quaternion.identity, new BurstSpec
            {
                Count = Mathf.RoundToInt((real ? 30 : 70) * P), ColorA = warm ? VfxArt.EmberHot : CoreLdr, ColorB = warm ? VfxArt.EmberCool : GlowLdr,
                Speed = new Vector2(maxR / time * 0.6f, maxR / time), Size = real ? new Vector2(0.012f, 0.03f) : new Vector2(0.02f, 0.07f), Life = new Vector2(0.3f, 0.6f),
                Radius = 0.3f, Stretched = true, Drag = 1f, Gravity = 0.4f, Collide = true, Noise = El.turbulence * 0.5f, Material = real ? VfxArt.EmberMat : VfxKit.Hot
            });
            if (!liquid && !Inert && !holy) GroundDust(center - Vector3.up * 0.75f, Vector3.up, maxR * 0.8f);
            // The element erupts along the wave front in two rings (inner, then outer), never at the center:
            // the player stands there and a fireball around the VR camera would blind them.
            Vector3 floor = GroundPoint(center);
            float spin = Random.Range(0f, 360f);
            int ringsDone = 0;
            if (warm)
            {
                // Realistic fire: one unbroken front of flame rolling outward, not a circle of separate fireballs.
                VfxArt.FireWave(floor, maxR, time);
                ringsDone = 2;
            }
            float nextFront = 0f, nextRing = 0.9f;
            if (liquid)
            {
                ringsDone = 2;
                if (aqua) WaterRing(floor, maxR, time);
                // Wet or frosted ground stays behind.
                WorldFx.Impact(floor, maxR * 0.6f, El, P);
            }
            if (holy)
            {
                ringsDone = 2;
                HolyLights.Dim(1.5f);
                HolyFront(floor, maxR, time);
            }
            float nextMist = 0.6f;
            if (volt)
            {
                VfxArt.LichtenbergMark(floor, Vector3.up, maxR * 0.7f, true);
                ringsDone = 2;
            }
            if (terra || gale)
            {
                ringsDone = 2;
                WorldFx.Impact(floor, maxR * 0.6f, El, P);
                if (terra)
                {
                    VfxArt.StoneDustFall(floor);
                }
                else
                {
                    VfxArt.DustRing(floor, Vector3.up, maxR * 0.9f);
                    DriftingMist.Disturb(floor, maxR * 1.5f, 6f, 0.5f);
                }
            }
            int heave = 0;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float r = maxR * EaseOutCubic(t / time);
                // Two rings break the floor (or burst the air) as the front passes, a third at the rim.
                while ((terra || gale) && heave < 3 && r >= maxR * (0.3f + 0.32f * heave) * 0.98f)
                {
                    float ringR = maxR * (0.3f + 0.32f * heave);
                    if (terra) HeaveRing(floor, ringR, heave, spin);
                    else GustRing(floor, ringR, heave, spin);
                    heave++;
                }
                while (holy && r >= nextMist)
                {
                    // Lit haze and grains left along the passing front.
                    float ringR = nextMist;
                    nextMist += 0.75f;
                    int n = Mathf.RoundToInt(ringR * 6f);
                    for (int k = 0; k < n; k++)
                    {
                        float a = (spin + (k + Random.Range(-0.4f, 0.4f)) * 360f / n) * Mathf.Deg2Rad;
                        var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Vector3 at = GroundPoint(floor + outward * ringR);
                        if (k % 2 == 0) VfxArt.HolyHaze(at + Vector3.up * 0.3f, outward, 1, new Vector2(1f, 2.5f), new Vector2(0.7f, 1.5f),
                            new Vector2(0.7f, 1.4f), 15f, 0.15f, 0.2f);
                        VfxArt.HolyGrains(at + Vector3.up * 0.12f, outward + Vector3.up * 0.8f, 4, new Vector2(0.4f, 2.2f), new Vector2(0.012f, 0.03f),
                            new Vector2(0.7f, 1.8f), 35f, 0.2f);
                    }
                }
                if (volt && t >= nextFront)
                {
                    nextFront = t + 0.07f;
                    NovaFront(floor, r, maxR, spin, t < 0.01f);
                }
                while (liquid && nextRing <= maxR && r >= nextRing * 0.97f)
                {
                    float ringR = nextRing;
                    nextRing += maxR * (frost ? 0.19f : 0.3f);
                    int n = Mathf.RoundToInt(ringR * (frost ? 3.6f : 3.4f));
                    for (int k = 0; k < n; k++)
                    {
                        float a = (spin + (k + Random.Range(-0.3f, 0.3f)) * 360f / n) * Mathf.Deg2Rad;
                        var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Vector3 at = GroundPoint(floor + outward * (ringR + Random.Range(-0.25f, 0.25f)));
                        if (aqua)
                        {
                            VfxArt.Drops(at + Vector3.up * 0.15f, (Vector3.up + outward).normalized, 4, new Vector2(1.5f, 4f),
                                new Vector2(0.03f, 0.09f), new Vector2(0.3f, 0.7f), 35f, 0.2f, 0.65f, 0.03f, 1.3f);
                            VfxArt.Spray(at + Vector3.up * 0.2f, outward + Vector3.up * 0.6f, 2, new Vector2(1f, 3.5f),
                                new Vector2(0.5f, 1.15f), new Vector2(0.5f, 1.1f), 35f, 0.25f, 0.6f);
                            if (k % 3 == 0) VfxArt.Vapour(at + Vector3.up * 0.2f, 1, 0.3f, new Vector2(0.8f, 1.6f), new Vector2(0.3f, 1.2f), 0.24f);
                            // Churned foam left on the flags behind the front.
                            if (k % 2 == 0)
                            {
                                var foam = GroundMark.Spawn(at + Vector3.up * 0.012f, Vector3.up, VfxArt.FoamTex, false,
                                    new Color(0.62f, 0.68f, 0.74f, 0.34f), Random.Range(1.1f, 2.3f), Random.Range(0f, 360f), 2.2f, fadeFast: true);
                                foam.gameObject.AddComponent<GrowMark>().Init(0.45f, 0.4f);
                            }
                        }
                        else
                        {
                            float h = Mathf.Lerp(0.35f, 0.95f, ringR / maxR) * Random.Range(0.55f, 1.25f) * Mathf.Sqrt(S);
                            IceSpike.Erupt(at + Vector3.down * 0.05f, (Vector3.up + outward * Random.Range(0.4f, 0.9f)).normalized, h,
                                h * Random.Range(0.3f, 0.45f), Random.Range(1.4f, 2.2f), 0f, 0.09f, k % 2 == 0);
                            if (k % 4 == 0) VfxArt.Vapour(at + Vector3.up * 0.25f, 1, 0.2f, new Vector2(0.5f, 1.1f), new Vector2(0.3f, 1f), 0.3f, 0.02f);
                            if (k % 3 == 0) VfxArt.IceGrains(at + Vector3.up * 0.2f, outward + Vector3.up, 5, new Vector2(1f, 4f), 40f, 0.1f);
                        }
                    }
                }
                while (ringsDone < 2 && r >= maxR * (ringsDone == 0 ? 0.5f : 0.92f))
                {
                    float ringR = maxR * (ringsDone == 0 ? 0.5f : 0.92f);
                    int n = ringsDone == 0 ? 6 : 12;
                    for (int k = 0; k < n; k++)
                    {
                        float a = (spin + (k + (ringsDone == 0 ? 0f : 0.5f)) * 360f / n) * Mathf.Deg2Rad;
                        Vector3 p = GroundPoint(floor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ringR);
                        ElementFlourish(p, Vector3.up, maxR * 0.22f, ringsDone == 0 ? 0.3f : 0.4f);
                    }
                    ringsDone++;
                }
                ForEachTarget(center, r, d =>
                {
                    if (!hit.Add(d)) return;
                    Vector3 away = d.Center - center; away.y = 0.3f;
                    HitTarget(d, T.damage * P, away.normalized * (T.knockback + 2f * P));
                    Sparks(d.Center, away, 20, 4f);
                });
                yield return null;
            }
        }

        /// <summary>A low rolling wall of lit haze that starts clear of the caster and dies at the rim.</summary>
        private void HolyFront(Vector3 floor, float maxR, float time)
        {
            float seed = Random.value * 10f;
            const float after = 0.9f;
            for (int layer = 0; layer < 2; layer++)
            {
                float lag = layer * 0.45f, tall = layer == 0 ? 0.9f : 0.55f;
                WaterSurface.Spawn(transform, 64, 8, VfxArt.FrontMat, time + after,
                    (float u, float v, float t, out Vector3 p, out Color c) =>
                    {
                        float a = u * Mathf.PI * 2f;
                        float run = t < time ? EaseOutCubic(t / time) : 1f + (t - time) * 0.15f;
                        float r = Mathf.Max(1.2f, maxR * run - lag);
                        float n = Mathf.PerlinNoise(Mathf.Cos(a) * 4f + seed + layer * 7f, Mathf.Sin(a) * 4f + t * 2.5f);
                        float h = tall * (0.45f + n * 1.1f);
                        // Leans outward, like a front.
                        float lean = v * 0.55f + (n - 0.5f) * 0.5f;
                        p = floor + new Vector3(Mathf.Cos(a) * (r + lean), 0.02f + v * h, Mathf.Sin(a) * (r + lean));
                        float fade = Mathf.Clamp01(t / 0.15f) * (1f - Mathf.Clamp01((t - time) / after));
                        c = VfxArt.Gold(0.38f * fade * fade);
                    });
            }
            HolyLights.Flare(floor + Vector3.up * 1.6f, 3.2f * P, maxR * 2.2f, 0.18f, 0.15f, 1.1f);
            VfxArt.HolyMark(floor, Vector3.up, maxR * 0.85f, 0.18f, 5f);
            DriftingMist.Disturb(floor, maxR * 1.3f, 3f, 0.3f);
        }

        /// <summary>The floor bucking: broken slabs thrust up round the circle, cracks between them, dust behind.</summary>
        private void HeaveRing(Vector3 floor, float ringR, int index, float spin)
        {
            int n = 7 + index * 3;
            VfxArt.RaisedRing(floor, ringR, n, (0.62f + 0.18f * index) * S, 0f, 1.5f - 0.2f * index, spin + index * 23f);
            // Smaller broken rubble fills the gaps, so it reads as one heaved rim and not separate blocks.
            VfxArt.RaisedRing(floor, ringR, n + 4 + index * 2, (0.3f + 0.08f * index) * S, 0.02f, 1.3f - 0.2f * index, spin + index * 23f + 17f, false);
            var rubble = VfxArt.Grit(floor + Vector3.up * 0.1f, Vector3.up, 14 + index * 6, new Vector2(0.3f, 1.5f), new Vector2(0.04f, 0.13f),
                new Vector2(0.6f, 1.2f), 80f, ringR, 1.2f);
            if (rubble != null)
            {
                var rim = rubble.shape;
                rim.radiusThickness = 0.08f;
                rim.shapeType = ParticleSystemShapeType.Circle;
                rim.rotation = Vector3.zero;
                rubble.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
            for (int i = 0; i < n; i++)
            {
                float a = (spin + index * 40f + (i + Random.Range(-0.3f, 0.3f)) * 360f / n) * Mathf.Deg2Rad;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 at = GroundPoint(floor + outward * ringR);
                VfxArt.Dust(at + Vector3.up * 0.15f, outward + Vector3.up * 0.9f, 1, new Vector2(1f, 3.5f), new Vector2(0.6f, 1.3f) * S,
                    new Vector2(1.2f, 2.8f), 30f, 0.15f);
                if (i % 2 == 0) VfxArt.Gravel(at + Vector3.up * 0.1f, outward + Vector3.up, 4, new Vector2(1.5f, 5f), new Vector2(0.03f, 0.1f), 40f);
                if (i % 3 == index) VfxArt.CrackGround(at, 0.8f * S);
            }
        }

        /// <summary>One shell of the pressure wave: air bends, threads fly outward, the floor is stripped.</summary>
        private void GustRing(Vector3 floor, float ringR, int index, float spin)
        {
            int n = 8 + index * 3;
            for (int i = 0; i < n; i++)
            {
                float a = (spin + index * 40f + (i + Random.Range(-0.3f, 0.3f)) * 360f / n) * Mathf.Deg2Rad;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 at = GroundPoint(floor + outward * ringR);
                VfxArt.Air(at + Vector3.up * 0.6f, outward, 2, new Vector2(3f, 7f), new Vector2(0.7f, 1.5f) * S, new Vector2(0.2f, 0.4f), 20f, 0.2f);
                VfxArt.Wisps(at + Vector3.up * 0.35f, outward + Vector3.up * 0.12f, 4, new Vector2(5f, 11f), new Vector2(0.18f, 0.55f) * S,
                    new Vector2(0.25f, 0.6f), 18f, 0.3f, 0.6f, 2.8f, 1.2f);
                VfxArt.BlownDust(at, outward, 1, 7f, 0.8f * S, 0.2f);
                if (i % 2 == 0) VfxArt.Litter(at + Vector3.up * 0.1f, outward + Vector3.up * 0.8f, 9, new Vector2(2f, 7f), 30f, 0.3f);
            }
        }

        /// <summary>Ground channels racing outward from around the feet to the current front.</summary>
        private void NovaFront(Vector3 floor, float front, float maxR, float spin, bool first)
        {
            const int Arms = 9;
            var spec = BoltSpec.Default(GlowLdr);
            spec.Width = 0.022f * Mathf.Sqrt(S);
            spec.Branches = 3;
            spec.Strikes = 2;
            spec.Afterglow = 0.14f;
            spec.Roughness = 0.3f;
            float reach = Mathf.Min(maxR, Mathf.Max(1.4f, front * 1.25f));
            for (int i = 0; i < Arms; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, spin + i * 360f / Arms + Random.Range(-16f, 16f), 0f);
                Vector3 from = floor + turn * Vector3.forward * 0.8f + Vector3.up * 0.04f;
                Vector3 to = GroundPoint(floor + turn * Vector3.forward * reach * Random.Range(0.75f, 1f)) + Vector3.up * 0.09f;
                spec.Lift = Random.Range(0.05f, 0.3f);
                // Three lights around the ring are enough.
                spec.Light = i % 3 == 0 ? (first ? 5f : 2.5f) * P : 0f;
                spec.LightRange = 6f;
                // No two arms alike: heavy ones and faint ones, each splitting off toward the ground beside it.
                var arm = spec;
                arm.Width *= i % 3 == 0 ? Random.Range(1.2f, 1.7f) : Random.Range(0.35f, 0.9f);
                arm.Branches = 5;
                VfxArt.GroundBolt(from, to, arm);
                var fork = arm;
                fork.Width *= 0.45f;
                fork.Light = 0f;
                Vector3 split = Vector3.Lerp(from, to, Random.Range(0.2f, 0.65f));
                Vector3 astray = Quaternion.Euler(0f, Random.Range(30f, 75f) * (Random.value < 0.5f ? -1f : 1f), 0f) * (to - split);
                VfxArt.GroundBolt(split, GroundPoint(split + astray * Random.Range(0.4f, 0.8f)) + Vector3.up * 0.09f, fork);
                // The front throws a fork up as it goes.
                var post = spec;
                post.Light = 0f;
                post.Width *= 0.8f;
                LightningBolt.Fire(to, to + Vector3.up * Random.Range(0.5f, 1.4f) + Random.insideUnitSphere * 0.3f, post);
                if (i % 2 == 0) VfxArt.SparkSpray(to, Vector3.up, Mathf.RoundToInt(3 * P), 4f);
            }
            if (front < maxR * 0.8f) return;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = GroundPoint(floor + Quaternion.Euler(0f, spin + 40f + i * 90f, 0f) * Vector3.forward * maxR * 0.9f);
                VfxArt.Puff(p, 1.2f);
                ArcCrawler.Ground(p, 0.8f, 0.6f, GlowLdr);
            }
        }

        private IEnumerator Ring(Vector3 center, float radius)
        {
            int n = Mathf.Max(4, T.count);
            float ringR = radius * 1.4f;
            if (!Holy) FadingQuad.Spawn(center + Vector3.up * 0.04f, Vector3.up, VfxKit.RingMat, GlowLdr, ringR * 2.4f, ringR * 2.2f, 0.6f, false);
            var hit = new System.Collections.Generic.HashSet<IDamageable>();
            for (int i = 0; i < n; i++)
            {
                float a = i * 360f / n;
                Vector3 p = GroundPoint(center + Quaternion.Euler(0f, a, 0f) * Vector3.forward * ringR);
                if (Holy) VfxArt.HolyPillar(transform, p, 3.5f, radius * 0.25f, 0.7f, 0.15f, 0.1f, 0.9f);
                else if (Volt) LightningLights.Pulse(p + Vector3.up * 0.4f, 2f * P, 3f);
                else FlashLight.Spawn(p + Vector3.up * 0.4f, Glow, 2f * P, 3f, 0.2f);
                Sparks(p, Vector3.up, Mathf.RoundToInt(18 * P), 5f);
                Shockwave(p + Vector3.up * 0.04f, Vector3.up, Glow, radius * 0.5f, 0.3f);
                Damage(p + Vector3.up * 0.5f, radius * 0.5f, T.damage * P * 0.5f, 2f, hit, false);
                Sound(SfxKind.Thump, p, 0.4f, 1.3f + i * 0.05f);
                yield return new WaitForSeconds(0.05f);
            }
            yield return new WaitForSeconds(0.1f);
            ForEachTarget(center, ringR, d => d.Push((center - d.Center).normalized * 3f));
            Impact(center + Vector3.up * 0.3f, Vector3.up, ringR, T.damage * P, 2f, 1.3f);
            DustRing(center, ringR);
        }

        private IEnumerator Zone(Vector3 center, float radius)
        {
            float duration = (T.duration > 0f ? T.duration : 4f) * (Spec.Tier == 2 ? 1.5f : 1f);
            Sound(ProceduralAudio.FromElement(El.sound), center, 0.7f, El.soundPitch * 0.8f);
            Shockwave(center + Vector3.up * 0.05f, Vector3.up, Glow, radius, 0.5f);
            var zone = GroundZone.Spawn(center, radius, duration, T.damage * P / 2f, Spec, Caster.HitMask);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                // Pull toward the center a little so targets stay in.
                ForEachTarget(center, radius * 1.2f, d => { Vector3 to = center - d.Center; to.y = 0f; d.Push(to * Time.deltaTime * 1.5f); });
                yield return null;
            }
            if (zone != null) Impact(center + Vector3.up * 0.3f, Vector3.up, radius, T.damage * P, 3f, 0.8f);
        }

        private IEnumerator Quake(Vector3 target, float radius)
        {
            Vector3 start = GroundPoint(Caster.Head.position + Caster.BodyForward * 1.2f);
            Vector3 dir = target - start; dir.y = 0f;
            if (dir.sqrMagnitude < 1f) dir = Caster.BodyForward * 6f;
            float length = Mathf.Max(dir.magnitude, 6f) * (Spec.Tier == 2 ? 1.3f : 1f);
            dir.Normalize();
            int steps = Mathf.Max(4, T.count);
            var hit = new System.Collections.Generic.HashSet<IDamageable>();
            Caster.Hitstop(0.03f);
            for (int i = 0; i < steps; i++)
            {
                float u = (i + 1) / (float)steps;
                Vector3 p = GroundPoint(start + dir * length * u);
                float r = radius * Mathf.Lerp(0.6f, 1f, u);
                Debris(p, Vector3.up, Mathf.RoundToInt(10 * S), 5f);
                Smoke(p, 4, 0.9f * S);
                Shockwave(p + Vector3.up * 0.04f, Vector3.up, Glow, r, 0.35f);
                Sparks(p, Vector3.up, Mathf.RoundToInt(12 * P), 5f);
                if (Holy) VfxArt.HolyPillar(transform, p, 3f, r * 0.4f, 0.65f, 0.15f, 0.1f, 1f);
                if (Terra)
                {
                    // The ground ruptures along the line: slabs tipped to both sides of the fissure.
                    Vector3 side = Vector3.Cross(Vector3.up, dir);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Vector3 at = GroundPoint(p + side * k * r * Random.Range(0.3f, 0.55f));
                        float s = r * Random.Range(0.45f, 0.75f);
                        EarthRock.Raise(at, Quaternion.LookRotation(side * k) * Quaternion.Euler(Random.Range(20f, 45f), Random.Range(-25f, 25f),
                            Random.Range(-25f, 25f)), new Vector3(s * 1.1f, s, s * 0.45f), 0f, 0.1f, 1.6f);
                    }
                    EarthRock.Toss(p + Vector3.up * 0.2f, Vector3.up * Random.Range(3f, 6f) + Random.insideUnitSphere * 2f,
                        Random.Range(0.12f, 0.26f) * S, 3f);
                    VfxArt.CrackGround(p, r * 0.8f);
                    VfxArt.Dust(p + Vector3.up * 0.2f, Vector3.up, 3, new Vector2(2f, 5f), new Vector2(0.6f, 1.3f) * S, new Vector2(1.2f, 2.6f),
                        35f, r * 0.4f);
                }
                else if (Gale)
                {
                    VfxArt.Air(p + Vector3.up * 0.5f, Vector3.up, 3, new Vector2(2f, 6f), new Vector2(0.8f, 1.6f) * S, new Vector2(0.2f, 0.4f), 60f, r * 0.3f);
                    VfxArt.Wisps(p + Vector3.up * 0.3f, dir + Vector3.up * 0.5f, 10, new Vector2(4f, 10f), new Vector2(0.2f, 0.55f) * S,
                        new Vector2(0.25f, 0.6f), 55f, r * 0.3f, 0.6f, 2.6f, 1.4f);
                    VfxArt.GustDust(p, dir, r * 0.8f, 5);
                    VfxArt.Litter(p + Vector3.up * 0.1f, dir + Vector3.up, 8, new Vector2(2f, 7f), 40f, r * 0.3f);
                }
                if (Damage(p + Vector3.up * 0.5f, r, T.damage * P, 0f, hit) > 0) Caster.Hitstop(0.03f);
                ForEachTarget(p + Vector3.up * 0.5f, r, d => d.Push(Vector3.up * 4f + dir * 2f));
                Sound(SfxKind.Rumble, p, 0.5f, 1.2f - 0.05f * i);
                yield return new WaitForSeconds(0.07f);
            }
        }

        private void DustRing(Vector3 point, float radius)
        {
            if (Holy) return; // the bloom already rolls its own haze outward
            bool dusty = El.solidDebris || Tr.Solid;
            var ring = VfxKit.NewSystem("DustRing", VfxArt.DustMat);
            ring.transform.position = point + Vector3.up * 0.1f;
            ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var main = ring.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f * radius, 2.8f * radius);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f * S, 0.9f * S);
            main.startColor = dusty ? new Color(0.45f, 0.4f, 0.32f, 0.6f) : Color.Lerp(new Color(0.55f, 0.55f, 0.58f, 0.35f), VfxKit.Ldr(Glow, 0.35f), 0.2f);
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.duration = 0.1f;
            var em = ring.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(50 * S)) });
            var shape = ring.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.3f;
            var lv = ring.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.drag = 3f;
            VfxKit.OverLife(ring, VfxArt.DustMat);
            ring.Play();
        }

    }

    internal static class VecExt
    {
        public static Vector3 Flat(this Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
