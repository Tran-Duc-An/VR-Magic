using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Plants and wooden things: heat ignites them, fire spreads to neighbours and burns nearby
    /// targets, water and cold put it out, wind fans it. Burnt objects stay charred, then slowly
    /// recover (light speeds that up) so the test scene resets itself.
    /// </summary>
    public class Burnable : MonoBehaviour, IEnvReactive
    {
        [Tooltip("Seconds of burning before it is charred.")]
        [SerializeField] private float fuel = 9f;
        [Tooltip("Heat needed to ignite. A full fire impact adds ~1 per power.")]
        [SerializeField] private float ignition = 0.9f;
        [SerializeField] private float spreadRadius = 2.6f;
        [Tooltip("Seconds charred before it starts recovering (0 = never).")]
        [SerializeField] private float recoverAfter = 35f;
        [SerializeField] private Color charColor = new Color(0.09f, 0.08f, 0.07f);

        private enum State { Fresh, Burning, Charred }

        private State state;
        private float heat, wet, frost, char01, burnT, charredT, flare, spreadTick, damageTick;
        private ElementDef fireSource;
        private Renderer[] renderers;
        private MaterialPropertyBlock mpb;
        private Bounds bounds;
        private ParticleSystem flames, smoke, embers;
        private Light fireLight;
        private static readonly Collider[] Near = new Collider[32];

        public bool IsBurning => state == State.Burning;

        private void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            mpb = new MaterialPropertyBlock();
            bounds = ComputeBounds();
        }

        private Bounds ComputeBounds()
        {
            var b = new Bounds(transform.position + Vector3.up * 0.5f, Vector3.one * 0.5f);
            bool first = true;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        public void React(in EnvHit hit)
        {
            float k = hit.Falloff(bounds.center) * (hit.Strong ? 1f : 0.45f);
            if (k <= 0f) return;
            // Fire only catches inside the blast itself, not in its wide shove radius.
            float kHeat = hit.Falloff(bounds.center, 1f) * (hit.Strong ? 1f : 0.45f);

            if (hit.Has(EnvFlags.Wet) || hit.Has(EnvFlags.Cold))
            {
                if (state == State.Burning) Extinguish(hit.Has(EnvFlags.Cold));
                if (hit.Has(EnvFlags.Wet)) wet = 1f;
                if (hit.Has(EnvFlags.Cold)) frost = 1f;
                heat = 0f;
            }
            if (hit.Has(EnvFlags.Heat))
            {
                if (frost > 0.2f) { frost = 0f; Steam(); }
                else if (wet > 0.25f) { wet -= 0.5f * k; Steam(); }
                else AddHeat(hit.Power * kHeat * 0.8f, hit.Element);
            }
            if (hit.Has(EnvFlags.Shock) && wet < 0.25f && frost < 0.2f)
                AddHeat(hit.Power * kHeat * 0.35f, hit.Element);
            if (hit.Has(EnvFlags.Gust) && state == State.Burning)
            {
                flare = 1.5f;
                SpreadHeat(0.3f);
            }
            if (hit.Has(EnvFlags.Radiant) && state == State.Charred)
                charredT = Mathf.Max(charredT, recoverAfter);
        }

        public void AddHeat(float amount, ElementDef source)
        {
            if (state != State.Fresh || amount <= 0f) return;
            heat += amount;
            if (source != null && ElementEnv.Of(source).HasFlag(EnvFlags.Heat)) fireSource = source;
            if (heat >= ignition) Ignite();
        }

        private void Ignite()
        {
            state = State.Burning;
            burnT = 0f;
            Vector3 size = bounds.size;
            var root = new GameObject("Fire").transform;
            root.SetParent(transform, false);
            root.position = new Vector3(bounds.center.x, bounds.min.y + size.y * 0.35f, bounds.center.z);

            flames = VfxKit.NewSystem("Flames", VfxArt.FlameMat, root);
            var main = flames.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
            float fs = Mathf.Clamp(size.magnitude * 0.12f, 0.2f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(fs * 0.7f, fs * 1.3f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            main.gravityModifier = -0.35f;
            var shape = flames.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(size.x * 0.55f, size.y * 0.45f, size.z * 0.55f);
            var col = flames.colorOverLifetime;
            col.enabled = true;
            col.color = FireGradient();
            VfxKit.Shrink(flames);
            VfxKit.AddNoise(flames, 0.4f, 1.2f);
            flames.Play();

            smoke = VfxKit.NewSystem("Smoke", VfxArt.SmokeMat, root);
            var sm = smoke.main;
            sm.loop = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            sm.startSize = new ParticleSystem.MinMaxCurve(fs * 1.5f, fs * 3f);
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.12f, 0.11f, 0.1f, 0.55f), new Color(0.25f, 0.24f, 0.23f, 0.4f));
            sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            sm.gravityModifier = -0.05f;
            var ss = smoke.shape;
            ss.enabled = true;
            ss.shapeType = ParticleSystemShapeType.Box;
            ss.scale = shape.scale * 0.6f;
            ss.position = Vector3.up * size.y * 0.4f;
            var rol = smoke.rotationOverLifetime;
            rol.enabled = true;
            rol.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var sol = smoke.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            VfxKit.FadeOut(smoke, 1f);
            VfxKit.AddNoise(smoke, 0.5f, 0.4f);
            smoke.Play();

            embers = VfxKit.Emitter(root, VfxKit.Hot, 25f * fs, new Vector2(0.8f, 1.8f), new Vector2(0.5f, 2f),
                new Vector2(0.02f, 0.04f), new Color(1f, 0.6f, 0.2f), new Color(1f, 0.3f, 0.05f), false, fs * 0.6f);
            var em = embers.main;
            em.gravityModifier = -0.25f;
            VfxKit.AddNoise(embers, 1f, 1.5f);

            var lightGo = new GameObject("FireLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = Vector3.up * size.y * 0.3f;
            fireLight = lightGo.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, 0.55f, 0.2f);
            fireLight.range = 3f + size.magnitude * 1.5f;
            fireLight.shadows = LightShadows.None;

            ProceduralAudio.Play(SfxKind.Crackle, bounds.center, 0.7f, 0.8f);
        }

        private static Gradient FireGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.12f), 0.3f),
                    new GradientColorKey(new Color(0.9f, 0.2f, 0.03f), 0.7f), new GradientColorKey(new Color(0.3f, 0.05f, 0.02f), 1f)
                },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        private void Extinguish(bool cold)
        {
            Steam();
            StopFire();
            state = char01 > 0.5f ? State.Charred : State.Fresh;
            charredT = 0f;
            heat = 0f;
            ProceduralAudio.Play(cold ? SfxKind.Chime : SfxKind.Splash, bounds.center, 0.6f, 1.3f);
        }

        private void StopFire()
        {
            if (flames != null) flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (embers != null) embers.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (smoke != null) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (fireLight != null) Destroy(fireLight.gameObject, 0.05f);
            if (flames != null) Destroy(flames.transform.parent.gameObject, 5f);
            flames = null; embers = null; smoke = null; fireLight = null;
        }

        private void Steam()
        {
            VfxKit.Burst(bounds.center, Quaternion.LookRotation(Vector3.up), new BurstSpec
            {
                Count = 14, ColorA = new Color(0.9f, 0.92f, 0.95f, 0.5f), ColorB = new Color(0.8f, 0.82f, 0.85f, 0.3f),
                Speed = new Vector2(0.5f, 1.8f), Size = new Vector2(0.5f, 1.2f) * Mathf.Clamp(bounds.size.magnitude * 0.4f, 0.4f, 1.5f),
                Life = new Vector2(1f, 2f), Gravity = -0.08f, ConeAngle = 35f, Radius = bounds.extents.magnitude * 0.4f, Drag = 1f,
                Noise = 0.4f, Material = VfxArt.SmokeMat
            });
            ProceduralAudio.Play(SfxKind.Splash, bounds.center, 0.35f, 1.6f);
        }

        private void SpreadHeat(float amount)
        {
            int n = Physics.OverlapSphereNonAlloc(bounds.center, spreadRadius, Near, Physics.AllLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var b = Near[i].GetComponentInParent<Burnable>();
                if (b != null && b != this) b.AddHeat(amount * Random.Range(0.6f, 1.2f), fireSource);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            wet = Mathf.Max(0f, wet - dt / 25f);
            frost = Mathf.Max(0f, frost - dt / 15f);
            if (state == State.Fresh) heat = Mathf.Max(0f, heat - dt * 0.15f);

            if (state == State.Burning)
            {
                burnT += dt;
                flare = Mathf.Max(0f, flare - dt);
                char01 = Mathf.Max(char01, Mathf.Clamp01(burnT / fuel));
                float life = Mathf.Sin(Mathf.Clamp01(burnT / fuel) * Mathf.PI); // grows, then dies down
                float strength = Mathf.Clamp01(0.35f + life) * (1f + flare);
                if (flames != null) { var e = flames.emission; e.rateOverTime = 14f * strength * Mathf.Clamp(bounds.size.magnitude, 0.6f, 4f); }
                if (fireLight != null)
                    fireLight.intensity = (2.5f + 1.5f * Mathf.PerlinNoise(Time.time * 9f, transform.position.x)) * strength;

                spreadTick += dt;
                if (spreadTick > 0.8f) { spreadTick = 0f; SpreadHeat(0.14f * strength); }
                damageTick += dt;
                if (damageTick > 1f)
                {
                    damageTick = 0f;
                    BurnTargets(strength);
                }
                if (burnT >= fuel)
                {
                    StopFire();
                    state = State.Charred;
                    charredT = 0f;
                }
            }
            else if (state == State.Charred && recoverAfter > 0f)
            {
                charredT += dt;
                if (charredT > recoverAfter)
                {
                    char01 = Mathf.Max(0f, char01 - dt / 6f);
                    if (char01 <= 0f) { state = State.Fresh; heat = 0f; }
                }
            }

            Color tint = Color.Lerp(Color.white, charColor, char01);
            tint = Color.Lerp(tint, tint * 0.6f, wet * 0.6f);
            tint = Color.Lerp(tint, new Color(0.85f, 0.93f, 1.1f), frost * 0.7f);
            foreach (var r in renderers)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", tint);
                r.SetPropertyBlock(mpb);
            }
        }

        private void BurnTargets(float strength)
        {
            if (fireSource == null) return;
            var traits = ElementTraits.From(fireSource, 1);
            traits.Chain = 0;
            int n = Physics.OverlapSphereNonAlloc(bounds.center, bounds.extents.magnitude + 0.8f, Near, Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
            var seen = new System.Collections.Generic.HashSet<IDamageable>();
            for (int i = 0; i < n; i++)
            {
                var d = Near[i].GetComponentInParent<IDamageable>();
                if (d != null && seen.Add(d)) SpellHits.Apply(d, 3f * strength, Vector3.zero, fireSource, traits);
            }
        }
    }
}
