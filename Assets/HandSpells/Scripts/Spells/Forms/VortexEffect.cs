using System.Collections;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Vortex / Storm: a swirling vortex opens at the aim point and drags targets in, then
    /// collapses. speed &gt; 0 → it travels forward (Storm).</summary>
    public class VortexEffect : SpellEffect
    {
        protected override IEnumerator Run()
        {
            Vector3 fwd = Caster.BodyForward;
            float radius = T.radius * S * Tr.RadiusMul;
            // A travelling storm starts clear of the player, then rolls toward the aim point.
            Vector3 center = T.speed > 0f
                ? GroundPoint(Caster.Head.position + fwd * (radius + 2.5f)) + Vector3.up * 1.2f
                : TargetPoint() + Vector3.up * 1.2f;

            ReleaseBurst(Spec.Origin, -fwd, 0.6f);
            Sound(SfxKind.Whoosh, center, 1f, 0.55f);
            Sound(ProceduralAudio.FromElement(El.sound), center, 0.6f, El.soundPitch * 0.8f);

            if (VfxArt.Realistic)
            {
                yield return Column(center, fwd, radius);
                yield break;
            }

            var root = new GameObject("Vortex");
            root.transform.SetParent(transform, false);
            root.transform.position = center;
            root.transform.rotation = Quaternion.LookRotation(Vector3.up, fwd); // local Z = up: circle shape (local XY) lies flat

            // Swirl: particles orbit the vertical axis and spiral inward.
            var swirl = VfxKit.NewSystem("Swirl", VfxKit.Hot, root.transform);
            swirl.transform.localRotation = Quaternion.identity;
            var main = swirl.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f * S, 0.14f * S);
            main.startColor = new ParticleSystem.MinMaxGradient(CoreLdr, GlowLdr);
            var em = swirl.emission;
            em.rateOverTime = 260f * S;
            var shape = swirl.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.radiusThickness = 0.3f;
            var vel = swirl.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(5f);
            vel.radial = new ParticleSystem.MinMaxCurve(-2f * S);
            VfxKit.FadeOut(swirl);
            VfxKit.Stretch(swirl, 0.12f, 1f);
            swirl.Play();

            // The funnel itself: flame or lit mist spiraling upward (local Z is up).
            bool hot = (Env & EnvFlags.Heat) != 0;
            var funnel = VfxKit.NewSystem("Funnel", hot ? VfxArt.FlameMat : VfxArt.SmokeMat, root.transform);
            funnel.transform.localRotation = Quaternion.identity;
            var fm = funnel.main;
            fm.loop = true;
            fm.simulationSpace = ParticleSystemSimulationSpace.Local;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.5f * S, 1.1f * S);
            fm.startColor = hot
                ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.55f), new Color(1f, 0.4f, 0.1f))
                : new ParticleSystem.MinMaxGradient(Color.Lerp(new Color(0.65f, 0.68f, 0.72f, 0.4f), VfxKit.Ldr(Glow, 0.4f), 0.3f), new Color(0.45f, 0.47f, 0.5f, 0.3f));
            fm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var fe = funnel.emission;
            fe.rateOverTime = 38f * S;
            var fs = funnel.shape;
            fs.enabled = true;
            fs.shapeType = ParticleSystemShapeType.Cone;
            fs.angle = 22f;
            fs.radius = radius * 0.45f;
            var fv = funnel.velocityOverLifetime;
            fv.enabled = true;
            fv.space = ParticleSystemSimulationSpace.Local;
            fv.x = new ParticleSystem.MinMaxCurve(0f);
            fv.y = new ParticleSystem.MinMaxCurve(0f);
            fv.z = new ParticleSystem.MinMaxCurve(0f);
            fv.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            fv.orbitalY = new ParticleSystem.MinMaxCurve(0f);
            fv.orbitalZ = new ParticleSystem.MinMaxCurve(3.5f);
            VfxKit.OverLife(funnel, hot ? VfxArt.FlameMat : VfxArt.SmokeMat);
            funnel.Play();

            var core = VfxKit.Emitter(root.transform, VfxKit.Hot, 20f, new Vector2(0.2f, 0.4f), Vector2.zero,
                new Vector2(0.3f * S, 0.55f * S), CoreLdr, GlowLdr, true, 0.05f);
            var light = AttachLight(root.transform, 3f * P, 6f * S);

            float duration = (T.duration > 0f ? T.duration : 1.6f) + 0.2f * P;
            Vector3 travel = fwd * T.speed;
            float tick = 0f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                center += travel * Time.deltaTime;
                root.transform.position = center;
                root.transform.localScale = Vector3.one * EaseOutBack(Mathf.Clamp01(t / 0.25f));
                light.intensity = 3f * P * (0.8f + 0.2f * Mathf.Sin(t * 25f));

                Drag(center, radius, travel, ref tick);
                yield return null;
            }

            // Collapse: implode then burst.
            VfxKit.StopEmitting(root.transform);
            for (float t = 0f; t < 0.12f; t += Time.deltaTime)
            {
                root.transform.localScale = Vector3.one * (1f - t / 0.12f);
                yield return null;
            }
            light.enabled = false;
            Impact(center, Vector3.up, radius, T.damage * P, T.knockback, 1.1f);
            yield return new WaitForSeconds(0.8f);
        }

        private void Drag(Vector3 center, float radius, Vector3 travel, ref float tick)
        {
            ForEachTarget(center, radius * 2.5f, d =>
            {
                Vector3 toCenter = center - d.Center;
                Vector3 swirlDir = Vector3.Cross(Vector3.up, toCenter.normalized);
                d.Push((toCenter.normalized * 5f + swirlDir * 2f + travel * 0.8f) * Time.deltaTime * 4f);
            });

            tick += Time.deltaTime;
            if (tick > 0.3f)
            {
                tick = 0f;
                Damage(center, radius, T.damage * 0.3f * P, 0f, null, false);
            }
        }

        /// <summary>Realistic look: a column rooted in the ground (a fire whirl for hot elements).</summary>
        private IEnumerator Column(Vector3 center, Vector3 fwd, float radius)
        {
            bool hot = (Env & EnvFlags.Heat) != 0;
            float height = 4.8f * S;
            Vector3 ground = GroundPoint(center);

            var root = new GameObject("Vortex").transform;
            root.SetParent(transform, false);
            root.position = ground;

            Color pale = Color.Lerp(new Color(0.78f, 0.8f, 0.83f, 0.8f), VfxKit.Ldr(Glow, 0.8f), 0.25f);
            bool volt = Volt, aqua = Aqua, frost = Frost;
            // Thunderhead colors: the column is dirt and cloud, lit only by what strikes inside it.
            bool terra = Terra, gale = Gale, holy = Holy;
            var whirl = holy
                ? Whirl.Spawn(root, height, S, false, VfxArt.Gold(0.12f), VfxArt.Pale(0.08f), false, 5)
                : terra
                ? Whirl.Spawn(root, height, S, false, new Color(0.62f, 0.5f, 0.37f, 0.7f), new Color(0.37f, 0.3f, 0.23f, 0.6f), true, 3)
                : gale
                ? Whirl.Spawn(root, height, S, false, new Color(0.62f, 0.62f, 0.6f, 0.36f), new Color(0.42f, 0.4f, 0.36f, 0.3f), true, 4)
                : aqua || frost
                ?Whirl.Spawn(root, height, S, false, Color.white, Color.white, false, aqua ? 1 : 2)
                : volt
                ? Whirl.Spawn(root, height, S, false, new Color(0.46f, 0.42f, 0.4f, 0.7f), new Color(0.2f, 0.18f, 0.19f, 0.6f), true)
                : Whirl.Spawn(root, height, S, hot, pale, new Color(0.4f, 0.41f, 0.44f, 0.6f));
            float nextStrike = 0f;
            var loop = ProceduralAudio.StartLoop(SfxKind.Stream, root, 0.9f, 1f, El);
            Light low = null, high = null;
            if (hot)
            {
                // Two lights, so the floor is lit without one hot spot under the column.
                low = AttachLight(root, 1f, 4f * S);
                high = AttachLight(root, 1f, 5f * S);
                low.transform.localPosition = Vector3.up * 1.1f;
                high.transform.localPosition = Vector3.up * height * 0.6f;
                low.color = high.color = VfxKit.Warm(new Color(1f, 0.44f, 0.12f));
            }

            float duration = (T.duration > 0f ? T.duration : 1.6f) + 0.2f * P;
            Vector3 travel = fwd * T.speed;
            if (holy)
            {
                // A faint slow column inside the circling grains, moving with its foot.
                HolyLights.Dim(duration + 0.5f);
                System.Func<float, (Vector3, Vector3)> ends = t => (ground + Vector3.down * 0.1f, ground + Vector3.up * height * EaseOutCubic(Mathf.Clamp01(t / 0.6f)));
                VfxArt.HolyShaft(transform, ends, 0.8f * S, 1.3f * S, 0.1f, 0.4f, duration - 0.5f, 0.6f);
                // Ribbons of light winding up around it, slowly.
                for (int k = 0; k < 7; k++) HolyRibbon(() => ground, k / 7f, height, duration);
                // Grains carried round and slowly up.
                var circling = VfxArt.HolyGrainEmitter(root, 130f * S, new Vector2(1f, 1.8f), Vector2.zero, new Vector2(0.03f, 0.07f), 0.1f, 0f);
                circling.transform.localPosition = Vector3.up * height * 0.45f;
                var box = circling.shape;
                box.shapeType = ParticleSystemShapeType.Box;
                box.scale = new Vector3(2f * S, height * 0.9f, 2f * S);
                var turn = circling.velocityOverLifetime;
                turn.enabled = true;
                turn.space = ParticleSystemSimulationSpace.World;
                turn.x = 0f;
                turn.y = 0.5f;
                turn.z = 0f;
                turn.orbitalX = 0f;
                turn.orbitalY = 2.2f;
                turn.orbitalZ = 0f;
                low = AttachLight(root, 1.6f * P, 4f * S);
                high = AttachLight(root, 1.2f * P, 5f * S);
                low.transform.localPosition = Vector3.up * 1f;
                high.transform.localPosition = Vector3.up * height * 0.6f;
            }
            float tick = 0f, sinceScorch = 1f, nextThrow = 0f;
            if (aqua)
            {
                Funnel(() => ground, height, 0.34f * S, duration, 7f, 1f, 0.5f);
                Funnel(() => ground, height * 0.85f, 0.52f * S, duration, -5f, 0.75f, 0.3f);
            }
            int marks = 0;
            const float thinFrom = 0.35f, liftOff = 0.12f;

            void Frame(float t, Vector3 velocity)
            {
                float grow = EaseOutCubic(Mathf.Clamp01(t / 0.6f));
                float thin = Mathf.Clamp01((t - (duration - thinFrom)) / (thinFrom + liftOff));
                ground = GroundPoint(center);
                whirl.Tick(ground, velocity, grow, thin);
                if (low == null) return;
                float flicker = holy ? 1f : 0.7f + 0.6f * Mathf.PerlinNoise(t * 9f, 0.5f);
                low.intensity = (2.5f + 1.5f * P) * flicker * grow * (1f - thin * 0.7f);
                high.intensity = (2f + 1.2f * P) * flicker * grow * (1f - thin * 0.5f);
            }

            if (terra) CarriedStones(() => ground, height, duration);
            if (gale) WindBody(root, height);
            float nextDebris = 0f;

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                center += travel * Time.deltaTime;
                Frame(t, travel);
                if ((terra || gale) && t >= nextDebris)
                {
                    nextDebris = t + 0.16f;
                    Vector2 d = Random.insideUnitCircle.normalized * 0.9f * S;
                    Vector3 at = ground + new Vector3(d.x, 0.12f, d.y);
                    Vector3 fling = new Vector3(-d.y, 0.9f, d.x).normalized;
                    if (terra) VfxArt.Gravel(at, fling, 5, new Vector2(2f, 6f), new Vector2(0.03f, 0.1f), 30f, 0.2f);
                    else VfxArt.Litter(at, fling, 14, new Vector2(3f, 7f), 30f, 0.25f);
                    if (gale) DriftingMist.Disturb(ground, 3f * S, 2f, 2f);
                    sinceScorch += travel.magnitude * 0.16f;
                    if (sinceScorch >= 1f && marks < 12)
                    {
                        sinceScorch = 0f;
                        marks++;
                        if (terra) VfxArt.CrackGround(ground, 0.8f * S, 14f);
                        else VfxArt.Scour(ground, Vector3.up, 1f * S);
                    }
                }
                if (volt && t >= nextStrike)
                {
                    nextStrike = t + Random.Range(0.55f, 0.9f); // at most two swells of light a second
                    InnerStrike(ground, height * EaseOutCubic(Mathf.Clamp01(t / 0.6f)));
                }
                // Between strikes the column keeps a steady faint charge.
                if (volt) LightningLights.Add(ground + Vector3.up * height * 0.45f - fwd * 1.3f * S,
                    4f * P * Mathf.Clamp01(t / 0.6f), 6f * S);
                if (hot && t > 0.2f)
                {
                    sinceScorch += travel.magnitude * Time.deltaTime;
                    // Close enough that neighbours overlap into one burnt streak.
                    if (sinceScorch >= 0.35f && marks < 32)
                    {
                        sinceScorch = 0f;
                        VfxArt.ScorchTrail(ground, 1.5f * S, marks % 8 == 2);
                        marks++;
                    }
                }
                if (holy && t > 0.2f)
                {
                    sinceScorch += travel.magnitude * Time.deltaTime;
                    if (sinceScorch >= 1.2f && marks < 10)
                    {
                        sinceScorch = 0f;
                        marks++;
                        VfxArt.HolyMark(ground, Vector3.up, 1.1f * S, 0.13f, 4f);
                    }
                }
                // Water and ice mark the path: drenched or frosted ground, spray or shards thrown at the foot.
                if ((aqua || frost) && t > 0.2f)
                {
                    sinceScorch += travel.magnitude * Time.deltaTime;
                    if (sinceScorch >= 0.8f && marks < 14)
                    {
                        sinceScorch = 0f;
                        marks++;
                        if (aqua) WorldFx.Touch(ground, 1.6f * S, El, P, 0f);
                        else VfxArt.CreepingFrost(ground, 1f * S, 16f);
                    }
                    if (t >= nextThrow)
                    {
                        nextThrow = t + 0.14f;
                        Vector2 d = Random.insideUnitCircle.normalized * 0.8f * S;
                        Vector3 at = ground + new Vector3(d.x, 0.15f, d.y);
                        Vector3 fling = new Vector3(-d.y, 0.8f, d.x).normalized;
                        if (aqua) VfxArt.Drops(at, fling, 9, new Vector2(2f, 5f), new Vector2(0.03f, 0.1f), new Vector2(0.4f, 0.8f), 30f,
                            0.2f, 0.65f, 0.03f);
                        else
                        {
                            VfxArt.IceChips(at, fling, 4, new Vector2(2f, 5f), new Vector2(0.04f, 0.14f), 30f, 0.2f);
                            if (marks % 2 == 0) VfxArt.IceCluster(GroundPoint(at), 0.3f, 0.4f * S, 2, 1.4f);
                        }
                    }
                }
                Drag(center, radius, travel, ref tick);
                yield return null;
            }

            for (float t = 0f; t < liftOff; t += Time.deltaTime)
            {
                Frame(duration + t, Vector3.zero);
                yield return null;
            }
            whirl.Release();
            if (loop != null) loop.Stop(0.35f);
            if (low != null) low.enabled = high.enabled = false;
            Impact(center, Vector3.up, radius, T.damage * P, T.knockback, 1.1f);
            yield return new WaitForSeconds(0.8f);
        }

        /// <summary>Stones caught in the dust devil: circling, rising and falling, dropped when it dies.</summary>
        private void CarriedStones(System.Func<Vector3> foot, float height, float duration)
        {
            const int Count = 22;
            for (int i = 0; i < Count; i++)
            {
                float a = i * 2.4f, level = (i + Random.value) / Count, spin = Random.Range(4.5f, 7.5f), wide = Random.Range(0.85f, 1.25f);
                float phase = Random.value * 6f;
                EarthRock.Drive(t =>
                {
                    float grow = EaseOutCubic(Mathf.Clamp01(t / 0.6f));
                    float h = Mathf.Clamp01(Mathf.Lerp(0.05f, 0.75f, level * level) + Mathf.Sin(t * 2f + phase) * 0.08f);
                    float r = Mathf.Lerp(0.7f, 1.4f, Mathf.Pow(h, 1.6f)) * S * wide;
                    float angle = a + t * spin;
                    return foot() + new Vector3(Mathf.Cos(angle) * r, 0.08f + h * height * grow, Mathf.Sin(angle) * r);
                }, Random.Range(0.1f, 0.3f) * Mathf.Sqrt(S) * Mathf.Lerp(1.3f, 0.7f, level), duration + Random.Range(-0.25f, 0.05f));
            }
        }

        /// <summary>What shows the wind of a tornado: bent air and torn threads whipping round the column.</summary>
        private void WindBody(Transform root, float height)
        {
            void Orbit(ParticleSystem ps, float y, float radius, float spin, float lift)
            {
                if (ps == null) return;
                ps.transform.localPosition = Vector3.up * y;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.rotation = new Vector3(90f, 0f, 0f);
                shape.radius = radius;
                shape.radiusThickness = 0.25f;
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.y = new ParticleSystem.MinMaxCurve(lift * 0.5f, lift);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(spin * 0.8f, spin);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            }
            for (int i = 0; i < 4; i++)
            {
                float h = i / 3f;
                float radius = Mathf.Lerp(0.65f, 1.5f, h) * S;
                Orbit(VfxArt.WispEmitter(root, 34f * S, new Vector2(0.35f, 0.65f), Vector2.zero, new Vector2(0.12f, 0.42f) * S, 0.1f, 0.6f,
                    2.8f, 0.6f, true), 0.2f + h * height * 0.75f, radius, 8f, 2.2f);
                Orbit(VfxArt.AirEmitter(root, 9f * S, new Vector2(0.3f, 0.5f), Vector2.zero, new Vector2(0.8f, 1.5f) * S, 0.1f, 1f, true),
                    0.4f + h * height * 0.75f, radius * 0.9f, 6f, 1.5f);
            }
        }

        /// <summary>The twisting wall of a waterspout: a flared, swaying shell with spiralling streaks.</summary>
        private void Funnel(System.Func<Vector3> foot, float height, float radius, float duration, float spin, float foam, float seed)
        {
            WaterSurface.Spawn(transform, 26, 34, VfxArt.WaterRingMat, duration + 0.4f,
                (float u, float v, float t, out Vector3 p, out Color c) =>
                {
                    float grow = EaseOutCubic(Mathf.Clamp01(t / 0.6f));
                    float thin = Mathf.Clamp01((t - duration + 0.35f) / 0.75f);
                    float a = u * Mathf.PI * 2f + v * 7f + t * spin;
                    float n = Mathf.PerlinNoise(Mathf.Cos(a) * 1.5f + seed * 9f, v * 6f - t * 4f);
                    // Wide skirt, narrow waist, opening out at the top.
                    float shape = Mathf.Lerp(2f, 0.7f, Mathf.Clamp01(v * 5f)) + v * v * 2f;
                    float r = radius * shape * (0.7f + n * 0.6f) * (1f - thin * 0.8f);
                    var sway = new Vector3(Mathf.Sin(v * 5f - t * 5f), 0f, Mathf.Cos(v * 4f - t * 4f)) * 0.22f * S * v;
                    p = foot() + sway + new Vector3(Mathf.Cos(a) * r, v * height * grow + thin * thin * height * 0.4f, Mathf.Sin(a) * r);
                    c = VfxArt.Wet(foam * (Mathf.Clamp01((0.18f - v) * 6f) + Mathf.Clamp01(n * 1.6f - 0.55f) + v * 0.3f),
                        (1f - thin) * (1f - Mathf.Clamp01((v - 0.8f) * 5f)));
                }, 1.4f, 0.55f);
        }

        /// <summary>An irregular stroke inside the column, sometimes earthing at its foot.</summary>
        /// <summary>
        /// A short torn band of light circling the column at its own height, radius and pace (no two
        /// alike, so it never reads as a drawn helix).
        /// </summary>
        private void HolyRibbon(System.Func<Vector3> foot, float phase, float height, float duration)
        {
            float seed = phase * 20f;
            float level = Random.Range(0.05f, 0.75f), climb = Random.Range(0.05f, 0.2f), span = Random.Range(0.35f, 0.7f);
            float radius = Random.Range(0.6f, 1.3f) * S, pace = Random.Range(0.3f, 0.55f), wide = Random.Range(0.5f, 1.1f) * S;
            WaterSurface.Spawn(transform, 32, 6, VfxArt.VeilMat, duration + 0.6f,
                (float u, float v, float t, out Vector3 p, out Color c) =>
                {
                    float a = (phase + v * span + t * pace) * Mathf.PI * 2f;
                    float r = radius * (0.8f + 0.4f * Mathf.PerlinNoise(v * 3f + seed, t * 0.8f));
                    float h = (level + v * climb) * height * EaseOutCubic(Mathf.Clamp01(t / 0.8f)) + (u - 0.5f) * wide;
                    p = foot() + new Vector3(Mathf.Cos(a) * r, Mathf.Max(0.02f, h + 0.2f), Mathf.Sin(a) * r);
                    float fade = Mathf.Clamp01(t / 0.4f) * (1f - Mathf.Clamp01((t - duration) / 0.6f));
                    // The head of the band is brightest; its tail thins away.
                    c = VfxArt.Gold(0.34f * fade * Mathf.Lerp(0.2f, 1f, v));
                });
        }

        private void InnerStrike(Vector3 ground, float height)
        {
            if (height < 0.6f) return;
            float low = Random.Range(0f, 0.6f), high = Mathf.Min(1f, low + Random.Range(0.25f, 0.6f));
            Vector2 a = Random.insideUnitCircle * 0.6f * S, b = Random.insideUnitCircle * 1.1f * S;
            bool earths = Random.value < 0.4f;
            Vector3 from = ground + new Vector3(a.x, high * height, a.y);
            Vector3 to = ground + new Vector3(b.x, earths ? 0.03f : low * height, b.y);
            var spec = BoltSpec.Default(GlowLdr);
            spec.Width = 0.03f * Mathf.Sqrt(S) * Random.Range(0.5f, 1.3f);
            spec.Branches = 4;
            spec.Roughness = 0.3f;
            spec.Light = 7f * P;
            spec.LightRange = 6f * S;
            spec.LightAttack = 0.14f;
            spec.FadeIn = 0.08f;
            spec.Afterglow = 0.32f;
            // Inside the cloud, a little toward the viewer, so the near face takes the light.
            var cam = Camera.main;
            Vector3 toEye = cam != null ? Vector3.ProjectOnPlane(cam.transform.position - ground, Vector3.up).normalized * 1.4f * S : Vector3.zero;
            spec.LightAt = Vector3.Lerp(from, to, 0.5f) + toEye;
            LightningBolt.Fire(from, to, spec);
            if (!earths) return;
            VfxArt.SparkSpray(to, Vector3.up, Mathf.RoundToInt(6 * P), 4f);
            ArcCrawler.Ground(to, 1f * S, 0.3f, GlowLdr);
            if (Random.value < 0.5f) VfxArt.LichtenbergMark(to - Vector3.up * 0.03f, Vector3.up, 0.6f * S, false);
        }
    }
}
