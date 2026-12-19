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

            float speed = range / Mathf.Max(0.05f, T.duration > 0f ? T.duration : 0.35f);
            VfxKit.Burst(origin, Quaternion.LookRotation(flatDir), new BurstSpec
            {
                Count = Mathf.RoundToInt(160 * P * S), ColorA = CoreLdr, ColorB = GlowLdr,
                Speed = new Vector2(speed * 0.6f, speed), Size = new Vector2(0.08f * S, 0.25f * S),
                Life = new Vector2(range / speed * 0.8f, range / speed * 1.1f), ConeAngle = half, Radius = 0.15f,
                Gravity = Tr.Gravity > 0f ? 0.4f : -0.05f * El.upwardDrift, Stretched = true, Drag = 0.6f,
                Noise = El.turbulence * 0.6f, Material = VfxKit.Hot
            });
            VfxKit.Burst(origin, Quaternion.LookRotation(flatDir), new BurstSpec
            {
                Count = Mathf.RoundToInt(30 * S), ColorA = VfxKit.Ldr(Glow, 0.35f), ColorB = VfxKit.Ldr(AccentGlow, 0.2f),
                Speed = new Vector2(speed * 0.4f, speed * 0.8f), Size = new Vector2(0.6f * S, 1.2f * S),
                Life = new Vector2(0.4f, 0.7f), ConeAngle = half * 0.8f, Radius = 0.2f, Drag = 1.2f,
                Noise = 0.3f + El.turbulence, Material = VfxKit.Soft
            });
            FlashLight.Spawn(origin + flatDir, Glow, 5f * P, range, 0.3f);

            // Rolling front: targets are hit when the front reaches them.
            var hit = new HashSet<IDamageable>();
            float duration = range / speed;
            for (float t = 0f; t <= duration; t += Time.deltaTime)
            {
                float front = speed * t;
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
            yield return new WaitForSeconds(0.8f);
        }
    }
}
