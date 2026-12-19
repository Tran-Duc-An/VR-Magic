using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Loose object (barrier, crate, car) that blasts shove around. Needs a Rigidbody.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PhysicsProp : MonoBehaviour, IEnvReactive
    {
        [Tooltip("Impulse per unit of spell power at the blast center.")]
        [SerializeField] private float force = 180f;

        private Rigidbody body;

        private void Awake() => body = GetComponent<Rigidbody>();

        public void React(in EnvHit hit)
        {
            float k = hit.Falloff(body.worldCenterOfMass, hit.Has(EnvFlags.Gust) ? 2.2f : 1.5f);
            if (k <= 0f) return;
            float f = force * hit.Power * k * (hit.Has(EnvFlags.Gust) ? 1.8f : 1f) * (hit.Strong ? 1f : 0.15f);
            if (hit.Has(EnvFlags.Solid)) f *= 1.3f;
            Vector3 dir = body.worldCenterOfMass - hit.Point;
            dir.y = Mathf.Max(dir.y, 0f) + 0.35f * dir.magnitude;
            body.AddForceAtPosition(dir.normalized * f, body.worldCenterOfMass + Random.insideUnitSphere * 0.2f, ForceMode.Impulse);
        }
    }
}
