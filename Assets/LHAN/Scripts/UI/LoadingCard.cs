using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>What the curtain says while the next place is made: where you are going, one tip, and how far it is.</summary>
    public sealed class LoadingCard : MonoBehaviour
    {
        private TMP_Text title, line, tip;
        private Image bar;
        private GameObject content;
        private float shown, wanted;

        public static LoadingCard Create(Transform curtain)
        {
            var rect = UiFactory.Rect(curtain, "LoadingCard", Vector2.zero, Vector2.zero, true);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var card = rect.gameObject.AddComponent<LoadingCard>();
            card.Build();
            return card;
        }

        private void Build()
        {
            UiFactory.Shade(transform, new Color(0.055f, 0.05f, 0.06f, 1f));
            content = UiFactory.Rect(transform, "Content", new Vector2(1500f, 700f), Vector2.zero, true).gameObject;
            title = UiFactory.Text(content.transform, "Title", string.Empty, new Vector2(1500f, 120f), new Vector2(0f, 90f), 82, UiTheme.Gold, TextAlignmentOptions.Center, true);
            line = UiFactory.Text(content.transform, "Line", string.Empty, new Vector2(1500f, 46f), new Vector2(0f, 10f), 30, UiTheme.Ink, TextAlignmentOptions.Center, true);
            UiFactory.Image(content.transform, "Divider", new Vector2(640f, 24f), new Vector2(0f, -40f), "divider_ornate_gold", null, true);
            UiFactory.Image(content.transform, "Track", new Vector2(560f, 8f), new Vector2(0f, -110f), null, new Color(1f, 1f, 1f, 0.12f), true);
            bar = UiFactory.Image(content.transform, "Bar", new Vector2(560f, 8f), new Vector2(0f, -110f), null, UiTheme.Ember, true);
            tip = UiFactory.Text(content.transform, "Tip", string.Empty, new Vector2(1500f, 40f), new Vector2(0f, -170f), 25, UiTheme.Muted, TextAlignmentOptions.Center, true);
            Set(null, null);
        }

        /// <summary>Without a title the curtain stays plain.</summary>
        public void Set(string place, string words)
        {
            content.SetActive(!string.IsNullOrEmpty(place));
            title.text = place ?? string.Empty;
            line.text = words ?? string.Empty;
            tip.text = Strings.LoadTips[Mathf.FloorToInt(Time.realtimeSinceStartup * 7f) % Strings.LoadTips.Length];
            shown = wanted = 0f;
            UiFactory.SetFill(bar, 0f);
        }

        public void Progress(float value) => wanted = Mathf.Max(wanted, value);

        private void Update()
        {
            if (!content.activeSelf) return;
            shown = Mathf.MoveTowards(shown, wanted, Time.unscaledDeltaTime * 1.8f);
            UiFactory.SetFill(bar, shown);
        }
    }
}
