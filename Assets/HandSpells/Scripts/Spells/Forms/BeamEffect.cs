using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Beam / Lance: (optional charge) then a straight ray that damages what it hits.
    /// Lance = short range, short duration, no charge. Pierce elements go through targets.</summary>
    public class BeamEffect : SpellEffect
    {
        private const int Points = 18;

        protected override IEnumerator Run()
        {
            Vector3 dir = Spec.Direction.sqrMagnitude > 1e-4f ? Spec.Direction.normalized : Caster.BodyForward;
            // Start a little ahead of the hands so the beam never fills the player's view.
            Vector3 origin = Spec.Origin + dir * 0.35f;

            // Charge: energy converging into the hands.
            bool real = VfxArt.Realistic, fire = real && (Env & EnvFlags.Heat) != 0;
            bool volt = Volt;
            bool liquid = Liquid, aqua = Aqua;
            if (liquid)
            {
                // Water or frost gathering in front of the hand.
                if (aqua) VfxArt.Drops(origin, Random.onUnitSphere, 14, new Vector2(-1.2f, -0.6f), new Vector2(0.015f, 0.04f),
                    new Vector2(0.15f, 0.2f), 0f, 0.22f, 0.5f, 0f, 0f);
                else VfxArt.Vapour(origin, 3, 0.1f, new Vector2(0.12f, 0.3f), new Vector2(0f, 0.2f), 0.3f, 0.03f);
            }
            if (volt)
            {
                var gather = BoltSpec.Default(GlowLdr);
                gather.Width = 0.004f;
                gather.Branches = 1;
                for (int i = 0; i < 6; i++)
                    LightningBolt.Fire(origin + Random.onUnitSphere * 0.3f, origin, gather);
            }
            bool terra = Terra, gale = Gale, inert = Inert, holy = Holy;
            if (holy)
            {
                HolyLights.Dim(2.4f);
                VfxArt.HolyGather(origin, P);
            }
            // Loose grit, or air and dust, sucked in toward the hand.
            if (terra) VfxArt.Grit(origin, Random.onUnitSphere, Mathf.RoundToInt(22 * P), new Vector2(-2.4f, -1.2f), new Vector2(0.012f, 0.035f),
                new Vector2(0.15f, 0.2f), 0f, 0.35f, 0f);
            if (gale)
            {
                VfxArt.Air(origin, Vector3.up, 4, new Vector2(0f, 0.2f), new Vector2(0.25f, 0.5f), new Vector2(0.15f, 0.22f), 0f, 0.05f);
                VfxArt.Wisps(origin, Random.onUnitSphere, Mathf.RoundToInt(10 * P), new Vector2(-2.6f, -1.4f), new Vector2(0.03f, 0.09f),
                    new Vector2(0.14f, 0.2f), 0f, 0.4f, 0.45f, 3f, 0.3f);
            }
            var charge = volt || liquid || inert || holy ? null : VfxKit.Burst(origin, Quaternion.identity, new BurstSpec
            {
                Count = Mathf.RoundToInt((real ? 24 : 40) * P), ColorA = fire ? VfxArt.EmberHot : CoreLdr, ColorB = fire ? VfxArt.EmberCool : GlowLdr,
                Speed = real ? new Vector2(-3f, -1.5f) : new Vector2(-6f, -3f), Size = real ? new Vector2(0.012f, 0.028f) : new Vector2(0.03f, 0.07f),
                Life = new Vector2(0.15f, 0.2f), Radius = real ? 0.4f : 0.8f, Stretched = true, Material = real ? VfxArt.EmberMat : VfxKit.Hot
            });
            var chargeLight = volt || liquid || inert || holy ? null : FlashLight.Spawn(origin, Glow, 1.5f * P, 2f, 0.25f);            Sound(SfxKind.Ready, origin, 0.8f, 0.7f);
            if (T.delay > 0f) yield return new WaitForSeconds(T.delay);

            ReleaseBurst(origin, dir, 0.6f);
            Caster.Hitstop(0.04f);
            Sound(SfxKind.Whoosh, origin, 1f, 0.7f);
            Sound(ProceduralAudio.FromElement(El.sound), origin + dir * 3f, 1f, El.soundPitch * 0.9f);

            var glow = MakeLine("Glow", 0.4f * S, GlowLdr);
            var core = MakeLine("Core", 0.16f * S, CoreLdr);
            LineRenderer accent = Spec.Accent != null ? MakeLine("Accent", 0.3f * S, AccentLdr) : null;

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(transform, false);
            muzzle.transform.position = origin;
            if (!volt && !liquid && !inert && !holy) VfxKit.Emitter(muzzle.transform, VfxKit.Soft, 30f, new Vector2(0.1f, 0.2f), Vector2.zero,
                new Vector2(0.18f * S, 0.3f * S), CoreLdr, GlowLdr, true, 0.02f);
            var muzzleLight = AttachLight(muzzle.transform, 1.5f * P, 3f);
            ProceduralAudio.StartLoop(SfxKind.Stream, muzzle.transform, 0.9f, 1f, El); // fades out with the muzzle

            var end = new GameObject("End");
            end.transform.SetParent(transform, false);
            var endSparks = Embers(end.transform, 200f * P, 0.08f * S);
            if (!inert) VfxKit.Stretch(endSparks);
            var endLight = AttachLight(end.transform, 4f * P, 5f * S);

            // Realistic fire: a jet of burning gas around a thin hot thread, not a neon tube.
            ParticleSystem jet = fire ? VfxArt.FireJet(muzzle.transform, dir, S * T.size / 0.7f) : null;
            float thread = fire ? 0.22f : 1f;
            if (fire)
            {
                // Orange, not white-yellow: the thread must not read as a laser inside the flame.
                core.startColor = VfxArt.EmberHot;
                core.endColor = VfxArt.EmberCool;
            }

            float duration = (T.duration > 0f ? T.duration : 1f) + 0.2f * P;
            float w = T.size;

            // Realistic light: a volumetric ray with dust turning in it, no lines.
            Vector3 rayEnd = origin + dir * T.range;
            ParticleSystem motes = null, veil = null;
            if (holy)
            {
                glow.enabled = core.enabled = false;
                if (accent != null) accent.enabled = false;
                float wide = S * w;
                System.Func<float, (Vector3, Vector3)> ends = t => (origin, rayEnd);
                VfxArt.HolyShaft(transform, ends, 0.05f * wide, 0.42f * wide, 0.5f, 0.16f, duration - 0.16f, 0.5f, VfxArt.RayMat);
                VfxArt.HolyShaft(transform, ends, 0.02f * wide, 0.14f * wide, 0.8f, 0.15f, duration - 0.15f, 0.35f, VfxArt.RayMat, VfxArt.HolyPale);
                motes = VfxArt.HolyGrainEmitter(transform, 260f, new Vector2(0.5f, 1.2f), Vector2.zero, new Vector2(0.01f, 0.026f), 0.1f, 0.03f);
                veil = VfxArt.HolyHazeEmitter(transform, 24f, new Vector2(0.6f, 1.2f), Vector2.zero, new Vector2(0.3f, 0.8f) * wide, 0.1f, 0.14f);
                foreach (var ps in new[] { motes, veil })
                {
                    var box = ps.shape;
                    box.shapeType = ParticleSystemShapeType.Box;
                    var vel = ps.velocityOverLifetime;
                    vel.enabled = true;
                    vel.space = ParticleSystemSimulationSpace.World;
                    vel.x = dir.x * 2.5f;
                    vel.y = dir.y * 2.5f;
                    vel.z = dir.z * 2.5f;
                }
            }

            // Realistic water / ice: a pressurised jet of real matter instead of lines.
            Vector3 beamEnd = origin + dir * T.range;
            ParticleSystem stream = null, mist = null, frost = null;
            float nextSpikes = 0f, nextShard = 0f;
            if (liquid)
            {
                glow.enabled = core.enabled = false;
                if (accent != null) accent.enabled = false;
                muzzle.transform.rotation = Quaternion.LookRotation(dir);
                stream = VfxArt.DropEmitter(muzzle.transform, aqua ? 190f : 480f, new Vector2(0.3f, 0.34f), new Vector2(20f, 26f),
                    aqua ? new Vector2(0.03f, 0.1f) * Mathf.Sqrt(S) : new Vector2(0.012f, 0.042f) * Mathf.Sqrt(S),
                    aqua ? 0.8f : 0.6f, 0.04f, aqua ? 0.2f : 0.07f, aqua ? 0.022f : 0.016f); // ice: fine matte grains
                var cone = stream.shape;
                cone.shapeType = ParticleSystemShapeType.Cone;
                cone.angle = aqua ? 2.2f : 4f;
                // Ice: broken beads of frost shed along the jet and only a thin trace of cold, no puffs.
                mist = aqua
                    ? VfxArt.SprayEmitter(transform, 45f, new Vector2(0.3f, 0.7f), new Vector2(0f, 0.5f), new Vector2(0.25f, 0.65f) * S, 0.08f, 0.55f)
                    : VfxArt.SprayEmitter(transform, 30f, new Vector2(0.2f, 0.45f), new Vector2(0.2f, 1.2f), new Vector2(0.07f, 0.18f) * S, 0.14f, 0.4f, 0.8f);
                if (!aqua)
                {
                    var frostJet = VfxArt.WispEmitter(muzzle.transform, 80f, new Vector2(0.28f, 0.38f), new Vector2(19f, 25f),
                        new Vector2(0.06f, 0.2f) * Mathf.Sqrt(S), 0.05f, 0.45f, 3.5f, 0.3f);
                    var spread = frostJet.shape;
                    spread.shapeType = ParticleSystemShapeType.Cone;
                    spread.angle = 3f;
                    var tint = frostJet.main;
                    tint.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.9f, 1f, 0.6f), new Color(0.5f, 0.65f, 0.82f, 0.45f));
                    frost = frostJet;
                }
                var box = mist.shape;
                box.shapeType = ParticleSystemShapeType.Box;
                if (aqua)
                {
                    WaterJet(origin, dir, () => beamEnd, duration, 0.16f * S * w, 0.9f, 3f);
                    WaterJet(origin, dir, () => beamEnd, duration, 0.085f * S * w, 1f, -5f);
                }
            }
            var streams = new List<ParticleSystem>();
            float nextBurst = 0f, nextStones = 0f;
            if (inert)
            {
                glow.enabled = core.enabled = false;
                if (accent != null) accent.enabled = false;
                muzzle.transform.rotation = Quaternion.LookRotation(dir);
                StreamBody(muzzle.transform, terra, S * Mathf.Sqrt(w), streams);
            }
            bool pierce = Tr.Pierce;
            float tick = 0.1f; // hit on the first frame (lance)
            var hitOnce = new HashSet<IDamageable>();
            var positions = new Vector3[Points];

            // Realistic lightning: no tube, one heavy channel and two thinner ones that keep re-forming.
            LightningBolt channel = null, second = null, third = null;
            float nextContact = 0f;
            if (volt)
            {
                glow.enabled = core.enabled = false;
                var spec = BoltSpec.Default(GlowLdr);
                spec.Owner = transform;
                spec.Width = 0.028f * S * w;
                spec.Roughness = 0.14f;
                spec.MaxKink = 0.35f;
                spec.ThinStart = true;
                spec.Branches = 6;
                spec.Seek = 2.5f;
                spec.Light = 2.5f * P;
                spec.LightRange = 6f;
                spec.LightAt = origin + dir * 4f;
                channel = LightningBolt.Hold(origin, origin + dir * T.range, spec);
                spec.Width *= 0.4f;
                spec.Roughness = 0.22f;
                spec.Branches = 2;
                spec.Light = 0f;
                second = LightningBolt.Hold(origin, origin + dir * T.range, spec);
                third = LightningBolt.Hold(origin, origin + dir * T.range, spec);
            }

            for (float t = 0f; t < duration + 0.25f; t += Time.deltaTime)
            {
                float fade = t < duration ? 1f : 1f - (t - duration) / 0.25f;
                float pulse = 1f + 0.18f * Mathf.Sin(t * 45f);

                float maxLength = T.range;
                Vector3 endPoint = origin + dir * maxLength;
                Vector3 normal = -dir;
                RaycastHit info = default;
                bool hit = !pierce && Physics.SphereCast(origin, 0.2f * S, dir, out info, maxLength, Caster.HitMask, QueryTriggerInteraction.Ignore);
                if (hit) { endPoint = origin + dir * info.distance; normal = info.normal; }

                for (int i = 0; i < Points; i++)
                {
                    float u = i / (float)(Points - 1);
                    Vector3 p = Vector3.Lerp(origin, endPoint, u);
                    float wobble = Mathf.Sin(u * 20f - t * 30f) * 0.02f;
                    float jitter = El.jitter > 0f ? El.jitter * 0.25f : 0f;
                    if (i > 0 && i < Points - 1) p += Random.insideUnitSphere * jitter + Vector3.up * wobble;
                    positions[i] = p;
                }
                Apply(glow, positions, 0.4f * S * w * pulse * fade * thread);
                Apply(core, positions, 0.11f * S * w * pulse * fade * thread);
                if (accent != null) Apply(accent, positions, 0.3f * S * w * (2f - pulse) * fade);
                if (jet != null) VfxArt.AimJet(jet, Vector3.Distance(origin, endPoint), t < duration);

                if (liquid)
                {
                    beamEnd = endPoint;
                    float length = Vector3.Distance(origin, endPoint);
                    var sm = stream.main;
                    sm.startLifetime = new ParticleSystem.MinMaxCurve(length / 26f, length / 21f);
                    // Mist or vapour shed along the whole jet, not at the hand.
                    mist.transform.SetPositionAndRotation(origin + dir * (length * 0.5f + 0.8f), Quaternion.LookRotation(dir));
                    var box = mist.shape;
                    box.scale = new Vector3(0.1f, 0.1f, Mathf.Max(0.1f, length - 1.6f));
                    if (t >= duration)
                    {
                        VfxKit.StopEmitting(stream);
                        VfxKit.StopEmitting(mist);
                        if (frost != null) VfxKit.StopEmitting(frost);
                    }
                    else if (!aqua && t >= nextShard)
                    {
                        // Real shards driven down the stream, so it is not just a white streak.
                        nextShard = t + 0.035f;
                        VfxArt.IceChips(origin + dir * Random.Range(0.6f, 2.5f), dir, 3,new Vector2(15f, 22f), new Vector2(0.05f, 0.15f) * Mathf.Sqrt(S), 2.5f, 0.06f);
                    }
                    if (t < duration && t >= nextSpikes)
                    {
                        nextSpikes = t + 0.22f;
                        if (aqua) VfxArt.Splash(endPoint, normal, 0.45f * S, hit ? 0.5f : 0.25f, hit);
                        else
                        {
                            VfxArt.IceChips(endPoint, normal, Mathf.RoundToInt(5 * P), new Vector2(1.5f, 4f), new Vector2(0.04f, 0.12f));
                            if (hit) VfxArt.IceCluster(GroundPoint(endPoint), 0.6f * S, 0.5f * S, 4, 2f);
                        }
                    }
                }

                if (holy)
                {
                    rayEnd = endPoint;
                    float length = Vector3.Distance(origin, endPoint);
                    foreach (var ps in new[] { motes, veil })
                    {
                        ps.transform.SetPositionAndRotation(origin + dir * (length * 0.5f + 0.4f), Quaternion.LookRotation(dir));
                        var box = ps.shape;
                        box.scale = new Vector3(0.3f * S, 0.3f * S, Mathf.Max(0.1f, length - 0.8f));
                        if (t >= duration) VfxKit.StopEmitting(ps);
                    }
                    if (t < duration && t >= nextBurst)
                    {
                        nextBurst = t + 0.2f;
                        VfxArt.HolyGrains(endPoint + normal * 0.15f, normal, Mathf.RoundToInt(9 * P), new Vector2(0.6f, 2.6f),
                            new Vector2(0.012f, 0.03f), new Vector2(0.7f, 1.8f), 75f, 0.15f);
                        VfxArt.HolyHaze(endPoint + normal * 0.2f, normal, 2, new Vector2(0.3f, 1.2f), new Vector2(0.6f, 1.3f) * S,
                            new Vector2(0.7f, 1.4f), 80f, 0.2f, 0.14f);
                    }
                }

                if (inert)
                {
                    float length = Vector3.Distance(origin, endPoint);
                    foreach (var ps in streams)
                    {
                        var m = ps.main;
                        float v = m.startSpeed.constantMax;
                        m.startLifetime = new ParticleSystem.MinMaxCurve(length / v, length / (v * 0.8f));
                        if (t >= duration) VfxKit.StopEmitting(ps);
                    }
                    if (terra && t < duration && t >= nextStones)
                    {
                        // Solid stones riding the stream: they catch the light where the grit cannot.
                        nextStones = t + 0.035f;
                        VfxArt.Gravel(origin + dir * Random.Range(0.3f, 1.5f), dir, 3, new Vector2(18f, 26f), new Vector2(0.06f, 0.17f), 1.8f, 0.08f);
                    }
                    if (t < duration && t >= nextBurst)
                    {
                        nextBurst = t + 0.11f;
                        Vector3 floor = GroundPoint(origin + dir * Mathf.Min(length, Random.Range(2.5f, 9f)));
                        if (terra)
                        {
                            // Real stones hammering down the stream and off whatever it meets.
                            VfxArt.Gravel(endPoint, normal + Random.insideUnitSphere * 0.4f, 6, new Vector2(2f, 6f), new Vector2(0.03f, 0.11f), 55f);
                            VfxArt.Grit(endPoint, normal, 16, new Vector2(2f, 8f), new Vector2(0.02f, 0.06f), new Vector2(0.3f, 0.8f), 65f, 0.15f);
                            VfxArt.Dust(endPoint + normal * 0.15f, normal, 3, new Vector2(1f, 3.5f), new Vector2(0.55f, 1.3f) * S,
                                new Vector2(1.2f, 2.8f), 70f, 0.2f);
                            if (Random.value < 0.6f)
                                EarthRock.Toss(endPoint + normal * 0.2f, normal * Random.Range(1.5f, 3.5f) + Random.insideUnitSphere * 2.5f,
                                    Random.Range(0.08f, 0.2f) * S, 2.5f);
                        }
                        else
                        {
                            VfxArt.Air(endPoint + normal * 0.2f, normal, 3, new Vector2(1f, 5f), new Vector2(0.7f, 1.5f) * S, new Vector2(0.2f, 0.4f),
                                80f, 0.2f);
                            VfxArt.Wisps(endPoint + normal * 0.15f, normal, 9, new Vector2(3f, 9f), new Vector2(0.14f, 0.45f) * S,
                                new Vector2(0.25f, 0.6f), 85f, 0.2f, 0.55f, 2.6f, 1.4f);
                            VfxArt.Litter(floor + Vector3.up * 0.1f, dir + Vector3.up * 0.6f, 7, new Vector2(3f, 8f), 30f, 0.3f);
                            DriftingMist.Disturb(endPoint, 2f, 2f, 0.5f);
                        }
                        VfxArt.BlownDust(floor, dir, 2, 6f, 0.6f * S, 0.3f);
                    }
                }

                if (volt)
                {
                    if (t < duration)
                    {
                        channel.SetEnds(origin, endPoint);
                        second.SetEnds(origin, endPoint);
                        third.SetEnds(origin, endPoint);
                        if (t >= nextContact)
                        {
                            nextContact = t + 0.12f;
                            VfxArt.SparkSpray(endPoint, normal, Mathf.RoundToInt(6 * P), 5f);
                            if (hit) ArcCrawler.Ground(GroundPoint(endPoint), 0.8f * S, 0.25f, GlowLdr);
                        }
                    }
                    else if (channel != null)
                    {
                        // Once only: a released bolt goes back to the pool and belongs to someone else.
                        channel.Release();
                        second.Release();
                        third.Release();
                        channel = null;
                    }
                }

                end.transform.SetPositionAndRotation(endPoint, Quaternion.LookRotation(normal));
                endLight.intensity = inert ? 0f : (hit ? 4f : 1.5f) * P * fade;
                muzzleLight.intensity = inert ? 0f : 1.5f * P * fade * pulse;

                tick += Time.deltaTime;
                if (t < duration && tick > 0.1f)
                {
                    tick = 0f;
                    if (pierce)
                    {
                        // Everything along the ray.
                        var along = Physics.SphereCastAll(origin, 0.35f * S * w, dir, maxLength, Caster.HitMask, QueryTriggerInteraction.Ignore);
                        var seen = new HashSet<IDamageable>();
                        foreach (var h in along)
                        {
                            var d = h.collider.GetComponentInParent<IDamageable>();
                            if (d == null || !seen.Add(d)) continue;
                            HitTarget(d, T.damage * P / Mathf.Max(1f, duration * 10f), dir * 1.2f);
                            if (hitOnce.Add(d)) { Caster.Hitstop(0.04f); Sparks(d.Center, -dir, Mathf.RoundToInt(15 * P), 4f); }
                        }
                    }
                    else if (hit)
                    {
                        int n = Damage(endPoint, 0.7f * S * w, T.damage * P / Mathf.Max(1f, duration * 10f), 1.2f, null, hitOnce.Count == 0);
                        if (n > 0)
                        {
                            if (hitOnce.Count == 0) Caster.Hitstop(0.05f);
                            ForEachTarget(endPoint, 0.7f * S, d => hitOnce.Add(d));
                            Sparks(endPoint, normal, Mathf.RoundToInt(10 * P), 4f);
                        }
                        if (!volt) Shockwave(endPoint + normal * 0.05f, normal, Glow, 0.7f * S, 0.25f);
                    }
                }
                yield return null;
            }

            VfxKit.StopEmitting(transform);
            glow.enabled = core.enabled = false;
            if (accent != null) accent.enabled = false;
            muzzleLight.enabled = endLight.enabled = false;
            if (chargeLight != null) Destroy(chargeLight.gameObject);
            if (charge != null) Destroy(charge.gameObject);
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>A pressurised stream of gravel and dust, or a howling jet of mist, grit and bent air.</summary>
        private static void StreamBody(Transform muzzle, bool stone, float scale, List<ParticleSystem> into)
        {
            void Jet(ParticleSystem ps, float angle, float width)
            {
                if (ps == null) return;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = angle;
                shape.radius = width;
                into.Add(ps);
            }
            var speed = new Vector2(19f, 25f);
            if (stone)
            {
                Jet(VfxArt.GritEmitter(muzzle, 420f, new Vector2(0.3f, 0.4f), speed, new Vector2(0.025f, 0.1f) * scale, 0.04f, 0.05f), 2f, 0.07f);
                var dust = VfxArt.DustEmitter(muzzle, 150f, new Vector2(0.3f, 0.45f), speed * 0.85f, new Vector2(0.4f, 0.9f) * scale, 0.05f, 0.85f);
                Jet(dust, 2.2f, 0.05f);
                // Streaked along the flight, so it reads as a driven stream and not as separate puffs.
                var streak = dust.GetComponent<ParticleSystemRenderer>();
                streak.renderMode = ParticleSystemRenderMode.Stretch;
                streak.lengthScale = 2.4f;
                streak.velocityScale = 0f;
                var grow = dust.sizeOverLifetime;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1.6f));
                return;
            }
            Jet(VfxArt.WispEmitter(muzzle, 190f, new Vector2(0.3f, 0.4f), speed, new Vector2(0.08f, 0.3f) * scale, 0.05f, 0.55f, 4f, 0.5f), 2.4f, 0.08f);
            var air = VfxArt.AirEmitter(muzzle, 75f, new Vector2(0.3f, 0.4f), speed * 0.9f, new Vector2(0.35f, 0.75f) * scale, 0.04f);
            Jet(air, 1.6f, 0.04f);
            if (air != null)
            {
                var grow = air.sizeOverLifetime;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1.4f));
            }
            Jet(VfxArt.GritEmitter(muzzle, 120f, new Vector2(0.3f, 0.4f), speed, new Vector2(0.012f, 0.035f), 0.08f, 0.1f), 3f, 0.1f);
        }

        /// <summary>A lumpy, streaked tube of water under pressure, thin at the hand.</summary>
        private void WaterJet(Vector3 origin, Vector3 dir, System.Func<Vector3> end, float duration, float radius, float foam, float spin)
        {
            Vector3 right = Vector3.Cross(Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up, dir).normalized;
            Vector3 up = Vector3.Cross(dir, right);
            float seed = Random.value * 10f;
            WaterSurface.Spawn(transform, 12, 60, VfxArt.WaterRingMat, duration + 0.25f,
                (float u, float v, float t, out Vector3 p, out Color c) =>
                {
                    float length = Vector3.Distance(origin, end());
                    // The front shoots out; when it stops the tail leaves the hand and runs after it.
                    float head = Mathf.Min(length, t * 90f);
                    float tail = t > duration ? (t - duration) / 0.25f * length : 0f;
                    float d = Mathf.Lerp(Mathf.Min(tail, head), head, v);
                    float a = u * Mathf.PI * 2f + d * spin - t * spin * 9f;
                    float n = Mathf.PerlinNoise(d * 2.4f - t * 40f + seed, Mathf.Cos(a) * 1.5f);
                    float swell = Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(d / 2.5f)) * (1f + d * 0.03f);
                    float r = radius * swell * (0.5f + n * 1.1f);
                    p = origin + dir * d + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * r + up * (Mathf.Sin(d * 2.3f - t * 30f) * 0.025f);
                    // Clear glassy stretches near the hand, breaking into white further out.
                    float aerate = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(d / 5f));
                    c = VfxArt.Wet(foam * aerate * (0.15f + n * 1.2f), Mathf.Clamp01(d * 1.6f));
                }, 4f, 0.5f);
        }

        private LineRenderer MakeLine(string name, float width, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = VfxKit.BeamMat;
            lr.positionCount = Points;
            lr.useWorldSpace = true;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.View;
            lr.numCapVertices = 6;
            lr.startColor = color;
            lr.endColor = new Color(color.r, color.g, color.b, 0.6f);
            lr.widthMultiplier = width;
            // Thin at the hands, full width ~2 m out: keeps the near end from washing out the screen.
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(0.08f, 1f), new Keyframe(1f, 0.85f));
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private static void Apply(LineRenderer lr, Vector3[] positions, float width)
        {
            lr.SetPositions(positions);
            lr.widthMultiplier = Mathf.Max(0f, width);
        }
    }
}
