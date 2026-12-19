using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Foliage that bends: a gentle idle sway, plus a damped spring kick away from blasts.
    /// Wind spells push much harder and strip leaves. Pivot is the object's transform (its base).
    /// </summary>
    public class Swayable : MonoBehaviour, IEnvReactive
    {
        [SerializeField] private float stiffness = 14f;
        [SerializeField] private float damping = 3f;
        [SerializeField] private float maxAngle = 28f;
        [Tooltip("Idle sway amplitude, degrees.")]
        [SerializeField] private float idle = 1.2f;
        [Tooltip("Smaller = bends more (bushes ~0.5, trees ~1.5).")]
        [SerializeField] private float mass = 1f;
        [SerializeField] private bool leaves = true;
        [SerializeField] private Color leafColor = new Color(0.32f, 0.4f, 0.18f);

        /// <summary>Scene-wide breeze strength (wind spells raise it for a moment).</summary>
        public static float Breeze = 1f;
        private static float breezeBoostUntil;

        private Quaternion rest;
        private Vector2 tilt, tiltVel; // degrees, world XZ direction of lean
        private float phase, height = 1f;

        private void Awake()
        {
            rest = transform.localRotation;
            phase = Random.value * 10f;
            var b = new Bounds(transform.position, Vector3.zero);
            foreach (var r in GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            height = Mathf.Max(0.3f, b.max.y - transform.position.y);
        }

        public void React(in EnvHit hit)
        {
            Vector3 away = transform.position - hit.Point;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere.Flat();
            float k = hit.Falloff(transform.position, hit.Has(EnvFlags.Gust) ? 2.4f : 1.5f);
            if (k <= 0f) return;
            float strength = hit.Power * k * (hit.Has(EnvFlags.Gust) ? 3f : 1f) * (hit.Strong ? 1f : 0.35f) / mass;
            Vector3 d = away.normalized;
            tiltVel += new Vector2(d.x, d.z) * strength * 60f;

            if (hit.Has(EnvFlags.Gust))
            {
                breezeBoostUntil = Time.time + 2.5f;
                if (leaves && hit.Strong) Leaves(d, strength);
            }
            else if (leaves && hit.Strong && strength > 0.8f) Leaves(d, strength * 0.4f);
        }

        private void Leaves(Vector3 dir, float strength)
        {
            Color a = leafColor, b = leafColor * 0.7f;
            a.a = b.a = 1f;
            VfxKit.Burst(transform.position + Vector3.up * height * 0.6f, Quaternion.LookRotation(dir + Vector3.up * 0.4f), new BurstSpec
            {
                Count = Mathf.RoundToInt(Mathf.Clamp(8f * strength, 4f, 30f)), ColorA = a, ColorB = b,
                Speed = new Vector2(1.5f, 4.5f), Size = new Vector2(0.03f, 0.07f), Life = new Vector2(1.5f, 3f),
                Gravity = 0.15f, ConeAngle = 40f, Radius = height * 0.35f, Drag = 1.2f, Noise = 1.2f, Material = VfxKit.Smoke
            });
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Breeze = Mathf.MoveTowards(Breeze, Time.time < breezeBoostUntil ? 3.5f : 1f, dt * 1.5f);

            // Damped spring toward the idle sway target.
            float s = Time.time * 0.9f + phase;
            Vector2 target = new Vector2(Mathf.Sin(s), Mathf.Sin(s * 0.73f + 1.3f) * 0.5f) * idle * Breeze / Mathf.Sqrt(mass);
            Vector2 accel = (target - tilt) * stiffness - tiltVel * damping;
            tiltVel += accel * dt;
            tilt += tiltVel * dt;
            if (tilt.magnitude > maxAngle) { tilt = tilt.normalized * maxAngle; tiltVel *= 0.5f; }

            Vector3 lean = new Vector3(tilt.x, 0f, tilt.y);
            float angle = lean.magnitude;
            Quaternion q = angle > 0.001f ? Quaternion.AngleAxis(angle, Vector3.Cross(Vector3.up, lean / angle)) : Quaternion.identity;
            var parent = transform.parent;
            Quaternion world = q * (parent != null ? parent.rotation * rest : rest);
            transform.rotation = world;
        }
    }
}
