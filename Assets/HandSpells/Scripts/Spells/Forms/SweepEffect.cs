using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Blade, Sweep, Rake, Cross: crescent blades sweep around the player in the swing direction
    /// while their radius grows. count 2 → mirrored pair (X), count ≥ 3 → stacked claw marks.
    /// </summary>
    public class SweepEffect : SpellEffect
    {
        private readonly HashSet<IDamageable> hit = new HashSet<IDamageable>();

        protected override IEnumerator Run()
        {
            Vector3 fwd = Caster.BodyForward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float sweepSign = Mathf.Sign(Vector3.Dot(Spec.Direction, right));
            if (sweepSign == 0f) sweepSign = 1f;

            Vector3 center = Caster.Head.position + Vector3.down * 0.35f;
            ReleaseBurst(Spec.Origin, Spec.Direction);
            Sound(SfxKind.Whoosh, center + fwd, 0.9f, 1.5f);
            Sound(ProceduralAudio.FromElement(El.sound), center + fwd * 2f, 0.7f, El.soundPitch * 1.1f);

            var blades = new List<Coroutine>();
            int count = Mathf.Max(1, T.count);
            if (count == 2)
            {
                blades.Add(StartCoroutine(Blade(center, fwd, sweepSign, 0.25f, 0f)));
                blades.Add(StartCoroutine(Blade(center, fwd, -sweepSign, -0.25f, 0f)));
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    float h = count == 1 ? 0f : Mathf.Lerp(-0.35f, 0.35f, i / (float)(count - 1));
                    blades.Add(StartCoroutine(Blade(center, fwd, sweepSign, h, i * 0.06f)));
                }
            }
            foreach (var b in blades) yield return b;

            yield return new WaitForSeconds(0.6f);
        }

        private IEnumerator Blade(Vector3 center, Vector3 fwd, float sign, float height, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            var blade = new GameObject("Blade");
            blade.transform.SetParent(transform, false);

            float width = 0.9f * S * T.size;
            // Realistic fire is a crescent of flame, not a glowing line.
            bool fire = VfxArt.Realistic && (Env & EnvFlags.Heat) != 0;
            if (!fire)
            {
                Trail(blade, width, 0.4f, CoreLdr, GlowLdr);
                var inner = new GameObject("Inner");
                inner.transform.SetParent(blade.transform, false);
                inner.transform.localPosition = Vector3.up * 0.12f;
                Trail(inner, width * 0.5f, 0.35f, AccentLdr, GlowLdr);
            }
            var sparks = Embers(blade.transform, 160f * P, 0.06f * S);
            if (!fire) VfxKit.Stretch(sparks);
            var light = AttachLight(blade.transform, 3f * P, 4f * S);

            float startRadius = 1.5f;
            float endRadius = (T.range + 0.8f * P) * S; // reaches mid-range targets
            float arcHalf = T.angle;
            float duration = (T.duration > 0f ? T.duration : 0.32f) / Mathf.Sqrt(Tr.SpeedMul);
            Vector3 lastPos = center;
            bool wake = false;

            for (float t = 0f; t <= duration; t += Time.deltaTime)
            {
                float u = EaseOutCubic(Mathf.Clamp01(t / duration));
                float angle = Mathf.Lerp(-arcHalf, arcHalf, u) * sign;
                float r = Mathf.Lerp(startRadius, endRadius, EaseOutCubic(Mathf.Clamp01(u * 2.5f))); // full reach before mid-sweep
                Vector3 p = center + Quaternion.AngleAxis(angle, Vector3.up) * fwd * r + Vector3.up * (height + 0.15f * Mathf.Sin(u * Mathf.PI));
                if (El.jitter > 0f) p += Random.insideUnitSphere * El.jitter * 0.1f;
                blade.transform.position = p;
                blade.transform.rotation = Quaternion.LookRotation(p - lastPos + fwd * 1e-3f);
                lastPos = p;
                // Added once the blade is in place, so no fire is laid between the origin and the arc.
                if (fire && !wake)
                {
                    VfxArt.FireCrescent(blade.transform, S * T.size);
                    wake = true;
                }

                int before = hit.Count;
                Damage(p, T.radius * S * Tr.RadiusMul, T.damage * P, T.knockback + P, hit);
                if (hit.Count > before)
                {
                    Caster.Hitstop(0.04f);
                    Sparks(p, Vector3.up, Mathf.RoundToInt(25 * P), 5f);
                    Sound(SfxKind.Thump, p, 0.6f, 1.3f);
                }
                yield return null;
            }

            FlashLight.Spawn(blade.transform.position, Glow, 3f * P, 4f, 0.2f);
            Sparks(blade.transform.position, fwd, Mathf.RoundToInt(20 * P), 4f);
            VfxKit.StopEmitting(blade.transform);
            light.enabled = false;
        }
    }
}
