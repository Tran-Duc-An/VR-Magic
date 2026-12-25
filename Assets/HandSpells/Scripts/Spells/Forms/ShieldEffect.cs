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
            // Realistic fire: the barrier is a ring of real flame and embers; the lattice is only a hint.
            bool real = VfxArt.Realistic, fire = real && (Env & EnvFlags.Heat) != 0;
            float latticeScale = fire ? 0.1f : real ? 0.4f : 1f;
            var rim = VfxKit.NewSystem("Rim", fire ? VfxArt.FlameMat : VfxKit.Hot, root.transform);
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
            if (fire)
            {
                main.simulationSpace = ParticleSystemSimulationSpace.World; // flames lick upward off the ring
                // Many small overlapping tongues read as one fire; a few big ones read as cut-out triangles.
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.75f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.16f * S, 0.42f * S);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.42f, 0.5f), new Color(0.95f, 0.4f, 0.16f, 0.35f));
                main.gravityModifier = -0.16f;
                em.rateOverTime = 420f * S;
                shape.radiusThickness = 0.12f;
                VfxKit.OverLife(rim, VfxArt.FlameMat);
                VfxKit.AddNoise(rim, 0.35f, 2f);
                // Tilt and desynchronise the sheet, or every tongue shows the same pointed frame at once.
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.9f, 0.9f);
                var sheet = rim.textureSheetAnimation;
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
                em.rateOverTime = 260f * S;
            }
            rim.Play();
            if (fire)
            {
                // Boiling fire along the same ring breaks up the tongues' outlines.
                var churn = VfxArt.ChurnEmitter(root.transform, 110f * S, new Vector2(0.35f, 0.7f), Vector2.zero,
                    new Vector2(0.55f * S, 1.05f * S), false, r);
                if (churn != null)
                {
                    var cs = churn.shape;
                    cs.shapeType = ParticleSystemShapeType.Circle;
                    cs.radius = r;
                    cs.radiusThickness = 0.08f;
                    var cm = churn.main;
                    cm.gravityModifier = -0.12f;
                }
            }

            var sparkle = VfxKit.Emitter(root.transform, real ? VfxArt.EmberMat : VfxKit.Hot, (real ? 30f : 60f) * S, new Vector2(0.3f, 0.6f), new Vector2(0f, 0.2f),
                new Vector2(0.03f, 0.07f) * (real ? 0.4f : 1f), fire ? VfxArt.EmberHot : Color.white, fire ? VfxArt.EmberCool : GlowLdr, true, 1.1f * S);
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
                shellMat.SetColor("_BaseColor", VfxKit.Ldr(Glow, shimmer * latticeScale));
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
                shellMat.SetColor("_BaseColor", VfxKit.Ldr(Glow, 0.2f * latticeScale * (1f - t / 0.2f)));
                yield return null;
            }
            shell.SetActive(false);
            light.enabled = false;
            yield return new WaitForSeconds(0.6f);
            Destroy(shellMat);
        }
    }
}
