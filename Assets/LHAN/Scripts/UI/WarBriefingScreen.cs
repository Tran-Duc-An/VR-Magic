using LHAN.Core;
using TMPro;
using UnityEngine;

namespace LHAN.UI
{
    /// <summary>Who fights, why, and which soldier you are (docs/CAMPAIGN_MODE.md §3.4).</summary>
    public sealed class WarBriefingScreen : MenuList
    {
        private TMP_Text title, sides, story, soldier;

        private void Awake()
        {
            var shade = UiFactory.Image(transform, "Shade", Vector2.zero, Vector2.zero, null, new Color(0.03f, 0.03f, 0.05f, 0.84f));
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            title = UiFactory.Text(transform, "Title", string.Empty, new Vector2(1400f, 120f), new Vector2(0f, 330f), 80, UiTheme.Gold, TextAlignmentOptions.Center, true);
            sides = UiFactory.Text(transform, "Sides", string.Empty, new Vector2(1200f, 50f), new Vector2(0f, 240f), 30, UiTheme.Muted, TextAlignmentOptions.Center, true);
            UiFactory.Image(transform, "Divider", new Vector2(640f, 24f), new Vector2(0f, 190f), "divider_ornate_gold", null, true);
            story = UiFactory.Wrapped(UiFactory.Text(transform, "Story", string.Empty, new Vector2(1240f, 190f), new Vector2(0f, 70f), 32, UiTheme.Ink, TextAlignmentOptions.Center, true));
            soldier = UiFactory.Text(transform, "Soldier", string.Empty, new Vector2(1200f, 40f), new Vector2(0f, -90f), 26, UiTheme.Gold, TextAlignmentOptions.Center, true);
            SetRows(UiFactory.Button(transform, "Start", Strings.WarStart, new Vector2(420f, 100f), new Vector2(0f, -210f), 36),
                UiFactory.Button(transform, "Back", Strings.WarBack, new Vector2(300f, 80f), new Vector2(0f, -320f), 28));
            UiFactory.Text(transform, "Hint", Strings.CampaignHint, new Vector2(1500f, 34f), new Vector2(0f, -490f), 22, UiTheme.Muted, TextAlignmentOptions.Center, true);
        }

        protected override int FirstRow
        {
            get
            {
                var war = RunManager.Instance != null ? RunManager.Instance.SelectedWar : null;
                if (war == null) return 0;
                title.text = war.title;
                sides.text = war.sides;
                story.text = war.briefing;
                soldier.text = Strings.WarSoldier + " " + war.soldierName;
                return 0;
            }
        }

        protected override void Activate(int row)
        {
            var run = RunManager.Instance;
            if (row == 1) Back();
            else if (run != null && run.SelectedWar != null) run.StartWar(run.SelectedWar.scene);
        }

        protected override void Back() => RunManager.Instance?.OpenCampaign();
    }
}
