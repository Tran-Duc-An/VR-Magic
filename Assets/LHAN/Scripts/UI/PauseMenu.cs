using TMPro;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class PauseMenu : MonoBehaviour
    {
        private Button restartConfirm;
        private Button cancelRestart;
        private GameObject confirmPanel;
        private UiPoseNavigator navigator;
        private readonly Image[] holdRings = new Image[4];
        private int selectedRow;

        private void Awake()
        {
            transform.Find("Resume")?.GetComponent<Button>()?.onClick.AddListener(() => Click(Resume));
            transform.Find("Recalibrate")?.GetComponent<Button>()?.onClick.AddListener(() => Click(Recalibrate));
            transform.Find("Restart")?.GetComponent<Button>()?.onClick.AddListener(() => Click(ShowRestartConfirm));
            transform.Find("BackToHub")?.GetComponent<Button>()?.onClick.AddListener(() => Click(BackToHub));
            var quit = transform.Find("BackToHub")?.GetComponentInChildren<TMP_Text>(true);
            if (quit != null) quit.text = Strings.PauseQuit;
            confirmPanel = transform.Find("RestartConfirm")?.gameObject;
            restartConfirm = transform.Find("RestartConfirm/Confirm")?.GetComponent<Button>();
            cancelRestart = transform.Find("RestartConfirm/Cancel")?.GetComponent<Button>();
            var rowNames = new[] { "Resume", "Recalibrate", "Restart", "BackToHub" };
            for (int i = 0; i < rowNames.Length; i++)
                holdRings[i] = transform.Find(rowNames[i] + "/HoldRing")?.GetComponent<Image>();
            if (restartConfirm != null) restartConfirm.onClick.AddListener(() => Click(Restart));
            if (cancelRestart != null) cancelRestart.onClick.AddListener(() => Click(HideRestartConfirm));
            if (confirmPanel != null) confirmPanel.SetActive(false);
        }

        private void OnEnable()
        {
            bool war = LHAN.Core.RunManager.Instance != null && LHAN.Core.RunManager.Instance.Context.War != null;
            SetText("Restart", war ? Strings.WarPauseRestart : Strings.PauseRestart);
            SetText("BackToHub", war ? Strings.WarPauseQuit : Strings.PauseQuit);
            var question = transform.Find("RestartConfirm/Question")?.GetComponent<TMP_Text>();
            if (question != null) question.text = war ? Strings.WarRestartConfirm : Strings.RestartConfirmTitle;
        }

        private void SetText(string row, string value)
        {
            var label = transform.Find(row)?.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = value;
        }

        public void BindNavigator(UiPoseNavigator value)
        {
            if (navigator != null)
            {
                navigator.SelectionChanged -= SelectRow;
                navigator.Confirmed -= ConfirmSelection;
                navigator.HoldProgressChanged -= SetHoldProgress;
            }
            navigator = value;
            if (navigator == null) return;
            navigator.Configure(4, UiSelectionAxis.PauseRows);
            navigator.SelectionChanged += SelectRow;
            navigator.Confirmed += ConfirmSelection;
            navigator.HoldProgressChanged += SetHoldProgress;
            SelectRow(navigator.SelectedIndex);
        }

        private void OnDestroy()
        {
            if (navigator != null) navigator.HoldProgressChanged -= SetHoldProgress;
            if (navigator != null)
            {
                navigator.SelectionChanged -= SelectRow;
                navigator.Confirmed -= ConfirmSelection;
            }
        }

        private void SelectRow(int index)
        {
            selectedRow = Mathf.Clamp(index, 0, holdRings.Length - 1);
            var labels = new[] { "Resume", "Recalibrate", "Restart", "BackToHub" };
            if (index < 0 || index >= labels.Length) return;
            for (int i = 0; i < labels.Length; i++)
                UiTheme.Highlight(transform.Find(labels[i])?.GetComponent<Image>(), i == index);
        }

        private void SetHoldProgress(float progress)
        {
            if (selectedRow >= 0 && selectedRow < holdRings.Length && holdRings[selectedRow] != null)
                holdRings[selectedRow].fillAmount = progress;
        }

        private void ConfirmSelection()
        {
            if (navigator == null) return;
            switch (navigator.SelectedIndex)
            {
                case 0: Resume(); break;
                case 1: Recalibrate(); break;
                case 2: ShowRestartConfirm(); break;
                default: BackToHub(); break;
            }
        }

        private static void Resume()
        {
            LHAN.Core.RunManager.Instance?.Resume();
        }

        private static void Recalibrate()
        {
            Toasts.Show(Strings.PauseRecalibrateHint);
        }

        private void ShowRestartConfirm()
        {
            if (confirmPanel != null) confirmPanel.SetActive(true);
            if (cancelRestart != null) cancelRestart.Select();
        }

        private void HideRestartConfirm()
        {
            if (confirmPanel != null) confirmPanel.SetActive(false);
        }

        private void Restart()
        {
            HideRestartConfirm();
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
