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
    }
}
