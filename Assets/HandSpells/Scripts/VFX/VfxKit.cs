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

        private static Texture2D softDot, ring, beam, white;
        private static Material hot, soft, smoke, ringMat, beamMat, flat;

        public static Texture2D SoftDot => softDot ? softDot : softDot = MakeRadial(64, r => Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f));
        public static Texture2D Ring => ring ? ring : ring = MakeRadial(128, r => Mathf.Exp(-Mathf.Pow((r - 0.82f) / 0.07f, 2f)) + 0.15f * Mathf.Exp(-Mathf.Pow((r - 0.6f) / 0.2f, 2f)));
        public static Texture2D BeamTex => beam ? beam : beam = MakeBeam();
        public static Texture2D White => white ? white : white = MakeRadial(4, r => 1f);

        /// <summary>Bright additive: cores, sparks. HDR tint so it blooms.</summary>
        public static Material Hot => hot ? hot : hot = MakeParticleMaterial("HS_Hot", SoftDot, true, 3f);
        /// <summary>Gentle additive: glows, auras.</summary>
        public static Material Soft => soft ? soft : soft = MakeParticleMaterial("HS_Soft", SoftDot, true, 1.2f);
        /// <summary>Alpha-blended: dust, smoke, scorch, solid debris.</summary>
        public static Material Smoke => smoke ? smoke : smoke = MakeParticleMaterial("HS_Smoke", SoftDot, false, 1f);
        public static Material RingMat => ringMat ? ringMat : ringMat = MakeParticleMaterial("HS_Ring", Ring, true, 2.5f);
        /// <summary>Untextured additive (shield shells).</summary>
        public static Material Flat => flat ? flat : flat = MakeParticleMaterial("HS_Flat", White, true, 1f);
        public static Material BeamMat => beamMat ? beamMat : beamMat = MakeParticleMaterial("HS_Beam", BeamTex, true, 3f);

        #region Textures

        private static Texture2D MakeRadial(int size, System.Func<float, float> alphaOfRadius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "HS_Radial"
            };
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = size <= 4 ? 0f : Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Clamp01(alphaOfRadius(r));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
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
            return ps;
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

            FadeOut(ps);
            Shrink(ps);
            AddNoise(ps, s.Noise);
            if (s.Stretched) Stretch(ps);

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

            FadeOut(ps);
            Shrink(ps);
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
