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
            var charge = VfxKit.Burst(origin, Quaternion.identity, new BurstSpec
            {
                Count = Mathf.RoundToInt((real ? 24 : 40) * P), ColorA = fire ? VfxArt.EmberHot : CoreLdr, ColorB = fire ? VfxArt.EmberCool : GlowLdr,
                Speed = real ? new Vector2(-3f, -1.5f) : new Vector2(-6f, -3f), Size = real ? new Vector2(0.012f, 0.028f) : new Vector2(0.03f, 0.07f),
                Life = new Vector2(0.15f, 0.2f), Radius = real ? 0.4f : 0.8f, Stretched = true, Material = real ? VfxArt.EmberMat : VfxKit.Hot
            });
            var chargeLight = FlashLight.Spawn(origin, Glow, 1.5f * P, 2f, 0.25f);
            Sound(SfxKind.Ready, origin, 0.8f, 0.7f);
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
            VfxKit.Emitter(muzzle.transform, VfxKit.Soft, 30f, new Vector2(0.1f, 0.2f), Vector2.zero,
                new Vector2(0.18f * S, 0.3f * S), CoreLdr, GlowLdr, true, 0.02f);
            var muzzleLight = AttachLight(muzzle.transform, 1.5f * P, 3f);
            ProceduralAudio.StartLoop(SfxKind.Stream, muzzle.transform, 0.9f, 1f, El); // fades out with the muzzle

            var end = new GameObject("End");
            end.transform.SetParent(transform, false);
            var endSparks = Embers(end.transform, 200f * P, 0.08f * S);
            VfxKit.Stretch(endSparks);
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
            bool pierce = Tr.Pierce;
            float tick = 0.1f; // hit on the first frame (lance)
            var hitOnce = new HashSet<IDamageable>();
            var positions = new Vector3[Points];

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

                end.transform.SetPositionAndRotation(endPoint, Quaternion.LookRotation(normal));
                endLight.intensity = (hit ? 4f : 1.5f) * P * fade;
                muzzleLight.intensity = 1.5f * P * fade * pulse;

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
                        Shockwave(endPoint + normal * 0.05f, normal, Glow, 0.7f * S, 0.25f);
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
