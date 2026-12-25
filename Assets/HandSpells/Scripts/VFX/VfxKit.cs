using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Parameters for a one-shot particle burst.</summary>
    public struct BurstSpec
    {
        public int Count;
        public Color ColorA, ColorB;
        public Vector2 Speed, Size, Life;
        public float Gravity;
        public float Radius;
        [Tooltip("0 = sphere, otherwise cone half-angle (degrees) around the burst rotation's forward.")]
        public float ConeAngle;
        public bool Stretched;
        public float Drag;
        public float Noise;
        public Material Material;
        [Tooltip("Bounce off world geometry (sparks, embers, shards).")]
        public bool Collide;
    }

    /// <summary>
    /// Procedural VFX building blocks: textures, URP particle materials and particle-system
    /// presets, all generated in code so the module has no art dependencies. Swap in authored
    /// textures/materials later without touching the effects.
    /// </summary>
    public static class VfxKit
    {
        private const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";
        private const string LitShader = "Universal Render Pipeline/Lit";

        /// <summary>How a particle material behaves over a particle's life (see <see cref="OverLife"/>).</summary>
        public enum Kind { Spark, Flame, Smoke, Blast, Ember }

        private static Texture2D softDot, hotDot, ring, beam, white;
        private static Material hot, soft, smoke, ringMat, beamMat, flat;
        private static readonly Dictionary<Material, Kind> kinds = new Dictionary<Material, Kind>();
        private static readonly Dictionary<Material, int> grids = new Dictionary<Material, int>();

        /// <summary>Soft halo with uneven breakup, so glows never read as perfect discs.</summary>
        public static Texture2D SoftDot => softDot ? softDot : softDot = MakeRadial(64, (r, x, y) =>
        {
            float n = Mathf.PerlinNoise(x * 3.1f + 5f, y * 3.1f + 9f);
            return Mathf.Pow(Mathf.Clamp01(1f - r), 2.6f) * Mathf.Lerp(0.7f, 1.2f, n);
        });
        /// <summary>Tight white-hot core with a small halo (sparks, embers, cores; stretches into streaks).</summary>
        public static Texture2D HotDot => hotDot ? hotDot : hotDot = MakeRadial(64, (r, x, y) =>
            Mathf.Exp(-r * r * 16f) + 0.22f * Mathf.Pow(Mathf.Clamp01(1f - r), 3f));
        /// <summary>Thin, broken ring: never a clean uniform circle.</summary>
        public static Texture2D Ring => ring ? ring : ring = MakeRadial(128, (r, x, y) =>
        {
            float ang = Mathf.Atan2(y, x);
            float n = Mathf.PerlinNoise(Mathf.Cos(ang) * 2.2f + 4f, Mathf.Sin(ang) * 2.2f + 4f);
            float wobble = (n - 0.5f) * 0.12f;
            float band = Mathf.Exp(-Mathf.Pow((r - 0.8f - wobble) / 0.045f, 2f));
            return band * Mathf.Lerp(0.25f, 1f, n) + 0.08f * Mathf.Exp(-Mathf.Pow((r - 0.6f) / 0.2f, 2f));
        });
        public static Texture2D BeamTex => beam ? beam : beam = MakeBeam();
        public static Texture2D White => white ? white : white = MakeRadial(4, (r, x, y) => 1f);

        /// <summary>Bright additive: cores, sparks. HDR tint so it blooms.</summary>
        public static Material Hot { get { VfxArt.Sync(); return hot ? hot : hot = MakeParticleMaterial("HS_Hot", HotDot, true, VfxArt.Realistic ? 2f : 2.4f); } }
        /// <summary>Gentle additive: glows, auras.</summary>
        public static Material Soft { get { VfxArt.Sync(); return soft ? soft : soft = MakeParticleMaterial("HS_Soft", SoftDot, true, VfxArt.Realistic ? 0.4f : 0.9f); } }
        /// <summary>Alpha-blended: dust, smoke, scorch, solid debris.</summary>
        public static Material Smoke
        {
            get
            {
                VfxArt.Sync();
                if (smoke) return smoke;
                smoke = VfxArt.Realistic ? MakeLitParticle("HS_Smoke", SoftDot, 1f) : MakeParticleMaterial("HS_Smoke", SoftDot, false, 1f);
                Register(smoke, Kind.Smoke);
                return smoke;
            }
        }
        public static Material RingMat { get { VfxArt.Sync(); return ringMat ? ringMat : ringMat = MakeParticleMaterial("HS_Ring", Ring, true, 1.5f); } }
        /// <summary>Untextured additive (shield shells).</summary>
        public static Material Flat { get { VfxArt.Sync(); return flat ? flat : flat = MakeParticleMaterial("HS_Flat", White, true, 1f); } }
        public static Material BeamMat { get { VfxArt.Sync(); return beamMat ? beamMat : beamMat = MakeParticleMaterial("HS_Beam", BeamTex, true, VfxArt.Realistic ? 1.3f : 2.2f); } }

        /// <summary>Forget cached materials (the look changed). Live objects keep the ones they hold.</summary>
        internal static void ResetMaterials() => hot = soft = smoke = ringMat = beamMat = flat = null;

        /// <summary>Lit particle materials need normals in their vertex stream.</summary>
        private static readonly HashSet<Material> litSheets = new HashSet<Material>();

        /// <summary>Tag a material: life behavior, and an optional flipbook grid (n x n frames).</summary>
        public static void Register(Material m, Kind kind, int grid = 0, bool real = false)
        {
            kinds[m] = kind;
            if (grid > 1) grids[m] = grid;
            if (real) realSheets.Add(m);
        }

        /// <summary>Materials backed by the rendered flipbooks (natural colors, frame blending, baked fade).</summary>
        private static readonly HashSet<Material> realSheets = new HashSet<Material>();
        private static readonly List<ParticleSystemVertexStream> blendStreams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend
        };

        private static readonly List<ParticleSystemVertexStream> litStreams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV
        };
        private static readonly List<ParticleSystemVertexStream> litBlendStreams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend
        };

        /// <summary>Turn on frame interpolation (needs the AnimBlend vertex stream, set up in <see cref="NewSystem"/>).</summary>
        public static void EnableFrameBlend(Material m)
        {
            m.SetFloat("_FlipbookBlending", 1f);
            m.EnableKeyword("_FLIPBOOKBLENDING_ON");
        }

        #region Textures

        private static Texture2D MakeRadial(int size, System.Func<float, float, float, float> alphaOfRadius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "HS_Radial"
            };
            float c = (size - 1) * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float r = size <= 4 ? 0f : Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(alphaOfRadius(r, dx, dy));
                if (r > 0.97f && size > 4) a *= Mathf.Clamp01((1f - r) / 0.03f);
                byte b = (byte)Mathf.RoundToInt(a * 255f);
                px[y * size + x] = new Color32(255, 255, 255, b);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }


        private static Texture2D MakeBeam()
        {
            // U runs along the beam (constant), V across it (gaussian core + wide halo).
            var tex = new Texture2D(4, 64, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "HS_Beam"
            };
            for (int y = 0; y < 64; y++)
            {
                float v = (y / 63f - 0.5f) * 2f;
                float a = Mathf.Clamp01(Mathf.Exp(-v * v * 18f) + 0.35f * Mathf.Exp(-v * v * 3f));
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return tex;
        }

        #endregion

        #region Materials

        public static Material MakeParticleMaterial(string name, Texture tex, bool additive, float intensity)
        {
            var shader = Shader.Find(ParticleShader);
            var m = new Material(shader) { name = name };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(intensity, intensity, intensity, 1f));
            return m;
        }

        /// <summary>True when the active URP asset renders a depth texture (soft particles need it).</summary>
        public static bool SoftParticlesAvailable
        {
            get
            {
                // The asmdef does not reference URP, so read the flag by reflection.
                var rp = GraphicsSettings.currentRenderPipeline;
                if (rp == null) return false;
                var prop = rp.GetType().GetProperty("supportsCameraDepthTexture");
                return prop != null && (bool)prop.GetValue(rp);
            }
        }

        /// <summary>True when the active URP asset copies the opaque scene color (heat haze needs it).</summary>
        public static bool OpaqueTextureAvailable
        {
            get
            {
                var rp = GraphicsSettings.currentRenderPipeline;
                if (rp == null) return false;
                var prop = rp.GetType().GetProperty("supportsCameraOpaqueTexture");
                return prop != null && (bool)prop.GetValue(rp);
            }
        }

        /// <summary>Fade particle edges where they intersect geometry (no-op without a depth texture).</summary>
        public static void EnableSoft(Material m, float near = 0f, float far = 0.6f)
        {
            if (!SoftParticlesAvailable) return;
            m.SetFloat("_SoftParticlesEnabled", 1f);
            m.SetFloat("_SoftParticlesNearFadeDistance", near);
            m.SetFloat("_SoftParticlesFarFadeDistance", far);
            m.SetVector("_SoftParticleFadeParams", new Vector4(near, 1f / Mathf.Max(0.001f, far - near), 0f, 0f));
            m.EnableKeyword("_SOFTPARTICLES_ON");
        }

        /// <summary>
        /// Alpha-blended smoke/dust that takes light from the scene (so flashes and fire light it up and
        /// it sits in the world instead of glowing). Falls back to unlit if Simple Lit is missing.
        /// </summary>
        public static Material MakeLitParticle(string name, Texture tex, float tint)
        {
            var shader = UseLitSmoke || VfxArt.Realistic ? Shader.Find(SimpleLitParticleShader) : null;
            if (shader == null) return MakeParticleMaterial(name, tex, false, tint);
            var m = new Material(shader) { name = name };
            litSheets.Add(m);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(tint, tint, tint, 1f));
            m.SetColor("_SpecColor", Color.black);
            m.SetFloat("_Smoothness", 0f);
            return m;
        }

        /// <summary>
        /// Realistic look: red-orange light on cool blue-grey stone reads pink, so fire light is pushed
        /// to a yellower orange. Other hues pass through unchanged.
        /// </summary>
        public static Color Warm(Color c)
        {
            if (!VfxArt.Realistic || c.r < 0.5f || c.g > c.r * 0.6f || c.g < c.b || c.b > c.r * 0.4f) return c;
            return new Color(c.r, c.r * 0.6f, c.r * 0.14f, c.a);
        }

        public static bool UseLitSmoke = false;
        private const string SimpleLitParticleShader = "Universal Render Pipeline/Particles/Simple Lit";

        /// <summary>Per-object copy of a particle material (for objects that fade their own color).</summary>
        public static Material Instance(Material source, Color tint)
        {
            var m = new Material(source);
            m.SetColor("_BaseColor", tint);
            return m;
        }

        public static Material MakeLit(Color baseColor, Color emission, float smoothness = 0.4f)
        {
            var m = new Material(Shader.Find(LitShader)) { name = "HS_Lit" };
            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.001f)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", emission);
            }
            return m;
        }

        #endregion

        #region Particle systems

        /// <summary>A stopped, blank particle system ready to configure.</summary>
        public static ParticleSystem NewSystem(string name, Material material, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.maxParticles = 2000;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = false;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            // Flipbook materials animate through their frames over each particle's life.
            if (material != null && grids.TryGetValue(material, out int g))
            {
                var tsa = ps.textureSheetAnimation;
                tsa.enabled = true;
                tsa.mode = ParticleSystemAnimationMode.Grid;
                tsa.numTilesX = g;
                tsa.numTilesY = g;
                tsa.animation = ParticleSystemAnimationType.WholeSheet;
                tsa.cycleCount = 1;
                tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
                tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.25f);
                if (realSheets.Contains(material))
                {
                    kinds.TryGetValue(material, out Kind k);
                    // Fire body loops, so any start frame is fine; smoke and blast must play from frame 0.
                    if (k == Kind.Flame) tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
                    else tsa.startFrame = new ParticleSystem.MinMaxCurve(0f);
                    if (material.IsKeywordEnabled("_FLIPBOOKBLENDING_ON"))
                        r.SetActiveVertexStreams(blendStreams);
                }
            }
            if (material != null && litSheets.Contains(material))
            {
                r.SetActiveVertexStreams(material.IsKeywordEnabled("_FLIPBOOKBLENDING_ON") ? litBlendStreams : litStreams);
                // Bend normals outward so a puff shades like a ball, not a flat card.
                r.normalDirection = 0.5f;
            }
            return ps;
        }

        /// <summary>Fade/size behavior over life, chosen by the material's registered <see cref="Kind"/>.</summary>
        public static void OverLife(ParticleSystem ps, Material mat)
        {
            kinds.TryGetValue(mat != null ? mat : Hot, out Kind k);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            var g = new Gradient();
            bool real = mat != null && realSheets.Contains(mat);
            if (real && VfxArt.Realistic && k != Kind.Ember)
            {
                if (VfxArt.PhotoSheet(ps, k)) return;
            }
            if (real && k == Kind.Flame)
            {
                // Rendered flames are upright: keep them near vertical instead of spinning them.
                var fm = ps.main;
                fm.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
                // Natural fire colors: only fade in and out, size swells then shrinks.
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.9f, 0.7f), new GradientAlphaKey(0f, 1f) });
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.7f)));
                col.color = g;
                return;
            }
            if (real && k == Kind.Blast)
            {
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f, 3f, 3f), new Keyframe(1f, 1f, 0.2f, 0.2f)));
                col.color = g;
                return;
            }
            if (real && k == Kind.Smoke)
            {
                // The sheet already thins out in its last frames; just soften the first few.
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f, 2f, 2f), new Keyframe(1f, 1f, 0.3f, 0.3f)));
                col.color = g;
                return;
            }
            switch (k)
            {
                case Kind.Ember:
                    // Cools as it drifts: bright, orange, dull red, out.
                    g.SetKeys(new[]
                        {
                            new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.6f, 0.35f), 0.35f),
                            new GradientColorKey(new Color(0.55f, 0.12f, 0.05f), 1f)
                        },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
                    sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.45f));
                    break;
                case Kind.Smoke:
                    // Swells as it rises and thins out; never pops.
                    g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.8f, 0.8f), 1f) },
                        new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
                    sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f, 3f, 3f), new Keyframe(1f, 1f, 0.3f, 0.3f)));
                    break;
                case Kind.Flame:
                    // White-hot birth, orange body, dark red tail, gone.
                    g.SetKeys(new[]
                        {
                            new GradientColorKey(new Color(1f, 0.95f, 0.8f), 0f), new GradientColorKey(new Color(1f, 0.75f, 0.4f), 0.2f),
                            new GradientColorKey(new Color(0.9f, 0.4f, 0.12f), 0.55f), new GradientColorKey(new Color(0.3f, 0.08f, 0.03f), 1f)
                        },
                        new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.8f, 0.55f), new GradientAlphaKey(0f, 1f) });
                    sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.45f)));
                    break;
                default:
                    g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.4f), new GradientAlphaKey(0f, 1f) });
                    sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f));
                    break;
            }
            col.color = g;
        }

        /// <summary>Particles bounce on world colliders (sparks, embers, shards).</summary>
        public static void Collide(ParticleSystem ps, float bounce = 0.4f, float dampen = 0.35f)
        {
            var c = ps.collision;
            c.enabled = true;
            c.type = ParticleSystemCollisionType.World;
            c.mode = ParticleSystemCollisionMode.Collision3D;
            c.dampen = dampen;
            c.bounce = bounce;
            c.lifetimeLoss = 0.1f;
            c.radiusScale = 0.5f;
            c.quality = ParticleSystemCollisionQuality.Low;
            c.maxCollisionShapes = 16;
            c.collidesWith = Physics.DefaultRaycastLayers;
        }

        public static void FadeOut(ParticleSystem ps, float peak = 1f)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(peak, 0f), new GradientAlphaKey(peak, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        public static void Shrink(ParticleSystem ps)
        {
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f));
        }

        public static void AddNoise(ParticleSystem ps, float strength, float frequency = 0.8f)
        {
            if (strength <= 0f) return;
            var n = ps.noise;
            n.enabled = true;
            n.strength = strength;
            n.frequency = frequency;
            n.scrollSpeed = 0.5f;
        }

        public static void Stretch(ParticleSystem ps, float velocityScale = 0.06f, float lengthScale = 1.2f)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = velocityScale;
            r.lengthScale = lengthScale;
        }

        /// <summary>Fire-and-forget burst that destroys itself when done.</summary>
        public static ParticleSystem Burst(Vector3 position, Quaternion rotation, BurstSpec s)
        {
            var ps = NewSystem("Burst", s.Material != null ? s.Material : Hot);
            ps.transform.SetPositionAndRotation(position, rotation);

            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(s.Life.x, s.Life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(s.Speed.x, s.Speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(s.Size.x, s.Size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(s.ColorA, s.ColorB);
            main.gravityModifier = s.Gravity;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.duration = 0.1f;

            var em = ps.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Max(1, s.Count)) });

            var shape = ps.shape;
            shape.enabled = true;
            if (s.ConeAngle > 0f)
            {
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = s.ConeAngle;
                shape.radius = Mathf.Max(0.01f, s.Radius);
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = Mathf.Max(0.01f, s.Radius);
            }

            if (s.Drag > 0f)
            {
                var lv = ps.limitVelocityOverLifetime;
                lv.enabled = true;
                lv.drag = s.Drag;
                lv.multiplyDragByParticleSize = false;
                lv.multiplyDragByParticleVelocity = true;
            }

            OverLife(ps, s.Material);
            AddNoise(ps, s.Noise);
            // Realistic embers leave a short smear, not a half-meter yellow streak next to the hand.
            if (s.Stretched && VfxArt.Realistic && s.Material == VfxArt.EmberMat) Stretch(ps, 0.014f, 1.3f);
            else if (s.Stretched) Stretch(ps);
            if (s.Collide) Collide(ps);

            ps.Play();
            return ps;
        }

        /// <summary>Looping emitter (caller stops/destroys it).</summary>
        public static ParticleSystem Emitter(Transform parent, Material material, float rate, Vector2 life, Vector2 speed,
            Vector2 size, Color a, Color b, bool localSpace, float radius = 0.05f)
        {
            var ps = NewSystem("Emitter", material, parent);
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = localSpace ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            var em = ps.emission;
            em.rateOverTime = rate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Max(0.001f, radius);

            OverLife(ps, material);
            ps.Play();
            return ps;
        }

        public static Gradient TwoColor(Color a, Color b, float alphaStart = 1f, float alphaEnd = 0f)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                new[] { new GradientAlphaKey(alphaStart, 0f), new GradientAlphaKey(alphaEnd, 1f) });
            return g;
        }

        /// <summary>LDR-safe version of an HDR color (vertex colors are clamped to 0..1 anyway).</summary>
        public static Color Ldr(Color c, float alpha = 1f)
        {
            float m = Mathf.Max(1f, c.maxColorComponent);
            return new Color(c.r / m, c.g / m, c.b / m, alpha);
        }

        public static void StopEmitting(Component root)
        {
            if (root == null) return;
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>())
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            foreach (var tr in root.GetComponentsInChildren<TrailRenderer>())
                tr.emitting = false;
        }

        #endregion
    }
}
