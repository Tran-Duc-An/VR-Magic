using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class HubScreen : MonoBehaviour
    {
        private Button start;
        private TMP_Text bestRun;
        private TMP_Text wins;
        private UiPoseNavigator navigator;
        private Image holdRing;

        private void Awake()
        {
            start = transform.Find("StartButton")?.GetComponent<Button>();
            bestRun = transform.Find("BestRun")?.GetComponent<TMP_Text>();
            wins = transform.Find("Wins")?.GetComponent<TMP_Text>();
            holdRing = transform.Find("StartButton/HoldRing")?.GetComponent<Image>();
            if (start != null) start.onClick.AddListener(ClickStart);
        }

        public void BindNavigator(UiPoseNavigator value)
        {
            if (navigator != null)
            {
                navigator.Confirmed -= StartRun;
                navigator.HoldProgressChanged -= SetHoldProgress;
            }
            navigator = value;
            if (navigator == null) return;
            navigator.Configure(1, UiSelectionAxis.Horizontal);
            navigator.Confirmed += StartRun;
            navigator.HoldProgressChanged += SetHoldProgress;
        }

        private void SetHoldProgress(float progress)
        {
            if (holdRing != null) holdRing.fillAmount = progress;
        }

        private void OnDestroy()
        {
            if (navigator != null) navigator.Confirmed -= StartRun;
        }

        public void Refresh()
        {
            float best = PlayerPrefs.GetFloat("LHAN.Best.v1", 0f);
            int winsValue = PlayerPrefs.GetInt("LHAN.Wins.v1", 0);
            if (bestRun != null) bestRun.text = string.Format(Strings.HubBestRun, best > 0f ? FormatTime(best) : "--:--");
            if (wins != null) wins.text = string.Format(Strings.HubWins, winsValue);
        }

        private static string FormatTime(float seconds)
            => $"{Mathf.FloorToInt(seconds / 60f):0}:{Mathf.FloorToInt(seconds % 60f):00}";

        private static void StartRun()
        {
            LHAN.Core.RunManager.Instance?.StartRun();
        }

        private static void ClickStart()
        {
            StartRun();
            LHAN.Audio.AudioManager.Instance?.Play(LHAN.Combat.SfxId.UiConfirm);
        }
    }
}
