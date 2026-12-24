using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Nhu Nguyet: fire arrows light the floating bridge and it burns from one end to the other.</summary>
    public sealed class BridgeFire : BattleMoment
    {
        private const float ArrowsLand = 1.6f, PerPart = 0.55f, SinkAfter = 5f;
        [SerializeField] private Transform[] parts = new Transform[0];
        [SerializeField] private Flames[] fires = new Flames[0];
        [SerializeField] private Transform[] arrows = new Transform[0];
        [SerializeField] private Transform archers;
        private Vector3[] home;

        public override float HoldSeconds => 7f;

        private void Awake()
        {
            home = System.Array.ConvertAll(parts, p => p.localPosition);
            foreach (var fire in fires) fire.strength = 0f;
            foreach (var arrow in arrows) arrow.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!Started) return;
            float t = Elapsed;
            for (int i = 0; i < arrows.Length; i++)
            {
                float k = (t - i * 0.05f) / ArrowsLand;
                bool flying = k > 0f && k < 1f;
                if (arrows[i].gameObject.activeSelf != flying) arrows[i].gameObject.SetActive(flying);
                if (!flying) continue;
                Vector3 from = archers.position + new Vector3(0f, 2f, (i % 6 - 2.5f) * 1.4f), to = parts[i % parts.Length].position;
                Vector3 at = Vector3.Lerp(from, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 11f);
                Vector3 next = Vector3.Lerp(from, to, k + 0.02f) + Vector3.up * (Mathf.Sin((k + 0.02f) * Mathf.PI) * 11f);
                arrows[i].SetPositionAndRotation(at, Quaternion.LookRotation(next - at));
            }
            for (int i = 0; i < parts.Length; i++)
            {
                float burning = t - ArrowsLand - i * PerPart;
                float sink = Mathf.SmoothStep(0f, 1f, (burning - SinkAfter) / 6f);
                parts[i].localPosition = home[i] + Vector3.down * (sink * 2.4f);
                parts[i].localRotation = Quaternion.Euler(sink * (i % 2 == 0 ? 16f : -13f), 0f, sink * 9f);
                if (i < fires.Length) fires[i].strength = Mathf.Clamp01(burning / 1.2f) * (1f - Mathf.Clamp01((burning - SinkAfter - 3f) / 3f));
            }
        }
    }
}
