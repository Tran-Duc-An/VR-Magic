using LHAN.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>§6.6 Title, built at runtime; shown once per launch over the Hub.</summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        private Image ring;
        private UiPoseNavigator navigator;

        private void Awake()
        {
            // Menu on a dark strip at the left, the fighters stay in view on the right.
            var strip = UiFactory.Image(transform, "Shade", new Vector2(860f, 0f), Vector2.zero, null,
                new Color(0.03f, 0.03f, 0.04f, 0.78f));
            strip.rectTransform.anchorMin = new Vector2(0f, 0f);
            strip.rectTransform.anchorMax = new Vector2(0f, 1f);
            strip.rectTransform.pivot = new Vector2(0f, 0.5f);
            strip.rectTransform.sizeDelta = new Vector2(860f, 0f);
            var menu = strip.transform;
            UiFactory.Text(menu, "Title", Strings.HubTitle, new Vector2(800f, 150f), new Vector2(0f, 200f),
                UiTheme.HeroSize, UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Text(menu, "Subtitle", Strings.HubSubtitle, new Vector2(800f, 60f), new Vector2(0f, 96f),
                36, UiTheme.Ink, TextAlignmentOptions.Center, true);
            UiFactory.Image(menu, "Divider", new Vector2(640f, 24f), new Vector2(0f, 34f), "divider_ornate_gold", null, true);
            var button = UiFactory.Button(menu, "Play", "PLAY", new Vector2(400f, 96f), new Vector2(0f, -110f), 42);
            button.onClick.AddListener(Confirm);
            ring = UiFactory.Image(button.transform, "HoldRing", new Vector2(330f, 6f), new Vector2(0f, -30f), null,
                UiTheme.Ember, true);
            UiFactory.SetFill(ring, 0f);
            UiFactory.Text(menu, "Prompt", Strings.TitlePrompt, new Vector2(800f, 44f), new Vector2(0f, -210f),
                UiTheme.BodySize, UiTheme.Muted, TextAlignmentOptions.Center, true);
        }

        public void BindNavigator(UiPoseNavigator value)
        {
            if (navigator != null)
            {
                navigator.Confirmed -= Confirm;
                navigator.HoldProgressChanged -= SetHoldProgress;
            }
            navigator = value;
            if (navigator == null) return;
            navigator.Configure(1, UiSelectionAxis.Horizontal, 0);
            navigator.Confirmed += Confirm;
            navigator.HoldProgressChanged += SetHoldProgress;
        }

        private void OnDestroy() => BindNavigator(null);

        private void SetHoldProgress(float progress) => UiFactory.SetFill(ring, progress);

        private static void Confirm()
        {
            LHAN.Audio.AudioManager.Instance?.Play(LHAN.Combat.SfxId.UiConfirm);
            RunManager.Instance?.ConfirmTitle();
        }
    }
}
