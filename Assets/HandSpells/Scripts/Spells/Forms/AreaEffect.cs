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
            GroundMark.Spawn(g, Vector3.up, VfxArt.SigilTex, true, VfxKit.Ldr(Glow, 0.9f), radius * 2.2f, Random.Range(0f, 360f),
                T.delay + 0.15f, fadeFast: false, rotate: 90f);
            FadingQuad.Spawn(g + Vector3.up * 0.03f, Vector3.up, VfxKit.RingMat, GlowLdr, radius * 2f, radius * 1.6f, T.delay + 0.1f, false);
        }

        private IEnumerator SkyStrike(Vector3 point, float radius, float weight)
        {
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

        private IEnumerator Nova(Vector3 center, float radius)
        {
            center = GroundPoint(Caster.Head.position) + Vector3.up * 0.8f;
            Caster.Hitstop(0.04f);
            FlashLight.Spawn(center, Glow, 6f * P, 8f, 0.35f);
            Sound(SfxKind.Thump, center, 0.9f, 0.8f);
            Sound(ProceduralAudio.FromElement(El.sound), center, 0.8f, El.soundPitch);
            var hit = new System.Collections.Generic.HashSet<IDamageable>();
            const float time = 0.35f;
            float maxR = radius;
            bool real = VfxArt.Realistic, warm = real && (Env & EnvFlags.Heat) != 0;
            // Realistic: no additive ring (the ground dust below carries the wave) and fewer, cooling embers.
            if (!real) FadingQuad.Spawn(center - Vector3.up * 0.75f, Vector3.up, VfxKit.RingMat, GlowLdr, 0.5f, maxR * 2.2f, time * 1.4f);
            VfxKit.Burst(center, Quaternion.identity, new BurstSpec
            {
                Count = Mathf.RoundToInt((real ? 30 : 70) * P), ColorA = warm ? VfxArt.EmberHot : CoreLdr, ColorB = warm ? VfxArt.EmberCool : GlowLdr,
                Speed = new Vector2(maxR / time * 0.6f, maxR / time), Size = real ? new Vector2(0.012f, 0.03f) : new Vector2(0.02f, 0.07f), Life = new Vector2(0.3f, 0.6f),
                Radius = 0.3f, Stretched = true, Drag = 1f, Gravity = 0.4f, Collide = true, Noise = El.turbulence * 0.5f, Material = real ? VfxArt.EmberMat : VfxKit.Hot
            });
            GroundDust(center - Vector3.up * 0.75f, Vector3.up, maxR * 0.8f);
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
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float r = maxR * EaseOutCubic(t / time);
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

        private IEnumerator Ring(Vector3 center, float radius)
        {
            int n = Mathf.Max(4, T.count);
            float ringR = radius * 1.4f;
            FadingQuad.Spawn(center + Vector3.up * 0.04f, Vector3.up, VfxKit.RingMat, GlowLdr, ringR * 2.4f, ringR * 2.2f, 0.6f, false);
            var hit = new System.Collections.Generic.HashSet<IDamageable>();
            for (int i = 0; i < n; i++)
            {
                float a = i * 360f / n;
                Vector3 p = GroundPoint(center + Quaternion.Euler(0f, a, 0f) * Vector3.forward * ringR);
                FlashLight.Spawn(p + Vector3.up * 0.4f, Glow, 2f * P, 3f, 0.2f);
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
                if (Damage(p + Vector3.up * 0.5f, r, T.damage * P, 0f, hit) > 0) Caster.Hitstop(0.03f);
                ForEachTarget(p + Vector3.up * 0.5f, r, d => d.Push(Vector3.up * 4f + dir * 2f));
                Sound(SfxKind.Rumble, p, 0.5f, 1.2f - 0.05f * i);
                yield return new WaitForSeconds(0.07f);
            }
        }

        private void DustRing(Vector3 point, float radius)
        {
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
