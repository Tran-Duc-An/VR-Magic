using LHAN.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>§6.6 Title, built at runtime; choose between the dungeon and the campaign.</summary>
    public sealed class TitleScreen : MenuList
    {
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
            SetRows(Mode(menu, "Dungeon", Strings.ModeDungeon, Strings.ModeDungeonLine, -70f), Mode(menu, "Campaign", Strings.ModeCampaign, Strings.ModeCampaignLine, -210f));
            UiFactory.Text(menu, "Prompt", Strings.TitlePrompt, new Vector2(800f, 44f), new Vector2(0f, -330f),
                UiTheme.BodySize, UiTheme.Muted, TextAlignmentOptions.Center, true);
        }

        private static Button Mode(Transform menu, string name, string label, string line, float y)
        {
            var button = UiFactory.Button(menu, name, label, new Vector2(560f, 120f), new Vector2(0f, y), 40);
            ((RectTransform)button.transform.Find("Label")).anchoredPosition = new Vector2(0f, 16f);
            UiFactory.Text(button.transform, "Line", line, new Vector2(500f, 32f), new Vector2(0f, -22f), 22, UiTheme.Ink, TextAlignmentOptions.Center, true);
            return button;
        }

        /// <summary>The campaign the first time, then whatever was played last.</summary>
        protected override int FirstRow => PlayerPrefs.GetInt(LHAN.Campaign.CampaignSave.KeyLastMode, 1);

        protected override void Activate(int row)
        {
            // Help > How to Play always shows the dungeon.
            if (row == 0 || RunManager.Instance != null && RunManager.Instance.Practice) RunManager.Instance?.ConfirmTitle();
            else RunManager.Instance?.OpenCampaign();
        }
    }
}
