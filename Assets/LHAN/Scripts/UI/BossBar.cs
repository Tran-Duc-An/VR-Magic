using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class BossBar : MonoBehaviour
    {
        private TMP_Text bossName;
        private TMP_Text phaseLabel;
        private Image fill;
        private Image phaseOne;
        private Image phaseTwo;

        private void Awake()
        {
            bossName = transform.Find("BossName")?.GetComponent<TMP_Text>();
            if (bossName != null) { bossName.enableAutoSizing = true; bossName.fontSizeMax = bossName.fontSize; bossName.fontSizeMin = 18f; }
            phaseLabel = transform.Find("PhaseLabel")?.GetComponent<TMP_Text>();
            fill = transform.Find("Bar/Fill")?.GetComponent<Image>();
            phaseOne = transform.Find("PhaseOne")?.GetComponent<Image>();
            phaseTwo = transform.Find("PhaseTwo")?.GetComponent<Image>();
            gameObject.SetActive(false);
        }

        public void SetBossHealth(string name, int health, int maxHealth, int phase = 1)
        {
            if (bossName != null) bossName.text = name;
            float ratio = Mathf.Clamp01(health / (float)Mathf.Max(1, maxHealth));
            UiFactory.SetFill(fill, ratio);
            if (phaseLabel != null) phaseLabel.text = string.Format(Strings.BossPhase, phase);
            if (phaseOne != null) phaseOne.color = ratio <= 0.6f ? UiTheme.Muted : Color.white;
            if (phaseTwo != null) phaseTwo.color = ratio <= 0.25f ? UiTheme.Muted : Color.white;
            gameObject.SetActive(true);
        }
    }
}
