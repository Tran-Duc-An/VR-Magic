using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>A checkpoint: the flag climbs its pole when the player arrives.</summary>
    public sealed class WarBanner : MonoBehaviour
    {
        public const float Reach = 5f;
        [SerializeField] private Transform flag;
        [SerializeField] private float height = 4.2f;
        private bool raised;
        private float shown;

        public void Raise(bool atOnce)
        {
            raised = true;
            if (atOnce) shown = 1f;
        }

        private void Update()
        {
            if (flag == null) return;
            shown = Mathf.MoveTowards(shown, raised ? 1f : 0f, Time.unscaledDeltaTime * 0.8f);
            flag.localPosition = new Vector3(flag.localPosition.x, Mathf.Lerp(1f, height, Mathf.SmoothStep(0f, 1f, shown)), flag.localPosition.z);
            flag.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 2.3f) * 9f, 0f);
        }
    }
}
