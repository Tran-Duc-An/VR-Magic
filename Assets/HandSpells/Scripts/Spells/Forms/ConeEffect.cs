using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Wave / Flash: a cone blast from the hand. Wave = rolling front that shoves (water hits hard,
    /// wind shoves far), Flash = instant bright cone (blind with light, burn with fire).
    /// </summary>
    public class ConeEffect : SpellEffect
    {
        protected override IEnumerator Run()
        {
            Vector3 dir = Spec.Direction.sqrMagnitude > 1e-4f ? Spec.Direction.normalized : Caster.BodyForward;
            Vector3 flatDir = Vector3.ProjectOnPlane(dir, Vector3.up).normalized;
            if (flatDir.sqrMagnitude < 0.5f) flatDir = Caster.BodyForward;
            Vector3 origin = Spec.Origin + flatDir * 0.3f;
            float range = T.range * Mathf.Sqrt(S) * Tr.RadiusMul;
            float half = T.angle;

            ReleaseBurst(origin, flatDir, 1.2f);
            Sound(SfxKind.Whoosh, origin, 1f, 0.8f);
            Sound(ProceduralAudio.FromElement(El.sound), origin + flatDir * 2f, 0.8f, El.soundPitch);
            Caster.Hitstop(0.03f);
            var stream = ProceduralAudio.StartLoop(SfxKind.Stream, transform, 0.9f, 1f, El);

            float speed = range / Mathf.Max(0.05f, T.duration > 0f ? T.duration : 0.35f);
            // Fast glints riding the front.
            bool real = VfxArt.Realistic, warm = real && (Env & EnvFlags.Heat) != 0;
            bool volt = Volt;
            bool liquid = Liquid;
            float floorY = GroundPoint(origin + flatDir * 1.5f).y;
            bool holy = Holy;
            if (holy) HolyFan(origin, flatDir, half, range, speed);
            if (Aqua)
            {
                Surge(origin, flatDir, half, range, speed, floorY, 1f, 0f);
                Surge(origin, flatDir, half * 0.7f, range * 0.85f, speed, floorY, 0.65f, 0.09f);
                VfxArt.Drops(origin + flatDir * 0.4f, flatDir, Mathf.RoundToInt(55 * S), new Vector2(speed * 0.2f, speed * 0.7f),
                    new Vector2(0.03f, 0.1f), new Vector2(0.4f, 1f), half, 0.12f, 0.6f, 0.025f);
            }
            else if (liquid)
            {
                VfxArt.IceGrains(origin + flatDir * 0.2f, flatDir, Mathf.RoundToInt(130 * S), new Vector2(speed * 0.3f, speed), half * 0.8f,
                    0.1f, 0.35f);
                VfxArt.Vapour(origin + flatDir * 1.6f, 8, 0.3f, new Vector2(0.6f, 1.3f), new Vector2(0.5f, 2f), 0.3f, 0.03f);
                VfxArt.IceChips(origin + flatDir * 0.5f, flatDir, Mathf.RoundToInt(16 * S), new Vector2(speed * 0.3f, speed * 0.8f),
                    new Vector2(0.03f, 0.1f), half * 0.7f);
            }
            bool terra = Terra, gale = Gale, inert = Inert;
            if (terra)
            {
                VfxArt.Gravel(origin + flatDir * 0.5f, flatDir + Vector3.down * 0.15f, Mathf.RoundToInt(30 * S), new Vector2(speed * 0.25f, speed * 0.6f),
                    new Vector2(0.03f, 0.1f), half * 0.7f);
                VfxArt.Grit(origin + flatDir * 0.4f, flatDir, Mathf.RoundToInt(80 * S), new Vector2(speed * 0.3f, speed * 0.9f),
                    new Vector2(0.015f, 0.05f), new Vector2(0.3f, 0.7f), half, 0.1f);
                VfxArt.StoneDustFall(origin + flatDir * range * 0.6f);
            }
            else if (gale)
            {
                VfxArt.Air(origin + flatDir * 0.8f, flatDir, Mathf.RoundToInt(16 * S), new Vector2(speed * 0.3f, speed * 1.1f),
                    new Vector2(0.5f, 1.8f) * S, new Vector2(0.25f, 0.55f), half * 0.8f, 0.2f, 1f, 1f);
                VfxArt.Wisps(origin + flatDir * 0.5f, flatDir, Mathf.RoundToInt(90 * S), new Vector2(speed * 0.4f, speed * 1.4f),
                    new Vector2(0.08f, 0.4f) * S, new Vector2(0.3f, 0.75f), half, 0.15f, 0.55f, 3f, 1.2f);
                VfxArt.Litter(origin + flatDir * 0.8f, flatDir, Mathf.RoundToInt(28 * S), new Vector2(speed * 0.3f, speed * 0.8f), half, 0.2f);
                DriftingMist.Disturb(origin + flatDir * range * 0.5f, range * 0.6f, 6f, 0.3f);
            }
            if (!volt && !liquid && !inert && !holy) VfxKit.Burst(origin, Quaternion.LookRotation(flatDir), new BurstSpec
            {
                Count = Mathf.RoundToInt((real ? 28 : 70) * P * S), ColorA = warm ? VfxArt.EmberHot : CoreLdr,
                ColorB = warm ? VfxArt.EmberCool : GlowLdr,
                Speed = new Vector2(speed * 0.6f, speed), Size = new Vector2(0.025f * S, 0.08f * S) * (real ? 0.5f : 1f),
                Life = new Vector2(range / speed * 0.8f, range / speed * 1.1f), ConeAngle = half, Radius = 0.15f,
                Gravity = Tr.Gravity > 0f ? 0.6f : 0.1f, Stretched = true, Drag = 0.6f, Collide = true,
                Noise = El.turbulence * 0.6f, Material = real ? VfxArt.EmberMat : VfxKit.Hot
            });
            if (warm) VfxArt.FireBreath(origin, flatDir, half, range, speed, S);
            // The body: roiling flame for heat, a pale lit mist otherwise (never an additive blob).
            bool hot = (Env & EnvFlags.Heat) != 0;
            if (!warm && !volt && !liquid && !inert && !holy) VfxKit.Burst(origin, Quaternion.LookRotation(flatDir), new BurstSpec
            {
                Count = Mathf.RoundToInt((hot ? 48 : 26) * S), ColorA = hot ? new Color(1f, 0.9f, 0.6f) : Color.Lerp(new Color(0.7f, 0.72f, 0.78f, 0.35f), VfxKit.Ldr(Glow, 0.4f), 0.3f),
                ColorB = hot ? new Color(1f, 0.45f, 0.12f) : new Color(0.5f, 0.52f, 0.58f, 0.25f),
                Speed = new Vector2(speed * 0.35f, speed * 0.8f), Size = new Vector2(0.7f * S, 1.5f * S),
                Life = new Vector2(range / speed * 0.9f, range / speed * 1.6f), ConeAngle = half * 0.8f, Radius = 0.2f, Drag = 1.0f,
                Gravity = hot ? -0.1f : 0f, Noise = 0.4f + El.turbulence, Material = hot ? VfxArt.FlameMat : VfxArt.SmokeMat
            });
            if (hot && !warm)
                VfxKit.Burst(origin,Quaternion.LookRotation(flatDir), new BurstSpec
                {
                    Count = Mathf.RoundToInt(10 * S), ColorA = new Color(0.1f, 0.09f, 0.08f, 0.5f), ColorB = new Color(0.25f, 0.23f, 0.21f, 0.35f),
                    Speed = new Vector2(speed * 0.3f, speed * 0.6f), Size = new Vector2(1f * S, 2f * S),
                    Life = new Vector2(1.4f, 2.4f), ConeAngle = half * 0.7f, Radius = 0.3f, Drag = 1.2f, Gravity = -0.08f,
                    Noise = 0.5f, Material = VfxArt.SmokeMat
                });
            if (!volt && !liquid && !inert && !holy) FlashLight.Spawn(origin + flatDir, Glow, 5f * P, range, 0.3f);
            float nextRow = 1.5f;

            // Rolling front: targets are hit when the front reaches them.
            var hit = new HashSet<IDamageable>();
            float duration = range / speed;
            float nextFan = 0f;
            for (float t = 0f; t <= duration; t += Time.deltaTime)
            {
                float front = speed * t;
                while (liquid && nextRow <= range && front >= nextRow)
                {
                    Row(origin, flatDir, half, nextRow, range);
                    nextRow += Frost ? 0.65f : 1.4f;
                }
                while (inert && nextRow <= range && front >= nextRow)
                {
                    if (terra) Rupture(origin, flatDir, half, nextRow, range);
                    else Sweepfront(origin, flatDir, half, nextRow);
                    nextRow += terra ? 0.85f : 1.1f;
                }
                if (volt && t >= nextFan)
                {
                    nextFan = t + 0.1f;
                    Fan(origin, flatDir, half, Mathf.Clamp(front * 1.3f, 1.5f, range), t < 0.01f);
                }
                ForEachTarget(origin, front, d =>
                {
                    Vector3 to = d.Center - origin;
                    Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up);
                    if (Vector3.Angle(flatDir, flat) > half + 8f || hit.Contains(d)) return;
                    hit.Add(d);
                    float falloff = Mathf.Lerp(1f, 0.6f, flat.magnitude / range);
                    HitTarget(d, T.damage * P * falloff, (flatDir + Vector3.up * 0.25f).normalized * (T.knockback + 1.5f * P) * falloff);
                    Sparks(d.Center, -flatDir, Mathf.RoundToInt(18 * P), 4f);
                    Caster.Hitstop(0.025f);
                });
                yield return null;
            }
            if (stream != null) stream.Stop(0.6f);
            if (liquid)
            {
                // The far end: the wave breaks, or the last spikes stand; the ground stays wet or frosted.
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 p = GroundPoint(origin + Quaternion.AngleAxis(i * half * 0.6f, Vector3.up) * flatDir * range * 0.82f);
                    if (Aqua) VfxArt.Splash(p, Vector3.up, 0.9f * S, 0.55f, false);
                    WorldFx.Impact(Vector3.Lerp(origin, p, i == 0 ? 0.75f : 0.55f), 1.2f * S, El, P * 0.5f);
                }
            }
            if (volt)
            {
                // The last strokes reach the far end and earth there.
                for (int i = 0; i < 2; i++)
                {
                    yield return new WaitForSeconds(0.08f);
                    Fan(origin, flatDir, half, range, false);
                }
            }
            yield return new WaitForSeconds(0.8f);
        }

        /// <summary>
        /// A fan of soft shafts opening out of the hand, grains riding the front and the floor lit
        /// under it. The slow Wave runs out with its front; the Flash opens at once and lingers.
        /// </summary>
        private void HolyFan(Vector3 origin, Vector3 dir, float half, float range, float speed)
        {
            HolyLights.Dim(1.4f);
            float run = range / speed;
            bool flash = run < 0.2f;
            float rise = 0.17f;
            const int Count = 9;
            for (int i = 0; i < Count; i++)
            {
                float yaw = Mathf.Lerp(-half, half, (i + Random.Range(0.2f, 0.8f)) / Count);
                Vector3 outward = Quaternion.AngleAxis(yaw, Vector3.up) * dir;
                float length = range * Random.Range(0.75f, 1.1f);
                Vector3 end = origin + outward * length;
                // Spread between a little above the hand and down to the floor.
                end.y = Mathf.Lerp(GroundPoint(end).y + 0.1f, origin.y + 0.5f, (i % 3) / 2f);
                Vector3 from = origin + outward * 0.5f;
                VfxArt.HolyShaft(transform, t => (from, Vector3.Lerp(from, end, Mathf.Clamp01(0.25f + t / Mathf.Max(0.16f, run)))),
                    0.03f, length * Mathf.Tan(half * Mathf.Deg2Rad) * 0.2f, flash ? 0.8f : 1f, rise, flash ? 0.15f : run * 0.8f,
                    flash ? 1.2f : 0.9f, VfxArt.FanMat, i % 2 == 0 ? VfxArt.HolyGold : VfxArt.HolyPale);
            }
            VfxArt.HolyGrains(origin + dir * 0.6f, dir, Mathf.RoundToInt(90 * S), new Vector2(speed * 0.1f, speed * 0.75f),
                new Vector2(0.012f, 0.03f), new Vector2(0.6f, 1.5f), half, 0.15f, 0.2f, 2.2f);
            VfxArt.HolyHaze(origin + dir * 1.6f, dir, 10, new Vector2(speed * 0.1f, speed * 0.45f), new Vector2(0.7f, 1.7f),
                new Vector2(0.8f, 1.6f), half, 0.3f, 0.15f);
            HolyLights.Flare(origin + dir * range * 0.45f + Vector3.up * 0.4f, 3f * P, range * 1.6f, 0.18f, flash ? 0.12f : run, 1f);
            for (int i = -1; i <= 1; i++)
            {
                Vector3 p = GroundPoint(origin + Quaternion.AngleAxis(i * half * 0.55f, Vector3.up) * dir * range * (i == 0 ? 0.7f : 0.55f));
                VfxArt.HolyMark(p, Vector3.up, range * 0.22f, 0.13f, 4f);
            }
            DriftingMist.Disturb(origin + dir * range * 0.5f, range * 0.5f, 2f, 0.3f);
        }

        /// <summary>One step of the front: spray torn off the wave, or a row of ice breaking out of the ground.</summary>
        private void Row(Vector3 origin, Vector3 dir, float half, float r, float range)
        {
            bool aqua = Aqua;
            int n = Mathf.Clamp(Mathf.RoundToInt(r * half / 30f * (aqua ? 1f : 1.7f)), 2, aqua ? 5 : 8);
            for (int i = 0; i < n; i++)
            {
                float yaw = Mathf.Lerp(-half, half, (i + Random.value) / n);
                Vector3 outward = Quaternion.AngleAxis(yaw, Vector3.up) * dir;
                Vector3 at = GroundPoint(origin + outward * r);
                if (aqua)
                {
                    VfxArt.Drops(at + Vector3.up * 0.6f * S, outward + Vector3.up * 0.8f, 7, new Vector2(2f, 6f), new Vector2(0.03f, 0.1f),
                        new Vector2(0.35f, 0.8f), 30f, 0.25f, 0.7f, 0.03f, 1.3f);
                    if (i % 2 == 0) VfxArt.Spray(at + Vector3.up * 0.5f * S, outward, 1, new Vector2(2f, 5f), new Vector2(0.6f, 1.2f) * S,
                        new Vector2(0.4f, 0.8f), 25f, 0.2f, 0.7f);
                }
                else
                {
                    float h = Mathf.Lerp(0.3f, 1.25f, r / range) * Random.Range(0.55f, 1.25f) * S;
                    IceSpike.Erupt(at + Vector3.down * 0.05f, (Vector3.up + outward * Random.Range(0.5f, 1f)).normalized, h,
                        h * Random.Range(0.28f, 0.45f), Random.Range(1.8f, 2.6f));
                    if (i % 3 == 0) VfxArt.Vapour(at + Vector3.up * 0.3f, 1, 0.2f, new Vector2(0.6f, 1.2f), new Vector2(0.3f, 1f), 0.28f, 0.02f);
                    if (i % 3 == 1) VfxArt.IceGrains(at + Vector3.up * 0.3f, outward + Vector3.up, 6, new Vector2(1f, 4f), 35f, 0.1f);
                }
            }
        }

        /// <summary>One row of ground breaking open: slabs thrust up leaning forward, rock and dust thrown.</summary>
        private void Rupture(Vector3 origin, Vector3 dir, float half, float r, float range)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(r * half / 30f), 1, 5);
            for (int i = 0; i < n; i++)
            {
                float yaw = Mathf.Lerp(-half, half, (i + Random.value) / n);
                Vector3 outward = Quaternion.AngleAxis(yaw, Vector3.up) * dir;
                Vector3 at = GroundPoint(origin + outward * r);
                float s = Mathf.Lerp(0.35f, 0.95f, r / range) * Random.Range(0.65f, 1.3f) * S;
                EarthRock.Raise(at, Quaternion.LookRotation(outward) * Quaternion.Euler(Random.Range(22f, 52f), Random.Range(-35f, 35f),
                    Random.Range(-28f, 28f)), new Vector3(s, s * Random.Range(0.8f, 1.2f), s * Random.Range(0.35f, 0.55f)), 0f, 0.1f,
                    Random.Range(1.1f, 1.8f));
                VfxArt.Dust(at + Vector3.up * 0.2f, outward + Vector3.up * 1.2f, 1, new Vector2(1.5f, 4.5f), new Vector2(0.7f, 1.6f) * S,
                    new Vector2(1.2f, 2.8f), 30f, 0.2f);
                VfxArt.Gravel(at + Vector3.up * 0.1f, outward + Vector3.up * 1.3f, 4, new Vector2(2f, 6f), new Vector2(0.03f, 0.1f), 35f);
                if (i % 2 == 0) VfxArt.CrackGround(at, 0.7f * S);
                if (Random.value < 0.35f)
                    EarthRock.Toss(at + Vector3.up * 0.2f, outward * Random.Range(1f, 3f) + Vector3.up * Random.Range(3f, 5.5f),
                        Random.Range(0.1f, 0.24f) * S, 3f);
            }
        }

        /// <summary>The front of the gust passing one distance: bent air and dust stripped off the floor.</summary>
        private void Sweepfront(Vector3 origin, Vector3 dir, float half, float r)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(r * half / 35f), 2, 5);
            for (int i = 0; i < n; i++)
            {
                float yaw = Mathf.Lerp(-half, half, (i + Random.value) / n);
                Vector3 outward = Quaternion.AngleAxis(yaw, Vector3.up) * dir;
                Vector3 at = GroundPoint(origin + outward * r);
                VfxArt.Air(at + Vector3.up * Random.Range(0.5f, 1.3f), outward, 1, new Vector2(4f, 8f), new Vector2(0.7f, 1.4f) * S,
                    new Vector2(0.2f, 0.4f), 12f, 0.2f);
                VfxArt.BlownDust(at, outward, 2, 8f, 0.7f * S, 0.25f);
                if (i % 2 == 0) VfxArt.Litter(at + Vector3.up * 0.1f, outward + Vector3.up * 0.7f, 8, new Vector2(2f, 7f), 30f, 0.3f);
            }
        }

        /// <summary>A thrown sheet of water: leaves the hand as a narrow tongue, drops and runs on as a breaking wave.</summary>
        private void Surge(Vector3 origin, Vector3 dir, float half, float range, float speed, float floorY, float tall, float delay)
        {
            float seed = Random.value * 10f;
            float run = range / speed;
            WaterSurface.Spawn(transform, 44, 14, VfxArt.WaterSheetMat, delay + run + 0.45f,
                (float u, float v, float t, out Vector3 p, out Color c) =>
                {
                    float time = Mathf.Max(0f, t - delay);
                    float over = Mathf.Clamp01((time - run) / 0.45f);
                    float front = Mathf.Min(range, speed * time) + over * 0.6f;
                    float depth = 1.9f;
                    float d = Mathf.Max(0.25f, front - (1f - v) * depth + Mathf.Max(0f, v - 0.72f) * 1.3f);
                    float yaw = Mathf.Lerp(-half, half, u);
                    float side = Mathf.Abs(u - 0.5f) * 2f;
                    float n = Mathf.PerlinNoise(u * 6f + seed, time * 4f + v * 1.5f);
                    float m = Mathf.PerlinNoise(u * 15f + seed, v * 5f - time * 9f);
                    float lift = Mathf.Sin(Mathf.Pow(v, 1.5f) * Mathf.PI * 0.82f);
                    float height = (0.35f + n * 0.9f + (m - 0.5f) * 0.4f) * tall * S * Mathf.Clamp01(front / 2.5f) *
                                   (1f - side * side * 0.55f) * (1f - over);
                    float ground = Mathf.Lerp(origin.y - 0.15f, floorY, Mathf.SmoothStep(0f, 1f, d / 2.2f));
                    Vector3 q = origin + Quaternion.AngleAxis(yaw, Vector3.up) * dir * d;
                    p = new Vector3(q.x, ground + 0.03f + lift * height, q.z);
                    float foam = Mathf.Clamp01((v - 0.5f) * 2.2f * (0.6f + m)) + Mathf.Clamp01(0.3f - v) + over * 0.5f;
                    c = VfxArt.Wet(foam, (time > 0f ? 1f - over : 0f) * Mathf.Clamp01(v * 2.5f));
                }, 1f, 0.9f);
        }

        /// <summary>Forked channels from the hand, spread over the cone; most of them earth on the floor.</summary>
        private void Fan(Vector3 origin, Vector3 dir, float half, float reach, bool first)
        {
            int n = P > 1.5f ? 3 : 2;
            // One flash as it leaves the hand, then a steady light down the cone.
            LightningLights.Add(origin + dir * reach * 0.5f + Vector3.up * 0.4f, (first ? 6f : 3.5f) * P, 6f);
            int thick = Random.Range(0, n);
            for (int i = 0; i < n; i++)
            {
                float yaw = Mathf.Lerp(-half, half, (i + Random.value) / n);
                Vector3 end = origin + Quaternion.AngleAxis(yaw, Vector3.up) * dir * reach * Random.Range(0.65f, 1f);
                bool earths = Random.value < 0.65f;
                if (earths) end = GroundPoint(end) + Vector3.up * 0.03f;
                else end.y += Random.Range(-0.3f, 0.5f);
                var spec = BoltSpec.Default(GlowLdr);
                spec.Width = (i == thick ? 0.017f : 0.006f) * Mathf.Sqrt(S) * Random.Range(0.8f, 1.2f);
                spec.Branches = i == thick ? 3 : 1;
                spec.Strikes = 2;
                spec.ThinStart = true;
                spec.MaxKink = 0.28f;
                spec.Roughness = 0.17f;
                spec.Afterglow = 0.16f;
                LightningBolt.Fire(origin, end, spec);
                if (!earths) continue;
                VfxArt.SparkSpray(end, Vector3.up, Mathf.RoundToInt(4 * P), 3.5f);
                if (i % 3 == 0) VfxArt.LichtenbergMark(end - Vector3.up * 0.03f, Vector3.up, 0.6f * S, false);
            }
        }
    }
}
