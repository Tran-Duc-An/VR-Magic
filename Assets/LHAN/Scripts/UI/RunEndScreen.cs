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
            stats = transform.Find("Stats")?.GetComponent<TMP_Text>();
            credit = transform.Find("Credit")?.GetComponent<TMP_Text>();
            boons = transform.Find("Boons");
            holdRing = transform.Find("Restart/HoldRing")?.GetComponent<Image>();
            transform.Find("Restart")?.GetComponent<Button>()?.onClick.AddListener(() => Click(Restart));
            transform.Find("Hub")?.GetComponent<Button>()?.onClick.AddListener(() => Click(BackToHub));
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
            navigator.Configure(2, UiSelectionAxis.RunEndYaw);
            navigator.Confirmed += Confirm;
            navigator.HoldProgressChanged += SetHoldProgress;
        }

        private void OnDestroy()
        {
            if (navigator != null)
            {
                navigator.Confirmed -= Confirm;
                navigator.HoldProgressChanged -= SetHoldProgress;
            }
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
                    $"{Strings.SeedLabel}  {manager.Context.Seed}";
            if (boons != null)
            {
                for (int i = 0; i < boons.childCount; i++)
                {
                    var icon = boons.GetChild(i).GetComponent<TMP_Text>();
                    if (icon == null) continue;
                    icon.text = i < manager.Context.Boons.Length &&
                        manager.Context.Boons[i] != null &&
                        !string.IsNullOrEmpty(manager.Context.Boons[i].displayName)
                        ? manager.Context.Boons[i].displayName.Substring(0, 1).ToUpperInvariant()
                        : Strings.BoonIconFallback;
                }
            }
            if (credit != null)
                credit.text = HudController.SessionRunCount >= 3
                    ? Strings.SessionStretch : victory ? Strings.VictoryCredit : Strings.DeathCredit;
        }

        private static string FormatTime(float seconds)
        {
            int safe = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{safe / 60:0}:{safe % 60:00}";
        }

        private void Confirm()
        {
            if (navigator != null && navigator.SelectedIndex == 1) BackToHub();
            else Restart();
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
