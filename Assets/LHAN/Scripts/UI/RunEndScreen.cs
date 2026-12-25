using LHAN.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>GDD §6.6: how it went, and three ways on. Shared by the dungeon and the campaign.</summary>
    public sealed class RunEndScreen : MenuList
    {
        private TMP_Text title, quip, history, build, record, credit;
        private readonly TMP_Text[] numbers = new TMP_Text[5];
        private readonly float[] amounts = new float[5];
        private readonly Image[] boons = new Image[8];
        private GameObject tiles;
        private Button leave, again, menu;
        private float shownAt;
        private bool retryFirst;

        protected override UiSelectionAxis Axis => UiSelectionAxis.Horizontal;
        protected override int FirstRow => retryFirst ? 1 : 0;

        private void Awake()
        {
            UiFactory.Shade(transform, new Color(0.02f, 0.02f, 0.03f, 0.66f));
            var box = UiFactory.Image(transform, "Panel", new Vector2(1260f, 920f), Vector2.zero, "panel_stone_ornate", UiTheme.Panel, true, true).transform;
            title = UiFactory.Text(box, "Title", string.Empty, new Vector2(1100f, 112f), new Vector2(0f, 330f), 80, UiTheme.Gold, TextAlignmentOptions.Center, true);
            quip = UiFactory.Text(box, "Quip", string.Empty, new Vector2(1000f, 48f), new Vector2(0f, 250f), 29, UiTheme.Ink, TextAlignmentOptions.Center, true);
            UiFactory.Image(box, "Divider", new Vector2(640f, 24f), new Vector2(0f, 206f), "divider_ornate_gold", null, true);

            tiles = UiFactory.Rect(box, "Tiles", new Vector2(1100f, 200f), new Vector2(0f, 90f), true).gameObject;
            var captions = new[] { Strings.TimeLabel, Strings.FloorStatLabel, Strings.RoomsLabel, Strings.KillsLabel, Strings.GoldEarned };
            for (int i = 0; i < numbers.Length; i++)
            {
                var tile = UiFactory.Image(tiles.transform, "Tile" + i, new Vector2(200f, 150f), new Vector2((i - 2) * 214f, 0f), "panel_iron_dark", UiTheme.Panel, true, true).transform;
                numbers[i] = UiFactory.Text(tile, "Number", string.Empty, new Vector2(180f, 66f), new Vector2(0f, 14f), 46, UiTheme.Gold, TextAlignmentOptions.Center, true);
                UiFactory.Text(tile, "Caption", captions[i], new Vector2(180f, 30f), new Vector2(0f, -40f), 21, UiTheme.Muted, TextAlignmentOptions.Center, true);
            }
            build = UiFactory.Text(tiles.transform, "Build", string.Empty, new Vector2(1000f, 36f), new Vector2(0f, -112f), 25, UiTheme.Ink, TextAlignmentOptions.Center, true);
            record = UiFactory.Text(tiles.transform, "Record", string.Empty, new Vector2(1000f, 40f), new Vector2(0f, -152f), 27, UiTheme.Ember, TextAlignmentOptions.Center, true);
            for (int i = 0; i < boons.Length; i++)
                boons[i] = UiFactory.Image(box, "Boon" + i, new Vector2(60f, 60f), Vector2.zero, null, null, true);

            history = UiFactory.Wrapped(UiFactory.Text(box, "History", string.Empty, new Vector2(1040f, 400f), new Vector2(0f, -14f), 25, UiTheme.Ink, TextAlignmentOptions.Top, true));
            history.richText = true;
            history.enableAutoSizing = true;
            history.fontSizeMin = 18f;
            history.fontSizeMax = 26f;
            leave = Choice(box, "Leave", -1);
            again = Choice(box, "Again", 0);
            menu = Choice(box, "MainMenu", 1);
            SetLabel(menu, Strings.PauseMainMenu);
            SetRows(leave, again, menu);
            credit = UiFactory.Text(box, "Credit", string.Empty, new Vector2(1000f, 36f), new Vector2(0f, -394f), 22, UiTheme.Muted, TextAlignmentOptions.Center, true);
        }

        private static Button Choice(Transform box, string name, int side)
            => UiFactory.Button(box, name, string.Empty, new Vector2(340f, 92f), new Vector2(side * 362f, -308f), 28);

        private static void SetLabel(Button row, string value) => row.transform.Find("Label").GetComponent<TMP_Text>().text = value;

        public void Refresh(bool victory, bool best)
        {
            var manager = RunManager.Instance;
            if (manager == null) return;
            var run = manager.Context.Stats;
            var war = manager.Context.War is SceneId scene ? LHAN.Campaign.CampaignDef.Load()?.Find(scene) : null;
            // Beaten in a battle, the next thing you want is another try from the banner.
            retryFirst = war != null && !victory;
            shownAt = Time.unscaledTime;
            tiles.SetActive(war == null);
            history.gameObject.SetActive(war != null);
            SetLabel(leave, war != null ? Strings.WarEndMap : Strings.RunEndChooseHero);
            SetLabel(again, war == null ? Strings.RunEndRunItBack : victory ? Strings.WarEndReplay : Strings.WarEndRetry);
            for (int i = 0; i < boons.Length; i++)
            {
                int count = Mathf.Min(boons.Length, manager.Context.Boons.Length);
                boons[i].sprite = war == null && i < count ? UiTheme.Icon("LHAN/Icons/" + manager.Context.Boons[i].iconKey) : null;
                boons[i].enabled = boons[i].sprite != null;
                if (!boons[i].enabled) continue;
                boons[i].color = manager.Context.Boons[i].iconTint;
                boons[i].rectTransform.anchoredPosition = new Vector2((i - (count - 1) * 0.5f) * 78f, -206f);
            }
            if (war != null)
            {
                title.text = victory ? war.victoryTitle : war.defeatTitle;
                quip.text = victory ? war.victoryLine : war.defeatLine;
                string line = $"{Strings.TimeLabel}  {UiFactory.Clock(run.Duration)}     {Strings.KillsLabel}  {run.kills}     {Strings.WarDefeats}  {manager.WarProgress.Defeats}";
                history.text = victory
                    ? $"{line}\n\n<color=#F0CE82>{Strings.WarHappened}</color>\n{war.happened}\n\n<color=#F0CE82>{Strings.WarInvented}</color>\n{war.invented}"
                    : $"{line}\n\n{war.briefing}\n\n{Strings.WarRetryLine}";
                credit.text = string.Empty;
                return;
            }
            title.text = victory ? Strings.VictoryTitle : Strings.DeathTitle;
            var quips = victory ? Strings.VictoryQuips : Strings.DeathQuips;
            quip.text = quips[Rng.For(manager.Context.Seed, manager.Context.FloorIndex, RngStream.Ui, 17).Next(quips.Length)];
            amounts[0] = run.Duration;
            amounts[1] = run.floorReached;
            amounts[2] = run.roomsCleared;
            amounts[3] = run.kills;
            amounts[4] = run.goldEarned;
            build.text = manager.SelectedHero != null && manager.SelectedSkill != null ? $"{manager.SelectedHero.displayName} · {manager.SelectedSkill.displayName}" : string.Empty;
            record.text = best ? Strings.NewBest : string.Empty;
            credit.text = HudController.SessionRunCount >= 3 ? Strings.SessionStretch : victory ? Strings.VictoryCredit : Strings.DeathCredit;
            Count();
        }

        /// <summary>The numbers count up, one tile after the other.</summary>
        protected override void Update()
        {
            base.Update();
            if (tiles.activeSelf) Count();
        }

        private void Count()
        {
            for (int i = 0; i < numbers.Length; i++)
            {
                float t = Application.isPlaying ? Mathf.Clamp01((Time.unscaledTime - shownAt - 0.2f - i * 0.12f) / 0.6f) : 1f;
                float value = amounts[i] * (1f - (1f - t) * (1f - t));
                if (i == 0) numbers[i].text = UiFactory.Clock(value);
                else numbers[i].SetText("{0:0}", Mathf.Floor(value + 0.01f));
            }
        }

        protected override void Activate(int row)
        {
            var run = RunManager.Instance;
            if (row == 0) run?.BackToHub();
            else if (row == 1) run?.RestartRun();
            else run?.ReturnToTitle();
        }

        protected override void Back() => RunManager.Instance?.BackToHub();
    }
}
