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
            if (Holy)
            {
                yield return Film(center, fwd, dome);
                yield break;
            }
            if (Liquid)
            {
                yield return Pane(center, fwd, dome);
                yield break;
            }
            if (Inert)
            {
                yield return Shell(center, fwd, dome);
                yield break;
            }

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
            bool volt = Volt; // no rim, no motes: only arcs over a barely visible surface
            float latticeScale = volt ? 0.14f : fire ? 0.1f : real ? 0.4f : 1f;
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
            if (volt) em.rateOverTime = 0f;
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
            var light = AttachLight(root.transform, (volt ? 0.4f : 2f) * P, 4f * S);
            float hold = (T.duration > 0f ? T.duration : 3f) + 0.4f * P;
            if (volt)
            {
                var motes = sparkle.emission;
                motes.enabled = false;
                SurfaceArcs.Attach(root, shellScale * 0.5f, hold, GlowLdr, dome);
            }

            // Pop in + repel wave.
            if (!volt) FlashLight.Spawn(center, Glow, 4f * P, 6f, 0.25f);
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
                light.intensity = (volt ? 0.4f : 2f) * P * (0.8f + 0.2f * Mathf.Sin(t * 7f));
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

        /// <summary>Realistic light: a barely visible golden film with worn filigree, clear enough to see through.</summary>
        private IEnumerator Film(Vector3 center, Vector3 fwd, bool dome)
        {
            float r = T.radius * S;
            float hold = (T.duration > 0f ? T.duration : 3f) + 0.4f * P;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 half = dome ? new Vector3(r, r, r) : new Vector3(1.4f, 1.1f, 0.35f) * (r / 1.3f);
            HolyLights.Dim(1f);

            var mat = new Material(VfxArt.WardMat) { name = "HS_WardFilm" };
            mat.SetVector("_Tiling", dome ? new Vector4(6f, 2f, 0f, 0f) : new Vector4(1.6f, 1.3f, 0f, 0f));
            // x, y in -1..1 over the film.
            Vector3 At(float x, float y)
            {
                if (dome)
                {
                    float yaw = x * Mathf.PI, pitch = (y * 0.5f + 0.35f) * Mathf.PI * 0.65f;
                    return center + (fwd * Mathf.Cos(yaw) + right * Mathf.Sin(yaw)) * (r * Mathf.Cos(pitch)) + Vector3.up * (r * Mathf.Sin(pitch));
                }
                return center + right * (x * half.x) + Vector3.up * (y * half.y) + fwd * ((1f - x * x) * half.z - half.z * 0.5f);
            }
            WaterSurface.Spawn(transform, dome ? 48 : 30, dome ? 14 : 22, mat, hold + 0.6f,
                (float u, float v, float t, out Vector3 p, out Color c) =>
                {
                    float x = u * 2f - 1f, y = v * 2f - 1f;
                    float grow = EaseOutCubic(Mathf.Clamp01(t / 0.3f));
                    float edge = dome ? Mathf.Abs(y) : Mathf.Sqrt(x * x * x * x + y * y * y * y);
                    // Oval: the corners are drawn in.
                    float pull = dome ? 1f : Mathf.Min(1f, 1f / Mathf.Max(0.001f, edge));
                    p = At(x * pull * grow, y * pull * grow);
                    float shimmer = 0.85f + 0.3f * Mathf.PerlinNoise(x * 2f + t * 0.5f, y * 2f - t * 0.4f);
                    float rim = VfxArt.Smooth(0.55f, 0.95f, edge);
                    float fade = Mathf.Clamp01(t / 0.2f) * (1f - Mathf.Clamp01((t - hold) / 0.6f));
                    // Low: the film sits close to the eyes.
                    c = VfxArt.Gold((dome ? 0.13f : 0.15f) * (1f + rim * 1.1f) * shimmer * fade * VfxArt.ViewClear(p));
                });

            var motes = VfxArt.HolyGrainEmitter(transform, dome ? 30f : 22f, new Vector2(0.8f, 1.8f), Vector2.zero, new Vector2(0.008f, 0.02f), r, 0.03f);
            var shape = motes.shape;
            if (dome)
            {
                motes.transform.position = center + Vector3.down * 0.3f;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.rotation = new Vector3(90f, 0f, 0f);
                shape.radiusThickness = 0.05f;
            }
            else
            {
                motes.transform.SetPositionAndRotation(center, Quaternion.LookRotation(fwd));
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(half.x * 1.8f, half.y * 1.8f, 0.1f);
            }
            VfxArt.HolyMark(GroundPoint(center), Vector3.up, dome ? r * 1.15f : r, 0.16f, hold + 1f);
            VfxArt.HolyScript(GroundPoint(center), Vector3.up, (dome ? r : 1f) * 2.1f, hold + 0.6f);
            HolyLights.Flare(center + (dome ? Vector3.up * 0.8f : fwd * 0.3f), 1.4f * P, 5f * S, 0.25f, hold - 0.3f, 0.8f);

            Shockwave(GroundPoint(center) + Vector3.up * 0.05f, Vector3.up, Glow, 2f * S, 0.4f);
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

            for (float t = 0f; t < hold; t += Time.deltaTime)
            {
                if (dome) ForEachTarget(center, r * 1.1f, d => { Vector3 a = d.Center - center; a.y = 0f; d.Push(a.normalized * 8f * Time.deltaTime); });
                yield return null;
            }

            VfxKit.StopEmitting(motes);
            // It comes apart into grains.
            VfxArt.HolyGrains(center + fwd * (dome ? 0f : half.z), fwd, 60, new Vector2(0.2f, 1.2f), new Vector2(0.008f, 0.022f),
                new Vector2(0.6f, 1.4f), dome ? 180f : 50f, dome ? r : half.x * 0.7f, 0.3f);
            Sound(SfxKind.Chime, center, 0.5f, 1.4f);
            yield return new WaitForSeconds(0.7f);
            Destroy(mat);
        }

        /// <summary>Moves a burst's birthplace to the edge of its disc, so none of it starts before the eyes.</summary>
        private static void RimOnly(ParticleSystem ps)
        {
            if (ps == null) return;
            var shape = ps.shape;
            shape.radiusThickness = 0.1f;
        }

        /// <summary>Realistic stone / wind: rock fragments packed into a shield, or a spinning shell of air and dust.</summary>
        private IEnumerator Shell(Vector3 center, Vector3 fwd, bool dome)
        {
            bool terra = Terra;
            float r = T.radius * S;
            float hold = (T.duration > 0f ? T.duration : 3f) + 0.4f * P;
            var emitters = new System.Collections.Generic.List<ParticleSystem>();
            if (terra) StoneShell(center, fwd, dome, r, hold, emitters);
            else AirShell(center, fwd, dome, r, emitters);

            Shockwave(center, fwd, Glow, 2.4f * S, 0.4f);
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

            float next = 0f;
            for (float t = 0f; t < hold; t += Time.deltaTime)
            {
                if (dome) ForEachTarget(center, r * 1.1f, d => { Vector3 a = d.Center - center; a.y = 0f; d.Push(a.normalized * 8f * Time.deltaTime); });
                if (!terra && t >= next)
                {
                    next = t + 0.12f;
                    float a = Random.value * Mathf.PI * 2f;
                    Vector3 face = dome ? center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r : center + fwd * 0.2f;
                    Vector3 g = GroundPoint(face);
                    VfxArt.Litter(g + Vector3.up * 0.1f, Vector3.up, 7, new Vector2(2.5f, 5.5f), 25f, 0.25f);
                }
                yield return null;
            }

            foreach (var ps in emitters) VfxKit.StopEmitting(ps);
            Sound(SfxKind.Chime, center, 0.5f, 1.4f);
            if (terra)
                VfxArt.Dust(new Vector3(center.x, GroundPoint(center).y + 0.2f, center.z), Vector3.up, 8, new Vector2(0.2f, 0.8f),
                    new Vector2(0.4f, 0.9f), new Vector2(1f, 2f), 90f, r * 0.8f, 0.55f);
            else
            {
                Vector3 face = dome ? center : center + fwd * 0.1f;
                RimOnly(VfxArt.Wisps(face, fwd, Mathf.RoundToInt(26 * S), new Vector2(3f, 8f), new Vector2(0.1f, 0.35f), new Vector2(0.25f, 0.6f),
                    dome ? 180f : 65f, r * 1.1f, 0.4f, 2.6f, 1f));
                RimOnly(VfxArt.Air(face, fwd, 6, new Vector2(1f, 4f), new Vector2(0.6f, 1.2f), new Vector2(0.25f, 0.45f), 80f, r));
            }
            yield return new WaitForSeconds(0.6f);
        }

        private void StoneShell(Vector3 center, Vector3 fwd, bool dome, float r, float hold,
            System.Collections.Generic.List<ParticleSystem> emitters)
        {
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float floor = GroundPoint(center).y;
            void Stone(Vector3 at, float size)
            {
                if (VfxArt.ViewClear(at) < 0.65f) return; // the middle of the view stays open
                Vector3 from = new Vector3(at.x, floor, at.z) + Random.insideUnitSphere.Flat() * 0.4f;
                float delay = Random.value * 0.16f, phase = Random.value * 6f;
                EarthRock.Drive(t =>
                {
                    float u = Mathf.Clamp01((t - delay) / 0.24f);
                    Vector3 p = Vector3.Lerp(from, at, u * u);
                    return p + Vector3.up * (Mathf.Sin(t * 2.6f + phase) * 0.025f * u);
                }, size, hold * Random.Range(0.97f, 1.04f));
            }
            if (dome)
            {
                // Three courses round the caster, open above and sparse at eye height.
                for (int i = 0; i < 36; i++)
                {
                    int course = i % 3;
                    float a = (i * 10f + course * 7f + Random.Range(-4f, 4f)) * Mathf.Deg2Rad;
                    float y = course == 0 ? -0.7f : course == 1 ? -0.42f : -0.15f;
                    Vector3 at = center + (fwd * Mathf.Cos(a) + right * Mathf.Sin(a)) * r * (course == 2 ? 0.96f : 1.04f) +
                                 Vector3.up * (y + Random.Range(-0.1f, 0.1f));
                    Stone(at, Random.Range(0.13f, 0.24f) * (course == 2 ? 0.75f : 1f));
                }
            }
            else
            {
                var half = new Vector2(1.4f, 1.1f) * (r / 1.3f);
                int made = 0;
                for (int row = 0; row < 7; row++)
                for (int col = 0; col < 7 && made < 38; col++)
                {
                    float x = (col + (row % 2) * 0.5f - 3.2f) / 3.2f + Random.Range(-0.07f, 0.07f);
                    float y = (row - 3f) / 3f + Random.Range(-0.08f, 0.08f);
                    if (x * x + y * y > 1.15f || x * x + y * y < 0.3f) continue;
                    made++;
                    Vector3 at = center + right * x * half.x + Vector3.up * y * half.y + fwd * ((1f - x * x) * 0.3f - 0.15f);
                    // Gaps between the stones so the caster can still see through.
                    Stone(at, Random.Range(0.17f, 0.31f) * (r / 1.3f) * (1.15f - 0.3f * Mathf.Abs(y)));
                }
            }
            var grit = VfxArt.GritEmitter(transform, 45f, new Vector2(0.35f, 0.8f), new Vector2(0f, 0.2f), new Vector2(0.012f, 0.04f), 0.1f, 0.9f);
            var shape = grit.shape;
            if (dome)
            {
                grit.transform.position = center;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.rotation = new Vector3(90f, 0f, 0f);
                shape.radius = r;
                shape.radiusThickness = 0.1f;
            }
            else
            {
                grit.transform.SetPositionAndRotation(center, Quaternion.LookRotation(fwd));
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 1.3f * r / 1.3f;
                shape.radiusThickness = 0.15f;
            }
            emitters.Add(grit);
            VfxArt.RaisedRing(GroundPoint(center), dome ? r : 0.9f, dome ? 9 : 5, 0.3f * S, 0f, hold - 0.4f);
            VfxArt.Dust(new Vector3(center.x, floor + 0.2f, center.z), Vector3.up, 7, new Vector2(0.5f, 1.8f), new Vector2(0.4f, 0.9f),
                new Vector2(1.2f, 2.4f), 75f, dome ? r : 1f, 0.6f);
        }

        private void AirShell(Vector3 center, Vector3 fwd, bool dome, float r, System.Collections.Generic.List<ParticleSystem> emitters)
        {
            var root = new GameObject("AirShell").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(center, Quaternion.LookRotation(fwd));
            void Ring(ParticleSystem ps, float y, float radius, float spin)
            {
                if (ps == null) return;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = radius;
                shape.radiusThickness = 0.12f;
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                if (dome)
                {
                    ps.transform.localPosition = Vector3.up * y;
                    shape.rotation = new Vector3(90f, 0f, 0f);
                    vel.orbitalY = new ParticleSystem.MinMaxCurve(spin * 0.8f, spin);
                }
                else
                {
                    ps.transform.localScale = new Vector3(1.08f, 0.85f, 1f);
                    vel.orbitalZ = new ParticleSystem.MinMaxCurve(spin * 0.8f, spin);
                }
                emitters.Add(ps);
            }
            for (int i = 0; i < 3; i++)
            {
                float y = dome ? -0.6f + i * 0.45f : 0f;
                float radius = dome ? r * (i == 2 ? 0.92f : 1f) : r * (0.8f + 0.22f * i);
                float spin = (dome ? 5f : 6.5f) * (i == 1 ? 1.25f : 1f);
                Ring(VfxArt.WispEmitter(root, (dome ? 34f : 16f + 14f * i) * S, new Vector2(0.3f, 0.55f), Vector2.zero,
                    new Vector2(0.08f, 0.24f) * S, 0.1f, dome ? 0.45f : 0.6f, 2.8f, 0.25f, true), y, radius, spin);
                Ring(VfxArt.AirEmitter(root, (dome ? 16f : 7f + 6f * i) * S, new Vector2(0.25f, 0.45f), Vector2.zero,
                    new Vector2(0.4f, 0.75f) * S, 0.1f, 1f, true), y, radius, spin * 0.7f);
            }
            VfxArt.DustRing(GroundPoint(center), Vector3.up, r * 1.4f, true);
            DriftingMist.Disturb(center, r * 3f, 4f, 1f);
        }

        /// <summary>
        /// Realistic water / ice: a thin running film, or a pane of cracked ice with a broken rim,
        /// curved around the caster.
        /// </summary>
        private IEnumerator Pane(Vector3 center, Vector3 fwd, bool dome)
        {
            bool aqua = Aqua;
            float r = T.radius * S;
            float hold = (T.duration > 0f ? T.duration : 3f) + 0.4f * P;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 half = dome ? new Vector3(r, r, r) : new Vector3(1.4f, 1.1f, 0.35f) * (r / 1.3f);
            float seed = Random.value * 10f;
            // x, y in -1..1 over the pane.
            Vector3 At(float x, float y)
            {
                if (dome)
                {
                    float yaw = x * Mathf.PI, pitch = (y * 0.5f + 0.35f) * Mathf.PI * 0.65f;
                    return center + (fwd * Mathf.Cos(yaw) + right * Mathf.Sin(yaw)) * (r * Mathf.Cos(pitch)) + Vector3.up * (r * Mathf.Sin(pitch));
                }
                return center + right * (x * half.x) + Vector3.up * (y * half.y) + fwd * ((1f - x * x) * half.z - half.z * 0.5f);
            }

            var mat = aqua ? VfxArt.WaterFilmMat : new Material(VfxArt.IceBodyMat) { name = "HS_IcePane" };
            if (!aqua)
            {
                mat.SetFloat("_Opacity", 0.55f);
                mat.SetFloat("_Frost", 0.4f);
                mat.SetFloat("_Scale", 3.5f);
            }
            var pane = WaterSurface.Spawn(transform, dome ? 48 : 30, dome ? 14 : 22, mat, hold + 0.25f,
                (float u, float v, float t, out Vector3 p, out Color c) =>
                {
                    float x = u * 2f - 1f, y = v * 2f - 1f;
                    float grow = EaseOutBack(Mathf.Clamp01(t / 0.25f));
                    float burst = Mathf.Clamp01((t - hold) / 0.25f);
                    float edge = dome ? Mathf.Abs(y) : Mathf.Sqrt(x * x * x * x + y * y * y * y);
                    float ragged = Mathf.PerlinNoise(x * 4f + seed, y * 4f);
                    // Oval pane: the corners are drawn in.
                    float pull = dome ? 1f : Mathf.Min(1f, (0.95f + ragged * 0.14f) / Mathf.Max(0.001f, edge));
                    p = At(x * pull * grow, y * pull * grow);
                    float wave = aqua
                        ? Mathf.Sin((x * 3f + y * 9f) - t * 8f) * 0.012f + (Mathf.PerlinNoise(x * 3f + seed, y * 3f + t * 2.4f) - 0.5f) * 0.09f
                        : (Mathf.PerlinNoise(x * 7f + seed, y * 7f) - 0.5f) * 0.1f;
                    p += (p - center).normalized * (wave + burst * 0.5f);
                    float rim = dome ? VfxArt.Smooth(0.7f, 1f, edge) : VfxArt.Smooth(0.75f, 1.02f, edge);
                    float clear = VfxArt.ViewClear(p);
                    c = aqua ? VfxArt.Wet(rim * ragged * 1.1f * clear, (1f - burst) * clear) : new Color(1f, 1f, 1f, (1f - burst) * clear);
                });
            var effects = new System.Collections.Generic.List<ParticleSystem>();
            if (aqua)
            {
                // Water running off the lower rim and beads thrown from the upper.
                for (int i = 0; i < 2; i++)
                {
                    var ps = VfxArt.DropEmitter(transform, i == 0 ? 45f : 30f, new Vector2(0.35f, 0.7f), new Vector2(0f, 0.15f),
                        new Vector2(0.012f, 0.04f), 0.55f, 0.05f, 0.9f, 0.06f);
                    ps.transform.SetPositionAndRotation(At(0f, i == 0 ? -0.82f : 0.92f), Quaternion.LookRotation(fwd));
                    var shape = ps.shape;
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.scale = new Vector3(half.x * 1.5f, 0.05f, 0.1f);
                    effects.Add(ps);
                }
                RimOnly(VfxArt.Drops(center + fwd * half.z, fwd, Mathf.RoundToInt(30 * S), new Vector2(1f, 3f), new Vector2(0.02f, 0.07f),
                    new Vector2(0.3f, 0.7f), 60f, half.x * 0.95f, 0.6f, 0.02f));
            }
            else
            {
                // Broken shards crowding the rim, thickest at the foot.
                int count = dome ? 46 : 30;
                for (int i = 0; i < count; i++)
                {
                    // Heaped in uneven clumps with gaps, not set at even steps round the rim.
                    float spot = (i / 4) / (float)(count / 4 + 1) + Random.Range(-0.05f, 0.05f);
                    float a = spot * Mathf.PI * 2f;
                    float x = dome ? spot * 2f - 1f : Mathf.Cos(a) * Random.Range(0.8f, 0.98f);
                    float y = dome ? -0.7f + Random.Range(-0.12f, 0.22f) : Mathf.Sin(a) * Random.Range(0.8f, 0.98f);
                    Vector3 p = At(x, y);
                    Vector3 along = dome ? Vector3.up : (right * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)).normalized;
                    float h = Random.Range(0.14f, 0.45f) * S * (y < -0.3f ? 1.4f : 1f);
                    var spike = IceSpike.Erupt(p - along * h * 0.3f, (along + Random.insideUnitSphere * 0.45f).normalized, h,
                        h * Random.Range(0.3f, 0.5f), hold, Random.value * 0.12f);
                    spike.transform.SetParent(transform, true);
                }
                var cold = VfxArt.VapourEmitter(transform, 9f, 0.7f, 0.1f, 0.22f, 0.05f);
                cold.transform.SetPositionAndRotation(At(0f, -0.6f), Quaternion.LookRotation(fwd));
                var shape = cold.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(half.x * 1.6f, 0.1f, 0.2f);
                effects.Add(cold);
            }

            Shockwave(center, fwd, Glow, 2f * S, 0.4f);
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

            for (float t = 0f; t < hold; t += Time.deltaTime)
            {
                if (dome) ForEachTarget(center, r * 1.1f, d => { Vector3 a = d.Center - center; a.y = 0f; d.Push(a.normalized * 8f * Time.deltaTime); });
                yield return null;
            }

            foreach (var ps in effects) VfxKit.StopEmitting(ps);
            Sound(SfxKind.Chime, center, 0.5f, 1.4f);
            Vector3 face = center + fwd * half.z;
            if (aqua)
                RimOnly(VfxArt.Drops(face, fwd, Mathf.RoundToInt(80 * S), new Vector2(0.5f, 3.5f), new Vector2(0.02f, 0.09f), new Vector2(0.4f, 1f),
                    80f, half.x * 0.95f, 0.6f, 0.02f, 1.3f));
            else
            {
                // It breaks at the rim: nothing is thrown into the middle of the view.
                for (int i = 0; i < 8; i++)
                {
                    float a = (i + Random.value * 0.6f) * Mathf.PI * 0.25f;
                    Vector3 at = dome ? At(i / 4f - 1f, -0.7f) : At(Mathf.Cos(a) * 0.9f, Mathf.Sin(a) * 0.9f);
                    VfxArt.IceChips(at, fwd, Mathf.RoundToInt(5 * S), new Vector2(0.5f, 2f), new Vector2(0.04f, 0.14f), 80f, 0.15f);
                }
                VfxArt.Vapour(At(0f, -0.75f), 6, half.x * 0.6f, new Vector2(0.5f, 1.1f), new Vector2(0.1f, 0.5f), 0.22f, 0.05f);
            }
            yield return new WaitForSeconds(0.6f);
            if (!aqua) Destroy(mat);
        }
    }
}
