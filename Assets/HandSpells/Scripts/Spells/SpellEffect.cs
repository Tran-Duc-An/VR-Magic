using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Base for all technique effects. Every effect follows the same beats:
    ///   Anticipation (seal charge, handled by ChargeVisualizer) → Release → Travel → Impact → Aftermath.
    /// The helpers here give each beat a consistent look; effects only decide WHERE and WHEN.
    /// Power (stroke strength × hand count) scales size, particle count, light and sound.
    ///
    /// Element behavior lives ONLY in the hit pipeline and a few trait reads (gravity, homing,
    /// solid...): <see cref="Damage"/> applies damage/knockback multipliers, statuses, chains and
    /// reactions, <see cref="Impact"/> adds explosions and lingering zones. Effects never test
    /// which element they are.
    /// </summary>
    public abstract class SpellEffect : MonoBehaviour
    {
        protected SpellSpec Spec;
        protected SpellCaster Caster;

        protected ElementDef El => Spec.Element;
        protected TechniqueDef T => Spec.Technique;
        protected ElementTraits Tr => Spec.Traits;
        protected float P => Mathf.Clamp(Spec.Power, 0.5f, 4f);
        /// <summary>Overall size multiplier.</summary>
        protected float S => Spec.Scale * Mathf.Lerp(0.85f, 1.35f, Mathf.InverseLerp(0.5f, 3f, Spec.Power));
        protected Color Glow => Spec.Glow;
        protected Color AccentGlow => Spec.AccentGlow;
        protected Color CoreLdr => VfxKit.Ldr(El.core);
        protected Color GlowLdr => VfxKit.Ldr(Glow);
        protected Color AccentLdr => VfxKit.Ldr(AccentGlow);

        public void Init(SpellSpec spec, SpellCaster caster)
        {
            Spec = spec;
            Caster = caster;
            StartCoroutine(RunThenDie());
        }

        private IEnumerator RunThenDie()
        {
            yield return Run();
            Destroy(gameObject);
        }

        protected abstract IEnumerator Run();

        #region Helpers: beats

        protected void ReleaseBurst(Vector3 pos, Vector3 dir, float countScale = 1f)
        {
            bool real = VfxArt.Realistic;
            FlashLight.Spawn(pos, Glow, (real ? 4f : 2.2f) * P, (real ? 6f : 3f) * S, real ? 0.25f : 0.12f);
            CastCircle(pos, Spec.Direction.sqrMagnitude > 0.01f ? Spec.Direction : dir);
            // Snap: a few hard glints thrown forward, falling quickly.
            bool warm = real && (Env & EnvFlags.Heat) != 0; // embers, not white-yellow glints
            VfxKit.Burst(pos, Quaternion.LookRotation(dir), new BurstSpec
            {
                Count = Mathf.RoundToInt((real ? 5 : 12) * P * countScale),
                ColorA = warm ? VfxArt.EmberHot : CoreLdr, ColorB = warm ? VfxArt.EmberCool : GlowLdr,
                Speed = new Vector2(3f, 8f), Size = real ? new Vector2(0.007f, 0.018f) : new Vector2(0.012f, 0.035f), Life = new Vector2(0.2f, 0.5f),
                // Realistic: specks, never streaks. They leave from right in front of the face.
                ConeAngle = 22f, Radius = 0.04f, Stretched = !real, Drag = 1.6f, Gravity = 0.5f,
                Material = real ? VfxArt.EmberMat : VfxKit.Hot
            });
            Sound(SfxKind.Whoosh, pos, 0.55f, 1.25f);
        }

        /// <summary>Glyph circle at the cast origin facing the cast direction: pulses on release, then fades.</summary>
        protected MagicCircle CastCircle(Vector3 pos, Vector3 facing, float radiusScale = 1f, float life = 0.8f)
        {
            if (facing.sqrMagnitude < 0.0001f) facing = Vector3.forward;
            float r = 0.26f * Mathf.Sqrt(S) * (0.85f + 0.15f * P) * radiusScale;
            bool real = VfxArt.Realistic;
            if (real)
            {
                // It sits at arm's length: any larger or longer and it covers the view.
                r *= 0.3f;
                life = Mathf.Min(life, 0.25f);
            }
            var c = MagicCircle.Spawn(pos + facing.normalized * 0.06f, Quaternion.LookRotation(facing), r, GlowLdr, AccentLdr, life);
            if (real) c.AutoFade = 0.25f;
            c.Release();
            return c;
        }

        /// <summary>Flat telegraph circle on the ground at a target point (radius in meters).</summary>
        protected MagicCircle GroundCircle(Vector3 point, float radius, float life = 1.2f)
        {
            var c = MagicCircle.Spawn(point + Vector3.up * 0.03f, Quaternion.LookRotation(Vector3.up, Vector3.forward),
                Mathf.Max(0.3f, radius), GlowLdr, AccentLdr, life);
            c.Release();
            return c;
        }

        /// <summary>The big moment: hit-stop, flash, ring, sparks, debris, smoke, sound, damage.</summary>
        protected void Impact(Vector3 point, Vector3 normal, float radius, float damage, float push, float weight = 1f)
        {
            Caster.Hitstop((0.035f + 0.02f * P) * weight);
            // Blinding snap, then a longer warm afterglow that dies away.
            bool real = VfxArt.Realistic; // stronger and wider, so the surroundings visibly take the light
            FlashLight.Spawn(point + normal * 0.5f, Glow, (real ? 9f : 4.5f) * P * weight, (real ? 11f : 7f) * S * weight, real ? 0.3f : 0.2f);
            FlashLight.Spawn(point + normal * 0.5f, Glow * 0.5f, (real ? 5f : 1.6f) * P * weight, (real ? 9f : 5f) * S * weight, real ? 2.6f : 1.1f);
            Shockwave(point + normal * 0.04f, normal, Glow, radius * 1.4f, 0.4f);
            Sparks(point, normal, Mathf.RoundToInt(30 * P * weight), 7f * weight);
            Debris(point, normal, Mathf.RoundToInt(14 * weight * S), 4.5f * weight);
            Smoke(point, Mathf.RoundToInt(7 * weight), 1.1f * S * weight);
            if (Spec.Accent != null)
                Sparks(point, normal, Mathf.RoundToInt(18 * P * weight), 5f * weight, AccentLdr);

            // Explosive elements blow up bigger than the technique's own radius.
            if (Tr.ExplodeRadius > 0f && Tr.ExplodeRadius * S > radius)
            {
                radius = Tr.ExplodeRadius * S;
                Shockwave(point + normal * 0.05f, normal, AccentGlow, radius, 0.35f);
                Smoke(point, Mathf.RoundToInt(6 * weight), 1.4f * S);
            }
            inImpact = true;
            Damage(point, radius, damage, push, null, true);
            inImpact = false;
            ElementFlourish(point, normal, radius, weight);
            WorldFx.Impact(point, radius, El, P * weight);
            if (Spec.Accent != null && Spec.Accent != El) WorldFx.Impact(point, radius * 0.7f, Spec.Accent, P * weight * 0.5f);
            if (Tr.Linger > 0f) GroundZone.Spawn(GroundPoint(point), radius * 0.9f, Tr.Linger, 4f * Tr.DamageMul, Spec, Caster.HitMask);
            Sound(SfxKind.Thump, point, Mathf.Clamp01(0.6f + 0.2f * P * weight), Mathf.Lerp(1.15f, 0.75f, Mathf.InverseLerp(0.5f, 4f, P * weight)));
            Sound(ProceduralAudio.FromElement(El.sound), point, 0.8f, El.soundPitch);
            Caster.ReportImpact(point, P * weight);
        }

        /// <summary>Flags of the cast element plus the accent (fusion or amplify) element.</summary>
        protected EnvFlags Env => ElementEnv.Of(El) | (Spec.Accent != null ? ElementEnv.Of(Spec.Accent) : EnvFlags.None);

        /// <summary>
        /// What the element itself looks like when it lands: flames and black smoke, splashes and
        /// mist, ice shards, lightning grounding out, real stones, wind streaks, light rays.
        /// </summary>
        protected void ElementFlourish(Vector3 point, Vector3 normal, float radius, float weight = 1f)
        {
            var env = Env;
            float w = Mathf.Clamp(weight * S, 0.4f, 3f);
            Quaternion up = Quaternion.LookRotation(normal.sqrMagnitude > 0f ? normal : Vector3.up);
            if ((env & EnvFlags.Heat) != 0 && VfxArt.Realistic) VfxArt.FireImpact(point, normal, radius, w);
            else if ((env & EnvFlags.Heat) != 0)
            {
                bool realFire = VfxArt.HasRealFire;
                if (VfxArt.ExplosionMat != null)
                {
                    // One big fireball (sheet carries the detail), centered a little above the ground.
                    float fb = Mathf.Clamp(radius * 2.2f, 1.2f, 7f);
                    VfxKit.Burst(point + normal * fb * 0.25f, up, new BurstSpec
                    {
                        Count = Mathf.Clamp(Mathf.RoundToInt(1.5f + w), 2, 4), ColorA = Color.white, ColorB = new Color(1f, 0.88f, 0.75f),
                        Speed = new Vector2(0f, 0.6f), Size = new Vector2(fb * 0.8f, fb), Life = new Vector2(0.9f, 1.2f),
                        Gravity = 0f, Radius = fb * 0.12f, Drag = 1f, Material = VfxArt.ExplosionMat
                    });
                }
                VfxKit.Burst(point, up, new BurstSpec
                {
                    Count = Mathf.RoundToInt((realFire ? 8 : 22) * w),
                    ColorA = realFire ? Color.white : new Color(1f, 0.85f, 0.5f), ColorB = realFire ? new Color(1f, 0.85f, 0.65f) : new Color(1f, 0.35f, 0.08f),
                    Speed = new Vector2(1f, 3.5f), Size = new Vector2(0.5f, 1.1f) * Mathf.Sqrt(w), Life = realFire ? new Vector2(0.9f, 1.5f) : new Vector2(0.35f, 0.75f),
                    Gravity = -0.4f, ConeAngle = 50f, Radius = radius * 0.35f, Drag = 2f, Noise = 0.6f, Material = VfxArt.FlameMat
                });
                VfxKit.Burst(point + normal * 0.4f, up, new BurstSpec
                {
                    Count = Mathf.RoundToInt(10 * w), ColorA = new Color(0.1f, 0.09f, 0.08f, 0.6f), ColorB = new Color(0.22f, 0.2f, 0.19f, 0.45f),
                    Speed = new Vector2(0.8f, 2.2f), Size = new Vector2(0.9f, 1.8f) * Mathf.Sqrt(w), Life = new Vector2(1.8f, 3.2f),
                    Gravity = -0.06f, ConeAngle = 25f, Radius = radius * 0.3f, Drag = 1.2f, Noise = 0.4f, Material = VfxArt.SmokeMat
                });
                // Embers drift up and away, slowly going out; a few land and bounce.
                Motes(point + normal * 0.2f, up, Mathf.RoundToInt(16 * w), new Color(1f, 0.7f, 0.3f), new Color(1f, 0.35f, 0.1f),
                    radius * 0.4f, 0.9f, -0.08f, true);
            }
            if ((env & EnvFlags.Wet) != 0)
            {
                Color wa = VfxKit.Ldr(Color.Lerp(El.core, Color.white, 0.5f), 0.9f), wb = VfxKit.Ldr(El.glow, 0.7f);
                VfxKit.Burst(point, up, new BurstSpec
                {
                    Count = Mathf.RoundToInt(45 * w), ColorA = wa, ColorB = wb, Speed = new Vector2(2.5f, 7f),
                    Size = new Vector2(0.04f, 0.11f), Life = new Vector2(0.5f, 1.1f), Gravity = 1.4f, ConeAngle = 55f,
                    Radius = radius * 0.3f, Stretched = true, Drag = 0.3f, Material = VfxArt.DropletMat
                });
                VfxKit.Burst(point + normal * 0.2f, up, new BurstSpec
                {
                    Count = Mathf.RoundToInt(8 * w), ColorA = new Color(0.85f, 0.92f, 1f, 0.35f), ColorB = new Color(0.7f, 0.8f, 0.9f, 0.2f),
                    Speed = new Vector2(0.5f, 1.8f), Size = new Vector2(0.8f, 1.6f) * Mathf.Sqrt(w), Life = new Vector2(0.8f, 1.6f),
                    Gravity = -0.02f, ConeAngle = 70f, Radius = radius * 0.4f, Drag = 2f, Noise = 0.3f, Material = VfxArt.SmokeMat
                });
            }
            if ((env & EnvFlags.Cold) != 0)
            {
                var ice = VfxKit.Burst(point, up, new BurstSpec
                {
                    Count = Mathf.RoundToInt(12 * w), ColorA = Color.white, ColorB = new Color(0.8f, 0.92f, 1f),
                    Speed = new Vector2(2f, 6f), Size = new Vector2(0.08f, 0.22f), Life = new Vector2(1f, 1.8f), Gravity = 1.2f,
                    ConeAngle = 60f, Radius = radius * 0.2f, Drag = 0.3f, Material = VfxArt.IceMat
                });
                MeshParticles(ice, VfxArt.ShardMesh, VfxArt.IceMat);
                VfxKit.Burst(point + normal * 0.1f, up, new BurstSpec
                {
                    Count = Mathf.RoundToInt(10 * w), ColorA = new Color(0.9f, 0.96f, 1f, 0.45f), ColorB = new Color(0.75f, 0.88f, 1f, 0.25f),
                    Speed = new Vector2(0.4f, 1.6f), Size = new Vector2(0.7f, 1.4f) * Mathf.Sqrt(w), Life = new Vector2(1f, 2f),
                    Gravity = 0.02f, ConeAngle = 80f, Radius = radius * 0.5f, Drag = 2f, Noise = 0.2f, Material = VfxArt.SmokeMat
                });
                // Glints hanging in the cold air.
                Motes(point + normal * 0.3f, up, Mathf.RoundToInt(14 * w), Color.white, new Color(0.65f, 0.82f, 1f),
                    radius * 0.5f, 0.6f, 0.02f, false);
            }
            if ((env & EnvFlags.Shock) != 0)
            {
                Color c = GlowLdr;
                int arcs = Mathf.RoundToInt(Mathf.Clamp(3f * w, 2f, 7f));
                for (int i = 0; i < arcs; i++)
                {
                    Vector2 d = Random.insideUnitCircle.normalized * radius * Random.Range(0.6f, 1.3f);
                    Vector3 end = GroundPoint(point + new Vector3(d.x, 0f, d.y));
                    LightningArc.Spawn(point + normal * 0.3f, end, c, Random.Range(0.12f, 0.25f));
                }
            }
            if ((env & EnvFlags.Solid) != 0)
            {
                VfxKit.Burst(point, up, new BurstSpec
                {
                    Count = Mathf.RoundToInt(14 * w), ColorA = new Color(0.52f, 0.47f, 0.4f, 0.6f), ColorB = new Color(0.36f, 0.32f, 0.27f, 0.45f),
                    Speed = new Vector2(1.5f, 4f), Size = new Vector2(0.8f, 1.8f) * Mathf.Sqrt(w), Life = new Vector2(1.2f, 2.4f),
                    Gravity = 0.05f, ConeAngle = 80f, Radius = radius * 0.4f, Drag = 2.5f, Noise = 0.3f, Material = VfxArt.DustMat
                });
            }
            if ((env & EnvFlags.Gust) != 0)
            {
                var swirl = VfxKit.Burst(point + normal * 0.3f, up, new BurstSpec
                {
                    Count = Mathf.RoundToInt(30 * w), ColorA = new Color(0.9f, 0.95f, 1f, 0.7f), ColorB = VfxKit.Ldr(El.glow, 0.5f),
                    Speed = new Vector2(3f, 8f), Size = new Vector2(0.03f, 0.06f), Life = new Vector2(0.4f, 0.9f), Gravity = -0.1f,
                    ConeAngle = 85f, Radius = radius * 0.3f, Stretched = true, Drag = 1.5f, Noise = 1.2f, Material = VfxArt.StreakMat
                });
                var vel = swirl.velocityOverLifetime;
                vel.enabled = true;
                // All three orbital curves must share one mode.
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(4f, 7f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            }
            if ((env & EnvFlags.Radiant) != 0)
            {
                VfxKit.Burst(point, up, new BurstSpec
                {
                    Count = Mathf.RoundToInt(16 * w), ColorA = Color.white, ColorB = GlowLdr, Speed = new Vector2(4f, 9f),
                    Size = new Vector2(0.05f, 0.12f), Life = new Vector2(0.3f, 0.7f), Gravity = 0f, ConeAngle = 15f,
                    Radius = radius * 0.5f, Stretched = true, Drag = 1f, Material = VfxArt.StreakMat
                });
                // Holy motes rising and flowing, never falling.
                Motes(point + normal * 0.2f, up, Mathf.RoundToInt(18 * w), Color.white, VfxKit.Ldr(Glow),
                    radius * 0.45f, 0.7f, -0.12f, false);
            }
        }

        /// <summary>Small bright specks that drift slowly (embers, glints, holy motes). Cheap, long-lived.</summary>
        protected static ParticleSystem Motes(Vector3 pos, Quaternion rot, int count, Color a, Color b, float radius, float speed,
            float gravity, bool bounce)
        {
            if (count <= 0) return null;
            return VfxKit.Burst(pos, rot, new BurstSpec
            {
                Count = count, ColorA = a, ColorB = b, Speed = new Vector2(speed * 0.4f, speed * 1.8f),
                Size = new Vector2(0.015f, 0.04f), Life = new Vector2(1.4f, 3f), Gravity = gravity, ConeAngle = 70f,
                Radius = Mathf.Max(0.05f, radius), Drag = 0.9f, Noise = 0.7f, Collide = bounce, Material = VfxKit.Hot
            });
        }

        /// <summary>Turns a burst into tumbling 3D meshes that bounce on the world.</summary>
        protected static void MeshParticles(ParticleSystem ps, Mesh mesh, Material mat, bool collide = true)
        {
            if (ps == null) return;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = mesh;
            r.sharedMaterial = mat;
            r.alignment = ParticleSystemRenderSpace.World;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var main = ps.main;
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rot.y = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var col = ps.colorOverLifetime;
            col.enabled = false;
            if (collide)
            {
                var c = ps.collision;
                c.enabled = true;
                c.type = ParticleSystemCollisionType.World;
                c.mode = ParticleSystemCollisionMode.Collision3D;
                c.dampen = 0.45f;
                c.bounce = 0.3f;
                c.lifetimeLoss = 0f;
                c.quality = ParticleSystemCollisionQuality.Low;
                c.collidesWith = Physics.DefaultRaycastLayers;
            }
            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
            // Stretched billboards make no sense for meshes.
            r.velocityScale = 0f;
            r.lengthScale = 1f;
        }

        #endregion

        #region Helpers: primitives

        protected void Shockwave(Vector3 pos, Vector3 normal, Color color, float radius, float duration)
        {
            if (VfxArt.Realistic)
            {
                VfxArt.DustRing(pos, normal, radius);
                return;
            }
            // A faint, broken ring of displaced air plus a rolling dust skirt: no solid expanding disc.
            Color c = VfxKit.Ldr(color, 0.35f);
            FadingQuad.Spawn(pos, normal, VfxKit.RingMat, c, radius * 0.3f, radius * 2f, duration);
            GroundDust(pos, normal, radius);
        }

        /// <summary>Dust/ash skirt rolling outward along the surface.</summary>
        protected void GroundDust(Vector3 pos, Vector3 normal, float radius)
        {
            if (radius < 0.2f) return;
            bool dusty = El.solidDebris || Tr.Solid;
            Color a = dusty ? new Color(0.5f, 0.44f, 0.36f, 0.5f) : Color.Lerp(new Color(0.5f, 0.5f, 0.52f, 0.3f), VfxKit.Ldr(Glow, 0.3f), 0.18f);
            Color b = dusty ? new Color(0.36f, 0.32f, 0.27f, 0.4f) : new Color(0.32f, 0.32f, 0.34f, 0.22f);
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(normal.sqrMagnitude > 0f ? normal : Vector3.up), new BurstSpec
            {
                Count = Mathf.Clamp(Mathf.RoundToInt(6 + radius * 5f), 6, 22), ColorA = a, ColorB = b,
                Speed = new Vector2(radius * 0.7f, radius * 1.5f), Size = new Vector2(0.35f, 0.7f) * Mathf.Clamp(radius * 0.6f, 0.5f, 2f),
                Life = new Vector2(0.8f, 1.6f), Gravity = -0.02f, Radius = radius * 0.12f, Drag = 2.4f, Noise = 0.25f,
                Material = VfxArt.DustMat
            });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = Mathf.Max(0.05f, radius * 0.12f);
            sh.arc = 360f;
        }

        protected void Sparks(Vector3 pos, Vector3 dir, int count, float speed, Color? tint = null)
        {
            float rise = -0.25f * El.upwardDrift;
            bool real = VfxArt.Realistic; // sparse, dimmer, cooling
            if (real)
            {
                count = Mathf.CeilToInt(count * ((Env & EnvFlags.Heat) != 0 ? 0.45f : 0.3f));
                if (tint.HasValue) tint = tint.Value * 0.8f;
            }
            VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 0 ? dir : Vector3.up), new BurstSpec
            {
                Count = count,
                ColorA = tint ?? CoreLdr, ColorB = tint.HasValue ? Color.white : GlowLdr,
                Speed = new Vector2(speed * 0.3f, speed), Size = new Vector2(0.012f, 0.045f), Life = new Vector2(0.4f, 1.3f),
                Gravity = El.solidDebris ? 1.4f : rise + 1.1f, ConeAngle = 70f, Radius = 0.1f,
                Stretched = true, Drag = 1.2f, Noise = El.turbulence * 0.5f, Collide = true, Material = real ? VfxArt.EmberMat : VfxKit.Hot
            });
        }

        protected void Debris(Vector3 pos, Vector3 dir, int count, float speed)
        {
            if (count <= 0) return;
            bool solid = El.solidDebris;
            Color a = solid ? El.debrisColor : GlowLdr;
            Color b = solid ? El.debrisColor * 0.6f : AccentLdr;
            if (VfxArt.Realistic && !solid)
            {
                // Whatever the spell, what flies off the floor is stone, not light.
                solid = true;
                count = Mathf.CeilToInt(count * 0.6f);
                a = new Color(0.45f, 0.4f, 0.35f);
                b = new Color(0.2f, 0.18f, 0.16f);
            }
            a.a = b.a = 1f;
            var ps = VfxKit.Burst(pos, Quaternion.LookRotation(dir.sqrMagnitude > 0 ? dir : Vector3.up), new BurstSpec
            {
                Count = count, ColorA = a, ColorB = b,
                Speed = new Vector2(speed * 0.4f, speed), Size = solid ? new Vector2(0.06f, 0.2f) : new Vector2(0.02f, 0.05f),
                Life = solid ? new Vector2(2f, 3.5f) : new Vector2(0.8f, 1.6f), Gravity = solid ? 1.8f : 1.2f, ConeAngle = 55f, Radius = 0.2f,
                Drag = 0.4f, Stretched = !solid, Collide = !solid, Material = solid ? VfxArt.RockMat : VfxKit.Hot
            });
            if (solid) MeshParticles(ps, VfxArt.RockMesh(Random.Range(0, 4)), VfxArt.RockMat);
        }

        protected void Smoke(Vector3 pos, int count, float size)
        {
            if (count <= 0) return;
            bool dusty = El.solidDebris || Tr.Solid;
            // Lit, alpha-blended: dust or a pale mist lightly tinted by the spell, never an additive blob.
            Color a = dusty ? new Color(0.45f, 0.4f, 0.33f, 0.55f) : Color.Lerp(new Color(0.55f, 0.56f, 0.6f, 0.4f), VfxKit.Ldr(Glow, 0.4f), 0.25f);
            Color b = dusty ? new Color(0.3f, 0.27f, 0.22f, 0.4f) : new Color(0.35f, 0.36f, 0.4f, 0.3f);
            if (VfxArt.Realistic && (Env & EnvFlags.Heat) != 0)
            {
                a = new Color(0.15f, 0.1f, 0.085f, 0.8f);
                b = new Color(0.08f, 0.06f, 0.055f, 0.65f);
            }
            var ps = VfxKit.Burst(pos, Quaternion.identity, new BurstSpec
            {
                Count = count, ColorA = a, ColorB = b,
                Speed = new Vector2(0.3f, 1.4f), Size = new Vector2(size * 0.6f, size * 1.4f), Life = new Vector2(1.6f, 3.2f),
                Gravity = -0.03f * El.upwardDrift, Radius = 0.3f * size, Drag = 1.5f, Noise = 0.3f + El.turbulence,
                Material = dusty ? VfxArt.DustMat : VfxArt.SmokeMat
            });
            if (VfxArt.Realistic) VfxArt.Behind(ps);
        }

        protected ParticleSystem Embers(Transform parent, float rate, float size = 0.06f)
        {
            bool real = VfxArt.Realistic;
            if (real)
            {
                bool hot = (Env & EnvFlags.Heat) != 0;
                rate *= hot ? 0.5f : 0.3f;
                size *= hot ? 0.65f : 0.55f;
            }
            var ps = VfxKit.Emitter(parent, real ? VfxArt.EmberMat : VfxKit.Hot, rate, real ? new Vector2(0.6f, 1.6f) : new Vector2(0.35f, 0.8f),
                new Vector2(0.2f, 1.2f), new Vector2(size * 0.5f, size), CoreLdr, GlowLdr, false, 0.12f * S);
            var main = ps.main;
            main.gravityModifier = El.solidDebris ? 0.8f : -0.15f * El.upwardDrift;
            VfxKit.AddNoise(ps, El.turbulence);
            return ps;
        }

        protected TrailRenderer Trail(GameObject go, float width, float time, Color head, Color tail)
        {
            if (VfxArt.Realistic)
            {
                width *= 0.45f;
                time *= 0.75f;
            }
            var tr = go.AddComponent<TrailRenderer>();
            // A thin streak with a hot core, not a fat glowing rope.
            tr.sharedMaterial = VfxKit.BeamMat;
            tr.time = time;
            tr.minVertexDistance = 0.04f;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, width * 0.5f), new Keyframe(0.3f, width * 0.3f), new Keyframe(1f, 0f));
            tr.colorGradient = VfxKit.TwoColor(head, tail, 1f, 0f);
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.numCapVertices = 4;
            return tr;
        }

        protected Light AttachLight(Transform parent, float intensity, float range)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = VfxKit.Warm(GlowLdr);
            l.intensity = VfxArt.Realistic ? intensity * 2f : intensity;
            l.range = VfxArt.Realistic ? range * 1.8f : range;
            l.shadows = LightShadows.None;
            return l;
        }

        protected void Sound(SfxKind kind, Vector3 pos, float volume, float pitch) =>
            ProceduralAudio.Play(kind, pos, volume, pitch, El);

        #endregion

        #region Helpers: world queries

        private static readonly Collider[] Overlap = new Collider[64];
        private bool inImpact;
        private static readonly RaycastHit[] RayHits = new RaycastHit[16];

        /// <summary>
        /// Hits every target in the sphere once. Element traits apply here: damage and knockback
        /// multipliers (negative knockback pulls), statuses (+reactions), chain to nearby targets.
        /// </summary>
        protected int Damage(Vector3 center, float radius, float amount, float push, HashSet<IDamageable> alreadyHit = null,
            bool chain = true)
        {
            // Lingering damage (beams, sweeps, walls, vortices) also touches the world, throttled.
            if (!inImpact) WorldFx.Touch(center, radius, El, P);
            int n = Physics.OverlapSphereNonAlloc(center, radius, Overlap, Caster.HitMask, QueryTriggerInteraction.Ignore);
            var seen = alreadyHit ?? new HashSet<IDamageable>();
            int hits = 0;
            IDamageable first = null;
            for (int i = 0; i < n; i++)
            {
                var d = Overlap[i].GetComponentInParent<IDamageable>();
                if (d == null || !seen.Add(d)) continue;
                Vector3 away = d.Center - center;
                away.y = Mathf.Max(away.y, 0.3f);
                HitTarget(d, amount, away.normalized * push);
                if (first == null) first = d;
                hits++;
            }
            if (chain && first != null && Tr.Chain > 0) StartCoroutine(Chain(first, amount * 0.7f, seen));
            return hits;
        }

        /// <summary>One target, all traits applied.</summary>
        protected void HitTarget(IDamageable d, float amount, Vector3 push)
        {
            SpellHits.Apply(d, amount * Tr.DamageMul, push * Tr.KnockbackMul, El, Tr);
        }

        /// <summary>Lightning-like: jumps from target to the nearest unhit target.</summary>
        private IEnumerator Chain(IDamageable from, float amount, HashSet<IDamageable> seen)
        {
            var current = from;
            for (int jump = 0; jump < Tr.Chain; jump++)
            {
                yield return new WaitForSeconds(0.07f);
                IDamageable next = null;
                float best = float.MaxValue;
                if (current == null || (current as Object) == null) yield break;
                Vector3 c = current.Center;
                int n = Physics.OverlapSphereNonAlloc(c, Tr.ChainRange, Overlap, Caster.HitMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var d = Overlap[i].GetComponentInParent<IDamageable>();
                    if (d == null || seen.Contains(d)) continue;
                    float dist = (d.Center - c).sqrMagnitude;
                    if (dist < best) { best = dist; next = d; }
                }
                if (next == null) yield break;
                seen.Add(next);
                LightningArc.Spawn(c, next.Center, GlowLdr, 0.25f);
                Sparks(next.Center, Vector3.up, 15, 4f);
                Sound(SfxKind.Zap, next.Center, 0.6f, 1.2f + 0.1f * jump);
                HitTarget(next, amount, (next.Center - c).normalized * 2f);
                amount *= 0.8f;
                current = next;
            }
        }

        protected void ForEachTarget(Vector3 center, float radius, System.Action<IDamageable> action)
        {
            int n = Physics.OverlapSphereNonAlloc(center, radius, Overlap, Caster.HitMask, QueryTriggerInteraction.Ignore);
            var seen = new HashSet<IDamageable>();
            for (int i = 0; i < n; i++)
            {
                var d = Overlap[i].GetComponentInParent<IDamageable>();
                if (d != null && seen.Add(d)) action(d);
            }
        }

        /// <summary>Ground under the aim point, at most <paramref name="range"/> from the player.</summary>
        protected Vector3 AimPoint(float range)
        {
            Vector3 eye = Caster.Head.position;
            Vector3 flat = (Spec.AimPoint - eye).Flat();
            if (flat.sqrMagnitude < 1f) flat = Caster.BodyForward * 6f;
            float dist = Mathf.Clamp(flat.magnitude, 2.5f, Mathf.Max(range, 2.5f));
            return GroundPoint(eye + flat.normalized * dist);
        }

        /// <summary>Technique target point.</summary>
        protected Vector3 TargetPoint()
        {
            switch (T.target)
            {
                case TargetMode.Self: return GroundPoint(Caster.Head.position);
                case TargetMode.Hand: return Spec.Origin;
                case TargetMode.AheadGround: return GroundPoint(Caster.Head.position + Caster.BodyForward * Mathf.Min(T.range, 4.5f) * Mathf.Sqrt(S));
                default: return AimPoint(T.range);
            }
        }

        protected Vector3 GroundPoint(Vector3 near)
        {
            // Ignore targets standing on the spot: we want the floor under them.
            int n = Physics.RaycastNonAlloc(near + Vector3.up * 4f, Vector3.down, RayHits, 20f, Caster.HitMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 point = new Vector3(near.x, 0f, near.z);
            for (int i = 0; i < n; i++)
            {
                if (RayHits[i].collider.GetComponentInParent<IDamageable>() != null) continue;
                if (RayHits[i].distance < best) { best = RayHits[i].distance; point = RayHits[i].point; }
            }
            if (best < float.MaxValue) return point;
            return new Vector3(near.x, 0f, near.z);
        }

        /// <summary>Heavy, non-bouncy rise: fast start that settles (kept under the old name; no overshoot).</summary>
        protected static float EaseOutBack(float t)
        {
            return 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 4f);
        }

        protected static float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);

        #endregion
    }
}
