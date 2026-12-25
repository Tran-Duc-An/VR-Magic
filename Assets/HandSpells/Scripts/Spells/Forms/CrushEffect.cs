using System.Collections;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Crush (two palms-up hands clapping): two slabs rise on both sides of the aim point and slam
    /// shut. Solid elements are rock slabs; others are energy plates.
    /// </summary>
    public class CrushEffect : SpellEffect
    {
        protected override IEnumerator Run()
        {
            Vector3 point = TargetPoint();
            Vector3 fwd = Caster.BodyForward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float gap = T.radius * Mathf.Sqrt(S) * 1.1f;
            float height = 2.2f * Mathf.Sqrt(S);
            Vector3 size = new Vector3(0.35f * S, height, 2f * S);
            if (Holy)
            {
                yield return LightCrush(point, right, fwd, gap, height);
                yield break;
            }
            if (Liquid)
            {
                yield return MassCrush(point, right, fwd, gap, height);
                yield break;
            }
            if (Inert)
            {
                yield return Terra ? StoneCrush(point, right, fwd, gap, height) : PressureCrush(point, right, fwd, gap, height);
                yield break;
            }

            // Stone slabs for solid elements, ice blocks for cold, faceted energy crystals otherwise.
            var env = Env;
            bool stone = Tr.Solid || (env & EnvFlags.Solid) != 0;
            bool ice = !stone && (env & EnvFlags.Cold) != 0;
            // Realistic fire clamps with burning dark rock, not glowing crystals.
            bool burning = VfxArt.Realistic && !ice && (env & EnvFlags.Heat) != 0;
            if (burning) stone = true;
            // Realistic lightning: two dark masses with arcs snapping between them.
            bool volt = !ice && Volt;
            if (volt) stone = true;
            Material mat = stone
                ? (!volt && (env & (EnvFlags.Heat | EnvFlags.Shock | EnvFlags.Radiant)) != 0 ?VfxArt.HotRock(Glow * (burning ? 0.025f : 0.22f)) : null)
                : ice ? null : VfxKit.MakeLit(VfxKit.Ldr(Glow) * 0.35f, Glow * 1.6f, 0.9f);
            Material use = mat != null ? mat : stone ? VfxArt.RockMat : VfxArt.IceMat;
            // Burning rock is visibly thick, so it stops just short of merging at the clap.
            if (burning || volt) size = new Vector3(0.62f * S, height, 1.7f * S);
            var left = burning || volt ? VfxArt.RockSlab(transform, size, use) : Slab(size, use, stone);
            var rightSlab = burning || volt ? VfxArt.RockSlab(transform, size, use) : Slab(size, use, stone);
            if (burning || volt)
                foreach (var slab in new[] { left, rightSlab })
                {
                    slab.rotation = Quaternion.LookRotation(Caster.BodyForward);
                    slab.position = Vector3.down * 10f;
                }
            if (burning)
                foreach (var slab in new[] { left, rightSlab })
                {
                    VfxArt.FireCling(slab, size.y, size.z);
                    var glow = AttachLight(slab, 1f * P, 2.5f * S);
                    glow.color = VfxKit.Warm(new Color(1f, 0.44f, 0.12f));
                }

            ReleaseBurst(Spec.Origin, Vector3.up, 0.6f); GroundCircle(GroundPoint(point), gap * 1.3f);
            Sound(SfxKind.Rumble, point, 0.9f, 1.1f);
            Sound(ProceduralAudio.FromElement(El.sound), point, 0.6f, El.soundPitch);

            // Rise on both sides.
            const float rise = 0.22f;
            for (float t = 0f; t < rise; t += Time.deltaTime)
            {
                float y = Mathf.LerpUnclamped(-height * 0.5f, height * 0.5f, EaseOutBack(t / rise));
                left.position = point - right * gap + Vector3.up * y;
                rightSlab.position = point + right * gap + Vector3.up * y;
                yield return null;
            }
            Debris(point - right * gap, Vector3.up, 8, 4f);
            Debris(point + right * gap, Vector3.up, 8, 4f);
            if (volt) Snap(point, right, fwd, gap - size.x * 0.4f, height, size.z, 3);
            yield return new WaitForSeconds(0.06f);
            if (volt) Snap(point, right, fwd, gap - size.x * 0.4f, height, size.z, 2);
            yield return new WaitForSeconds(0.06f);

            // Hold targets in place for the clap.
            ForEachTarget(point + Vector3.up, gap + 0.5f, d => d.Push(-d.Center + point));

            // Slam shut.
            const float close = 0.09f;
            float endGap = size.x * 0.55f;
            for (float t = 0f; t < close; t += Time.deltaTime)
            {
                float u = (t / close) * (t / close);
                float g = Mathf.Lerp(gap, endGap, u);
                left.position = point - right * g + Vector3.up * height * 0.5f;
                rightSlab.position = point + right * g + Vector3.up * height * 0.5f;
                if (volt) Snap(point, right, fwd, g - size.x * 0.4f, height, size.z, 2);
                yield return null;
            }
            Impact(point + Vector3.up * 1f, Vector3.up, gap, T.damage * P, 0f, 1.6f);
            if (volt) StartCoroutine(Arcing(point, right, fwd, endGap, height, size.z, T.duration > 0f ? T.duration : 0.8f));
            ForEachTarget(point + Vector3.up, gap, d => d.Push(Vector3.up * 3f));
            Sound(SfxKind.Thump, point, 1f, 0.6f);

            yield return new WaitForSeconds(T.duration > 0f ? T.duration : 0.8f);
            if (ice)
            {
                // Ice shatters instead of sinking.
                Sound(SfxKind.Chime, point, 0.9f, 0.7f);
                foreach (var slab in new[] { left, rightSlab })
                {
                    var ps = VfxKit.Burst(slab.position, Quaternion.identity, new BurstSpec
                    {
                        Count = Mathf.RoundToInt(16 * S), ColorA = Color.white, ColorB = Color.white, Speed = new Vector2(1.5f, 4.5f),
                        Size = new Vector2(0.1f, 0.3f) * S, Life = new Vector2(1.2f, 2f), Gravity = 1.3f, Radius = height * 0.3f,
                        Drag = 0.2f, Material = VfxArt.IceMat
                    });
                    MeshParticles(ps, VfxArt.ShardMesh, VfxArt.IceMat);
                    Destroy(slab.gameObject);
                }
                yield break;
            }
            if (stone)
                foreach (var slab in new[] { left, rightSlab }) Debris(slab.position, Vector3.up, Mathf.RoundToInt(6 * S), 2.5f);
            if (burning)
            {
                VfxKit.StopEmitting(left);
                VfxKit.StopEmitting(rightSlab);
            }
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                left.position += Vector3.down * height * 2.2f * Time.deltaTime;
                rightSlab.position += Vector3.down * height * 2.2f * Time.deltaTime;
                yield return null;
            }
            if (mat != null) Destroy(mat);
        }

        /// <summary>Realistic light: two sheets of light stand up on both sides, close on the spot and come apart.</summary>
        private IEnumerator LightCrush(Vector3 point, Vector3 right, Vector3 fwd, float gap, float height)
        {
            ReleaseBurst(Spec.Origin, Vector3.up, 0.6f);
            GroundCircle(GroundPoint(point), gap * 1.3f);
            Sound(SfxKind.Rumble, point, 0.9f, 1.1f);
            Sound(ProceduralAudio.FromElement(El.sound), point, 0.6f, El.soundPitch);
            HolyLights.Dim(2f);
            Vector3 floor = GroundPoint(point);
            float depth = 2.4f * S, tall = height * 1.25f;
            const float rise = 0.22f, wait = 0.12f, close = 0.09f;
            float endGap = 0.1f * S;
            // How far each sheet stands from the middle at time t: waits, then slams.
            float Gap(float t)
            {
                float u = Mathf.Clamp01((t - rise - wait) / close);
                return Mathf.Lerp(gap, endGap, u * u);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                float seed = Random.value * 10f;
                // Opened toward the caster like a book, so their faces show and not just their edges.
                Vector3 along = Quaternion.AngleAxis(side * 38f, Vector3.up) * fwd;
                for (int layer = 0; layer < 2; layer++)
                {
                    float back = layer * 0.18f, strength = layer == 0 ? 0.6f : 0.4f;
                    Color tint = layer == 0 ? VfxArt.HolyPale : VfxArt.HolyGold;
                    // Columns across the depth of the sheet, so its streaks stand upright.
                    WaterSurface.Spawn(transform, 28, 10, VfxArt.SlabMat, rise + wait + close + 0.7f,
                        (float u, float v, float t, out Vector3 p, out Color c) =>
                        {
                            float up = EaseOutCubic(Mathf.Clamp01(t / rise));
                            float x = (u - 0.5f) * 2f;
                            // A level, quiet top that dissolves: an uneven crown reads as flame.
                            float n = Mathf.PerlinNoise(u * 2f + seed, t * 1.2f);
                            float h = tall * 1.3f * up * (1f - x * x * 0.15f) * (0.95f + n * 0.1f);
                            // Bowed, concave toward the middle.
                            p = floor + right * side * (Gap(t) + back + (x * x - 0.4f) * 0.25f) + along * (x * depth * 0.5f) + Vector3.up * (v * h - 0.05f);
                            float fade = 1f - Mathf.Clamp01((t - rise - wait - close) / 0.6f);
                            c = new Color(tint.r, tint.g, tint.b, strength * 0.8f * Mathf.Clamp01(t / 0.15f) * fade * fade);
                        });
                }
                Vector3 foot = floor + right * gap * side;
                VfxArt.HolyMark(foot, Vector3.up, 1f * S, 0.2f, 3f);
                var lift = VfxArt.HolyGrains(foot + Vector3.up * 0.3f, Vector3.up, 30, new Vector2(0.3f, 1.8f), new Vector2(0.01f, 0.026f),
                    new Vector2(0.5f, 1.1f), 20f, 0.5f * S, -0.1f);
                if (lift != null) lift.transform.rotation = Quaternion.LookRotation(Vector3.up);
            }
            HolyLights.Flare(point + Vector3.up * height * 0.5f, 2.4f * P, 8f, 0.2f, rise + wait, 0.7f);

            yield return new WaitForSeconds(rise + wait);
            ForEachTarget(point + Vector3.up, gap + 0.5f, d => d.Push(-d.Center + point));
            yield return new WaitForSeconds(close);
            Impact(point + Vector3.up * 1f, Vector3.up, gap, T.damage * P, 0f, 1.6f);
            ForEachTarget(point + Vector3.up, gap, d => d.Push(Vector3.up * 3f));
            Sound(SfxKind.Thump, point, 1f, 0.6f);
            // Where they meet, the light squeezes out along the seam.
            foreach (float way in new[] { -1f, 1f })
                VfxArt.HolyGrains(point + Vector3.up * height * 0.5f, fwd * way, Mathf.RoundToInt(45 * S), new Vector2(1f, 5f),
                    new Vector2(0.012f, 0.032f), new Vector2(0.8f, 2f), 45f, 0.35f, 0.3f);
            HolyShaftSeam(floor, fwd, depth, tall);
            yield return new WaitForSeconds((T.duration > 0f ? T.duration : 0.8f) + 0.6f);
        }

        /// <summary>The thin line of light left standing where the sheets met.</summary>
        private void HolyShaftSeam(Vector3 floor, Vector3 fwd, float depth, float tall)
        {
            for (int i = -1; i <= 1; i++)
            {
                Vector3 foot = floor + fwd * i * depth * 0.28f + Vector3.down * 0.1f;
                float h = tall * (i == 0 ? 1.3f : 0.9f);
                VfxArt.HolyShaft(transform, t => (foot, foot + Vector3.up * h), 0.24f * S, 0.1f * S, 0.5f, 0.15f, 0.15f, 0.9f);
            }
        }

        /// <summary>Realistic stone: two ragged masses of rock tear out of the ground, slam shut and break apart.</summary>
        private IEnumerator StoneCrush(Vector3 point, Vector3 right, Vector3 fwd, float gap, float height)
        {
            var masses = new Transform[2];
            for (int k = 0; k < 2; k++)
            {
                float side = k == 0 ? -1f : 1f;
                var root = new GameObject("Mass").transform;
                root.SetParent(transform, false);
                root.rotation = Quaternion.LookRotation(fwd);
                // Local x points at the other mass for side -1. Heavy foot, broken face toward the middle.
                void Stone(Vector3 at, Vector3 size)
                {
                    var t = VfxArt.MeshObject("Stone", root, VfxArt.BigRock(out _, out _), VfxArt.StoneMat, size * S);
                    t.localPosition = new Vector3(at.x * -side * S, at.y * height, at.z * S);
                    t.localRotation = Quaternion.Euler(Random.Range(-35f, 35f), Random.Range(0f, 360f), Random.Range(-35f, 35f));
                }
                Stone(new Vector3(-0.1f, -0.34f, 0f), new Vector3(0.85f, 0.9f, 1.6f));
                Stone(new Vector3(0f, -0.08f, -0.4f), new Vector3(0.75f, 0.85f, 1f));
                Stone(new Vector3(-0.05f, -0.02f, 0.45f), new Vector3(0.7f, 0.95f, 0.95f));
                Stone(new Vector3(0.05f, 0.22f, -0.1f), new Vector3(0.75f, 0.85f, 1.15f));
                Stone(new Vector3(0f, 0.42f, -0.45f), new Vector3(0.45f, 0.6f, 0.6f));
                Stone(new Vector3(-0.1f, 0.36f, 0.42f), new Vector3(0.5f, 0.7f, 0.55f));
                Stone(new Vector3(0.28f, 0.08f, 0.1f), new Vector3(0.45f, 0.5f, 0.55f));
                root.position = Vector3.down * 10f;
                masses[k] = root;
            }

            ReleaseBurst(Spec.Origin, Vector3.up, 0.6f);
            GroundCircle(GroundPoint(point), gap * 1.3f);
            Sound(SfxKind.Rumble, point, 0.9f, 1.1f);
            Sound(ProceduralAudio.FromElement(El.sound), point, 0.6f, El.soundPitch);
            Vector3 floor = GroundPoint(point);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 foot = floor + right * gap * side;
                VfxArt.CrackGround(foot, 1f * S);
                VfxArt.Dust(foot + Vector3.up * 0.2f, Vector3.up, 6, new Vector2(1f, 4f), new Vector2(0.7f, 1.5f) * S, new Vector2(1.4f, 3f), 60f,
                    0.5f * S);
                VfxArt.RaisedRing(foot, 0.75f * S, 6, 0.34f * S, 0f, 1f);
            }

            void Set(float g, float y)
            {
                masses[0].position = point - right * g + Vector3.up * y;
                masses[1].position = point + right * g + Vector3.up * y;
            }
            const float rise = 0.22f;
            for (float t = 0f; t < rise; t += Time.deltaTime)
            {
                float u = t / rise;
                Set(gap, Mathf.LerpUnclamped(-height * 0.6f, height * 0.5f, u * u));
                yield return null;
            }
            Set(gap, height * 0.5f);
            foreach (var mass in masses)
            {
                VfxArt.SoilSpill(mass.position, 0.55f * S, height * 0.1f, 45);
                Debris(new Vector3(mass.position.x, floor.y, mass.position.z), Vector3.up, 10, 4f);
            }
            yield return new WaitForSeconds(0.12f);

            ForEachTarget(point + Vector3.up, gap + 0.5f, d => d.Push(-d.Center + point));
            const float close = 0.09f;
            float endGap = 0.36f * S;
            for (float t = 0f; t < close; t += Time.deltaTime)
            {
                float u = (t / close) * (t / close);
                Set(Mathf.Lerp(gap, endGap, u), height * 0.5f);
                yield return null;
            }
            Set(endGap, height * 0.5f);
            Impact(point + Vector3.up * 1f, Vector3.up, gap, T.damage * P, 0f, 1.6f);
            ForEachTarget(point + Vector3.up, gap, d => d.Push(Vector3.up * 3f));
            Sound(SfxKind.Thump, point, 1f, 0.6f);
            // The meeting faces shatter: rock and powder squeeze out fore and aft.
            foreach (float way in new[] { -1f, 1f })
            {
                Vector3 seam = point + Vector3.up * height * 0.5f + fwd * way * 0.5f * S;
                VfxArt.Gravel(seam, fwd * way, Mathf.RoundToInt(22 * S), new Vector2(2f, 8f), new Vector2(0.04f, 0.14f), 55f, 0.4f * S);
                VfxArt.Dust(seam, fwd * way + Vector3.up * 0.3f, 7, new Vector2(2f, 7f), new Vector2(0.6f, 1.5f) * S, new Vector2(1.4f, 3f), 40f,
                    0.3f * S);
            }

            yield return new WaitForSeconds(T.duration > 0f ? T.duration : 0.8f);
            Sound(SfxKind.Rumble, point, 0.6f, 1.4f);
            foreach (var mass in masses)
            {
                foreach (Transform stone in mass)
                {
                    Vector3 v = Vector3.ProjectOnPlane(stone.position - point, Vector3.up).normalized * Random.Range(0.3f, 2f);
                    EarthRock.Toss(stone.position, v + Random.insideUnitSphere, Random.Range(0.28f, 0.55f) * S, Random.Range(2f, 3.5f));
                }
                VfxArt.Dust(mass.position, Vector3.up, 6, new Vector2(0.2f, 1.2f), new Vector2(0.8f, 1.6f) * S, new Vector2(1.6f, 3.2f), 85f,
                    0.5f * S, 0.8f);
                VfxArt.Grit(mass.position, Vector3.up, 30, new Vector2(0.5f, 3f), new Vector2(0.025f, 0.08f), new Vector2(0.5f, 1f), 85f, 0.5f * S);
                Destroy(mass.gameObject);
            }
            yield return new WaitForSeconds(0.8f);
        }

        /// <summary>Realistic wind: two walls of driven air close on the spot and burst outward.</summary>
        private IEnumerator PressureCrush(Vector3 point, Vector3 right, Vector3 fwd, float gap, float height)
        {
            var fronts = new Transform[2];
            var emitters = new System.Collections.Generic.List<ParticleSystem>();
            for (int k = 0; k < 2; k++)
            {
                var root = new GameObject("Front").transform;
                root.SetParent(transform, false);
                root.rotation = Quaternion.LookRotation(fwd);
                void Sheet(ParticleSystem ps)
                {
                    if (ps == null) return;
                    var shape = ps.shape;
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.scale = new Vector3(0.12f, height, 1.8f * S);
                    emitters.Add(ps);
                }
                Sheet(VfxArt.AirEmitter(root, 70f * S, new Vector2(0.14f, 0.24f), Vector2.zero, new Vector2(0.6f, 1.1f) * S, 0.1f));
                Sheet(VfxArt.WispEmitter(root, 120f * S, new Vector2(0.2f, 0.4f), new Vector2(0.4f, 1.6f), new Vector2(0.1f, 0.3f) * S, 0.1f, 0.6f,
                    2.4f, 1.4f));
                Sheet(VfxArt.DustEmitter(root, 35f * S, new Vector2(0.35f, 0.7f), new Vector2(0f, 0.5f), new Vector2(0.3f, 0.75f) * S, 0.1f, 0.5f));
                fronts[k] = root;
            }

            ReleaseBurst(Spec.Origin, Vector3.up, 0.6f);
            GroundCircle(GroundPoint(point), gap * 1.3f);
            Sound(SfxKind.Rumble, point, 0.9f, 1.1f);
            Sound(ProceduralAudio.FromElement(El.sound), point, 0.6f, El.soundPitch);
            Vector3 floor = GroundPoint(point);

            void Set(float g)
            {
                fronts[0].position = point - right * g + Vector3.up * height * 0.5f;
                fronts[1].position = point + right * g + Vector3.up * height * 0.5f;
            }
            Set(gap);
            foreach (float side in new[] { -1f, 1f })
            {
                VfxArt.BlownDust(floor + right * gap * side, Vector3.up, 6, 3f, 0.8f * S, 0.5f, 60f);
                VfxArt.Litter(floor + right * gap * side + Vector3.up * 0.1f, Vector3.up, 22, new Vector2(2f, 5f), 30f, 0.5f);
            }
            // Same beats as the other elements: gather, then slam.
            yield return new WaitForSeconds(0.34f);
            ForEachTarget(point + Vector3.up, gap + 0.5f, d => d.Push(-d.Center + point));
            const float close = 0.09f;
            for (float t = 0f; t < close; t += Time.deltaTime)
            {
                float u = (t / close) * (t / close);
                Set(Mathf.Lerp(gap, 0.15f * S, u));
                foreach (float side in new[] { -1f, 1f })
                    VfxArt.Wisps(point + right * side * Mathf.Lerp(gap, 0.3f, u) + Vector3.up * height * Random.Range(0.2f, 0.8f), -right * side, 5,
                        new Vector2(6f, 12f), new Vector2(0.1f, 0.3f) * S, new Vector2(0.12f, 0.25f), 10f, 0.3f, 0.6f, 3f, 0.4f);
                yield return null;
            }
            foreach (var ps in emitters) VfxKit.StopEmitting(ps);
            Impact(point + Vector3.up * 1f, Vector3.up, gap, T.damage * P, 0f, 1.6f);
            ForEachTarget(point + Vector3.up, gap, d => d.Push(Vector3.up * 3f));
            Sound(SfxKind.Thump, point, 1f, 0.6f);
            Vector3 mid = point + Vector3.up * height * 0.5f;
            foreach (float way in new[] { -1f, 1f })
            {
                VfxArt.Air(mid, fwd * way, 9, new Vector2(3f, 10f), new Vector2(0.8f, 1.8f) * S, new Vector2(0.25f, 0.5f), 45f, 0.3f);
                VfxArt.Wisps(mid, fwd * way, Mathf.RoundToInt(30 * S), new Vector2(5f, 14f), new Vector2(0.18f, 0.6f) * S, new Vector2(0.35f, 0.85f),
                    55f, 0.4f, 0.6f, 2.6f, 1.6f);
                VfxArt.BlownDust(floor, fwd * way, 9, 9f, 1.1f * S, 0.4f, 45f);
            }
            VfxArt.Wisps(mid, Vector3.up, 22, new Vector2(4f, 10f), new Vector2(0.15f, 0.5f) * S, new Vector2(0.3f, 0.7f), 30f, 0.3f, 0.55f, 2.8f, 1.4f);
            yield return new WaitForSeconds(T.duration > 0f ? T.duration : 0.8f);
        }

        /// <summary>Realistic water / ice: two heaped masses rise on both sides and slam together.</summary>
        private IEnumerator MassCrush(Vector3 point, Vector3 right, Vector3 fwd, float gap, float height)
        {
            bool aqua = Aqua;
            var masses = new Transform[2];
            for (int k = 0; k < 2; k++)
            {
                float side = k == 0 ? -1f : 1f;
                var root = new GameObject("Mass").transform;
                root.SetParent(transform, false);
                root.rotation = Quaternion.LookRotation(fwd);
                if (aqua)
                {
                    // Overlapping lumps, heaviest at the foot, leaning in.
                    for (int i = 0; i < 9; i++)
                    {
                        float v = i / 8f;
                        var lump = VfxArt.MeshObject("Lump", root, VfxArt.BlobMesh, VfxArt.WaterLumpMat,
                            new Vector3(0.6f, 0.75f, 1f) * S * Mathf.Lerp(1.15f, 0.5f, v) * Random.Range(0.75f, 1.2f), false, false);
                        lump.localPosition = new Vector3(-side * v * v * 0.35f * S + Random.Range(-0.15f, 0.15f), (v - 0.45f) * height,
                            Random.Range(-0.6f, 0.6f) * S);
                        lump.localRotation = Random.rotation;
                    }
                    VfxArt.DropEmitter(root, 90f, new Vector2(0.3f, 0.7f), new Vector2(0.3f, 2f), new Vector2(0.03f, 0.1f), 0.6f, 0.6f * S, 1.2f, 0.03f);
                    VfxArt.SprayEmitter(root, 22f, new Vector2(0.3f, 0.7f), new Vector2(0f, 0.6f), new Vector2(0.5f, 1.1f) * S, 0.6f * S, 0.7f, 0.6f);
                }
                else
                {
                    for (int i = 0; i < 16; i++)
                    {
                        float v = i / 15f;
                        float h = Random.Range(0.6f, 1.2f) * S * Mathf.Lerp(1.15f, 0.7f, v);
                        var shard = VfxArt.MeshObject("Ice", root, VfxArt.IceSpikeMesh(i), VfxArt.IceBodyMat,
                            new Vector3(h * 0.5f, h, h * 0.45f), false);
                        shard.localPosition = new Vector3(Random.Range(-0.12f, 0.2f) * side, (v - 0.48f) * height, Random.Range(-0.75f, 0.75f) * S);
                        // Points toward the other side, jagged in every direction.
                        shard.localRotation = Quaternion.Euler(Random.Range(-45f, 45f), 0f, side * Random.Range(45f, 115f));
                    }
                    VfxArt.VapourEmitter(root, 12f, 1f, 0.6f * S, 0.26f, 0.05f);
                }
                root.position = Vector3.down * 10f;
                masses[k] = root;
            }

            ReleaseBurst(Spec.Origin, Vector3.up, 0.6f);
            GroundCircle(GroundPoint(point), gap * 1.3f);
            Sound(SfxKind.Rumble, point, 0.9f, 1.1f);
            Sound(ProceduralAudio.FromElement(El.sound), point, 0.6f, El.soundPitch);

            void Set(float g, float y)
            {
                masses[0].position = point - right * g + Vector3.up * y;
                masses[1].position = point + right * g + Vector3.up * y;
            }
            const float rise = 0.22f;
            for (float t = 0f; t < rise; t += Time.deltaTime)
            {
                Set(gap, Mathf.LerpUnclamped(-height * 0.5f, height * 0.5f, EaseOutBack(t / rise)));
                yield return null;
            }
            foreach (var side in new[] { -1f, 1f })
            {
                Vector3 foot = point + right * gap * side;
                if (aqua) VfxArt.Splash(foot, Vector3.up, 0.7f * S, 0.5f);
                else VfxArt.IceChips(foot + Vector3.up * 0.2f, Vector3.up, 12, new Vector2(1.5f, 4f), new Vector2(0.05f, 0.16f));
            }
            yield return new WaitForSeconds(0.12f);

            ForEachTarget(point + Vector3.up, gap + 0.5f, d => d.Push(-d.Center + point));
            const float close = 0.09f;
            for (float t = 0f; t < close; t += Time.deltaTime)
            {
                float u = (t / close) * (t / close);
                Set(Mathf.Lerp(gap, 0.2f * S, u), height * 0.5f);
                yield return null;
            }
            Impact(point + Vector3.up * 1f, Vector3.up, gap, T.damage * P, 0f, 1.6f);
            ForEachTarget(point + Vector3.up, gap, d => d.Push(Vector3.up * 3f));
            Sound(SfxKind.Thump, point, 1f, 0.6f);

            if (aqua)
            {
                // The two masses burst into a standing sheet along the seam that falls back.
                VfxKit.StopEmitting(masses[0]);
                VfxKit.StopEmitting(masses[1]);
                Destroy(masses[0].gameObject);
                Destroy(masses[1].gameObject);
                Vector3 floor = GroundPoint(point);
                float seed = Random.value * 10f;
                for (int k = -1; k <= 1; k += 2)
                {
                    float lean = k * 0.55f, ks = seed + k;
                    WaterSurface.Spawn(transform, 40, 14, VfxArt.WaterRingMat, 0.8f, (float u, float v, float t, out Vector3 p, out Color c) =>
                    {
                        float s = t / 0.8f;
                        float x = (u - 0.5f) * 2f;
                        float n = Mathf.PerlinNoise(u * 7f + ks, v * 3f - t * 6f);
                        float up = Mathf.Sin(Mathf.Clamp01(s * 1.25f) * Mathf.PI * 0.85f + 0.15f);
                        float h = height * 1.35f * (1f - x * x * 0.7f) * (0.6f + n * 0.8f) * up * v;
                        p = floor + fwd * (x * gap * 1.1f * (0.7f + s * 0.5f)) + right * (lean * v * v * gap * (0.3f + s * 1.4f) + (n - 0.5f) * 0.3f) +
                            Vector3.up * h;
                        c = VfxArt.Wet(Mathf.Clamp01((v - 0.65f) * 2f) + Mathf.Clamp01(0.2f - v) * 3f + s * 0.2f, 1f - s * s);
                    }, 1f, 0.5f);
                }
                VfxArt.Drops(point + Vector3.up * height * 0.6f, Vector3.up, Mathf.RoundToInt(70 * S), new Vector2(2f, 8f), new Vector2(0.03f, 0.13f),
                    new Vector2(0.5f, 1.3f), 75f, 0.5f * S, 0.6f, 0.03f, 1.3f);
                VfxArt.Spray(point + Vector3.up * height * 0.45f, Vector3.up, 12, new Vector2(1f, 5f), new Vector2(0.7f, 1.6f) * S,
                    new Vector2(0.5f, 1.1f), 80f, 0.5f * S, 0.8f);
                yield return new WaitForSeconds(1f);
                yield break;
            }

            yield return new WaitForSeconds(T.duration > 0f ? T.duration : 0.8f);
            Sound(SfxKind.Chime, point, 0.9f, 0.7f);
            foreach (var mass in masses)
            {
                VfxArt.IceChips(mass.position, Vector3.up, Mathf.RoundToInt(45 * S), new Vector2(0.8f, 4.5f), new Vector2(0.08f, 0.3f) * S, 85f,
                    height * 0.3f);
                VfxArt.IceGrains(mass.position, Vector3.up, 25, new Vector2(1f, 4f), 85f, 0.4f);
                VfxArt.Vapour(mass.position, 6, 0.5f, new Vector2(0.8f, 1.6f), new Vector2(0.3f, 1.2f), 0.3f, 0.04f);
                Destroy(mass.gameObject);
            }
            yield return new WaitForSeconds(0.8f);
        }

        /// <summary>Arcs jumping across the gap between the two masses.</summary>
        private void Snap(Vector3 point, Vector3 right, Vector3 fwd, float half, float height, float depth, int count)
        {
            half = Mathf.Max(0.08f, half);
            var spec = BoltSpec.Default(GlowLdr);
            spec.Branches = 2;
            spec.Strikes = Random.Range(1, 3);
            spec.Afterglow = 0.09f;
            for (int i = 0; i < count; i++)
            {
                float ya = Random.Range(0.1f, 1f) * height, yb = Mathf.Clamp(ya + Random.Range(-0.5f, 0.5f), 0.05f, height);
                Vector3 a = point - right * half + Vector3.up * ya + fwd * Random.Range(-0.4f, 0.4f) * depth;
                Vector3 b = point + right * half + Vector3.up * yb + fwd * Random.Range(-0.4f, 0.4f) * depth;
                spec.Width = 0.02f * Mathf.Sqrt(S) * Random.Range(0.5f, 1.3f);
                spec.Light = i == 0 ? 3f * P : 0f;
                spec.LightRange = 5f;
                spec.LightAt = point + Vector3.up * ya - fwd * 0.6f;
                LightningBolt.Fire(a, b, spec);
                if (Random.value < 0.4f) VfxArt.SparkSpray(a, right, 3, 3f);
            }
        }

        /// <summary>After the clap the trapped charge keeps jumping around the seam and into the ground.</summary>
        private IEnumerator Arcing(Vector3 point, Vector3 right, Vector3 fwd, float half, float height, float depth, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.08f)
            {
                Snap(point, right, fwd, half + 0.15f, height * 1.05f, depth * 1.2f, 1);
                Vector3 top = point + Vector3.up * height * Random.Range(0.5f, 1.05f) + fwd * Random.Range(-0.6f, 0.6f) * depth;
                Vector2 d = Random.insideUnitCircle * depth;
                var spec = BoltSpec.Default(GlowLdr);
                spec.Width = 0.012f;
                spec.Strikes = 1;
                LightningBolt.Fire(top, GroundPoint(point + new Vector3(d.x, 0f, d.y)), spec);
                yield return new WaitForSeconds(0.08f);
            }
        }

        private void OnDestroy()
        {
            // Covers the early exit of the ice branch.
            foreach (var r in GetComponentsInChildren<MeshRenderer>())
                if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("HS_HotRock")) Destroy(r.sharedMaterial);
        }

        private Transform Slab(Vector3 size, Material mat, bool stone)
        {
            Mesh mesh = stone ? VfxArt.BigRock(out _, out _) : VfxArt.RockMesh(Random.Range(0, 4));
            // Rocks are lumpy: oversize a bit so the silhouette still reads as a wall.
            var tr = VfxArt.MeshObject("Slab", transform, mesh, mat, Vector3.Scale(size, new Vector3(1.6f, 1.1f, 1.15f)));
            tr.rotation = Quaternion.LookRotation(Caster.BodyForward) * Quaternion.Euler(Random.Range(-5f, 5f), 0f, Random.Range(-6f, 6f));
            tr.position = Vector3.down * 10f;
            return tr;
        }
    }
}
