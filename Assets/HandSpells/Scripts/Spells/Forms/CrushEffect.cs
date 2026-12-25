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

            // Stone slabs for solid elements, ice blocks for cold, faceted energy crystals otherwise.
            var env = Env;
            bool stone = Tr.Solid || (env & EnvFlags.Solid) != 0;
            bool ice = !stone && (env & EnvFlags.Cold) != 0;
            // Realistic fire clamps with burning dark rock, not glowing crystals.
            bool burning = VfxArt.Realistic && !ice && (env & EnvFlags.Heat) != 0;
            if (burning) stone = true;
            Material mat = stone
                ? ((env & (EnvFlags.Heat | EnvFlags.Shock | EnvFlags.Radiant)) != 0 ? VfxArt.HotRock(Glow * (burning ? 0.025f : 0.22f)) : null)
                : ice ? null : VfxKit.MakeLit(VfxKit.Ldr(Glow) * 0.35f, Glow * 1.6f, 0.9f);
            Material use = mat != null ? mat : stone ? VfxArt.RockMat : VfxArt.IceMat;
            // Burning rock is visibly thick, so it stops just short of merging at the clap.
            if (burning) size = new Vector3(0.62f * S, height, 1.7f * S);
            var left = burning ? VfxArt.RockSlab(transform, size, use) : Slab(size, use, stone);
            var rightSlab = burning ? VfxArt.RockSlab(transform, size, use) : Slab(size, use, stone);
            if (burning)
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
            yield return new WaitForSeconds(0.12f);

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
                yield return null;
            }
            Impact(point + Vector3.up * 1f, Vector3.up, gap, T.damage * P, 0f, 1.6f);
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
