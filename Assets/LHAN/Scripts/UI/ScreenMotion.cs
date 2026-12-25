using UnityEngine;

namespace LHAN.UI
{
    /// <summary>
    /// How every screen comes and goes (docs/UX_FLOW.md §4): it fades in and settles from slightly too large, and fades out in
    /// place. Runs on real time, so it also works while the game stands still. Outside play mode it is instant.
    /// </summary>
    public sealed class ScreenMotion : MonoBehaviour
    {
        public const float InSeconds = 0.26f, OutSeconds = 0.14f;
        private const float StartScale = 1.045f;
        private CanvasGroup group;
        private bool visible;
        private float amount;

        public static void Set(GameObject screen, bool show)
        {
            if (screen == null) return;
            if (!screen.TryGetComponent(out ScreenMotion motion))
            {
                if (screen.activeSelf == show) return;
                motion = screen.AddComponent<ScreenMotion>();
            }
            motion.Show(show);
        }

        private void Show(bool show)
        {
            if (group == null && !TryGetComponent(out group)) group = gameObject.AddComponent<CanvasGroup>();
            if (show == visible && gameObject.activeSelf == show) return;
            if (show && !gameObject.activeSelf) amount = 0f;
            visible = show;
            group.blocksRaycasts = show;
            if (show) gameObject.SetActive(true);
            if (Application.isPlaying && (show || gameObject.activeInHierarchy)) { Apply(); return; }
            amount = show ? 1f : 0f;
            Apply();
            gameObject.SetActive(show);
        }

        private void Update()
        {
            float target = visible ? 1f : 0f;
            if (amount == target) return;
            // A long frame (a scene just loaded) must not skip the whole move.
            amount = Mathf.MoveTowards(amount, target, Mathf.Min(Time.unscaledDeltaTime, 1f / 30f) / (visible ? InSeconds : OutSeconds));
            Apply();
            if (!visible && amount == 0f) gameObject.SetActive(false);
        }

        private void Apply()
        {
            float ease = 1f - (1f - amount) * (1f - amount) * (1f - amount);
            group.alpha = ease;
            transform.localScale = Vector3.one * (visible ? Mathf.Lerp(StartScale, 1f, ease) : 1f);
        }
    }
}
