using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Something natural that closes a way: a boat, a fence, shields.</summary>
    public sealed class WarGate : MonoBehaviour
    {
        [SerializeField] private Collider block;
        [SerializeField] private Transform look;
        private bool closed;
        private float shown;
        private Vector3 home;
        private bool ready;

        public bool Closed => closed;

        private void Prepare()
        {
            if (ready) return;
            ready = true;
            if (look != null) home = look.localPosition;
        }

        public void Set(bool value, bool atOnce = false)
        {
            Prepare();
            closed = value;
            if (block != null) block.enabled = value;
            if (atOnce) shown = value ? 1f : 0f;
            Place();
        }

        private void Update()
        {
            float target = closed ? 1f : 0f;
            if (Mathf.Approximately(shown, target)) return;
            shown = Mathf.MoveTowards(shown, target, Time.deltaTime * 2.5f);
            Place();
        }

        private void Place()
        {
            if (look == null) return;
            look.gameObject.SetActive(shown > 0.01f);
            look.localPosition = home + Vector3.down * (3f * (1f - Mathf.SmoothStep(0f, 1f, shown)));
        }
    }
}
