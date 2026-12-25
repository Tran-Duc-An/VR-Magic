using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Bolt, Orb, Arrow, Shot, Greatbow, Tether. One template:
    ///  technique → count, spread, interval, speed, size, homing, pierce, gravity, pull (hook)
    ///  element   → speed ×, extra homing (light), drop (water/earth), pierce (wind), explode (fire),
    ///              chain (lightning), solid rock look (earth)
    /// </summary>
    public class ProjectileEffect : SpellEffect
    {
        private int alive;

        protected override IEnumerator Run()
        {
            Vector3 dir = Spec.Direction.sqrMagnitude > 1e-4f ? Spec.Direction.normalized : Caster.BodyForward;
            int count = Mathf.Max(1, T.count + (Spec.Tier == 2 && T.count > 1 ? 2 : 0));
            ReleaseBurst(Spec.Origin + dir * 0.2f, dir);
            if (T.delay > 0f) yield return new WaitForSeconds(T.delay);

            for (int i = 0; i < count; i++)
            {
                float spread = count > 1 && T.interval <= 0f
                    ? Mathf.Lerp(-T.spreadDeg, T.spreadDeg, i / (float)(count - 1))
                    : Random.Range(-T.spreadDeg, T.spreadDeg) * 0.3f;
                Vector3 d = Quaternion.AngleAxis(spread, Vector3.up) * dir;
                alive++;
                StartCoroutine(Fly(Spec.Origin + d * 0.2f, d, i));
                if (T.interval > 0f && i < count - 1)
                {
                    yield return new WaitForSeconds(T.interval);
                    Sound(SfxKind.Whoosh, Spec.Origin, 0.4f, 1.6f);
                }
            }
            while (alive > 0) yield return null;
            yield return new WaitForSeconds(0.9f);
        }

        private IEnumerator Fly(Vector3 pos, Vector3 dir, int index)
        {
            var orb = new GameObject("Projectile");
            orb.transform.SetParent(transform, false);
            orb.transform.position = pos;

            float size = 0.28f * S * T.size;
            var env = Env;
            bool realFire = VfxArt.Realistic && (env & EnvFlags.Heat) != 0;
            bool volt = Volt;
            bool liquid = Liquid;
            GameObject body = null; // realistic water / ice: hidden the moment it lands
            bool holy = Holy;
            if (holy) body = SpearOfLight(orb.transform, size, T.size);
            else if (volt) ArcWake.Attach(orb, size * 0.8f, 0.014f * Mathf.Sqrt(S * T.size), GlowLdr);
            else if (liquid) body = Aqua ? WaterBody(orb.transform, size) : IceBody(orb.transform, size);
            else if (Terra) body = BoulderBody(orb.transform, size);
            else if (Gale) AirBody(orb.transform, size);
            else if (Tr.Solid || (env & EnvFlags.Solid) != 0)
            {
                // A tumbling boulder; glowing from inside if it also carries heat/lightning/light.
                Material mat = (env & (EnvFlags.Heat | EnvFlags.Shock | EnvFlags.Radiant)) != 0 ? VfxArt.HotRock(Glow * 0.2f) : VfxArt.RockMat;
                var rock = VfxArt.MeshObject("Rock", orb.transform, VfxArt.RockMesh(index + Random.Range(0, 4)), mat,
                    new Vector3(1.5f, 1.25f, 1.35f) * size);
                rock.localRotation = Random.rotation;
                rock.gameObject.AddComponent<Spinner>();
                if (mat != VfxArt.RockMat) rock.gameObject.AddComponent<DestroyMaterialOnDestroy>().Material = mat;
            }
            else if ((env & EnvFlags.Cold) != 0)
            {
                // An ice lance that points where it flies.
                var shard = VfxArt.MeshObject("IceShard", orb.transform, VfxArt.ShardMesh, VfxArt.IceMat,
                    new Vector3(0.7f, 3.2f, 0.7f) * size, false, false);
                shard.gameObject.AddComponent<FaceTravel>();
                VfxKit.Emitter(orb.transform, VfxKit.Hot, 40f, new Vector2(0.1f, 0.18f), Vector2.zero,
                    new Vector2(size * 0.5f, size * 0.8f), Color.white, CoreLdr, true, 0.02f);
            }
            else if (realFire) VfxArt.FireCore(orb.transform, size, CoreLdr, GlowLdr);
            else
            {
                VfxKit.Emitter(orb.transform, VfxKit.Hot, 70f, new Vector2(0.12f, 0.2f), Vector2.zero,
                    new Vector2(size * 0.8f, size * 1.1f), CoreLdr, Color.white, true, 0.02f);
            }
            if (realFire)
            {
                var tongues = VfxKit.Emitter(orb.transform, VfxArt.FlameMat, 30f * P, new Vector2(0.12f, 0.3f), new Vector2(0.1f, 0.7f),
                    new Vector2(size * 0.8f, size * 1.5f), new Color(1f, 0.85f, 0.65f, 0.8f), new Color(1f, 0.55f, 0.3f, 0.7f), false, size * 0.25f);
                VfxKit.AddNoise(tongues, 0.6f, 1.5f);
                var tm = tongues.main;
                tm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); // torn off the ball, any way up
                // The ball itself: a boiling crust of soot split by bright cracks.
                VfxArt.ChurnEmitter(orb.transform, 34f, new Vector2(0.16f, 0.3f), Vector2.zero,
                    new Vector2(size * 3.2f, size * 4.4f), true, size * 0.15f);
                VfxArt.ChurnEmitter(orb.transform, 16f * P, new Vector2(0.25f, 0.5f), new Vector2(0.1f, 0.4f),
                    new Vector2(size * 2f, size * 3.4f), false, size * 0.25f);
                var soot = VfxKit.Emitter(orb.transform, VfxArt.SmokeMat, 34f, new Vector2(1f, 2.2f), new Vector2(0.05f, 0.3f),
                    new Vector2(size * 2.2f, size * 4f), new Color(0.24f, 0.16f, 0.13f, 0.75f), new Color(0.12f, 0.09f, 0.085f, 0.6f), false, size * 0.4f);
                var sootMain = soot.main;
                sootMain.gravityModifier = -0.05f;
                VfxArt.Behind(soot);
                VfxArt.HazeEmitter(orb.transform, size * 3f, 14f);
            }
            else if ((env & EnvFlags.Heat) != 0)
            {
                // Licking flames and a dark smoke trail.
                bool rf = VfxArt.HasRealFire; // rendered sheet needs longer life and bigger quads to read
                var flames = VfxKit.Emitter(orb.transform, VfxArt.FlameMat, (rf ? 22f : 60f) * P, rf ? new Vector2(0.45f, 0.75f) : new Vector2(0.18f, 0.32f), new Vector2(0.2f, 0.8f),
                    rf ? new Vector2(size * 3f, size * 4.5f) : new Vector2(size * 1.4f, size * 2.4f), rf ? Color.white : new Color(1f, 0.85f, 0.5f), rf ? new Color(1f, 0.85f, 0.65f) : new Color(1f, 0.4f, 0.1f), false, size * 0.4f);
                VfxKit.AddNoise(flames, 0.6f, 1.5f);
                var smoke = VfxKit.Emitter(orb.transform, VfxArt.SmokeMat, 18f, new Vector2(0.6f, 1.1f), new Vector2(0.1f, 0.4f),
                    new Vector2(size * 2f, size * 3.5f), new Color(0.12f, 0.11f, 0.1f, 0.45f), new Color(0.3f, 0.28f, 0.26f, 0.3f), false, size * 0.5f);
                var sm = smoke.main;
                sm.gravityModifier = -0.04f;
            }
            if ((env & EnvFlags.Wet) != 0 && !liquid)
            {
                var drops = VfxKit.Emitter(orb.transform, VfxArt.DropletMat, 50f, new Vector2(0.3f, 0.6f), new Vector2(0.3f, 1.2f),
                    new Vector2(0.03f, 0.07f), VfxKit.Ldr(Color.Lerp(El.core, Color.white, 0.5f), 0.9f), GlowLdr, false, size * 0.6f);
                var dm = drops.main;
                dm.gravityModifier = 1f;
            }
            if ((env & EnvFlags.Shock) != 0 && !volt) orb.AddComponent<ArcFlicker>().Init(GlowLdr, size * 2.5f);
            orb.AddComponent<ScaleIn>();
            if (!realFire && !volt && !liquid && !Inert && !holy)
                VfxKit.Emitter(orb.transform, VfxKit.Soft, 30f, new Vector2(0.15f, 0.25f), Vector2.zero,
                    new Vector2(size * 2.5f, size * 3.5f), GlowLdr, AccentLdr, true, 0.02f);
            if (!holy) Embers(orb.transform, 50f * P * T.size, 0.08f * S * T.size);
            Trail(orb, size * 1.6f, T.pull ? 0.6f : 0.22f, GlowLdr, AccentLdr);
            bool gale = Gale;
            float nextWake = 0f;
            if (Spec.Accent != null)
            {
                var accentGo = new GameObject("AccentTrail");
                accentGo.transform.SetParent(orb.transform, false);
                Trail(accentGo, size * 0.9f, 0.3f, AccentLdr, CoreLdr);
                accentGo.AddComponent<Orbiter>().Init(0.18f * S, 22f);
            }
            var light = AttachLight(orb.transform, 2.5f * P, 4f * S);
            float lightPeak = light.intensity;
            ProceduralAudio.StartLoop(SfxKind.Travel, orb.transform, 0.8f, 1f, El); // fades out with the orb

            float speed = (T.speed + 3f * P) * Tr.SpeedMul;
            float gravity = T.gravity + Tr.Gravity;
            float homing = Mathf.Max(T.homing, Tr.Homing);
            bool pierce = T.pierce || Tr.Pierce;
            Vector3 vel = dir * speed;
            if (gravity > 0f) vel += Vector3.up * gravity * 0.18f; // lob a little so it arcs onto targets
            float radius = 0.22f * S * T.size;
            float travelled = 0f;
            bool hitSomething = false;
            RaycastHit info = default;
            var pierced = new HashSet<IDamageable>();
            IDamageable homingTarget = homing > 0f ? FindTarget(pos, dir) : null;
            float damage = T.damage * P;

            while (travelled < T.range)
            {
                float dt = Time.deltaTime;
                if (homingTarget != null && (homingTarget as Object) != null)
                {
                    Vector3 want = (homingTarget.Center - pos).normalized * vel.magnitude;
                    vel = Vector3.RotateTowards(vel, want, homing * 6f * dt, 0f);
                }
                vel += Vector3.down * gravity * dt;
                Vector3 step = vel * dt;
                if (step.sqrMagnitude > 0f && Physics.SphereCast(pos, radius, step.normalized, out info, step.magnitude,
                        Caster.HitMask, QueryTriggerInteraction.Ignore))
                {
                    var d = info.collider.GetComponentInParent<IDamageable>();
                    if (pierce && d != null)
                    {
                        if (pierced.Add(d))
                        {
                            HitTarget(d, damage * 0.8f, vel.normalized * (T.knockback + P));
                            Sparks(info.point, -vel, Mathf.RoundToInt(20 * P), 5f);
                            Sound(SfxKind.Thump, info.point, 0.5f, 1.4f);
                            Caster.Hitstop(0.03f);
                        }
                        pos += step; // fly on through
                        travelled += step.magnitude;
                        orb.transform.position = pos;
                        yield return null;
                        continue;
                    }
                    pos = info.point;
                    hitSomething = true;
                    if (T.pull && d != null) { yield return Hook(orb, d, light); alive--; yield break; }
                    break;
                }
                pos += step;
                travelled += step.magnitude;
                Vector3 jitter = El.jitter > 0f ? Random.insideUnitSphere * (El.jitter * 0.12f) : Vector3.zero;
                orb.transform.position = pos + jitter;
                if (step.sqrMagnitude > 0f) orb.transform.rotation = Quaternion.LookRotation(step);
                light.intensity = lightPeak * (0.85f + 0.3f * Random.value * El.jitter + 0.15f * Mathf.Sin(Time.time * 30f));
                if (pos.y < -0.5f) break;
                if (gale && travelled >= nextWake)
                {
                    // The pocket drags the floor's dust and litter up behind it.
                    nextWake = travelled + 1.4f;
                    if (WorldFx.FindGround(pos, 2.5f, out var under, out _))
                    {
                        VfxArt.BlownDust(under, dir, 2, 4f, 0.55f * S, 0.3f, 30f);
                        VfxArt.Litter(under + Vector3.up * 0.1f, dir + Vector3.up * 0.9f, 7, new Vector2(1.5f, 5f), 35f, 0.35f);
                        DriftingMist.Disturb(under, 1.5f, 2f, 1f);
                    }
                }
                yield return null;
            }

            Vector3 normal = hitSomething ? info.normal : -vel.normalized;
            float weight = (hitSomething ? 1f : 0.6f) * Mathf.Lerp(0.6f, 1.2f, Mathf.InverseLerp(0.5f, 2f, T.size));
            Impact(pos, normal, T.radius * S, damage, T.knockback + 1.5f * P, weight);

            VfxKit.StopEmitting(orb.transform);
            if (volt) Destroy(orb.GetComponent<ArcWake>());
            if (body != null) body.SetActive(false);
            foreach (Transform c in orb.transform) if (c.GetComponent<MeshRenderer>() != null) c.gameObject.SetActive(false);
            light.enabled = false;
            alive--;
        }

        /// <summary>A small dense spear of light with a trailing veil of grains.</summary>
        private GameObject SpearOfLight(Transform orb, float size, float mass)
        {
            var body = new GameObject("Spear");
            body.transform.SetParent(orb, false);
            // Nested spindles along the flight: soft outside, dense at the heart.
            VfxArt.HolySpindle(body.transform, size * 0.45f, size * 8f, 0.45f, VfxArt.HolyGold);
            VfxArt.HolySpindle(body.transform, size * 0.22f, size * 4.5f, 0.9f, VfxArt.HolyPale);
            VfxArt.HolySpindle(body.transform, size * 0.1f, size * 2.6f, 1f, Color.white);
            // The veil: grains dropped by distance, so a fast flight leaves no gaps.
            var veil = VfxArt.HolyGrainEmitter(orb, 0f, new Vector2(0.45f, 1.3f), new Vector2(0f, 0.35f),
                new Vector2(0.03f, 0.075f) * Mathf.Sqrt(S), size * 0.65f, 0.14f);
            var em = veil.emission;
            em.rateOverDistance = 24f * Mathf.Sqrt(P * mass);
            VfxArt.HolyGrainEmitter(orb, 45f * mass, new Vector2(0.15f, 0.35f), new Vector2(0f, 0.2f), new Vector2(0.01f, 0.022f),
                size * 0.6f, 0f);
            var haze = VfxArt.HolyHazeEmitter(orb, 3f, new Vector2(0.3f, 0.7f), new Vector2(0f, 0.15f), new Vector2(size * 1.2f, size * 2.4f),
                size * 0.2f, 0.17f);
            var he = haze.emission;
            he.rateOverDistance = 2.2f;
            return body;
        }

        /// <summary>A tumbling broken boulder with pieces coming off it, shedding grit and dust.</summary>
        private GameObject BoulderBody(Transform orb, float size)
        {
            var body = new GameObject("Boulder");
            body.transform.SetParent(orb, false);
            body.AddComponent<Spinner>().SetSpeed(260f);
            for (int i = 0; i < 5; i++)
            {
                float k = i == 0 ? 1f : Random.Range(0.3f, 0.55f);
                var rock = VfxArt.MeshObject("Rock", body.transform, VfxArt.BigRock(out _, out _), VfxArt.StoneMat,
                    new Vector3(1.6f, 1.25f, 1.4f) * size * k);
                rock.localRotation = Random.rotation;
                if (i > 0) rock.localPosition = Random.onUnitSphere * size * 0.7f;
            }
            VfxArt.GritEmitter(orb, 130f, new Vector2(0.3f, 0.75f), new Vector2(0.2f, 1.4f), new Vector2(size * 0.07f, size * 0.28f),
                size * 0.6f, 1f);
            VfxArt.DustEmitter(orb, 30f, new Vector2(0.7f, 1.6f), new Vector2(0.1f, 0.5f), new Vector2(size * 1.2f, size * 2.6f), size * 0.4f, 0.55f);
            return body;
        }

        /// <summary>A compressed pocket of air: bent light, threads whipping round it, dust left behind.</summary>
        private void AirBody(Transform orb, float size)
        {
            VfxArt.AirEmitter(orb, 70f, new Vector2(0.1f, 0.18f), Vector2.zero, new Vector2(size * 2.2f, size * 3.2f), size * 0.15f, 1f, true);
            VfxArt.AirEmitter(orb, 30f, new Vector2(0.2f, 0.45f), new Vector2(0f, 0.4f), new Vector2(size * 1.2f, size * 2.6f), size * 0.5f, 0.8f);
            var shell = VfxArt.WispEmitter(orb, 130f, new Vector2(0.14f, 0.24f), Vector2.zero, new Vector2(size * 0.55f, size * 1.2f),
                size * 1.1f, 0.7f, 2f, 0f, true);
            var shape = shell.shape;
            shape.radiusThickness = 0.1f;
            var vel = shell.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(11f, 16f);
            VfxArt.DustEmitter(orb, 34f, new Vector2(0.45f, 1.1f), new Vector2(0.2f, 0.9f), new Vector2(size * 1f, size * 2.4f), size * 0.5f, 0.35f);
            VfxArt.WispEmitter(orb, 80f, new Vector2(0.3f, 0.7f), new Vector2(0.3f, 1.2f), new Vector2(size * 0.8f, size * 1.9f), size * 0.7f,
                0.6f, 2.4f, 1.6f);
        }

        /// <summary>A tumbling lump of water that sheds drops and a little mist.</summary>
        private GameObject WaterBody(Transform orb, float size)
        {
            var body = new GameObject("WaterLump");
            body.transform.SetParent(orb, false);
            for (int i = 0; i < 3; i++)
            {
                float k = i == 0 ? 1f : 0.5f;
                var lump = VfxArt.MeshObject("Lump", body.transform, VfxArt.BlobMesh, VfxArt.WaterLumpMat,
                    new Vector3(1.35f, 1.1f, 1.7f) * size * k, false, false);
                if (i > 0) lump.localPosition = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.4f, 0.4f), -0.7f * i) * size;
                lump.gameObject.AddComponent<Spinner>();
            }
            // Water torn off the lump: thrown a little, then left behind to fall.
            VfxArt.DropEmitter(orb, 110f, new Vector2(0.25f, 0.6f), new Vector2(0.2f, 1f), new Vector2(size * 0.12f, size * 0.38f),
                0.4f, size * 0.55f, 1f);
            VfxArt.DropEmitter(orb, 40f, new Vector2(0.1f, 0.2f), new Vector2(0f, 0.3f), new Vector2(size * 0.45f, size * 0.8f),
                0.25f, size * 0.4f, 0.3f);
            VfxArt.SprayEmitter(orb, 22f, new Vector2(0.25f, 0.55f), new Vector2(0f, 0.4f), new Vector2(size * 1.1f, size * 2f),
                size * 0.3f, 0.5f, 0.5f);
            return body;
        }

        /// <summary>A broken lance of ice with smaller splinters, trailing cold vapour and grains.</summary>
        private GameObject IceBody(Transform orb, float size)
        {
            var body = new GameObject("IceLance");
            body.transform.SetParent(orb, false);
            body.AddComponent<FaceTravel>();
            for (int i = 0; i < 4; i++)
            {
                float k = i == 0 ? 1f : Random.Range(0.35f, 0.55f);
                var piece = VfxArt.MeshObject("Ice", body.transform, VfxArt.IceSpikeMesh(i), VfxArt.IceBodyMat,
                    new Vector3(1.4f, 4.6f, 1.4f) * size * k, false, false);
                if (i == 0) continue;
                piece.localPosition = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-1.4f, -0.4f), Random.Range(-0.5f, 0.5f)) * size;
                piece.localRotation = Quaternion.Euler(Random.Range(-18f, 18f), Random.Range(0f, 360f), Random.Range(-18f, 18f));
            }
            // The broken butt of the lance.
            var tail = VfxArt.MeshObject("Butt", body.transform, VfxArt.IceSpikeMesh(4), VfxArt.IceBodyMat,
                new Vector3(1f, 1.2f, 1f) * size, false, false);
            tail.localPosition = Vector3.down * size * 2.2f;
            tail.localRotation = Quaternion.Euler(180f, 0f, 0f);
            VfxArt.VapourEmitter(orb, 28f, size * 1.6f, size * 0.3f, 0.3f, 0.04f);
            VfxArt.DropEmitter(orb, 60f, new Vector2(0.2f, 0.5f), new Vector2(0.2f, 0.9f), new Vector2(0.012f, 0.03f), 0.95f,
                size * 0.5f, 0.6f);
            return body;
        }

        /// <summary>Tether: latch onto the target and yank it toward the player.</summary>
        private IEnumerator Hook(GameObject orb, IDamageable d, Light light)
        {
            HitTarget(d, T.damage * P * 0.6f, Vector3.zero);
            Sparks(d.Center, Vector3.up, 25, 4f);
            Sound(SfxKind.Zap, d.Center, 0.7f, 0.8f);
            Caster.Hitstop(0.05f);
            LineRenderer line = null;
            LightningBolt tether = null;
            if (Volt)
            {
                if (orb.TryGetComponent<ArcWake>(out var wake)) Destroy(wake);
                var spec = BoltSpec.Default(GlowLdr);
                spec.Width = 0.024f * Mathf.Sqrt(S);
                spec.Branches = 4;
                spec.Seek = 1.6f;
                spec.ThinStart = true;
                spec.MaxKink = 0.28f;
                spec.Owner = orb.transform;
                spec.Light = 3f * P;
                spec.LightRange = 5f;
                tether = LightningBolt.Hold(Ahead(d.Center), d.Center, spec);
            }
            else if (Holy)
            {
                // A thin ray from the hand instead of a drawn line.
                VfxArt.HolyShaft(transform, t => (Spec.Origin, d.Center), 0.02f, 0.12f * S, 0.7f, 0.15f, 0.3f, 0.35f, VfxArt.RayMat);
            }
            else
            {
                line = orb.AddComponent<LineRenderer>();
                line.sharedMaterial = VfxKit.BeamMat;
                line.widthMultiplier = 0.08f * S;
                line.startColor = CoreLdr;
                line.endColor = GlowLdr;
                line.positionCount = 2;
            }
            Vector3 toPlayer = Caster.Head.position - d.Center;
            toPlayer.y = 0f;
            d.Push(toPlayer.normalized * (6f + 2f * P) + Vector3.up * 2f);
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                orb.transform.position = d.Center;
                if (tether != null) tether.SetEnds(Ahead(d.Center), d.Center);
                else if (line != null)
                {
                    line.SetPosition(0, Spec.Origin);
                    line.SetPosition(1, d.Center);
                    line.widthMultiplier = 0.08f * S * (1f - t / 0.45f);
                }
                yield return null;
            }
            if (tether != null) tether.Release();
            Impact(d.Center, Vector3.up, 0.8f * S, T.damage * P * 0.4f, 0f, 0.6f);
            VfxKit.StopEmitting(orb.transform);
            if (line != null) line.enabled = false;
            light.enabled = false;
        }

        /// <summary>A little out from the hand: so close to the eyes, every kink of a channel is magnified
        /// into a long ruled line.</summary>
        private Vector3 Ahead(Vector3 to) => Vector3.MoveTowards(Spec.Origin, to, 0.7f);

        private IDamageable FindTarget(Vector3 from, Vector3 dir)
        {
            IDamageable best = null;
            float bestScore = float.MaxValue;
            foreach (var t in AimTargets.All)
            {
                if (!t.Alive || !(t is IDamageable d)) continue;
                Vector3 to = t.Center - from;
                float ang = Vector3.Angle(dir, to);
                if (ang > 40f || to.magnitude > T.range) continue;
                float score = ang + to.magnitude * 0.5f;
                if (score < bestScore) { bestScore = score; best = d; }
            }
            return best;
        }
    }

    /// <summary>Spins a child around its parent's local Z (secondary-element trail).</summary>
    public class Orbiter : MonoBehaviour
    {
        private float radius, speed, angle;

        public void Init(float radius, float speed)
        {
            this.radius = radius;
            this.speed = speed;
        }

        private void Update()
        {
            angle += speed * Time.deltaTime;
            transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
        }
    }

    /// <summary>Tumbling rock.</summary>
    /// <summary>Points the object's +Y along the direction its parent moves.</summary>
    public class FaceTravel : MonoBehaviour
    {
        private Vector3 last;
        private void Start() => last = transform.position;
        private void LateUpdate()
        {
            Vector3 d = transform.position - last;
            last = transform.position;
            if (d.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        }
    }

    /// <summary>Grows from nothing in a few frames (spell bodies appear, never pop in).</summary>
    public class ScaleIn : MonoBehaviour
    {
        public float Duration = 0.09f;
        private float t;
        private void Awake() => transform.localScale = Vector3.one * 0.05f;
        private void Update()
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / Duration);
            transform.localScale = Vector3.one * Mathf.Lerp(0.05f, 1f, 1f - (1f - u) * (1f - u));
            if (u >= 1f) Destroy(this);
        }
    }

    /// <summary>Tiny lightning arcs crawling around a charged object.</summary>
    public class ArcFlicker : MonoBehaviour
    {
        private Color color;
        private float radius, next;
        public void Init(Color c, float r) { color = c; radius = r; }
        private void Update()
        {
            if (Time.time < next) return;
            next = Time.time + Random.Range(0.04f, 0.1f);
            Vector3 p = transform.position;
            LightningArc.Spawn(p + Random.insideUnitSphere * radius * 0.3f, p + Random.onUnitSphere * radius, color, 0.06f);
        }
    }

    /// <summary>Destroys a per-instance material with its owner.</summary>
    public class DestroyMaterialOnDestroy : MonoBehaviour
    {
        public Material Material;
        private void OnDestroy() { if (Material != null) Destroy(Material); }
    }

    public class Spinner : MonoBehaviour
    {
        private Vector3 axis;
        private void Awake() => axis = Random.onUnitSphere * 540f;
        public void SetSpeed(float degrees) => axis = axis.normalized * degrees;
        private void Update() => transform.Rotate(axis * Time.deltaTime, Space.Self);
    }
}
