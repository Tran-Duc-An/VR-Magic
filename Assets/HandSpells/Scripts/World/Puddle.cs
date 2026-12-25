using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Standing water. Soaks whoever stands in it (Wet), conducts lightning to everyone in it,
    /// freezes into an ice sheet with cold, evaporates (or melts) with heat. Water spells leave
    /// temporary puddles, so Water → Lightning works anywhere.
    /// </summary>
    public class Puddle : MonoBehaviour, IEnvReactive
    {
        [SerializeField] private float radius = 1.2f;
        [Tooltip("0 = permanent (refills after drying).")]
        [SerializeField] private float lifetime;
        [SerializeField] private bool startFrozen;

        private static readonly List<Puddle> All = new List<Puddle>();
        private static readonly Collider[] Near = new Collider[32];

        private enum State { Water, Frozen, Dry }

        private State state;
        private Material mat;
        private Transform surface;
        private float age, soakTick, stateTime, level = 1f;
        private bool electrified;

        public static bool AnyNear(Vector3 p, float r)
        {
            foreach (var pd in All)
                if (pd != null && (pd.transform.position - p).sqrMagnitude < (pd.radius + r) * (pd.radius + r) * 0.5f) return true;
            return false;
        }

        public static Puddle SpawnTemporary(Vector3 ground, float radius, float lifetime, bool frozen)
        {
            var go = new GameObject("Puddle (spell)");
            go.transform.position = ground;
            var p = go.AddComponent<Puddle>();
            p.radius = radius;
            p.lifetime = lifetime;
            p.startFrozen = frozen;
            p.level = 0f; // spreads in
            return p;
        }

        private void Awake()
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Surface";
            surface = q.transform;
            surface.SetParent(transform, false);
            surface.localPosition = Vector3.up * 0.018f;
            surface.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            mat = new Material(VfxArt.WaterMat);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.5f;
            All.Add(this);
        }

        private void Start()
        {
            trigger.radius = radius;
            if (startFrozen) Freeze();
            ApplyLook();
        }

        private SphereCollider trigger => GetComponent<SphereCollider>();

        private void OnDestroy()
        {
            All.Remove(this);
            if (mat != null) Destroy(mat);
        }

        public void React(in EnvHit hit)
        {
            if (state == State.Dry)
            {
                // Water refills a dried puddle; nothing else affects it.
                if (hit.Has(EnvFlags.Wet) && hit.Strong) { state = State.Water; stateTime = 0f; age = 0f; }
                return;
            }
            if (hit.Has(EnvFlags.Shock) && state == State.Water && !electrified) StartCoroutine(Electrify(hit));
            if (hit.Has(EnvFlags.Cold) && state == State.Water) Freeze();
            if (hit.Has(EnvFlags.Heat))
            {
                if (state == State.Frozen) Melt();
                else if (hit.Strong) StartCoroutine(Evaporate());
            }
            if (hit.Has(EnvFlags.Wet) && state == State.Water) { age = 0f; level = 1f; }
        }

        private IEnumerator Electrify(EnvHit hit)
        {
            electrified = true;
            var traits = ElementTraits.From(hit.Element, 1);
            traits.Chain = 0;
            Color c = VfxKit.Ldr(hit.Element != null ? hit.Element.glow : new Color(0.6f, 0.7f, 1f));
            // Realistic: the water carries arcs, it does not light up as a sheet.
            if (!VfxArt.Realistic)
                GroundMark.Spawn(transform.position, Vector3.up, VfxArt.SplatTex, true, VfxKit.Ldr(c, 0.8f), radius * 2.2f, 0f, 1.6f, fadeFast: true);
            ProceduralAudio.Play(SfxKind.Zap, transform.position, 0.9f, 0.8f);
            float tick = 0f;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                if (Random.value < 0.35f)
                {
                    Vector3 a = transform.position + Random.insideUnitSphere.Flat() * radius + Vector3.up * 0.03f;
                    Vector3 b = transform.position + Random.insideUnitSphere.Flat() * radius + Vector3.up * 0.03f;
                    LightningArc.Spawn(a, b, c, 0.08f);
                }
                tick -= Time.deltaTime;
                if (tick <= 0f)
                {
                    tick = 0.4f;
                    ForStanding(d =>
                    {
                        SpellHits.Apply(d, 6f * Mathf.Max(1f, hit.Power), Vector3.up * 0.5f, hit.Element, traits);
                        LightningArc.Spawn(transform.position + Vector3.up * 0.05f, d.Center, c, 0.12f);
                    });
                }
                yield return null;
            }
            electrified = false;
        }

        private void Freeze()
        {
            state = State.Frozen;
            stateTime = 0f;
            ApplyLook();
            ProceduralAudio.Play(SfxKind.Chime, transform.position, 0.6f, 0.8f);
        }

        private void Melt()
        {
            state = State.Water;
            stateTime = 0f;
            Steam(0.6f);
            ApplyLook();
        }

        private IEnumerator Evaporate()
        {
            if (state != State.Water) yield break;
            state = State.Dry;
            Steam(1f);
            float from = level;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                level = Mathf.Lerp(from, 0f, t / 1.5f);
                ApplyLook();
                yield return null;
            }
            level = 0f;
            stateTime = 0f;
            if (lifetime > 0f) Destroy(gameObject);
        }

        private void Steam(float amount)
        {
            VfxKit.Burst(transform.position + Vector3.up * 0.1f, Quaternion.LookRotation(Vector3.up), new BurstSpec
            {
                Count = Mathf.RoundToInt(20 * amount * radius), ColorA = new Color(0.92f, 0.93f, 0.96f, 0.45f),
                ColorB = new Color(0.8f, 0.82f, 0.86f, 0.25f), Speed = new Vector2(0.4f, 1.6f), Size = new Vector2(0.6f, 1.4f) * radius,
                Life = new Vector2(1.2f, 2.4f), Gravity = -0.06f, ConeAngle = 30f, Radius = radius * 0.8f, Drag = 1f, Noise = 0.4f,
                Material = VfxArt.SmokeMat
            });
            ProceduralAudio.Play(SfxKind.Splash, transform.position, 0.4f, 1.7f);
        }

        private void ForStanding(System.Action<IDamageable> action)
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position, radius + 0.3f, Near, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            var seen = new HashSet<IDamageable>();
            for (int i = 0; i < n; i++)
            {
                var d = Near[i].GetComponentInParent<IDamageable>();
                if (d == null || !seen.Add(d)) continue;
                Vector3 feet = d.Center; feet.y = transform.position.y;
                if ((feet - transform.position).sqrMagnitude <= (radius + 0.3f) * (radius + 0.3f)) action(d);
            }
        }

        private void ApplyLook()
        {
            if (surface == null) return;
            surface.localScale = Vector3.one * radius * 2.3f * Mathf.Lerp(0.2f, 1f, Mathf.Sqrt(level));
            if (state == State.Frozen)
            {
                // Realistic: dull grey ice on dark stone, not a white blot.
                bool real = VfxArt.Realistic;
                mat.SetColor("_BaseColor", real ? new Color(0.3f, 0.38f, 0.44f, 0.6f * level) : new Color(0.75f, 0.88f, 0.98f, 0.8f * level));
                mat.SetFloat("_Smoothness", real ? 0.82f : 0.98f);
            }
            else
            {
                mat.SetColor("_BaseColor", new Color(0.04f, 0.06f, 0.08f, 0.7f * level));
                mat.SetFloat("_Smoothness", 0.97f);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            stateTime += dt;
            if (level < 1f && state != State.Dry && (lifetime <= 0f || age < lifetime))
            {
                level = Mathf.MoveTowards(level, 1f, dt * 2.5f);
                ApplyLook();
            }

            // Ripples on water.
            if (state == State.Water && level > 0.5f)
                surface.localRotation = Quaternion.Euler(90f, surface.localEulerAngles.y + dt * 2f, 0f);

            soakTick += dt;
            if (soakTick > 1f && state == State.Water && level > 0.5f)
            {
                soakTick = 0f;
                ForStanding(d => SpellHits.AddStatus(d, new StatusApply(StatusKind.Wet, 3f), 1f, null));
            }

            if (state == State.Frozen && stateTime > 15f) Melt();
            if (state == State.Dry && lifetime <= 0f && stateTime > 20f)
            {
                state = State.Water;
                stateTime = 0f;
            }
            if (lifetime > 0f && age > lifetime && state != State.Dry)
            {
                level = Mathf.MoveTowards(level, 0f, dt * 0.8f);
                ApplyLook();
                if (level <= 0f) Destroy(gameObject);
            }
        }
    }
}
