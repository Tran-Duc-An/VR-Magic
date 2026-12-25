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
            bool liquid = Liquid;
            bool inert = Inert;
            bool holy = Holy;
            if (!fire && !liquid && !inert && !holy)
            {
                Trail(blade, width, 0.4f, CoreLdr, GlowLdr);
                var inner = new GameObject("Inner");
                inner.transform.SetParent(blade.transform, false);
                inner.transform.localPosition = Vector3.up * 0.12f;
                Trail(inner, width * 0.5f, 0.35f, AccentLdr, GlowLdr);
            }
            var sparks = Embers(blade.transform, 160f * P, 0.06f * S);
            if (!fire && !liquid && !inert && !holy) VfxKit.Stretch(sparks);
            float nextShed = 0f;
            bool volt = Volt, wake = false;
            var light = AttachLight(blade.transform, 3f * P, 4f * S);

            float startRadius = 1.5f;
            float endRadius = (T.range + 0.8f * P) * S; // reaches mid-range targets
            float arcHalf = T.angle;
            float duration = (T.duration > 0f ? T.duration : 0.32f) / Mathf.Sqrt(Tr.SpeedMul);
            Vector3 lastPos = center;
            if (holy) LightVeil(center, fwd, sign, height, arcHalf, startRadius, endRadius, duration);

            for (float t = 0f; t <= duration; t += Time.deltaTime)
            {
                float u = EaseOutCubic(Mathf.Clamp01(t / duration));
                float angle = Mathf.Lerp(-arcHalf, arcHalf, u) * sign;
                float r = Mathf.Lerp(startRadius, endRadius, EaseOutCubic(Mathf.Clamp01(u * 2.5f))); // full reach before mid-sweep
                Vector3 p = center + Quaternion.AngleAxis(angle, Vector3.up) * fwd * r + Vector3.up * (height + 0.15f * Mathf.Sin(u * Mathf.PI));
                if (El.jitter > 0f) p += Random.insideUnitSphere * El.jitter * 0.1f;
                blade.transform.position = p;
                blade.transform.rotation = Quaternion.LookRotation(p - lastPos + fwd * 1e-3f);
                Vector3 heading = p - lastPos;
                lastPos = p;
                if (holy && u < 0.985f && t > 0f)
                {
                    nextShed += heading.magnitude;
                    for (; nextShed > 0.6f; nextShed -= 0.6f)
                    {
                        VfxArt.HolyGrains(p, heading.normalized + Vector3.up * 0.2f, 6, new Vector2(0.4f, 2.5f), new Vector2(0.01f, 0.028f),
                            new Vector2(0.6f, 1.5f), 25f, 0.2f);
                        VfxArt.HolyHaze(p, heading, 1, new Vector2(0.3f, 1.2f), new Vector2(0.4f, 0.8f) * S, new Vector2(0.4f, 0.9f), 20f, 0.1f, 0.14f);
                    }
                }
                if (liquid && !wake)
                {
                    if (Aqua) WaterBlade(blade, width);
                    wake = true;
                }
                if (liquid && u < 0.985f)
                {
                    // Shed by distance so a fast swing leaves no gaps.
                    nextShed += heading.magnitude;
                    for (; nextShed > 0.45f; nextShed -= 0.45f) Shed(p, heading.normalized, center);
                }
                if (inert && u < 0.985f && t > 0f)
                {
                    nextShed += heading.magnitude;
                    // A stronger swing draws a longer arc: wider steps keep the particle count in hand.
                    float step = (Terra ? 0.7f : 0.55f) + 0.18f * P;
                    for (; nextShed > step; nextShed -= step)
                    {
                        if (Terra) ShedStone(p, heading.normalized, center);
                        else ShedGust(p, heading.normalized, center);
                    }
                }
                // Added once the blade is in place, so no fire is laid between the origin and the arc.
                if (fire && !wake)
                {
                    VfxArt.FireCrescent(blade.transform, S * T.size);
                    wake = true;
                }
                if (volt && !wake)
                {
                    ArcWake.Attach(blade, 0.45f * S * T.size, 0.03f * Mathf.Sqrt(S * T.size), GlowLdr).Ground = 2.5f;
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

            if (!volt && !liquid && !inert && !holy) FlashLight.Spawn(blade.transform.position, Glow, 3f * P, 4f, 0.2f);
            Sparks(blade.transform.position, fwd, Mathf.RoundToInt(20 * P), 4f);
            if (volt) Destroy(blade.GetComponent<ArcWake>());
            VfxKit.StopEmitting(blade.transform);
            light.enabled = false;
        }

        /// <summary>A thin veil of light left standing along the arc the blade has passed, thinning from its tail.</summary>
        private void LightVeil(Vector3 center, Vector3 fwd, float sign, float height, float arcHalf, float startRadius, float endRadius,
            float duration)
        {
            const float linger = 0.75f;
            float seed = Random.value * 10f;
            for (int layer = 0; layer < 2; layer++)
            {
                // Tall, faint and broken up: a thin bright band reads as a streak drawn across the screen.
                float tall = (layer == 0 ? 2.6f : 1.1f) * Mathf.Sqrt(S) * T.size, strength = layer == 0 ? 0.3f : 0.2f;
                Color tint = layer == 0 ? VfxArt.HolyGold : VfxArt.HolyPale;
                // Grid columns follow the arc so the shader's streaks stand upright instead of running along it.
                WaterSurface.Spawn(transform, 44, 8, VfxArt.VeilMat, duration + linger,
                    (float v, float u, float t, out Vector3 p, out Color c) =>
                    {
                        // v runs from the tail of the arc to the head, u up the veil.
                        float head = EaseOutCubic(Mathf.Clamp01(t / duration));
                        float q = v * head;
                        float angle = Mathf.Lerp(-arcHalf, arcHalf, q) * sign;
                        float r = Mathf.Lerp(startRadius, endRadius, EaseOutCubic(Mathf.Clamp01(q * 2.5f)));
                        float n = Mathf.PerlinNoise(v * 7f + seed, u * 2f - t * 2f);
                        float h = (u - 0.45f) * tall * (0.6f + n * 0.8f) * Mathf.Lerp(0.3f, 1f, v);
                        p = center + Quaternion.AngleAxis(angle, Vector3.up) * fwd * (r + h * 0.25f) +
                            Vector3.up * (height + 0.15f * Mathf.Sin(q * Mathf.PI) + h);
                        float fade = 1f - Mathf.Clamp01((t - duration) / linger);
                        // Gathered into uneven curtains along the arc, not one even band.
                        float clump = VfxArt.Smooth(0.25f, 0.75f, Mathf.PerlinNoise(v * 16f + seed, layer * 3.7f + t * 0.8f));
                        float a = strength * Mathf.Clamp01(t / 0.15f) * fade * fade * Mathf.Pow(v, 0.8f) * (0.25f + 1.5f * clump);
                        c = new Color(tint.r, tint.g, tint.b, a);
                    });
            }
            HolyLights.Dim(1f);
            HolyLights.Flare(center + fwd * (endRadius * 0.7f) + Vector3.up * 0.3f, 2.4f * P, endRadius + 3f, 0.18f, duration, 0.8f);
        }

        /// <summary>One step of a swung mass of rock: a stone thrown along the arc, slabs torn up under it.</summary>
        private void ShedStone(Vector3 p, Vector3 heading, Vector3 center)
        {
            Vector3 outward = Vector3.ProjectOnPlane(p - center, Vector3.up).normalized;
            float k = Mathf.Sqrt(S);
            EarthRock.Toss(p + Random.insideUnitSphere * 0.2f, heading * Random.Range(3f, 6f) + outward * Random.Range(0.5f, 2.5f) +
                Vector3.up * Random.Range(0.5f, 2.5f), Random.Range(0.14f, 0.32f) * k, Random.Range(2f, 3f));
            VfxArt.Gravel(p, heading + outward * 0.4f, 4, new Vector2(2f, 6f), new Vector2(0.03f, 0.1f) * k, 30f);
            VfxArt.Grit(p, heading + outward * 0.3f, 7,new Vector2(2f, 7f), new Vector2(0.02f, 0.06f), new Vector2(0.3f, 0.7f), 30f, 0.2f);
            Vector3 g = GroundPoint(p);
            float s = Random.Range(0.3f, 0.6f) * S;
            EarthRock.Raise(g, Quaternion.LookRotation(outward) * Quaternion.Euler(Random.Range(20f, 45f), Random.Range(-30f, 30f), Random.Range(-30f, 30f)),
                new Vector3(s, s, s * 0.5f), 0f, 0.09f, 1.2f);
            VfxArt.Dust(g + Vector3.up * 0.2f, heading + Vector3.up, 2, new Vector2(1f, 3f), new Vector2(0.5f, 1.2f) * S, new Vector2(1f, 2.4f),
                35f, 0.2f, 0.85f);
        }

        /// <summary>One step of the pressure front: bent air, a thin shear of mist, a line of dust off the floor.</summary>
        private void ShedGust(Vector3 p, Vector3 heading, Vector3 center)
        {
            Vector3 outward = Vector3.ProjectOnPlane(p - center, Vector3.up).normalized;
            VfxArt.Air(p, outward, 2, new Vector2(1f, 3f), new Vector2(0.55f, 1.1f) * S, new Vector2(0.18f, 0.34f), 15f, 0.15f);
            for (int i = -1; i <= 1; i++)
                VfxArt.Wisps(p + Vector3.up * i * 0.28f * S, heading + outward * 0.45f, 2, new Vector2(4f, 8f), new Vector2(0.1f, 0.34f) * S,
                    new Vector2(0.18f, 0.42f), 8f, 0.12f, 0.6f, 3.2f, 0.5f);
            Vector3 g = GroundPoint(p);
            VfxArt.GustDust(g, (outward + heading * 0.6f).normalized, 1.6f * S, 2);
            VfxArt.Litter(g + Vector3.up * 0.1f, heading + outward + Vector3.up * 0.8f, 4, new Vector2(2f, 6f), 30f, 0.25f);
            DriftingMist.Disturb(g, 1f, 1.5f, 1f);
        }

        /// <summary>The thrown sheet: two ragged ribbons behind the blade, one above the other.</summary>
        private void WaterBlade(GameObject blade, float width)
        {
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Sheet");
                go.transform.SetParent(blade.transform, false);
                go.transform.localPosition = Vector3.up * (i == 0 ? 0f : -0.18f * S);
                var tr = go.AddComponent<TrailRenderer>();
                tr.sharedMaterial = VfxArt.WaterBladeMat;
                tr.time = i == 0 ? 0.3f : 0.2f;
                tr.minVertexDistance = 0.08f;
                tr.alignment = LineAlignment.TransformZ;
                // Lie the ribbon nearly flat, tipped toward the eyes.
                go.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1f, 0f) - Caster.BodyForward * 0.8f);
                tr.generateLightingData = true;
                tr.textureMode = LineTextureMode.Stretch;
                float w = width * (i == 0 ? 1.3f : 0.9f);
                tr.widthCurve = new AnimationCurve(new Keyframe(0f, w * 0.35f), new Keyframe(0.08f, w * 1.1f), new Keyframe(0.22f, w * 0.6f),
                    new Keyframe(0.37f, w * 0.95f), new Keyframe(0.55f, w * 0.45f), new Keyframe(0.72f, w * 0.65f), new Keyframe(1f, w * 0.15f));
                tr.colorGradient = VfxKit.TwoColor(VfxArt.Wet(0.6f), VfxArt.Wet(0.25f), 1f, 0f);
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tr.receiveShadows = false;
                go.AddComponent<FixedFacing>();
            }
        }

        private void Shed(Vector3 p, Vector3 heading, Vector3 center)
        {
            Vector3 outward = p - center;
            outward.y = 0f;
            outward.Normalize();
            Vector3 throwDir = (heading + outward * 0.7f + Vector3.up * 0.25f).normalized;
            if (Aqua)
            {
                VfxArt.Drops(p, throwDir, 8, new Vector2(1.5f, 5.5f), new Vector2(0.025f, 0.1f) * Mathf.Sqrt(S), new Vector2(0.35f, 0.8f),
                    22f, 0.18f, 0.6f, 0.035f, 1.2f);
                VfxArt.Spray(p, throwDir, 1, new Vector2(1f, 3f), new Vector2(0.35f, 0.75f) * S, new Vector2(0.3f, 0.7f), 20f, 0.1f, 0.6f);
            }
            else
            {
                // Fewer but bigger pieces at high power: the arc gets longer, so the step count grows.
                VfxArt.IceChips(p, throwDir, Mathf.Max(2, Mathf.RoundToInt(5f / S)), new Vector2(1.5f, 5f), new Vector2(0.08f, 0.3f) * Mathf.Sqrt(S),
                    25f, 0.15f);
                // Stronger through bigger ice, not more of it: every standing spike bursts again later.
                VfxArt.IceGrains(p, throwDir, Mathf.RoundToInt(6f / S), new Vector2(1f, 6f), 30f, 0.3f);
                VfxArt.Vapour(p, 1, 0.1f, new Vector2(0.4f, 0.9f) * S, new Vector2(0f, 0.5f), 0.2f, 0.03f);
                Vector3 g = GroundPoint(p);
                float h = Random.Range(0.7f, 1.6f) * S;
                VfxArt.IceCluster(g, 0.35f * S, h, 2, 2f, 0f, outward * 0.6f + heading * 0.4f);
                VfxArt.CreepingFrost(g, 0.8f * S, 6f);
            }
        }
    }
}
