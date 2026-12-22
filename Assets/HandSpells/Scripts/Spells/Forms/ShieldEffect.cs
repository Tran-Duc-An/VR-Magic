using System.Collections;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Ward / Dome: a barrier pops up and repels targets. target = Self → dome around the
    /// player, otherwise a curved wall in front.</summary>
    public class ShieldEffect : SpellEffect
    {
        protected override IEnumerator Run()
        {
            Vector3 fwd = Caster.BodyForward;
            bool dome = T.target == TargetMode.Self;
            Vector3 center = dome ? Caster.Head.position + Vector3.down * 0.6f : Caster.Head.position + fwd * 1.8f + Vector3.down * 0.2f;
            Quaternion facing = Quaternion.LookRotation(fwd);

            var root = new GameObject("Shield");
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(center, facing);

            var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.name = "Shell";
            Destroy(shell.GetComponent<Collider>()); // never block the caster's own spells
            shell.transform.SetParent(root.transform, false);
            float r = T.radius * S;
            Vector3 shellScale = dome ? Vector3.one * r * 2f : new Vector3(2.8f, 2.3f, 0.35f) * (r / 1.3f);
            // Faint hexagonal lattice, not a flat tinted bubble.
            var shellMat = VfxKit.MakeParticleMaterial("HS_Barrier", VfxArt.HexTex, true, 1f);
            shellMat.SetColor("_BaseColor", VfxKit.Ldr(Glow, 0.2f));
            shellMat.mainTextureScale = dome ? new Vector2(4f, 3f) : new Vector2(3f, 2f);
            var mr = shell.GetComponent<MeshRenderer>();
            mr.sharedMaterial = shellMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Bright rim: particles orbiting the shield edge.
            var rim = VfxKit.NewSystem("Rim", VfxKit.Hot, root.transform);
            var main = rim.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f * S, 0.12f * S);
            main.startColor = new ParticleSystem.MinMaxGradient(CoreLdr, AccentLdr);
            var em = rim.emission;
            em.rateOverTime = 220f * S;
            var shape = rim.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = r;
            shape.radiusThickness = 0.05f;
            var vel = rim.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(3f);
            VfxKit.FadeOut(rim);
            rim.Play();

            var sparkle = VfxKit.Emitter(root.transform, VfxKit.Hot, 60f * S, new Vector2(0.3f, 0.6f), new Vector2(0f, 0.2f),
                new Vector2(0.03f, 0.07f), Color.white, GlowLdr, true, 1.1f * S);
            var light = AttachLight(root.transform, 2f * P, 4f * S);

            // Pop in + repel wave.
            FlashLight.Spawn(center, Glow, 4f * P, 6f, 0.25f);
            Shockwave(center, fwd, Glow, 3.2f * S, 0.4f);
            Sound(SfxKind.Chime, center, 0.9f, 0.9f);
            Sound(ProceduralAudio.FromElement(El.sound), center, 0.5f, El.soundPitch);
            if (dome)
                ForEachTarget(center, r * 2.2f, d =>
                {
                    Vector3 away = d.Center - center; away.y = 0f;
                    HitTarget(d, T.damage * P, away.normalized * (T.knockback + 2f * P) + Vector3.up);
                });
            else
                ForEachTarget(center + fwd * 2f, 4f * S, d => HitTarget(d, T.damage * P, fwd * (T.knockback + 2f * P) + Vector3.up));
            Caster.Hitstop(0.03f);

            float hold = (T.duration > 0f ? T.duration : 3f) + 0.4f * P;
            for (float t = 0f; t < hold; t += Time.deltaTime)
            {
                float pop = EaseOutBack(Mathf.Clamp01(t / 0.25f));
                shell.transform.localScale = shellScale * pop;
                rim.transform.localScale = Vector3.one * pop;
                // Keep pushing anything that walks into the barrier.
                if (dome) ForEachTarget(center, r * 1.1f, d => { Vector3 a = d.Center - center; a.y = 0f; d.Push(a.normalized * 8f * Time.deltaTime); });
                // Low alpha: the shell sits close to the eyes and must not wash out the view.
                float shimmer = 0.16f + 0.05f * Mathf.Sin(t * 9f) + 0.05f * Mathf.PerlinNoise(t * 6f, 0.3f);
                shellMat.SetColor("_BaseColor", VfxKit.Ldr(Glow, shimmer));
                light.intensity = 2f * P * (0.8f + 0.2f * Mathf.Sin(t * 7f));
                yield return null;
            }

            // Break apart.
            VfxKit.StopEmitting(root.transform);
            Sparks(center, fwd, Mathf.RoundToInt(50 * S), 5f);
            Sound(SfxKind.Chime, center, 0.5f, 1.4f);
            for (float t = 0f; t < 0.2f; t += Time.deltaTime)
            {
                shell.transform.localScale = shellScale * (1f + t * 1.5f);
                shellMat.SetColor("_BaseColor", VfxKit.Ldr(Glow, 0.2f * (1f - t / 0.2f)));
                yield return null;
            }
            shell.SetActive(false);
            light.enabled = false;
            yield return new WaitForSeconds(0.6f);
            Destroy(shellMat);
        }
    }
}
