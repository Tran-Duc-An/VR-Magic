using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Flickering low-poly fire. Children are the tongues; an optional light flickers with them.</summary>
    public sealed class Flames : MonoBehaviour
    {
        [Range(0f, 1f)] public float strength = 1f;
        [SerializeField] private Light glow;
        private Vector3[] full;
        private float phase, glowFull;

        private void Awake()
        {
            full = new Vector3[transform.childCount];
            for (int i = 0; i < full.Length; i++) full[i] = transform.GetChild(i).localScale;
            phase = Mathf.Repeat(transform.position.x * 3.7f + transform.position.z * 1.9f, 10f);
            if (glow != null) glowFull = glow.intensity;
            Update();
        }

        private void Update()
        {
            for (int i = 0; i < full.Length; i++)
            {
                var tongue = transform.GetChild(i);
                if (glow != null && tongue == glow.transform) continue;
                float n = Mathf.PerlinNoise(phase + i * 2.3f, Time.time * 3.4f);
                tongue.localScale = Vector3.Scale(full[i], new Vector3(0.75f + n * 0.4f, 0.5f + n, 0.75f + n * 0.4f)) * Mathf.Max(0.001f, strength);
                tongue.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 4f + i) * 7f, i * 70f + Time.time * 20f, Mathf.Cos(Time.time * 3.3f + i) * 7f);
            }
            if (glow != null) glow.intensity = glowFull * strength * (0.75f + 0.5f * Mathf.PerlinNoise(phase, Time.time * 5f));
        }
    }
}
