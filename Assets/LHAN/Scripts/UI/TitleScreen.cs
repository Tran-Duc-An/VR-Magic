using LHAN.Campaign;
using LHAN.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>GDD §6.6: the main menu over the live courtyard. Two ways to play, then help, settings and the way out.</summary>
    public sealed class TitleScreen : MenuList
    {
        private TMP_Text dungeonLine, campaignLine;

        private void Awake()
        {
            var menu = UiFactory.SidePanel(transform, 1060f, 0.9f);
            UiFactory.Text(menu, "Title", Strings.HubTitle, new Vector2(800f, 150f), new Vector2(0f, 330f),
                UiTheme.HeroSize, UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Text(menu, "Subtitle", Strings.HubSubtitle, new Vector2(800f, 60f), new Vector2(0f, 232f),
                36, UiTheme.Ink, TextAlignmentOptions.Center, true);
            UiFactory.Image(menu, "Divider", new Vector2(640f, 24f), new Vector2(0f, 176f), "divider_ornate_gold", null, true);
            SetRows(Mode(menu, "Dungeon", Strings.ModeDungeon, 82f, out dungeonLine), Mode(menu, "Campaign", Strings.ModeCampaign, -46f, out campaignLine),
                UiFactory.Button(menu, "HowToPlay", Strings.TitleHowTo, new Vector2(560f, 72f), new Vector2(0f, -164f), 28),
                UiFactory.Button(menu, "Settings", Strings.SettingsTitle, new Vector2(560f, 72f), new Vector2(0f, -248f), 28),
                UiFactory.Button(menu, "Quit", Strings.TitleQuit, new Vector2(560f, 72f), new Vector2(0f, -332f), 28));
            UiFactory.Text(menu, "Prompt", Strings.MenuHint, new Vector2(800f, 40f), new Vector2(0f, -440f),
                22, UiTheme.Muted, TextAlignmentOptions.Center, true);
        }

        private static Button Mode(Transform menu, string name, string label, float y, out TMP_Text line)
        {
            var button = UiFactory.Button(menu, name, label, new Vector2(560f, 116f), new Vector2(0f, y), 38);
            ((RectTransform)button.transform.Find("Label")).anchoredPosition = new Vector2(0f, 17f);
            line = UiFactory.Text(button.transform, "Line", string.Empty, new Vector2(500f, 32f), new Vector2(0f, -21f), 22, UiTheme.Ink, TextAlignmentOptions.Center, true);
            return button;
        }

        /// <summary>The campaign the first time, then whatever was played last.</summary>
        protected override int FirstRow
        {
            get
            {
                float best = PlayerPrefs.GetFloat(SaveData.KeyBest, 0f);
                dungeonLine.text = best > 0f ? string.Format(Strings.ModeDungeonBest, UiFactory.Clock(best)) : Strings.ModeDungeonLine;
                int won = 0;
                var campaign = CampaignDef.Load();
                var save = CampaignSave.Load();
                if (campaign != null) foreach (var war in campaign.wars) if (save.Won(war.scene)) won++;
                campaignLine.text = won > 0 ? string.Format(Strings.ModeCampaignWon, won, campaign.wars.Length) : Strings.ModeCampaignLine;
                return PlayerPrefs.GetInt(CampaignSave.KeyLastMode, 1);
            }
        }

        protected override void Activate(int row)
        {
            var run = RunManager.Instance;
            if (row == 2) HowToPlay.Begin();
            else if (row == 3) HudController.Current.OpenSettings();
            else if (row == 4) Quit();
            // Help > How to Play always shows the dungeon.
            else if (row == 0 || run != null && run.Practice) run?.ConfirmTitle();
            else run?.OpenCampaign();
        }

        protected override void Back() => Quit();

        private static void Quit() => HudController.Current.Ask(Strings.QuitQuestion, Strings.QuitLine, Strings.TitleQuit, GameMenus.Quit);
    }
}
