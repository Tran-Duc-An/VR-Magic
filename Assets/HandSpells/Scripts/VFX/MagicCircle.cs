using UnityEngine;
using UnityEngine.Rendering;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Debug helper: spawns a facing circle and a ground circle in front of the main camera on Start.</summary>
    public class MagicCircleDemo : MonoBehaviour
    {
        public float radius = 0.8f, distance = 2.2f;
        public bool ground = true;
        public Color glow = new Color(1f, 0.55f, 0.15f), accent = new Color(1f, 0.85f, 0.4f);

        private void Start() { Invoke(nameof(Go), 1.5f); }

        private void Go()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 fwd = cam.transform.forward;
            if (ground)
            {
                Vector3 gp = cam.transform.position + new Vector3(fwd.x, 0f, fwd.z).normalized * distance;
                gp.y = 0.02f;
                MagicCircle.Spawn(gp, Quaternion.LookRotation(Vector3.up, Vector3.forward), radius, glow, accent, 0f);
            }
            else
            {
                MagicCircle.Spawn(cam.transform.position + fwd * distance, Quaternion.LookRotation(-fwd), radius, glow, accent, 0f);
            }
        }
    }

    /// <summary>
    /// Elden Ring style arcane glyph circle: stacked, independently rotating rune layers (thin additive
    /// linework), angular "write-in" reveal, release pulse, fade + expand on dismiss, dust motes and a soft light.
    /// Disc normal = transform.forward. Spawn with <see cref="Spawn"/>; in charge mode drive with <see cref="SetCharge"/>.
    /// </summary>
    public class MagicCircle : MonoBehaviour
    {
        private const int Segs = 96;
        private const int LayerCount = 6; // outer, middle, inner, fragments, halo, hold ring
        private const int HoldLayer = 5;
        private static readonly float[] Speeds = { 5f, -9f, 14f, -3f, 0f, -6f };
        private static readonly float[] Gain = { 1.3f, 1.15f, 1.25f, 0.8f, 0.22f, 1.2f };
        private static readonly float[] Scale = { 1f, 1f, 1f, 1.12f, 1.02f, 1.55f };
        private static readonly float[] Start = { 0.00f, 0.12f, 0.26f, 0.40f, 0f, 0f };
        // Charge mode: each layer draws in over [ChargeFrom, ChargeTo] of the charge, so the circle is
        // complete exactly when the seal arms (charge = 1). Fragments appear only once complete.
        private static readonly float[] ChargeFrom = { 0.60f, 0.30f, 0.00f, 1.00f, 0f, 0f };
        private static readonly float[] ChargeTo = { 1.00f, 0.70f, 0.40f, 1.00f, 0f, 0f };
        private static readonly bool[] Sweeps = { true, true, true, true, false, true };
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static Mesh template;
        private static readonly Material[] mats = new Material[LayerCount];
        private static int liveLights;

        private class Layer
        {
            public Transform Tf;
            public MeshRenderer Mr;
            public Mesh Mesh;
            public Color32[] Cols;
            public float Angle, Reveal, Shown = -1f;
            public int Dir;
        }

        private readonly Layer[] layers = new Layer[LayerCount];
        private MaterialPropertyBlock mpb;
        private Light lightSrc;
        private bool hasLight;
        private ParticleSystem motes;
        private ParticleSystem.EmissionModule moteEmission;

        private float radius, duration, age, dismissT, dismissTime, pulse, seed, moteBase;
        private Color glow = Color.white, accent = Color.white;
        private bool dismissing, chargeDriven;
        private float charge, hold, intensityMul = 1f;
        private float hdr = 2.2f;

        public bool IsDismissing => dismissing;

        /// <summary>Fade length used when the circle's own duration runs out.</summary>
        public float AutoFade { get; set; } = 0.55f;

        /// <summary>Circle on the given pose; disc faces rot * forward. duration &lt;= 0 keeps it until Dismiss().</summary>
        public static MagicCircle Spawn(Vector3 pos, Quaternion rot, float radius, Color glow, Color accent, float duration)
        {
            return Create(pos, rot, radius, glow, accent, duration, false);
        }

        /// <summary>Charge-mode circle: layers appear with <see cref="SetCharge"/> instead of on a timer.</summary>
        public static MagicCircle SpawnCharge(Vector3 pos, Quaternion rot, float radius, Color glow, Color accent)
        {
            return Create(pos, rot, radius, glow, accent, 0f, true);
        }

        /// <summary>Forget cached layer materials (the look changed).</summary>
        internal static void ResetMaterials() => System.Array.Clear(mats, 0, mats.Length);

        /// <summary>The realistic look keeps circles at 40% brightness.</summary>
        private static float LookGain => VfxArt.Realistic ? 0.4f : 1f;

        public static void Warmup()
        {
            VfxArt.Sync();
            RuneArt.Warmup();
            for (int i = 0; i < LayerCount; i++) _ = LayerMat(i);
            _ = Template;
        }

        private static MagicCircle Create(Vector3 pos, Quaternion rot, float radius, Color glow, Color accent, float duration, bool charge)
        {
            var go = new GameObject("MagicCircle");
            go.transform.SetPositionAndRotation(pos, rot);
            var c = go.AddComponent<MagicCircle>();
            c.Init(radius, glow, accent, duration, charge);
            return c;
        }

        /// <summary>Releases the cast: bright pulse, scale bump, burst of motes.</summary>
        public void Release()
        {
            pulse = 1f;
            float v = Mathf.Lerp(0.35f, 0.7f, Mathf.Clamp01(radius));
            ProceduralAudio.Play(SfxKind.CircleRelease, transform.position, v, 1f);
            ProceduralAudio.Play(SfxKind.Shimmer, transform.position, v * 0.6f, 1f);
            if (motes != null) motes.Emit(Mathf.RoundToInt(Mathf.Lerp(10f, 40f, Mathf.Clamp01(radius))));
        }

        /// <summary>Fades out while expanding slightly, then destroys itself.</summary>
        public void Dismiss(float fadeTime = 0.55f)
        {
            if (dismissing) return;
            dismissing = true;
            dismissTime = Mathf.Max(0.05f, fadeTime);
            if (motes != null) moteEmission.rateOverTime = 0f;
        }

        /// <summary>Charge mode: 0..1 draw-in of the arming circle. Reaching 1 (seal armed) gives a pulse.</summary>
        public void SetCharge(float value)
        {
            value = Mathf.Clamp01(value);
            if (value >= 1f && charge < 1f) pulse = Mathf.Max(pulse, 0.6f);
            charge = value;
        }

        /// <summary>Charge mode: 0..1 draw-in of the outer hold ring (Hold moves). The move fires at 1.</summary>
        public void SetHold(float value) { hold = Mathf.Clamp01(value); }
        public void SetColors(Color newGlow, Color newAccent) { glow = VfxKit.Ldr(newGlow); accent = VfxKit.Ldr(newAccent); }
        public void SetPose(Vector3 pos, Quaternion rot) { transform.SetPositionAndRotation(pos, rot); }
        public void SetBrightness(float mul) { intensityMul = mul; }

        private void Init(float r, Color g, Color a, float dur, bool chargeMode)
        {
            radius = Mathf.Max(0.02f, r);
            glow = VfxKit.Ldr(g);
            accent = VfxKit.Ldr(a);
            duration = dur;
            chargeDriven = chargeMode;
            seed = Random.value * 100f;
            mpb = new MaterialPropertyBlock();

            for (int i = 0; i < LayerCount; i++)
            {
                var go = new GameObject("Layer" + i);
                go.transform.SetParent(transform, false);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                var mesh = Instantiate(Template);
                mesh.name = "MagicCircleLayer";
                mf.sharedMesh = mesh;
                mr.sharedMaterial = LayerMat(i);
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                var l = new Layer
                {
                    Tf = go.transform, Mr = mr, Mesh = mesh, Cols = new Color32[mesh.vertexCount],
                    Angle = Random.value * 360f, Dir = i % 2 == 0 ? 1 : -1
                };
                go.transform.localPosition = new Vector3(0f, 0f, -radius * 0.012f * i);
                go.transform.localScale = Vector3.one * radius * Scale[i];
                layers[i] = l;
                SetLayerReveal(l, Sweeps[i] ? 0f : 1f);
                mr.enabled = false;
            }

            // Dust motes rising off the disc.
            float size = Mathf.Clamp(radius, 0.25f, 1.5f);
            moteBase = Mathf.Lerp(6f, 28f, Mathf.Clamp01(radius));
            motes = VfxKit.Emitter(transform, VfxKit.Soft, 0f, new Vector2(1.2f, 2.4f), Vector2.zero,
                new Vector2(0.006f, 0.016f) * size, glow, accent, false, radius * 0.85f);
            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius * 0.85f;
            shape.radiusThickness = 1f;
            var vol = motes.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.Local;
            vol.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vol.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vol.z = new ParticleSystem.MinMaxCurve(0.06f, 0.22f);
            moteEmission = motes.emission;
            moteEmission.rateOverTime = moteBase;

            if (liveLights < 3)
            {
                var lg = new GameObject("Light");
                lg.transform.SetParent(transform, false);
                lg.transform.localPosition = new Vector3(0f, 0f, radius * 0.45f);
                lightSrc = lg.AddComponent<Light>();
                lightSrc.type = LightType.Point;
                lightSrc.range = Mathf.Clamp(radius * 4f, 1.2f, 6f);
                lightSrc.shadows = LightShadows.None;
                lightSrc.intensity = 0f;
                hasLight = true;
                liveLights++;
            }
        }

        /// <summary>Drops this circle's own light, for effects whose light is rationed elsewhere.</summary>
        public void RemoveLight()
        {
            if (!hasLight) return;
            Destroy(lightSrc.gameObject);
            lightSrc = null;
            hasLight = false;
            liveLights--;
        }

        private void OnDestroy()
        {
            if (hasLight) liveLights--;
            for (int i = 0; i < LayerCount; i++)
                if (layers[i] != null && layers[i].Mesh != null) Destroy(layers[i].Mesh);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;

            float fade = 1f, expand = 1f;
            if (dismissing)
            {
                dismissT += dt;
                float u = Mathf.Clamp01(dismissT / dismissTime);
                fade = 1f - u * u;
                expand = 1f + 0.18f * (1f - (1f - u) * (1f - u));
                if (u >= 1f) { Destroy(gameObject); return; }
            }
            else if (duration > 0f && age >= duration) Dismiss(AutoFade);

            pulse = Mathf.Max(0f, pulse - dt / 0.45f);
            float flicker = 1f + 0.10f * (Mathf.PerlinNoise(age * 6.5f, seed) - 0.5f) + 0.03f * Mathf.Sin(age * 31f + seed);
            float bright = chargeDriven ? Mathf.Lerp(0.35f, 1f, charge) : 1f;
            float boost = 1f + 1.6f * pulse * pulse;
            float bump = 1f + 0.08f * pulse;
            float speedMul = 1f + 5f * pulse;
            float revealSum = 0f;

            for (int i = 0; i < LayerCount; i++)
            {
                var l = layers[i];
                float target;
                if (i == HoldLayer) target = chargeDriven ? hold : 0f;
                else if (!chargeDriven) target = Mathf.Clamp01((age - Start[i]) / 0.55f);
                else if (i == 4) target = Mathf.Clamp01(charge * 3f);
                else if (ChargeTo[i] <= ChargeFrom[i]) target = charge >= ChargeTo[i] ? 1f : 0f;
                else target = Mathf.Clamp01((charge - ChargeFrom[i]) / (ChargeTo[i] - ChargeFrom[i]));
                // Draw-in follows the gesture exactly (the circle IS the arming/hold bar); losing it retracts quickly.
                if (chargeDriven && target < l.Reveal) l.Reveal = Mathf.MoveTowards(l.Reveal, target, dt * 4f);
                else if (chargeDriven && i == 3) l.Reveal = Mathf.MoveTowards(l.Reveal, target, dt * 4f);
                else l.Reveal = target;
                float ease = l.Reveal * l.Reveal * (3f - 2f * l.Reveal);
                revealSum += ease;

                bool visible = ease > 0.001f && fade > 0.001f;
                l.Mr.enabled = visible;
                if (!visible) continue;

                l.Angle += Speeds[i] * speedMul * dt;
                l.Tf.localRotation = Quaternion.Euler(0f, 0f, l.Angle);
                float s = radius * Scale[i] * Mathf.Lerp(0.9f, 1f, ease) * expand * bump;
                l.Tf.localScale = new Vector3(s, s, s);

                if (Sweeps[i] && !Mathf.Approximately(l.Shown, ease)) SetLayerReveal(l, ease);

                Color tint = i switch
                {
                    0 => glow,
                    1 => Color.Lerp(glow, accent, 0.5f),
                    2 => Color.Lerp(glow, Color.white, 0.25f),
                    3 => accent,
                    HoldLayer => Color.Lerp(glow, accent, 0.35f),
                    _ => glow
                };
                float a = Sweeps[i] ? 1f : ease;
                float k = Gain[i] * hdr * flicker * bright * boost * intensityMul * fade * LookGain;
                mpb.SetColor(BaseColorId, new Color(tint.r * k, tint.g * k, tint.b * k, a));
                l.Mr.SetPropertyBlock(mpb);
            }

            if (hasLight && lightSrc != null)
            {
                float rev = revealSum / LayerCount;
                lightSrc.color = VfxKit.Warm(glow);
                lightSrc.intensity = Mathf.Lerp(0.5f, 2.2f, Mathf.Clamp01(radius)) * rev * fade * bright * flicker * (1f + 1.5f * pulse) * intensityMul * LookGain;
                // The charge circle hangs a hand's width from the palm.
                if (chargeDriven && VfxArt.Realistic) lightSrc.intensity *= 0.1f;
            }
            if (motes != null && !dismissing)
                moteEmission.rateOverTime = moteBase * (chargeDriven ? Mathf.Lerp(0.2f, 1f, charge) : 1f);
        }

        private void SetLayerReveal(Layer l, float reveal)
        {
            l.Shown = reveal;
            const float soft = 0.25f;
            var cols = l.Cols;
            bool rev = l.Dir < 0;
            for (int k = 0; k < Segs; k++)
            {
                float f = rev ? 1f - (k + 0.5f) / Segs : (k + 0.5f) / Segs;
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01((reveal * (1f + soft) - f) / soft) * 255f);
                var c = new Color32(255, 255, 255, a);
                cols[k * 3] = c; cols[k * 3 + 1] = c; cols[k * 3 + 2] = c;
            }
            l.Mesh.colors32 = cols;
        }

        private static Material LayerMat(int i)
        {
            VfxArt.Sync();
            if (mats[i] != null) return mats[i];
            Texture tex;
            switch (i)
            {
                case 0: tex = RuneArt.OuterTex; break;
                case 1: tex = RuneArt.MiddleTex; break;
                case 2: tex = RuneArt.InnerTex; break;
                case 3: tex = RuneArt.FragmentTex; break;
                case HoldLayer: tex = RuneArt.OuterTex; break;
                default: tex = RuneArt.HaloTex; break;
            }
            return mats[i] = VfxKit.MakeParticleMaterial("HS_MagicCircle" + i, tex, true, 1f);
        }

        private static Mesh Template
        {
            get
            {
                if (template != null) return template;
                var verts = new Vector3[Segs * 3];
                var uvs = new Vector2[Segs * 3];
                var cols = new Color32[Segs * 3];
                var tris = new int[Segs * 3];
                for (int k = 0; k < Segs; k++)
                {
                    float a0 = Mathf.PI * 2f * k / Segs, a1 = Mathf.PI * 2f * (k + 1) / Segs;
                    verts[k * 3] = Vector3.zero;
                    verts[k * 3 + 1] = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f);
                    verts[k * 3 + 2] = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
                    for (int j = 0; j < 3; j++)
                    {
                        uvs[k * 3 + j] = new Vector2(verts[k * 3 + j].x * 0.5f + 0.5f, verts[k * 3 + j].y * 0.5f + 0.5f);
                        cols[k * 3 + j] = new Color32(255, 255, 255, 255);
                        tris[k * 3 + j] = k * 3 + j;
                    }
                }
                template = new Mesh { name = "MagicCircleDisc", vertices = verts, uv = uvs, colors32 = cols, triangles = tris };
                template.bounds = new Bounds(Vector3.zero, new Vector3(2.4f, 2.4f, 0.2f));
                return template;
            }
        }
    }
}
