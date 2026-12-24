using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Thang Long: patches of the street burn in a fixed order. The middle lane never burns.</summary>
    public sealed class FireStreet : BattleMoment
    {
        private const float Step = 5f, Embers = 1.5f, Burns = 13f;
        [SerializeField] private HazardField[] patches = new HazardField[0];
        [SerializeField] private Flames[] fires = new Flames[0];
        private bool over;

        public override float HoldSeconds => 4f;

        private void Awake() => Quiet();
        protected override void OnSettle() { over = true; Quiet(); }
        /// <summary>Fighting has ended here; the fires die down.</summary>
        public void Stop() { over = true; Quiet(); }

        private void Quiet()
        {
            foreach (var patch in patches) patch.live = false;
            foreach (var fire in fires) fire.strength = 0f;
        }

        private void Update()
        {
            if (!Started || over) return;
            float round = Step * patches.Length;
            for (int i = 0; i < patches.Length; i++)
            {
                float t = Elapsed - i * Step;
                if (t >= 0f) t = Mathf.Repeat(t, Mathf.Max(round, Burns + 3f));
                bool on = t >= 0f && t < Burns;
                patches[i].live = on && t > Embers;
                if (i < fires.Length) fires[i].strength = !on ? 0f : t < Embers ? 0.14f + 0.06f * Mathf.Sin(t * 25f) : Mathf.Min(1f, (Burns - t) * 0.6f);
            }
        }
    }
}
