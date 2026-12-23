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
            UiFactory.Image(transform, "Shade", new Vector2(4000f, 2400f), Vector2.zero, null,
                new Color(0.05f, 0.03f, 0.05f, 0.7f), true);
            UiFactory.Text(transform, "Title", Strings.HubTitle, new Vector2(1400f, 160f), new Vector2(0f, 220f),
                UiTheme.HeroSize, UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Text(transform, "Subtitle", Strings.HubSubtitle, new Vector2(1400f, 70f), new Vector2(0f, 90f),
                42, Color.white, TextAlignmentOptions.Center, true);
            var button = UiFactory.Button(transform, "Play", "PLAY", new Vector2(360f, 108f), new Vector2(0f, -160f), 42);
            button.onClick.AddListener(Confirm);
            ring = UiFactory.Image(button.transform, "HoldRing", new Vector2(330f, 12f), new Vector2(0f, -40f), null,
                UiTheme.Ember, true);
            UiFactory.SetFill(ring, 0f);
            UiFactory.Text(transform, "Prompt", Strings.TitlePrompt, new Vector2(1200f, 60f), new Vector2(0f, -300f),
                UiTheme.BodySize, Color.white, TextAlignmentOptions.Center, true);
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
