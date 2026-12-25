using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Chi Lang: flags rise along both cliffs at once, then rocks fall on the men in the mud.</summary>
    public sealed class CliffAmbush : BattleMoment
    {
        [SerializeField] private Transform[] fighters = new Transform[0];
        [SerializeField] private float rise = 5f;
        [SerializeField] private StrikeZone rocks;
        private Vector3[] up;

        public override float HoldSeconds => 5f;
        public override float LateLineAt => 2.5f;

        private void Awake()
        {
            up = System.Array.ConvertAll(fighters, f => f.localPosition);
            Place(0f);
        }

        protected override void OnBegin() { if (rocks != null) rocks.Volley(6); }

        private void Update() { if (Started) Place(Elapsed); }

        private void Place(float t)
        {
            for (int i = 0; i < fighters.Length; i++)
                fighters[i].localPosition = up[i] + Vector3.down * (rise * (1f - Mathf.SmoothStep(0f, 1f, t / 0.9f - i * 0.03f)));
        }
    }
}
