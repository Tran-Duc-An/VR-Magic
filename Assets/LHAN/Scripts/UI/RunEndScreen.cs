using TMPro;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class RunEndScreen : MonoBehaviour
    {
        private TMP_Text title;
        private TMP_Text quip;
        private TMP_Text stats;
        private TMP_Text credit;
        private Transform boons;
        private Image holdRing;
        private UiPoseNavigator navigator;

        private void Awake()
        {
            title = transform.Find("Title")?.GetComponent<TMP_Text>();
            quip = transform.Find("Quip")?.GetComponent<TMP_Text>();
            stats = transform.Find("StatsPanel/Stats")?.GetComponent<TMP_Text>();
            credit = transform.Find("Credit")?.GetComponent<TMP_Text>();
            boons = transform.Find("Boons");
            holdRing = transform.Find("Restart/HoldRing")?.GetComponent<Image>();
            transform.Find("Restart")?.GetComponent<Button>()?.onClick.AddListener(() => Click(Restart));
            // §6.6: "Choose Hero" is the primary button on the left; "Run it back" sits on the right.
            var again = transform.Find("Restart") as RectTransform;
            var choose = transform.Find("Hub") as RectTransform;
            if (again != null && choose != null)
            {
                if (again.anchoredPosition.x < choose.anchoredPosition.x)
                    (again.anchoredPosition, choose.anchoredPosition) = (choose.anchoredPosition, again.anchoredPosition);
                SetLabel(again, Strings.RunEndRunItBack);
                SetLabel(choose, Strings.RunEndChooseHero);
                if (holdRing != null) holdRing.transform.SetParent(choose, false);
            }
            transform.Find("Hub")?.GetComponent<Button>()?.onClick.AddListener(() => Click(BackToHub));
        }

        private static void SetLabel(Transform button, string value)
        {
            if (button == null) return;
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = value;
        }

        private void Select(int index)
        {
            var button = transform.Find(index == 0 ? "Hub" : "Restart");
            if (button == null) return;
            if (holdRing != null) holdRing.transform.SetParent(button, false);
            var other = transform.Find(index == 0 ? "Restart" : "Hub");
            button.localScale = Vector3.one * 1.06f;
            UiTheme.Highlight(button.GetComponent<Image>(), true);
            if (other != null) UiTheme.Highlight(other.GetComponent<Image>(), false);
            if (other != null) other.localScale = Vector3.one * 0.94f;
        }

        public void BindNavigator(UiPoseNavigator value)
        {
            if (navigator != null)
            {
                navigator.SelectionChanged -= Select;
                navigator.Confirmed -= Confirm;
                navigator.HoldProgressChanged -= SetHoldProgress;
            }
            navigator = value;
            if (navigator == null) return;
            navigator.SelectionChanged += Select;
            navigator.Configure(2, UiSelectionAxis.RunEndYaw, 0);
            navigator.Confirmed += Confirm;
            navigator.HoldProgressChanged += SetHoldProgress;
        }

        private void OnDestroy()
        {
            BindNavigator(null);
        }

        private void SetHoldProgress(float progress)
        {
            if (holdRing != null) holdRing.fillAmount = progress;
        }

        public void Refresh(bool victory)
        {
            var manager = LHAN.Core.RunManager.Instance;
            if (manager == null) return;
            if (title != null) title.text = victory ? Strings.VictoryTitle : Strings.DeathTitle;
            var quips = victory ? Strings.VictoryQuips : Strings.DeathQuips;
            var random = LHAN.Core.Rng.For(manager.Context.Seed, manager.Context.FloorIndex,
                LHAN.Core.RngStream.Ui, 17);
            if (quip != null) quip.text = quips[random.Next(quips.Length)];
            var run = manager.Context.Stats;
            if (stats != null)
                stats.text = $"{Strings.TimeLabel}  {FormatTime(run.Duration)}\n" +
                    $"{Strings.FloorStatLabel}  {run.floorReached}\n" +
                    $"{Strings.RoomsLabel}  {run.roomsCleared}\n" +
                    $"{Strings.KillsLabel}  {run.kills}\n" +
                    $"{Strings.GoldLabel}  {run.goldEarned}\n" +
                    $"{Strings.SeedLabel}  {manager.Context.Seed}" +
                    (manager.SelectedHero != null && manager.SelectedSkill != null
                        ? $"\n{manager.SelectedHero.displayName} · {manager.SelectedSkill.displayName}" : string.Empty);
            var war = manager.Context.War is LHAN.Core.SceneId scene ? LHAN.Campaign.CampaignDef.Load()?.Find(scene) : null;
            ShowWar(war, victory, manager);
            if (boons != null)
            {
                for (int i = 0; i < boons.childCount; i++)
                {
                    var icon = boons.GetChild(i).GetComponent<Image>();
                    if (icon == null) continue;
                    var boon = i < manager.Context.Boons.Length ? manager.Context.Boons[i] : null;
                    icon.sprite = boon != null ? UiTheme.Icon("LHAN/Icons/" + boon.iconKey) : null;
                    icon.enabled = icon.sprite != null;
                }
            }
            if (credit != null)
                credit.text = HudController.SessionRunCount >= 3
                    ? Strings.SessionStretch : war != null ? "" : victory ? Strings.VictoryCredit : Strings.DeathCredit;
        }

        private TMP_Text history;

        /// <summary>A battle ends with a card that separates what happened from what the game adds (§3.9).</summary>
        private void ShowWar(LHAN.Campaign.WarDef war, bool victory, LHAN.Core.RunManager manager)
        {
            SetLabel(transform.Find("Hub"), war != null ? Strings.WarEndMap : Strings.RunEndChooseHero);
            SetLabel(transform.Find("Restart"), war == null ? Strings.RunEndRunItBack : victory ? Strings.WarEndReplay : Strings.WarEndRetry);
            if (stats != null) stats.gameObject.SetActive(war == null);
            var panel = stats != null ? stats.transform.parent : transform;
            if (history == null)
            {
                history = UiFactory.Wrapped(UiFactory.Text(panel, "History", string.Empty, new Vector2(900f, 340f), Vector2.zero, 24,
                    UiTheme.InkDark, TextAlignmentOptions.Left, true));
                history.richText = true;
                history.enableAutoSizing = true;
                history.fontSizeMin = 18f;
                history.fontSizeMax = 27f;
            }
            history.gameObject.SetActive(war != null);
            if (panel is RectTransform box) box.sizeDelta = war != null ? new Vector2(1040f, 404f) : new Vector2(720f, 380f);
            if (panel is RectTransform place) place.anchoredPosition = new Vector2(0f, war != null ? -2f : 14f);
            if (war == null) return;
            if (title != null) title.text = victory ? war.victoryTitle : war.defeatTitle;
            if (quip != null) quip.text = victory ? war.victoryLine : war.defeatLine;
            var run = manager.Context.Stats;
            string numbers = $"{Strings.TimeLabel}  {FormatTime(run.Duration)}     {Strings.KillsLabel}  {run.kills}     {Strings.WarDefeats}  {manager.WarProgress.Defeats}";
            history.text = victory
                ? $"{numbers}\n\n<b>{Strings.WarHappened}</b>\n{war.happened}\n\n<b>{Strings.WarInvented}</b>\n{war.invented}"
                : $"{numbers}\n\n{war.briefing}";
        }

        private static string FormatTime(float seconds)
        {
            int safe = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{safe / 60:0}:{safe % 60:00}";
        }

        private void Confirm()
        {
            if (navigator != null && navigator.SelectedIndex == 1) Restart();
            else BackToHub();
        }

        private static void Restart()
        {
            LHAN.Core.RunManager.Instance?.RestartRun();
        }

        private static void BackToHub()
        {
            LHAN.Core.RunManager.Instance?.BackToHub();
        }

        private static void Click(Action action)
        {
            action?.Invoke();
            LHAN.Audio.AudioManager.Instance?.Play(LHAN.Combat.SfxId.UiConfirm);
        }
    }
}
