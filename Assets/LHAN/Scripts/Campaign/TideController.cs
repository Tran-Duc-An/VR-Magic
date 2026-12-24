using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>The falling river (docs/CAMPAIGN_MODE.md §5.5). It only falls; it never comes back in this battle.</summary>
    public sealed class TideController : BattleMoment
    {
        public const float HighLevel = 0.8f, LowLevel = -0.3f;
        public const float StakesLiveAt = 4f, WaveAt = 8f;
        public const float WadeSpeed = 0.85f;
        private const float GlintSeconds = 0.9f;

        [SerializeField] private Transform water;
        [SerializeField] private Transform foam;
        [SerializeField] private Transform[] yuanShips = new Transform[0];
        [SerializeField] private Transform[] tranBoats = new Transform[0];
        [SerializeField] private Material ironTips;
        [SerializeField] private HazardField stakes;

        private Quaternion[] shipUpright;
        private Vector3[] boatStart;
        private Material glint;

        public bool Falling => Started;
        public override float HoldSeconds => WaveAt;
        public override float LateLineAt => StakesLiveAt;
        public bool StakesLive => Falling && StakesLiveAfter(Elapsed);
        /// <summary>Everybody wades until the water is below the knee.</summary>
        public override float MoveMultiplier => Mathf.Lerp(1f, WadeSpeed, Mathf.InverseLerp(0.1f, HighLevel, Falling ? LevelAfter(Elapsed) : HighLevel));

        public static bool StakesLiveAfter(float seconds) => seconds >= StakesLiveAt;
        public static float LevelAfter(float seconds) => Mathf.Lerp(HighLevel, LowLevel, Mathf.SmoothStep(0f, 1f, seconds / StakesLiveAt));

        private void Awake()
        {
            shipUpright = System.Array.ConvertAll(yuanShips, s => s.localRotation);
            boatStart = System.Array.ConvertAll(tranBoats, b => b.localPosition);
            if (ironTips == null) return;
            // One copy for this play session, so the asset is never changed.
            glint = new Material(ironTips);
            glint.EnableKeyword("_EMISSION");
            foreach (var item in GetComponentsInChildren<Renderer>(true))
            {
                var shared = item.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                    if (shared[i] == ironTips) { shared[i] = glint; changed = true; }
                if (changed) item.sharedMaterials = shared;
            }
        }

        private void OnDestroy() { if (glint != null) Destroy(glint); }

        private void Update()
        {
            float t = Elapsed;
            if (stakes != null) stakes.live = StakesLive;
            // Small waves let the stake tips show now and then before the tide falls.
            float ripple = Mathf.Sin(Time.time * 1.1f) * 0.12f * (Falling ? Mathf.Clamp01(1f - t) : 1f);
            if (water != null) water.localPosition = new Vector3(0f, (Falling ? LevelAfter(t) : HighLevel) + ripple, 0f);
            if (foam != null)
            {
                foam.gameObject.SetActive(Falling && t < WaveAt);
                foam.localPosition = new Vector3(t * 5f, 0.03f, 0f);
            }
            float settle = Mathf.SmoothStep(0f, 1f, (t - StakesLiveAt) / (WaveAt - StakesLiveAt));
            for (int i = 0; i < yuanShips.Length; i++)
            {
                float roll = Falling ? settle * (i % 2 == 0 ? 14f : -11f) : Mathf.Sin(Time.time * 0.6f + i) * 1.5f;
                yuanShips[i].localRotation = shipUpright[i] * Quaternion.Euler(0f, 0f, roll);
            }
            for (int i = 0; i < tranBoats.Length; i++)
                tranBoats[i].localPosition = boatStart[i] + tranBoats[i].localRotation * Vector3.forward * (settle * 22f);
            if (glint != null)
            {
                float flash = Falling ? Mathf.Clamp01(1f - Mathf.Abs(t - StakesLiveAt - GlintSeconds * 0.3f) / GlintSeconds) : 0f;
                glint.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.55f) * (flash * 0.12f));
            }
        }
    }
}
