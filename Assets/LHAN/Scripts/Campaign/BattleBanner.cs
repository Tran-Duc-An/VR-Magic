using LHAN.UI;
using TMPro;
using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>One line, top centre, 3 seconds: the big moments of a battle (§10).</summary>
    public sealed class BattleBanner : MonoBehaviour
    {
        public const float Seconds = 3f;
        private TMP_Text label;
        private CanvasGroup group;
        private float until;

        private void Awake()
        {
            var layer = UiFactory.CanvasLayer(transform, "BattleBanner", 15);
            group = layer.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            var strip = UiFactory.Image(layer.transform, "Strip", new Vector2(820f, 84f), Vector2.zero, null, new Color(0.03f, 0.03f, 0.04f, 0.88f), true);
            strip.raycastTarget = false;
            var rect = strip.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -150f);
            label = UiFactory.Text(strip.transform, "Line", "", new Vector2(790f, 76f), Vector2.zero, 40, UiTheme.Ink, TextAlignmentOptions.Center, true);
        }

        public void Show(string line)
        {
            label.text = line;
            until = Time.time + Seconds;
        }

        /// <summary>Game time stands still behind a menu, so the line steps aside there and comes back for the seconds it has left.</summary>
        private void Update()
        {
            bool shown = Time.time < until && Time.timeScale > 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, shown ? 1f : 0f, Time.unscaledDeltaTime * (Time.timeScale > 0f ? 5f : 10f));
        }
    }
}
