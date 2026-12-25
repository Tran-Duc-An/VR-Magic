using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// The realistic look (<see cref="VfxLibrary.realistic"/>): the switch itself, material cache
    /// invalidation, and the presets only that look uses.
    /// </summary>
    public static partial class VfxArt
    {
        private static VfxLibrary lib;
        private static VfxLibrary builtLib;
        private static bool builtRealistic;
        private static Material emberMat;
        private static Texture2D emberBed;

        /// <summary>Authored art (set by the caster). May be null.</summary>
        public static VfxLibrary Lib
        {
            get => lib;
            set => lib = value;
        }

        /// <summary>True when the active library asks for the realistic look.</summary>
        public static bool Realistic => lib != null && lib.realistic;

        public static bool ShowDamageNumbers => lib == null || lib.showDamageNumbers;

        /// <summary>
        /// How much of a near surface (a ward) may be drawn at a world point: 0 in the middle of the view
        /// or right at the eyes, 1 out toward the edge of the view.
        /// </summary>
        public static float ViewClear(Vector3 point)
        {
            var cam = Camera.main;
            if (cam == null) return 1f;
            Vector3 to = point - cam.transform.position;
            float distance = to.magnitude;
            float angle = Vector3.Angle(cam.transform.forward, to);
            return Smooth(17f, 40f, angle) * Smooth(0.35f, 0.9f, distance);
        }

        /// <summary>Drops every cached material when the library or the look changed since it was built.</summary>
        internal static void Sync()
        {
            if (ReferenceEquals(builtLib, lib) && builtRealistic == Realistic) return;
            builtLib = lib;
            builtRealistic = Realistic;
            fireBodyMat = null;
            sparkMat = boltCore = boltHalo = ionMat = null;
            smokeMat = dustMat = flameMat = explosionMat = streakMat = dropletMat = sigilMat = emberMat = waterMat = null;
            VfxKit.ResetMaterials();
            RuneArt.SetLineScale(builtRealistic ? 0.55f : 1f);
            MagicCircle.ResetMaterials();
        }

        public static readonly Color EmberHot = new Color(1f, 0.42f, 0.1f);
        public static readonly Color EmberCool = new Color(0.7f, 0.16f, 0.03f);

        /// <summary>Small additive speck that cools from orange to dark red (embers, hot chips).</summary>
        public static Material EmberMat
        {
            get
            {
                Sync();
                if (emberMat) return emberMat;
                emberMat = VfxKit.MakeParticleMaterial("HS_Ember", VfxKit.HotDot, true, 3f);
                VfxKit.Register(emberMat, VfxKit.Kind.Ember);
                return emberMat;
            }
        }

        /// <summary>Patchy glowing coals (additive over a scorch mark).</summary>
        public static Texture2D EmberBedTex => emberBed ? emberBed : emberBed = Make(128, "HS_EmberBed", (u, v) =>
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            float n = Fbm(u * 9f + 13f, v * 9f + 4f, 4);
            float a = Smooth(0.54f, 0.7f, n) * Smooth(0.85f, 0.25f, r);
            return new Color(1f, 1f, 1f, a);
        }, TextureWrapMode.Clamp);

        /// <summary>The haze material, or null when it cannot work (normal look, unassigned, no opaque texture).</summary>
        public static Material HazeMaterial(bool opaqueTextureAvailable)
        {
            if (!Realistic || !opaqueTextureAvailable) return null;
            return lib.heatHazeMaterial;
        }

        /// <summary>Looping shimmer that follows a hot body. No-op without haze.</summary>
        public static void HazeEmitter(Transform parent, float size, float rate)
        {
            var mat = HazeMaterial(VfxKit.OpaqueTextureAvailable);
            if (mat == null) return;
            VfxKit.Register(mat, VfxKit.Kind.Smoke);
            var ps = VfxKit.Emitter(parent, mat, rate, new Vector2(0.3f, 0.5f), new Vector2(0.1f, 0.3f),
                new Vector2(size * 0.8f, size * 1.2f), Color.white, Color.white, false, size * 0.15f);
            var main = ps.main;
            main.gravityModifier = -0.08f;
        }

        /// <summary>A few seconds of rising shimmer over a fire impact. No-op without haze.</summary>
        public static void HazeBurst(Vector3 point, float radius, int count)
        {
            var mat = HazeMaterial(VfxKit.OpaqueTextureAvailable);
            if (mat == null) return;
            VfxKit.Register(mat, VfxKit.Kind.Smoke);
            VfxKit.Burst(point + Vector3.up * radius * 0.4f, Quaternion.identity, new BurstSpec
            {
                Count = count, ColorA = Color.white, ColorB = new Color(1f, 1f, 1f, 0.7f), Speed = new Vector2(0.1f, 0.5f),
                Size = new Vector2(radius * 0.9f, radius * 1.6f), Life = new Vector2(0.8f, 2.2f), Gravity = -0.06f,
                Radius = radius * 0.4f, Drag = 1f, Material = mat
            });
        }

        /// <summary>Draws a transparent system behind the others at about the same depth (soot behind flame).</summary>
        public static void Behind(ParticleSystem ps)
        {
            if (ps != null) ps.GetComponent<ParticleSystemRenderer>().sortingFudge = 2f;
        }

        /// <summary>
        /// Life curves for the photographic sheets. Smoke and blast sheets already grow from about a third
        /// of the cell and fade out on their own, so the particle must do neither a second time.
        /// </summary>
        internal static bool PhotoSheet(ParticleSystem ps, VfxKit.Kind kind)
        {
            var main = ps.main;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            var col = ps.colorOverLifetime;
            var sol = ps.sizeOverLifetime;
            col.enabled = sol.enabled = true;
            r.flip = new Vector3(0.5f, 0f, 0f); // mirrored half the time, so neighbours never match
            var tsa = ps.textureSheetAnimation;
            if (kind == VfxKit.Kind.Flame)
            {
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.75f, 0.75f);
                // Each tongue plays its own stretch of the loop at its own pace.
                tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.35f),
                    AnimationCurve.Linear(0f, 0f, 1f, 0.8f));
                col.color = Fade(0.2f, 0.55f);
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.6f)));
                return true;
            }
            if (kind != VfxKit.Kind.Smoke && kind != VfxKit.Kind.Blast) return false;
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.07f);
            col.color = Fade(kind == VfxKit.Kind.Blast ? 0.03f : 0.1f, 0.88f);
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.9f, 1f, 1.12f));
            if (kind == VfxKit.Kind.Smoke)
            {
                var size = main.startSize; // a puff is born small inside its quad
                main.startSize = new ParticleSystem.MinMaxCurve(size.constantMin * 1.35f, size.constantMax * 1.35f);
            }
            return true;
        }

        private static Gradient Fade(float inBy, float outFrom)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inBy), new GradientAlphaKey(1f, outFrom), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>
        /// Turns a fireball-sheet system into churning fire: only the burning part of the sheet, turned
        /// every way, so bright cracks and black soot roll through the body of a flame.
        /// </summary>
        private static void Churn(ParticleSystem ps, float from, float to)
        {
            var tsa = ps.textureSheetAnimation;
            tsa.startFrame = new ParticleSystem.MinMaxCurve(from, from + (to - from) * 0.35f);
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, (to - from) * 0.4f),
                AnimationCurve.Linear(0f, 0f, 1f, (to - from) * 0.65f));
            var main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var col = ps.colorOverLifetime;
            col.color = Fade(0.12f, 0.6f);
            var sol = ps.sizeOverLifetime;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.15f));
        }

        // Held below full brightness: brighter and the cracks and soot of the sheet flatten into yellow.
        private static readonly Color ChurnA = new Color(0.8f, 0.6f, 0.48f, 0.95f);
        private static readonly Color ChurnB = new Color(0.62f, 0.38f, 0.29f, 0.88f);

        /// <summary>Looping churning fire that goes with a flame emitter. Null without the fireball sheet.</summary>
        public static ParticleSystem ChurnEmitter(Transform parent, float rate, Vector2 life, Vector2 speed, Vector2 size,
            bool localSpace, float radius)
        {
            if (!Realistic || ExplosionMat == null) return null;
            var ps = VfxKit.Emitter(parent, ExplosionMat, rate, life, speed, size, ChurnA, ChurnB, localSpace, radius);
            Churn(ps, 0.05f, 0.6f);
            return ps;
        }

        /// <summary>One-shot churning fire. Null without the fireball sheet.</summary>
        private static ParticleSystem ChurnBurst(Vector3 pos, Quaternion rot, BurstSpec spec)
        {
            if (ExplosionMat == null) return null;
            spec.Material = ExplosionMat;
            spec.ColorA = ChurnA;
            spec.ColorB = ChurnB;
            var ps = VfxKit.Burst(pos, rot, spec);
            Churn(ps, 0.08f, 0.68f);
            return ps;
        }

        /// <summary>Small near-white heart with a tight orange skin: the body of a fire projectile.</summary>
        public static void FireCore(Transform parent, float size, Color core, Color glow)
        {
            VfxKit.Emitter(parent, VfxKit.Hot, 60f, new Vector2(0.08f, 0.14f), Vector2.zero,
                new Vector2(size * 0.45f, size * 0.6f), Color.Lerp(core, Color.white, 0.7f), Color.white, true, 0.01f);
            Color skin = glow;
            skin.a = 0.7f;
            VfxKit.Emitter(parent, VfxKit.Soft, 24f, new Vector2(0.12f, 0.2f), Vector2.zero,
                new Vector2(size * 1.3f, size * 1.8f), skin, skin, true, 0.02f);
        }

        /// <summary>
        /// A rolling gout of fire: thin and narrow at the hand so it never walls off the view, swelling as
        /// it travels, then turning into dark smoke at the far end, with its light moving along.
        /// </summary>
        public static void FireBreath(Vector3 origin, Vector3 dir, float halfAngle, float range, float speed, float scale)
        {
            float reach = range / speed;
            Quaternion look = Quaternion.LookRotation(dir);
            ChurnBurst(origin + dir * 0.7f, look, new BurstSpec
            {
                Count = Mathf.RoundToInt(15 * scale), Speed = new Vector2(speed * 0.2f, speed * 1.1f), Size = new Vector2(0.7f, 1.9f) * scale,
                Life = new Vector2(reach * 1.3f, reach * 2.4f), ConeAngle = halfAngle * 0.7f, Radius = 0.1f, Drag = 0.8f,
                Gravity = -0.12f, Noise = 0.6f
            });
            var flames = VfxKit.Burst(origin + dir * 0.4f, look, new BurstSpec
            {
                Count = Mathf.RoundToInt(44 * scale), ColorA = new Color(1f, 0.72f, 0.46f, 0.6f), ColorB = new Color(0.95f, 0.4f, 0.18f, 0.45f),
                Speed = new Vector2(speed * 0.12f, speed * 1.25f), Size = new Vector2(0.45f, 1.15f) * scale,
                Life = new Vector2(reach * 1.1f, reach * 2.1f), ConeAngle = halfAngle * 0.75f, Radius = 0.08f, Drag = 0.8f,
                Gravity = -0.12f, Noise = 0.8f, Material = FlameMat
            });
            var grow = flames.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.2f, 1f, 1.25f));
            Behind(VfxKit.Burst(origin + dir * range * 0.45f + Vector3.up * 0.2f, look, new BurstSpec
            {
                Count = Mathf.RoundToInt(16 * scale), ColorA = new Color(0.22f, 0.14f, 0.11f, 0.6f), ColorB = new Color(0.12f, 0.085f, 0.075f, 0.45f),
                Speed = new Vector2(speed * 0.15f, speed * 0.45f), Size = new Vector2(0.9f, 1.8f) * scale,
                Life = new Vector2(1.6f, 3f), ConeAngle = halfAngle * 0.7f, Radius = range * 0.12f, Drag = 1.4f,
                Gravity = -0.08f, Noise = 0.5f, Material = SmokeMat
            }));
            FlashLight.Spawn(origin + dir * range * 0.3f + Vector3.up * 0.3f, new Color(1f, 0.5f, 0.18f), 7f * scale, range, 0.9f);
            FlashLight.Spawn(origin + dir * range * 0.7f + Vector3.up * 0.3f, new Color(1f, 0.42f, 0.12f), 6f * scale, range, 1.4f);
            HazeBurst(origin + dir * range * 0.55f, range * 0.25f, 4);
        }

        private const float JetSpeed = 18f;

        /// <summary>A steady jet of flame along <paramref name="dir"/> (beam body). Length is set by <see cref="AimJet"/>.</summary>
        public static ParticleSystem FireJet(Transform parent, Vector3 dir, float scale)
        {
            var ps = VfxKit.Emitter(parent, FlameMat, 190f, new Vector2(0.3f, 0.4f), new Vector2(JetSpeed * 0.75f, JetSpeed),
                new Vector2(0.45f, 0.75f) * scale, new Color(1f, 0.72f, 0.45f, 0.65f), new Color(0.95f, 0.42f, 0.18f, 0.5f), false, 0.03f);
            ps.transform.rotation = Quaternion.LookRotation(dir);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 1.8f;
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1.2f));
            VfxKit.AddNoise(ps, 0.35f, 1.4f);
            var churn = ChurnEmitter(ps.transform, 80f, new Vector2(0.28f, 0.4f), new Vector2(JetSpeed * 0.6f, JetSpeed),
                new Vector2(0.3f, 0.7f) * scale, false, 0.03f);
            if (churn != null)
            {
                var cs = churn.shape;
                cs.shapeType = ParticleSystemShapeType.Cone;
                cs.angle = 2.2f;
                VfxKit.AddNoise(churn, 0.35f, 1.4f);
            }
            return ps;
        }

        /// <summary>Flames die where the beam stops.</summary>
        public static void AimJet(ParticleSystem jet, float length, bool burning)
        {
            var main = jet.main;
            float life = length / (JetSpeed * 0.9f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.85f, life * 1.05f);
            foreach (var ps in jet.GetComponentsInChildren<ParticleSystem>())
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.85f, life * 1.1f);
                var emission = ps.emission;
                emission.enabled = burning;
            }
        }

        /// <summary>
        /// A ring of fire racing outward along the ground. Born at a distance from the center, so the
        /// flames never fill the caster's view.
        /// </summary>
        public static void FireWave(Vector3 floor, float radius, float seconds)
        {
            void Ring(Material mat, int count, float inner, Vector2 size, Vector2 life, Color a, Color b, float lift, bool behind)
            {
                if (mat == null) return;
                float reach = radius - inner;
                const float drag = 2f;
                var ps = VfxKit.Burst(floor + Vector3.up * lift, Quaternion.LookRotation(Vector3.up), new BurstSpec
                {
                    // With linear drag d a particle covers about speed / d.
                    Count = count, ColorA = a, ColorB = b, Speed = new Vector2(reach * drag * 0.75f, reach * drag * 1.15f),
                    Size = size, Life = life, Gravity = -0.14f, Radius = inner, Drag = drag, Noise = 0.6f, Material = mat
                });
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = inner;
                shape.radiusThickness = 0f;
                shape.arc = 360f;
                if (behind) Behind(ps);
                if (mat == ExplosionMat) Churn(ps, 0.05f, 0.55f);
            }

            int n = Mathf.RoundToInt(radius * 24f);
            Ring(ExplosionMat, n * 2 / 5, 1.7f, new Vector2(0.9f, 2f), new Vector2(seconds * 2f, seconds * 3.4f),
                ChurnA, ChurnB, 0.35f, false);
            Ring(FlameMat, n * 3 / 4, 1.6f, new Vector2(0.4f, 1f), new Vector2(seconds * 1.6f, seconds * 3f),
                new Color(1f, 0.78f, 0.52f, 0.7f), new Color(0.95f, 0.45f, 0.2f, 0.55f), 0.3f, false);
            Ring(SmokeMat, n / 4, 1.8f, new Vector2(0.7f, 1.5f), new Vector2(1.4f, 2.8f),
                new Color(0.24f, 0.15f, 0.12f, 0.55f), new Color(0.13f, 0.09f, 0.08f, 0.4f), 0.55f, true);
            Ring(EmberMat, n * 3 / 2, 1.6f, new Vector2(0.016f, 0.038f), new Vector2(0.8f, 2.2f), EmberHot, EmberCool, 0.3f, false);
            for (int i = 0; i < 4; i++)
                FlashLight.Spawn(floor + Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward * radius * 0.7f + Vector3.up * 0.6f,
                    new Color(1f, 0.46f, 0.14f), 6f, radius * 1.6f, 1.1f);
        }

        /// <summary>Dust kicked outward along the surface (replaces the glowing shockwave ring).</summary>
        public static void DustRing(Vector3 point, Vector3 normal, float radius, bool dry = false)
        {
            // Dry (earth, wind): paler lit dust, or the ring reads as a black smudge under this sky.
            if (radius < 0.2f) return;
            if (normal.sqrMagnitude < 1e-4f) normal = Vector3.up;
            float k = Mathf.Clamp(radius * 0.5f, 0.45f, 1.6f);
            var ps = VfxKit.Burst(point + normal * 0.12f, Quaternion.LookRotation(normal), new BurstSpec
            {
                Count = Mathf.Clamp(Mathf.RoundToInt(10 + radius * 7f), 12, 36),
                // Near-neutral: a tan dust goes olive under orange fire light.
                ColorA = dry ? new Color(0.56f, 0.52f, 0.46f, 0.6f) : new Color(0.39f, 0.35f, 0.32f, 0.55f),
                ColorB = dry ? new Color(0.39f, 0.36f, 0.32f, 0.45f) : new Color(0.26f, 0.23f, 0.215f, 0.4f),
                Speed = new Vector2(radius * 2f, radius * 2.8f), Size = new Vector2(0.55f, 1f) * k,
                Life = new Vector2(0.9f, 1.8f), Gravity = -0.01f, Radius = radius * 0.2f, Drag = 3f, Noise = 0.2f,
                Material = dry ? EarthDustMat : DustMat
            });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Max(0.05f, radius * 0.2f);
            shape.radiusThickness = 0f;
            shape.arc = 360f;
        }

        /// <summary>Fire landing: brief compact fireball, a few tongues, thick dark smoke, drifting embers, haze.</summary>
        public static void FireImpact(Vector3 point, Vector3 normal, float radius, float w)
        {
            Quaternion up = Quaternion.LookRotation(normal.sqrMagnitude > 0f ? normal : Vector3.up);
            float k = Mathf.Sqrt(w);
            if (ExplosionMat != null)
            {
                float fb = Mathf.Clamp(radius * 1.5f, 0.9f, 4.5f);
                VfxKit.Burst(point + normal * fb * 0.25f, up, new BurstSpec
                {
                    // Green held low: the sheet's dim yellow pockets turn olive against the soot otherwise.
                    Count = 3, ColorA = new Color(0.9f, 0.56f, 0.46f), ColorB = new Color(0.78f, 0.45f, 0.37f), Speed = new Vector2(0f, 0.6f),
                    Size = new Vector2(fb * 1f, fb * 1.5f), Life = new Vector2(1.1f, 1.9f), Radius = fb * 0.15f, Drag = 1f,
                    Gravity = -0.05f,
                    Material = ExplosionMat
                });
            }
            bool real = HasRealFire;
            VfxKit.Burst(point + normal * 0.15f, up, new BurstSpec
            {
                Count = Mathf.RoundToInt((real ? 6 : 14) * w),
                ColorA = real ? Color.white : new Color(1f, 0.75f, 0.4f), ColorB = real ? new Color(1f, 0.7f, 0.45f) : new Color(0.9f, 0.28f, 0.05f),
                Speed = new Vector2(0.3f, 1.2f), Size = new Vector2(0.55f, 1f) * k, Life = real ? new Vector2(0.45f, 0.9f) : new Vector2(0.3f, 0.6f),
                Gravity = -0.25f, ConeAngle = 45f, Radius = radius * 0.15f, Drag = 2f, Noise = 0.5f, Material = FlameMat
            });
            // A very short yellow heart, so the burst reads as heat before it turns red and sooty.
            VfxKit.Burst(point + normal * 0.35f, up, new BurstSpec
            {
                Count = 2, ColorA = new Color(1f, 0.78f, 0.42f, 0.9f), ColorB = new Color(1f, 0.6f, 0.22f, 0.8f),
                Speed = new Vector2(0f, 0.3f), Size = new Vector2(0.6f, 0.95f) * Mathf.Clamp(radius, 0.6f, 2f),
                Life = new Vector2(0.12f, 0.22f), Radius = 0.05f, Material = VfxKit.Soft
            });
            // The fire lights the smoke and the stone around it for as long as it burns.
            // Pulled toward the viewer, so the near face of the smoke catches it too.
            var cam = Camera.main;
            Vector3 toEye = cam != null ? (cam.transform.position - point).normalized * Mathf.Min(1.5f, radius) : Vector3.zero;
            FlashLight.Spawn(point + normal * 0.7f + toEye, new Color(1f, 0.5f, 0.18f), 5f * w, 4f + radius * 2f, 2.8f);
            // Soot is neutral brown-black (a greenish dark reads as olive over the flames) and drawn behind the fire.
            Behind(VfxKit.Burst(point + normal * 0.5f, up, new BurstSpec
            {
                Count = Mathf.RoundToInt(16 * w), ColorA = new Color(0.2f, 0.14f, 0.125f, 0.9f), ColorB = new Color(0.11f, 0.082f, 0.078f, 0.8f),
                Speed = new Vector2(0.4f, 2f), Size = new Vector2(0.8f, 1.7f) * k, Life = new Vector2(2.5f, 4.5f),
                Gravity = -0.07f, ConeAngle = 40f, Radius = radius * 0.3f, Drag = 1.3f, Noise = 0.35f, Material = SmokeMat
            }));
            VfxKit.Burst(point + normal * 0.25f, up, new BurstSpec
            {
                Count = Mathf.RoundToInt(28 * w), ColorA = new Color(1f, 0.75f, 0.35f), ColorB = new Color(1f, 0.4f, 0.1f),
                Speed = new Vector2(0.5f, 3f), Size = new Vector2(0.016f, 0.038f), Life = new Vector2(1.6f, 3.5f), Gravity = -0.05f,
                ConeAngle = 75f, Radius = radius * 0.4f, Drag = 1f, Noise = 0.7f, Collide = true, Material = EmberMat
            });
            HazeBurst(point, Mathf.Clamp(radius, 0.6f, 2.5f), 4);
        }

        /// <summary>Aftermath: thin smoke and the odd ember rising off scorched ground, then gone.</summary>
        public static void Smolder(Vector3 point, float radius, float seconds)
        {
            Timed(VfxKit.Emitter(null, SmokeMat, 3.5f, new Vector2(1.8f, 3f), new Vector2(0.05f, 0.2f), new Vector2(0.3f, 0.75f),
                new Color(0.2f, 0.18f, 0.16f, 0.4f), new Color(0.11f, 0.1f, 0.09f, 0.3f), false, radius * 0.6f), point, seconds, -0.04f);
            Timed(VfxKit.Emitter(null, EmberMat, 7f, new Vector2(0.8f, 1.8f), new Vector2(0.1f, 0.4f), new Vector2(0.014f, 0.028f),
                new Color(1f, 0.6f, 0.2f), new Color(1f, 0.3f, 0.06f), false, radius * 0.6f), point, seconds * 0.7f, -0.04f);
        }

        private static void Timed(ParticleSystem ps, Vector3 point, float seconds, float gravity)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.position = point + Vector3.up * 0.08f;
            var main = ps.main;
            main.loop = false;
            main.duration = seconds;
            main.gravityModifier = gravity;
            main.stopAction = ParticleSystemStopAction.Destroy;
            ps.Play();
        }

        /// <summary>
        /// A target breaking apart: wooden splinters and stone chunks, or bent plates of dark
        /// <paramref name="metal"/> for armor, plus dust. No glow.
        /// </summary>
        public static void Fragments(Vector3 center, Vector3 ground, bool metal = false)
        {
            Rubble.Spray(ground, Vector3.up, metal ? 3 : 9, metal ? 0.6f : 0.9f);
            var wood = VfxKit.Burst(center, Quaternion.identity, new BurstSpec
            {
                Count = metal ? 14 : 16, ColorA = Color.white, ColorB = Color.white, Speed = new Vector2(1.5f, 4.5f),
                Size = new Vector2(0.08f, 0.2f), Life = new Vector2(1.6f, 2.6f), Gravity = 1.2f, Radius = 0.35f,
                Material = metal ? ArmorMat : WoodMat
            });
            var r = wood.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = metal ? PlateMesh : ShardMesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var main = wood.main;
            main.startSize3D = true;
            main.startSizeX = metal ? new ParticleSystem.MinMaxCurve(0.1f, 0.26f) : new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
            main.startSizeY = metal ? new ParticleSystem.MinMaxCurve(0.1f, 0.3f) : new ParticleSystem.MinMaxCurve(0.14f, 0.38f);
            main.startSizeZ = metal ? new ParticleSystem.MinMaxCurve(0.1f, 0.22f) : new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rot = wood.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-5f, 5f);
            rot.y = new ParticleSystem.MinMaxCurve(-5f, 5f);
            rot.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
            var col = wood.colorOverLifetime;
            col.enabled = false;
            var size = wood.sizeOverLifetime;
            size.enabled = false;
            VfxKit.Collide(wood, 0.3f, 0.5f);
            DustRing(ground, Vector3.up, 1.1f);
        }

        private static Material armorMat;

        private static Material ArmorMat
        {
            get
            {
                if (armorMat) return armorMat;
                // Tarnished gilt steel, like the suit. Not fully metallic: under a dim sky that reads as flat black.
                armorMat = VfxKit.MakeLit(new Color(0.36f, 0.3f, 0.19f), Color.black, 0.55f);
                armorMat.SetFloat("_Metallic", 0.65f);
                return armorMat;
            }
        }

        private static Mesh plate;

        /// <summary>A torn, bent armor plate about one unit across: curved, ragged outline, thin but solid.</summary>
        private static Mesh PlateMesh
        {
            get
            {
                if (plate) return plate;
                var outline = new[]
                {
                    new Vector2(-0.5f, -0.38f), new Vector2(-0.08f, -0.5f), new Vector2(0.42f, -0.34f), new Vector2(0.5f, 0.1f),
                    new Vector2(0.24f, 0.5f), new Vector2(-0.12f, 0.33f), new Vector2(-0.44f, 0.42f)
                };
                int n = outline.Length;
                var v = new System.Collections.Generic.List<Vector3>();
                var t = new System.Collections.Generic.List<int>();
                Vector3 P(Vector2 p, float side) => new Vector3(p.x, p.y, 0.6f * (p.x * p.x - 0.12f) + side * 0.045f);
                // Own vertices per face, so the edges stay crisp.
                void Tri(Vector3 a, Vector3 b, Vector3 c)
                {
                    t.Add(v.Count); v.Add(a); t.Add(v.Count); v.Add(b); t.Add(v.Count); v.Add(c);
                }
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = outline[i], b = outline[(i + 1) % n];
                    Tri(P(Vector2.zero, -1f), P(b, -1f), P(a, -1f));
                    Tri(P(Vector2.zero, 1f), P(a, 1f), P(b, 1f));
                    Tri(P(a, -1f), P(b, -1f), P(b, 1f));
                    Tri(P(a, -1f), P(b, 1f), P(a, 1f));
                }
                plate = new Mesh { name = "HS_Plate" };
                plate.SetVertices(v);
                plate.SetTriangles(t, 0);
                plate.RecalculateNormals();
                plate.RecalculateBounds();
                return plate;
            }
        }

        /// <summary>
        /// A standing slab of rock built from overlapping boulders: thick, jagged at the top, never the
        /// same twice. <paramref name="size"/> is (thickness, height, width); the pivot is its center.
        /// </summary>
        public static Transform RockSlab(Transform parent, Vector3 size, Material mat)
        {
            var root = new GameObject("Slab").transform;
            root.SetParent(parent, false);
            void Stone(Vector3 at, Vector3 s)
            {
                var mesh = BigRock(out _, out _);
                var stone = MeshObject("Stone", root, mesh, mat, Vector3.Scale(size, s));
                stone.localPosition = Vector3.Scale(size, at);
                stone.localRotation = Quaternion.Euler(Random.Range(-18f, 18f), Random.Range(-35f, 35f), Random.Range(-18f, 18f));
            }
            // Heavy foot, two courses, uneven crown.
            Stone(new Vector3(0f, -0.34f, 0f), new Vector3(1.25f, 0.42f, 1.05f));
            Stone(new Vector3(0.05f, -0.1f, -0.22f), new Vector3(1f, 0.4f, 0.62f));
            Stone(new Vector3(-0.05f, -0.06f, 0.24f), new Vector3(0.95f, 0.46f, 0.6f));
            Stone(new Vector3(0f, 0.18f, -0.08f), new Vector3(0.92f, 0.44f, 0.64f));
            Stone(new Vector3(Random.Range(-0.1f, 0.1f), 0.36f, Random.Range(-0.28f, -0.1f)), new Vector3(0.7f, 0.34f, 0.36f));
            Stone(new Vector3(Random.Range(-0.1f, 0.1f), 0.28f, Random.Range(0.18f, 0.32f)), new Vector3(0.66f, 0.3f, 0.34f));
            return root;
        }

        private static Material woodMat;
        private static Material WoodMat => woodMat ? woodMat : woodMat = VfxKit.MakeLit(new Color(0.24f, 0.15f, 0.08f), Color.black, 0.1f);

        private static Material fireBodyMat;

        /// <summary>
        /// The flame sheet alpha-blended: additive fire washes out against a bright sky, this keeps a
        /// solid orange body there. Falls back to <see cref="FlameMat"/> without the rendered sheet.
        /// </summary>
        public static Material FireBodyMat
        {
            get
            {
                Sync();
                if (fireBodyMat) return fireBodyMat;
                if (!HasRealFire) return FlameMat;
                fireBodyMat = VfxKit.MakeParticleMaterial("HS_FireBody", Lib.fireFlipbook, false, 2f);
                VfxKit.EnableFrameBlend(fireBodyMat);
                VfxKit.Register(fireBodyMat, VfxKit.Kind.Flame, LibGrid, true);
                VfxKit.EnableSoft(fireBodyMat, 0f, 0.4f);
                return fireBodyMat;
            }
        }

        /// <summary>Flames licking up a solid burning body (pivot at its center).</summary>
        public static void FireCling(Transform body, float height, float width)
        {
            var flames = VfxKit.Emitter(body, FireBodyMat, 45f, new Vector2(0.35f, 0.6f), new Vector2(0f, 0.2f),
                new Vector2(0.45f, 0.9f), new Color(1f, 0.5f, 0.18f, 0.8f), new Color(0.75f, 0.22f, 0.05f, 0.65f), false, width * 0.4f);
            flames.transform.localPosition = Vector3.down * height * 0.1f;
            var shape = flames.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(width * 0.3f, height * 0.6f, width * 0.8f);
            var main = flames.main;
            main.gravityModifier = -0.35f;
        }

        /// <summary>A scorch mark left where a moving fire passed, optionally still smoking.</summary>
        public static void ScorchTrail(Vector3 point, float size, bool smolder)
        {
            if (!WorldFx.FindGround(point, 2.5f, out var ground, out var normal)) return;
            Vector2 j = Random.insideUnitCircle * size * 0.14f;
            GroundMark.Spawn(ground + new Vector3(j.x, 0f, j.y), normal, BurnTex, false,
                new Color(1f, 1f, 1f, Random.Range(0.6f, 0.8f)), size * Random.Range(0.7f, 1.25f), Random.Range(0f, 360f), 30f);
            if (smolder) Smolder(ground, size * 0.3f, 3.5f);
        }

        private static Texture2D burn;

        /// <summary>Ragged, soft-edged burnt patch without a center or rays, made to be overlapped into a streak.</summary>
        public static Texture2D BurnTex => burn ? burn : burn = Make(256, "HS_Burn", (u, v) =>
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            float ragged = r + (Fbm(u * 5f + 21f, v * 5f + 8f, 5) - 0.5f) * 1.3f;
            float grain = Fbm(u * 14f + 3f, v * 14f + 31f, 3);
            float a = Smooth(0.85f, 0.2f, ragged) * Smooth(1f, 0.75f, r) * Mathf.Lerp(0.6f, 1f, Smooth(0.35f, 0.65f, grain));
            float c = Mathf.Lerp(0.012f, 0.06f, grain);
            return new Color(c, c * 0.88f, c * 0.78f, a);
        }, TextureWrapMode.Clamp);

        /// <summary>
        /// The wake of a fast fire blade: tongues and churn dropped by distance travelled (never gaps,
        /// whatever the swing speed), a little soot above.
        /// </summary>
        public static void FireCrescent(Transform blade, float scale)
        {
            ParticleSystem Wake(ParticleSystem ps, float perMeter)
            {
                if (ps == null) return null;
                var em = ps.emission;
                em.rateOverTime = 0f;
                em.rateOverDistance = perMeter;
                return ps;
            }

            var flames = Wake(VfxKit.Emitter(blade, FlameMat, 0f, new Vector2(0.2f, 0.4f), new Vector2(0f, 0.3f),
                new Vector2(0.4f, 0.85f) * scale, new Color(1f, 0.72f, 0.45f, 0.65f), new Color(0.95f, 0.4f, 0.16f, 0.5f), false,
                0.12f * scale), 14f);
            var fm = flames.main;
            fm.gravityModifier = -0.25f;
            Wake(ChurnEmitter(blade, 0f, new Vector2(0.2f, 0.35f), new Vector2(0f, 0.2f), new Vector2(0.35f, 0.7f) * scale, false,
                0.08f * scale), 5f);
            var soot = Wake(VfxKit.Emitter(blade, SmokeMat, 0f, new Vector2(0.7f, 1.3f), new Vector2(0f, 0.3f),
                new Vector2(0.45f, 0.9f) * scale, new Color(0.2f, 0.13f, 0.1f, 0.4f), new Color(0.12f, 0.09f, 0.08f, 0.3f), false,
                0.15f * scale), 2.5f);
            var sm = soot.main;
            sm.gravityModifier = -0.08f;
            Behind(soot);
        }
    }

    /// <summary>
    /// A rooted, twisting column (the realistic Storm). Its tongues are particles whose positions are
    /// written every frame from their age, so the column stays whole while it travels: braided strands
    /// that rise faster the higher they get, spin faster near the axis and tear apart at the top.
    /// Soot and embers live in world space and are left behind. With <c>fire</c> off it is only a
    /// pale column of the same shape.
    /// </summary>
    public class Whirl : MonoBehaviour
    {
        private enum Part { Body, Churn, Skirt, Dust }

        private class Layer
        {
            public Part Part;
            public ParticleSystem Ps;
            public float Rate, Owed, SizeMul = 1f;
        }

        private const int Strands = 3;
        private readonly System.Collections.Generic.List<Layer> layers = new System.Collections.Generic.List<Layer>();
        private static readonly ParticleSystem.Particle[] Buffer = new ParticleSystem.Particle[1024];

        private ParticleSystem smoke, embers;
        private float height, scale, smokeOwed, emberOwed, clock;
        private float grow, thin;
        private Vector3 travel;
        private bool fire, released, storm;
        private Color colorA, colorB;
        private int matter; // 0 = none of these, 1 = water, 2 = ice, 3/4 = dry dust, 5 = holy light

        /// <param name="storm">Without fire: a dark dust column with a skirt on the ground and dust left behind.</param>
        /// <param name="matter">1 = waterspout, 2 = blizzard column (colors are ignored).</param>
        public static Whirl Spawn(Transform parent, float height, float scale, bool fire, Color a, Color b, bool storm = false,
            int matter = 0)
        {
            var go = new GameObject("Whirl");
            go.transform.SetParent(parent, false);
            var w = go.AddComponent<Whirl>();
            w.height = height;
            w.scale = scale;
            w.fire = fire;
            w.colorA = a;
            w.colorB = b;
            w.storm = storm && !fire;
            w.matter = matter;
            w.Build();
            return w;
        }

        private void Build()
        {
            float density = Mathf.Sqrt(scale);
            if (matter == 5)
            {
                // Light: circling grains, thin luminous haze, no dark matter at all.
                Add(Part.Body, VfxArt.HolyHazeMat, 45f * density, new Vector2(1f, 1.5f), colorA, colorB);
                Grains(Part.Body, 190f * density, new Vector2(0.9f, 1.6f), 0.055f);
                Grains(Part.Skirt, 80f * density, new Vector2(0.7f, 1.2f), 0.065f);
                Add(Part.Dust, VfxArt.HolyHazeMat, 9f * density, new Vector2(1.2f, 1.8f), colorA, colorB);
                return;
            }
            if (matter == 1)
            {
                // Waterspout: torn water carried round the column, spray at the foot, dull mist above.
                Water(Part.Body, 130f * density, new Vector2(0.6f, 1f), 0.25f, 0.9f, 0.36f);
                Water(Part.Body, 90f * density, new Vector2(0.6f, 0.9f), 0.7f, 1f, 0.09f);
                Add(Part.Body, VfxArt.SmokeMat, 30f * density, new Vector2(0.8f, 1.2f), new Color(0.68f, 0.75f, 0.8f, 0.2f),
                    new Color(0.4f, 0.47f, 0.54f, 0.15f));
                Add(Part.Skirt, VfxArt.SprayMat, 45f * density, new Vector2(0.5f, 0.8f), new Color(0.92f, 0.96f, 1f, 0.8f),
                    new Color(0.7f, 0.77f, 0.83f, 0.6f));
                Add(Part.Dust, VfxArt.SprayMat, 14f * density, new Vector2(0.8f, 1.2f), new Color(0.8f, 0.86f, 0.9f, 0.6f),
                    new Color(0.6f, 0.67f, 0.74f, 0.45f));
                smoke = World(VfxArt.SmokeMat, new Vector2(1.6f, 2.8f), 0.02f);
                VfxArt.Behind(smoke);
                return;
            }
            if (matter == 2)
            {
                // Blizzard: mostly hard grains and clots of snow whipping round, very little fog.
                Add(Part.Body, VfxArt.SmokeMat, 28f * density, new Vector2(0.8f, 1.2f), new Color(0.55f, 0.66f, 0.78f, 0.2f),
                    new Color(0.26f, 0.35f, 0.47f, 0.18f));
                Add(Part.Body, VfxArt.SprayMat, 85f * density, new Vector2(0.5f, 0.8f), new Color(0.9f, 0.95f, 1f, 0.8f),
                    new Color(0.6f, 0.7f, 0.82f, 0.65f));
                layers[layers.Count - 1].SizeMul = 0.45f;
                Water(Part.Body, 330f * density, new Vector2(0.5f, 0.9f), 0.7f, 1f, 0.055f);
                Water(Part.Skirt, 80f * density, new Vector2(0.5f, 0.8f), 0.7f, 1f, 0.09f);
                Add(Part.Dust, VfxArt.SprayMat, 22f * density, new Vector2(0.8f, 1.2f), new Color(0.82f, 0.88f, 0.94f, 0.55f),
                    new Color(0.55f, 0.64f, 0.74f, 0.4f));
                layers[layers.Count - 1].SizeMul = 0.5f;
                smoke = World(VfxArt.SprayMat, new Vector2(0.4f, 1f), 0.25f);
                VfxArt.Behind(smoke);
                VfxKit.AddNoise(smoke, 0.35f, 0.5f);
                return;
            }
            if (storm && matter >= 3)
            {
                // Dry dust devil (3) or tornado (4): pale lit dust in the caller's colors.
                float thick = matter == 3 ? 1f : 0.75f;
                var foot = new Color(colorA.r, colorA.g, colorA.b, colorA.a * 1.3f);
                Add(Part.Body, VfxArt.EarthDustMat, (matter == 3 ? 100f : 150f * thick) * density, new Vector2(0.9f, 1.3f), colorA, colorB);
                if (matter == 3)
                {
                    // Earth: torn dust (later, broken frames of the sheet) with chips of stone whipping in it.
                    var torn = layers[layers.Count - 1].Ps.textureSheetAnimation;
                    torn.startFrame = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                    Add(Part.Body, VfxArt.GritMat, 150f * density, new Vector2(0.6f, 1f), new Color(0.75f, 0.64f, 0.5f), new Color(0.3f, 0.25f, 0.2f));
                    var chips = layers[layers.Count - 1];
                    chips.SizeMul = 0.11f;
                    var sheet = chips.Ps.textureSheetAnimation;
                    sheet.enabled = true;
                    sheet.numTilesX = sheet.numTilesY = 2;
                    sheet.animation = ParticleSystemAnimationType.WholeSheet;
                    sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
                    sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                    var whole = chips.Ps.sizeOverLifetime;
                    whole.enabled = false;
                }
                Add(Part.Skirt,VfxArt.EarthDustMat, 36f * density, new Vector2(0.6f, 1f), foot, colorB);
                Add(Part.Dust, VfxArt.EarthDustMat, 14f * density, new Vector2(1f, 1.5f), colorA, colorB);
                smoke = World(VfxArt.EarthDustMat, new Vector2(1.6f, 3f), -0.01f);
                VfxArt.Behind(smoke);
                VfxKit.AddNoise(smoke, 0.35f, 0.5f);
                return;
            }
            if (storm)
            {
                Add(Part.Body, VfxArt.SmokeMat, 170f * density,new Vector2(0.9f, 1.3f), colorA, colorB);
                Add(Part.Skirt, VfxArt.DustMat, 40f * density, new Vector2(0.6f, 1f),
                    new Color(0.27f, 0.23f, 0.2f, 0.75f), new Color(0.16f, 0.14f, 0.13f, 0.6f));
                Add(Part.Dust, VfxArt.DustMat, 14f * density, new Vector2(1f, 1.5f),
                    new Color(0.24f, 0.21f, 0.19f, 0.6f), new Color(0.14f, 0.12f, 0.12f, 0.45f));
                smoke = World(VfxArt.SmokeMat, new Vector2(1.6f, 3f), -0.01f);
                VfxArt.Behind(smoke);
                VfxKit.AddNoise(smoke, 0.35f, 0.5f);
                return;
            }
            if (!fire)
            {
                Add(Part.Body, VfxArt.SmokeMat, 100f * density, new Vector2(0.9f, 1.3f), colorA, colorB);
                Add(Part.Dust, VfxArt.DustMat, 14f * density, new Vector2(1f, 1.5f), colorA, colorB);
                return;
            }
            Add(Part.Body, VfxArt.FireBodyMat, 120f * density, new Vector2(0.7f, 1f),
                new Color(1f, 0.46f, 0.15f, 0.95f), new Color(0.68f, 0.17f, 0.04f, 0.9f));
            Add(Part.Body, VfxArt.FlameMat, 72f * density, new Vector2(0.6f, 0.85f),
                new Color(1f, 0.58f, 0.24f, 0.55f), new Color(0.95f, 0.32f, 0.08f, 0.45f));
            if (VfxArt.ExplosionMat != null)
                Add(Part.Churn, VfxArt.ExplosionMat, 45f * density, new Vector2(0.7f, 1f),
                    new Color(0.8f, 0.6f, 0.48f, 0.9f), new Color(0.6f, 0.36f, 0.27f, 0.8f));
            Add(Part.Skirt, VfxArt.FireBodyMat, 70f * density, new Vector2(0.5f, 0.8f),
                new Color(1f, 0.52f, 0.2f, 0.85f), new Color(0.75f, 0.22f, 0.05f, 0.7f));
            Add(Part.Dust, VfxArt.DustMat, 12f * density, new Vector2(1f, 1.6f),
                new Color(0.4f, 0.33f, 0.26f, 0.4f), new Color(0.24f, 0.2f, 0.17f, 0.3f));

            smoke = World(VfxArt.SmokeMat, new Vector2(2.2f, 3.6f), -0.03f);
            VfxArt.Behind(smoke);
            VfxKit.AddNoise(smoke, 0.35f, 0.5f);
            embers = World(VfxArt.EmberMat, new Vector2(0.9f, 2.2f), -0.02f);
            VfxKit.AddNoise(embers, 0.9f, 0.9f);

            int before = transform.childCount;
            VfxArt.HazeEmitter(transform, 1.5f * scale, 7f);
            // No child is added when haze is unavailable.
            if (transform.childCount > before) transform.GetChild(before).localPosition = Vector3.up * height * 0.45f;
        }

        private void Grains(Part part, float rate, Vector2 life, float sizeMul)
        {
            Add(part, VfxArt.HolyGrainMat, rate, life, VfxArt.Gold(1f), VfxArt.Pale(0.8f));
            var layer = layers[layers.Count - 1];
            layer.SizeMul = sizeMul;
            VfxKit.FadeOut(layer.Ps);
        }

        private void Water(Part part, float rate, Vector2 life, float foamA, float foamB, float sizeMul)
        {
            Add(part, VfxArt.WaterDropMat, rate, life, VfxArt.Wet(foamA), VfxArt.Wet(foamB));
            var layer = layers[layers.Count - 1];
            layer.SizeMul = sizeMul;
            VfxArt.AsWater(layer.Ps);
        }

        private void Add(Part part, Material mat, float rate, Vector2 life, Color a, Color b)
        {
            var ps = VfxKit.Emitter(transform, mat, 0f, life, Vector2.zero, Vector2.one, a, b, true);
            var shape = ps.shape;
            shape.enabled = false;
            var main = ps.main;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            // Mirroring would also flip the lean.
            ps.GetComponent<ParticleSystemRenderer>().flip = Vector3.zero;
            if (part == Part.Dust) VfxArt.Behind(ps);
            if (storm)
            {
                // Only the dense middle of the smoke sheet, or the column is mostly thin air.
                var sheet = ps.textureSheetAnimation;
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.3f));
            }
            if (fire &&(part == Part.Body || part == Part.Skirt))
            {
                // The sheet's own slow fade-in would leave the foot of the column empty.
                var col = ps.colorOverLifetime;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var sol = ps.sizeOverLifetime;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.9f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.6f)));
            }
            layers.Add(new Layer { Part = part, Ps = ps, Rate = rate });
        }

        /// <summary>A free-standing world system fed by hand, so what it left behind outlives the column.</summary>
        private static ParticleSystem World(Material mat, Vector2 life, float gravity)
        {
            var ps = VfxKit.NewSystem("WhirlWake", mat);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.gravityModifier = gravity;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            VfxKit.OverLife(ps, mat);
            ps.Play();
            return ps;
        }

        /// <param name="ground">Foot of the column.</param>
        /// <param name="growth">0..1, rising out of the ground.</param>
        /// <param name="thinning">0..1, necking and lifting off at the end.</param>
        public void Tick(Vector3 ground, Vector3 velocity, float growth, float thinning)
        {
            transform.position = ground;
            travel = velocity;
            grow = growth;
            thin = thinning;
        }

        /// <summary>Stop feeding; soot and embers finish on their own.</summary>
        public void Release()
        {
            if (released) return;
            released = true;
            Detach(smoke);
            Detach(embers);
            foreach (var l in layers) l.Rate = 0f;
            foreach (var ps in GetComponentsInChildren<ParticleSystem>()) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        private static void Detach(ParticleSystem ps)
        {
            if (ps == null) return;
            var main = ps.main;
            main.loop = false;
            main.stopAction = ParticleSystemStopAction.Destroy;
            ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        private void OnDestroy() => Release();

        private static float Hash(uint seed, uint salt)
        {
            uint h = seed * 2654435761u + salt * 2246822519u;
            h ^= h >> 15;
            h *= 3266489917u;
            h ^= h >> 13;
            return (h & 0xffffff) / 16777215f;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            clock += dt;
            var cam = Camera.main;
            Vector3 camRight = cam != null ? cam.transform.right : Vector3.right;
            foreach (var l in layers)
            {
                // Hidden once it has lifted off.
                l.Owed += l.Rate * dt * (1f - thin * 0.7f);
                int n = (int)l.Owed;
                if (n > 0 && !released)
                {
                    l.Owed -= n;
                    l.Ps.Emit(n);
                }
                int count = l.Ps.GetParticles(Buffer);
                for (int i = 0; i < count; i++)
                {
                    float spun = Buffer[i].rotation;
                    Place(l.Part, ref Buffer[i], camRight);
                    if (matter == 0 || matter == 4 || matter == 3 && l.SizeMul == 1f) continue;
                    Buffer[i].startSize *= l.SizeMul;
                    Buffer[i].rotation = spun; // water and ice have no up
                }
                l.Ps.SetParticles(Buffer, count);
            }
            if (!released && fire) Wake(dt);
            if (!released && storm) Cloud(dt);
            if (!released && (matter == 1 || matter == 2)) Mantle(dt);
        }

        /// <summary>Sideways offset of the column at height fraction h: it trails the travel and sways.</summary>
        private Vector3 Bend(float h)
        {
            Vector3 lag = -travel * (0.2f * h * h);
            float sway = 0.22f * scale * h;
            return lag + new Vector3(Mathf.Sin(h * 5f - clock * 5f) * sway, 0f, Mathf.Cos(h * 4f - clock * 4f) * sway);
        }

        private float ColumnRadius(float h) => Mathf.Lerp(0.55f, 1.35f, Mathf.Pow(h, 1.6f)) * scale * Mathf.Lerp(1f, 0.2f, thin);

        private void Place(Part part, ref ParticleSystem.Particle p, Vector3 camRight)
        {
            uint seed = p.randomSeed;
            float life = Mathf.Max(0.01f, p.startLifetime);
            float age = life - p.remainingLifetime;
            float u = Mathf.Clamp01(age / life);
            float born = clock - age;
            float q = Mathf.Sqrt(Hash(seed, 1));
            float strand = Mathf.Floor(Hash(seed, 2) * Strands) * (Mathf.PI * 2f / Strands) + (Hash(seed, 3) - 0.5f) * 0.9f;
            float omega = Mathf.Lerp(10f, 4.5f, q);
            float angle = strand + born * 3.5f + age * omega;
            float lift = thin * thin * height * 0.4f;
            float top = Mathf.Max(0.3f, height * grow);
            float shrink = Mathf.Lerp(0.45f, 1f, grow) * Mathf.Lerp(1f, 0.4f, thin);
            float h, r, y, size, rise;
            Color32 color = Color.Lerp(colorA, colorB, Hash(seed, 4));
            bool tongue = false;

            if (part == Part.Body || part == Part.Churn)
            {
                float from = Hash(seed, 5) * 0.14f;
                h = from + (1f - from) * Mathf.Pow(u, 1.3f);
                r = ColumnRadius(h) * q;
                // Tearing apart near the top.
                float tear = Mathf.Max(0f, h - 0.62f);
                r += tear * tear * 6f * Hash(seed, 6) * scale;
                size = Mathf.Lerp(0.75f, 1.6f, h) * Mathf.Lerp(0.65f, 1.35f, Hash(seed, 7)) * scale;
                if (h > 0.75f) size *= Mathf.Lerp(1f, 0.65f, (h - 0.75f) * 4f);
                if (part == Part.Churn)
                {
                    r *= 0.75f;
                    h *= 0.82f;
                    size *= 0.85f;
                }
                size *= shrink;
                if (storm) size *= 1.55f;
                // Tongues are pushed down at the foot: the sheet has an empty margin under the flame.
                y = lift + h * (top - lift * 0.5f) + size * (part == Part.Body ? Mathf.Lerp(-0.08f, 0.12f, h * 4f) : 0f);
                rise = 1.3f * Mathf.Pow(Mathf.Max(u, 0.05f), 0.3f) * top / life;
                tongue = part == Part.Body;
                if (fire && part == Part.Body)
                    color = Color32.Lerp(color, new Color(0.7f, 0.16f, 0.05f, color.a / 255f * 0.8f), Mathf.Clamp01((h - 0.45f) * 1.8f));
            }
            else
            {
                // Skirt and dust: low, drawn inward along the ground.
                float outer = Mathf.Lerp(0.9f, 1.8f, Hash(seed, 6)) * scale;
                r = Mathf.Lerp(outer, 0.2f * scale, u * u);
                angle = Hash(seed, 2) * Mathf.PI * 2f + age * Mathf.Lerp(2.5f, 7f, u);
                omega = 4f;
                size = (part == Part.Skirt ? Mathf.Lerp(0.45f, 0.95f, Hash(seed, 7)) : Mathf.Lerp(0.7f, 1.3f, Hash(seed, 7))) * scale * shrink;
                h = 0f;
                y = lift + size * (part == Part.Skirt ? 0.06f : 0.18f) + u * u * 0.4f;
                rise = 1.5f;
                tongue = part == Part.Skirt;
            }

            Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            p.position = Bend(h) + radial * r + Vector3.up * y;
            p.velocity = Vector3.zero;
            p.startSize = size;
            p.startColor = color;
            if (tongue)
            {
                // Upright, leaning a little with the spin as seen on screen.
                Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                float side = Vector3.Dot(tangent, camRight) * r * omega;
                float lean = Mathf.Clamp(Mathf.Atan2(side, rise) * Mathf.Rad2Deg, -28f, 28f);
                p.rotation = lean + (Hash(seed, 8) - 0.5f) * 14f;
            }
        }

        /// <summary>Dark cloud spilling from the top of a storm column.</summary>
        private void Cloud(float dt)
        {
            float top = Mathf.Max(0.3f, height * grow);
            smokeOwed += 14f * Mathf.Sqrt(scale) * grow * (1f - thin) * dt;
            while (smokeOwed >= 1f)
            {
                smokeOwed -= 1f;
                Spit(smoke, Random.Range(0.8f, 1.1f), top, new Vector2(1f, 2.2f), new Vector2(0f, 0.4f), new Vector2(1.6f, 2.8f) * scale,
                    Color.Lerp(colorA, colorB, Random.value));
            }
        }

        /// <summary>The dull cloud of mist or snow spilling off the top of a water or ice column.</summary>
        private void Mantle(float dt)
        {
            float top = Mathf.Max(0.3f, height * grow);
            smokeOwed += (matter == 2 ? 30f : 12f) * Mathf.Sqrt(scale) * grow * (1f - thin) * dt;
            if (matter == 2 && Random.value < 14f * dt * grow * (1f - thin))
            {
                // Lumps of broken ice torn out of the column.
                float a = Random.value * Mathf.PI * 2f, h = Random.Range(0.1f, 0.8f);
                var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                VfxArt.IceChips(transform.position + Bend(h) + radial * ColumnRadius(h) * 0.7f + Vector3.up * h * top,
                    new Vector3(-radial.z, 0.3f, radial.x), 2, new Vector2(3f, 7f), new Vector2(0.06f, 0.2f), 20f, 0.1f);
            }
            while (smokeOwed >= 1f)
            {
                smokeOwed -= 1f;
                Color c = matter == 1 ? new Color(0.45f, 0.53f, 0.6f, 0.35f) : new Color(0.68f, 0.76f, 0.83f, 0.42f);
                Spit(smoke, Random.Range(0.75f, 1.1f), top, new Vector2(1f, 2.4f), new Vector2(0f, 0.4f), new Vector2(1.2f, 2.4f) * scale,
                    c * Random.Range(0.85f, 1.05f));
            }
        }

        /// <summary>Soot twisting out of the top and embers flung off the sides.</summary>
        private void Wake(float dt)
        {
            float amount = grow * (1f - thin);
            float top = Mathf.Max(0.3f, height * grow);
            smokeOwed += 18f * Mathf.Sqrt(scale) * amount * dt;
            while (smokeOwed >= 1f)
            {
                smokeOwed -= 1f;
                Spit(smoke, Random.Range(0.65f, 1.05f), top, new Vector2(0.8f, 1.8f), new Vector2(0.6f, 1.6f), new Vector2(1.4f, 2.6f) * scale,
                    Color.Lerp(new Color(0.18f, 0.12f, 0.1f, 0.85f), new Color(0.09f, 0.07f, 0.065f, 0.7f), Random.value));
            }
            emberOwed += 70f * scale * amount * dt;
            while (emberOwed >= 1f)
            {
                emberOwed -= 1f;
                Spit(embers, Random.Range(0.05f, 0.95f), top, new Vector2(1.8f, 4.5f), new Vector2(0.5f, 2.8f), new Vector2(0.025f, 0.065f),
                    Color.Lerp(VfxArt.EmberHot, VfxArt.EmberCool, Random.value * 0.6f));
            }
        }

        private void Spit(ParticleSystem ps, float h, float top, Vector2 swirl, Vector2 up, Vector2 size, Color color)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
            var e = new ParticleSystem.EmitParams
            {
                position = transform.position + Bend(h) + radial * ColumnRadius(h) * 0.7f + Vector3.up * h * top,
                velocity = tangent * Random.Range(swirl.x, swirl.y) + radial * Random.Range(0.1f, 0.7f) + Vector3.up * Random.Range(up.x, up.y) +
                           travel * 0.25f,
                startSize = Random.Range(size.x, size.y),
                startColor = color
            };
            ps.Emit(e, 1);
        }
    }
}
