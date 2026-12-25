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
            VfxKit.Burst(origin, Quaternion.LookRotation(flatDir), new BurstSpec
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
            if (!warm) VfxKit.Burst(origin, Quaternion.LookRotation(flatDir), new BurstSpec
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
            if (stream != null) stream.Stop(0.6f);
            yield return new WaitForSeconds(0.8f);
        }
    }
}
