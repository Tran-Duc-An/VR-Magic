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
            var whirl = Whirl.Spawn(root, height, S, hot, pale, new Color(0.4f, 0.41f, 0.44f, 0.6f));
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
            float tick = 0f, sinceScorch = 1f;
            int marks = 0;
            const float thinFrom = 0.35f, liftOff = 0.12f;

            void Frame(float t, Vector3 velocity)
            {
                float grow = EaseOutCubic(Mathf.Clamp01(t / 0.6f));
                float thin = Mathf.Clamp01((t - (duration - thinFrom)) / (thinFrom + liftOff));
                ground = GroundPoint(center);
                whirl.Tick(ground, velocity, grow, thin);
                if (low == null) return;
                float flicker = 0.7f + 0.6f * Mathf.PerlinNoise(t * 9f, 0.5f);
                low.intensity = (2.5f + 1.5f * P) * flicker * grow * (1f - thin * 0.7f);
                high.intensity = (2f + 1.2f * P) * flicker * grow * (1f - thin * 0.5f);
            }

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                center += travel * Time.deltaTime;
                Frame(t, travel);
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
    }
}
