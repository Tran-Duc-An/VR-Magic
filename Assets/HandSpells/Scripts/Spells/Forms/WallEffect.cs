using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Rise: a row of pillars erupts from the ground, staggered from the center out. What a pillar
    /// is comes from the element's world flags: stone spires (solid), ice crystals (cold), fire
    /// columns (heat), water spouts (wet), whirlwinds (gust), else glowing energy crystals.
    /// Stone and ice block; at the end stone crumbles and ice shatters.
    /// </summary>
    public class WallEffect : SpellEffect
    {
        private enum Kind { Stone, Ice, Fire, Water, Wind, Energy }

        private class Pillar
        {
            public Transform T;
            public float Height;
            public Vector3 Base;
        }

        private readonly List<Pillar> pillars = new List<Pillar>();
        private readonly List<Object> owned = new List<Object>();
        private Material material;
        private Kind kind;

        protected override IEnumerator Run()
        {
            Vector3 fwd = Caster.BodyForward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 center = GroundPoint(Caster.Head.position + fwd * (T.range + 0.5f * Spec.HandCount));

            int count = Mathf.Max(3, T.count) + (Spec.Tier == 2 ? 2 : 0) + (Spec.HandCount == 2 ? 2 : 0);
            float spacing = 0.62f * S;
            float baseHeight = (1.3f + 0.25f * P) * Mathf.Sqrt(S);

            var env = Env;
            kind = Tr.Solid || (env & EnvFlags.Solid) != 0 ? Kind.Stone
                : (env & EnvFlags.Cold) != 0 ? Kind.Ice
                : (env & EnvFlags.Heat) != 0 ? Kind.Fire
                : (env & EnvFlags.Wet) != 0 ? Kind.Water
                : (env & EnvFlags.Gust) != 0 ? Kind.Wind
                : Kind.Energy;

            if (kind == Kind.Stone && (env & (EnvFlags.Heat | EnvFlags.Shock | EnvFlags.Radiant)) != 0)
                material = VfxArt.HotRock(Glow * 0.6f);
            else if (kind == Kind.Energy)
                material = VfxKit.MakeLit(VfxKit.Ldr(Glow) * 0.35f, Glow * 1.6f, 0.9f);
            if (material != null) owned.Add(material);

            ReleaseBurst(Spec.Origin, Vector3.up, 0.6f); GroundCircle(center, spacing * count * 0.35f);
            Sound(SfxKind.Rumble, center, 0.9f, 1.1f - 0.1f * P);
            Sound(ProceduralAudio.FromElement(El.sound), center, 0.6f, El.soundPitch);
            Caster.Hitstop(0.03f);

            float mid = (count - 1) * 0.5f;
            float lastDelay = 0f;
            for (int i = 0; i < count; i++)
            {
                float k = i - mid;
                Vector3 basePos = GroundPoint(center + right * (k * spacing) + fwd * (Mathf.Abs(k) * 0.12f * spacing));
                float h = baseHeight * (1f - 0.22f * Mathf.Abs(k) / Mathf.Max(1f, mid)) * Random.Range(0.9f, 1.1f);
                float delay = Mathf.Abs(k) * 0.045f;
                lastDelay = Mathf.Max(lastDelay, delay);
                StartCoroutine(Rise(basePos, h, delay, fwd));
            }

            yield return new WaitForSeconds(lastDelay + 0.3f);

            var hit = new HashSet<IDamageable>();
            foreach (var p in pillars)
                Damage(p.Base + Vector3.up * 0.8f, T.radius * S, T.damage * P, T.knockback + 2f * P, hit);
            WorldFx.Impact(center, spacing * count * 0.5f, El, P);

            yield return new WaitForSeconds(T.duration > 0f ? T.duration : 3f);
            yield return End(center);
            foreach (var o in owned) if (o != null) Destroy(o);
        }

        private IEnumerator End(Vector3 center)
        {
            switch (kind)
            {
                case Kind.Stone:
                {
                    // Crack, shudder, crumble into the ground.
                    Sound(SfxKind.Rumble, center, 0.6f, 1.4f);
                    for (float t = 0f; t < 0.3f; t += Time.deltaTime)
                    {
                        foreach (var p in pillars) p.T.position = p.Base + Random.insideUnitSphere.Flat() * 0.03f;
                        yield return null;
                    }
                    foreach (var p in pillars)
                    {
                        Debris(p.Base + Vector3.up * p.Height * 0.6f, Vector3.up, Mathf.RoundToInt(5 * S), 2.5f);
                        Smoke(p.Base, 3, 0.9f * S);
                    }
                    for (float t = 0f; t < 0.7f; t += Time.deltaTime)
                    {
                        float u = t / 0.7f;
                        foreach (var p in pillars)
                            p.T.position = p.Base + Vector3.down * (p.Height * 1.05f * u * u) + Random.insideUnitSphere.Flat() * 0.02f;
                        yield return null;
                    }
                    break;
                }
                case Kind.Ice:
                {
                    Sound(SfxKind.Chime, center, 0.9f, 0.7f);
                    foreach (var p in pillars)
                    {
                        var ps = VfxKit.Burst(p.Base + Vector3.up * p.Height * 0.5f, Quaternion.identity, new BurstSpec
                        {
                            Count = Mathf.RoundToInt(10 * S), ColorA = Color.white, ColorB = Color.white, Speed = new Vector2(1.5f, 4.5f),
                            Size = new Vector2(0.08f, 0.22f) * S, Life = new Vector2(1.2f, 2f), Gravity = 1.3f, Radius = p.Height * 0.3f,
                            Drag = 0.2f, Material = VfxArt.IceMat
                        });
                        MeshParticles(ps, VfxArt.ShardMesh, VfxArt.IceMat);
                        Sparks(p.Base + Vector3.up * p.Height * 0.5f, Vector3.up, 15, 4f, Color.white);
                        Destroy(p.T.gameObject);
                    }
                    yield return new WaitForSeconds(0.2f);
                    break;
                }
                case Kind.Energy:
                {
                    for (float t = 0f; t < 0.4f; t += Time.deltaTime)
                    {
                        float u = t / 0.4f;
                        foreach (var p in pillars) p.T.localScale = new Vector3(1f - u, 1f + u * 0.4f, 1f - u);
                        yield return null;
                    }
                    break;
                }
                default:
                {
                    // Particle columns: stop and let them fall and fade.
                    foreach (var p in pillars) VfxKit.StopEmitting(p.T);
                    yield return new WaitForSeconds(1.2f);
                    break;
                }
            }
        }

        private IEnumerator Rise(Vector3 basePos, float height, float delay, Vector3 fwd)
        {
            yield return new WaitForSeconds(delay);

            float w = 0.5f * S * Random.Range(0.85f, 1.15f);
            Quaternion rot = Quaternion.LookRotation(fwd) * Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(0f, 360f), Random.Range(-8f, 8f));
            Transform root = Build(height, w, rot);
            root.SetParent(transform, true);
            var p = new Pillar { T = root, Height = height, Base = basePos };
            pillars.Add(p);

            // Ground eruption at the base.
            Shockwave(basePos + Vector3.up * 0.03f, Vector3.up, Glow, 0.9f * S, 0.35f);
            Debris(basePos, Vector3.up, Mathf.RoundToInt(8 * S), 4f);
            Smoke(basePos, 4, 0.8f * S);
            ElementFlourish(basePos, Vector3.up, w, 0.35f);

            bool mesh = kind == Kind.Stone || kind == Kind.Ice || kind == Kind.Energy;
            float riseTime = kind == Kind.Ice ? 0.14f : 0.22f;
            for (float t = 0f; t < riseTime; t += Time.deltaTime)
            {
                float u = t / riseTime;
                if (mesh)
                {
                    float y = Mathf.LerpUnclamped(-height * 1.05f, 0f, EaseOutBack(u));
                    root.position = basePos + Vector3.up * y + Random.insideUnitSphere.Flat() * 0.04f * (1f - u);
                }
                else
                {
                    root.position = basePos;
                    root.localScale = new Vector3(1f, Mathf.Max(0.05f, EaseOutBack(u)), 1f);
                }
                yield return null;
            }
            root.position = basePos;
            root.localScale = Vector3.one;
        }

        /// <summary>Builds one pillar with its pivot at the base (y = 0).</summary>
        private Transform Build(float height, float w, Quaternion rot)
        {
            Transform root;
            switch (kind)
            {
                case Kind.Stone:
                {
                    var mesh = VfxArt.BigRock(out _, out _);
                    var mat = material != null ? material : VfxArt.RockMat;
                    root = VfxArt.MeshObject("StonePillar", null, mesh, mat, new Vector3(w * 1.4f, height * 1.08f, w * 1.2f), true);
                    // Sits a little into the ground.
                    root.GetChild(0).localPosition += Vector3.down * height * 0.06f;
                    AddBlocker(root, new Vector3(w, height, w));
                    break;
                }
                case Kind.Ice:
                {
                    root = new GameObject("IcePillar").transform;
                    // A main crystal plus two smaller ones leaning out.
                    for (int i = 0; i < 3; i++)
                    {
                        float hs = i == 0 ? 1f : Random.Range(0.45f, 0.65f);
                        float ws = i == 0 ? 1f : 0.6f;
                        var shard = VfxArt.MeshObject("Shard", root, VfxArt.ShardMesh, VfxArt.IceMat,
                            new Vector3(w * ws, height * hs, w * ws), true, false);
                        if (i > 0)
                        {
                            float a = i * 150f + Random.Range(-30f, 30f);
                            shard.localPosition = Quaternion.Euler(0f, a, 0f) * Vector3.forward * w * 0.35f;
                            shard.localRotation = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(Random.Range(18f, 30f), 0f, 0f);
                        }
                    }
                    var l = AttachLight(root, 1.2f * P, 2.5f * S);
                    l.transform.localPosition = Vector3.up * height * 0.5f;
                    AddBlocker(root, new Vector3(w, height, w));
                    break;
                }
                case Kind.Energy:
                {
                    root = VfxArt.MeshObject("EnergyPillar", null, VfxArt.ShardMesh, material, new Vector3(w * 0.8f, height, w * 0.8f), true, false);
                    var stream = Embers(root, 25f * P, 0.07f * S);
                    var shape = stream.shape;
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.scale = new Vector3(w, height, w);
                    stream.transform.localPosition = Vector3.up * height * 0.5f;
                    var l = AttachLight(root, 1.5f * P, 3f * S);
                    l.transform.localPosition = Vector3.up * height * 0.6f;
                    break;
                }
                default:
                {
                    root = new GameObject("Column").transform;
                    Column(root, height, w);
                    break;
                }
            }
            root.rotation = kind == Kind.Stone || kind == Kind.Ice ? rot : Quaternion.identity;
            return root;
        }

        private static void AddBlocker(Transform root, Vector3 size)
        {
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.size = size;
            box.center = Vector3.up * size.y * 0.5f;
        }

        /// <summary>A rising particle column: fire, a water spout or a whirlwind.</summary>
        private void Column(Transform root, float height, float w)
        {
            Material mat = kind == Kind.Fire ? VfxArt.FlameMat : kind == Kind.Water ? VfxArt.DropletMat : VfxArt.StreakMat;
            var ps = VfxKit.NewSystem("Column", mat, root);
            ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            float life = kind == Kind.Water ? 0.7f : 0.55f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life * 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(height / life * 0.9f, height / life * 1.3f);
            main.startColor = kind == Kind.Fire
                ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.5f), new Color(1f, 0.4f, 0.1f))
                : kind == Kind.Water
                    ? new ParticleSystem.MinMaxGradient(VfxKit.Ldr(Color.Lerp(El.core, Color.white, 0.4f), 0.9f), GlowLdr)
                    : new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.97f, 1f, 0.8f), GlowLdr);
            main.startSize = kind == Kind.Fire
                ? new ParticleSystem.MinMaxCurve(w * 0.8f, w * 1.6f)
                : kind == Kind.Water ? new ParticleSystem.MinMaxCurve(0.05f, 0.14f) : new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.gravityModifier = kind == Kind.Water ? 0.6f : 0f;
            var em = ps.emission;
            em.rateOverTime = (kind == Kind.Fire ? 45f : 90f) * P;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = kind == Kind.Water ? 6f : 3f;
            shape.radius = w * 0.4f;
            if (kind == Kind.Wind)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(8f, 12f);
                vel.radial = new ParticleSystem.MinMaxCurve(0.4f);
                VfxKit.Stretch(ps, 0.04f, 1f);
            }
            if (kind == Kind.Water) VfxKit.Stretch(ps, 0.03f, 1f);
            VfxKit.FadeOut(ps);
            if (kind == Kind.Fire)
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.25f));
                VfxKit.AddNoise(ps, 0.5f, 1.2f);
            }
            ps.Play();

            if (kind == Kind.Fire)
                VfxArt.ChurnEmitter(root, 9f * P, new Vector2(0.45f, 0.8f), new Vector2(0f, 0.2f),
                    new Vector2(w * 1.6f, w * 2.8f), true, w * 0.35f);
            if (kind == Kind.Fire && VfxArt.Realistic)
                for (int i = 1; i < 3; i++)
                {
                    // Churn at mid and upper height too, so the column is torn all the way up.
                    var c = VfxArt.ChurnEmitter(root, 4f * P, new Vector2(0.4f, 0.8f), new Vector2(0f, 0.2f),
                        new Vector2(w * 1.2f, w * 2.4f), true, w * 0.4f);
                    if (c != null) c.transform.localPosition = Vector3.up * height * 0.3f * i;
                }

            if (kind == Kind.Fire || kind == Kind.Water)
            {
                // A dark smoke or bright mist plume on top.
                var plume = VfxKit.Emitter(root, VfxArt.SmokeMat, 6f * P, new Vector2(1.2f, 2.2f), new Vector2(0.4f, 1f),
                    new Vector2(w * 1.5f, w * 3f),
                    kind == Kind.Fire ? new Color(0.12f, 0.11f, 0.1f, 0.5f) : new Color(0.9f, 0.95f, 1f, 0.3f),
                    kind == Kind.Fire ? new Color(0.25f, 0.23f, 0.22f, 0.35f) : new Color(0.75f, 0.85f, 0.95f, 0.2f), false, w * 0.4f);
                plume.transform.localPosition = Vector3.up * height * 0.9f;
                var pm = plume.main;
                pm.gravityModifier = kind == Kind.Fire ? -0.05f : 0.02f;
            }
            // Realistic lights are doubled by AttachLight and a wall stacks five or more: keep the floor below white.
            float share = VfxArt.Realistic && kind == Kind.Fire ? 0.5f : 1f;
            var light = AttachLight(root, (kind == Kind.Fire ? 2.5f * P : 0.8f * P) * share, 3f * S);
            light.transform.localPosition = Vector3.up * height * 0.5f;
        }
    }
}
