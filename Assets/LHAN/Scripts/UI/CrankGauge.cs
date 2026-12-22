using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class CrankGauge : MonoBehaviour
    {
        private TMP_Text readout;
        private TMP_Text dodge;
        private RectTransform needle;
        private Image sprintArc;
        private float smoothedRpm;
        private bool hasCrank = true;

        private void Awake()
        {
            readout = transform.Find("Readout")?.GetComponent<TMP_Text>();
            dodge = transform.Find("Dodge")?.GetComponent<TMP_Text>();
            needle = transform.Find("Needle") as RectTransform;
            sprintArc = transform.Find("SprintArc")?.GetComponent<Image>();
            if (sprintArc != null)
            {
                if (sprintArc.sprite == null) sprintArc.sprite = UiTheme.Ring();
                sprintArc.type = Image.Type.Filled;
                sprintArc.fillMethod = Image.FillMethod.Radial180;
                sprintArc.fillOrigin = (int)Image.Origin180.Bottom;
                sprintArc.fillClockwise = true;
            }
        }

        public void SetReadings(float rpm, float speed, bool crankFresh, int dodgeCharges = 2,
            float dodgeRecharge = 1f)
        {
            hasCrank = crankFresh;
            smoothedRpm = Mathf.MoveTowards(smoothedRpm, crankFresh ? Mathf.Clamp(rpm, 0f, 140f) : 0f,
                Time.unscaledDeltaTime * 1400f);
            if (needle != null) needle.localRotation = Quaternion.Euler(0f, 0f, -135f + smoothedRpm / 140f * 270f);
            if (readout != null)
            {
                if (!crankFresh) readout.text = Strings.NoCrank;
                else readout.SetText(Strings.CrankReadout, smoothedRpm, speed);
            }
            if (dodge != null) dodge.text = $"{Strings.DodgeLabel}  {(dodgeCharges > 0 ? "●" : "○")} {(dodgeCharges > 1 ? "●" : "○")}";
            if (sprintArc != null)
            {
                sprintArc.color = smoothedRpm >= 100f ? UiTheme.Ember : new Color(0.38f, 0.72f, 0.43f);
                sprintArc.fillAmount = smoothedRpm / 140f;
            }
            if (readout != null) readout.color = crankFresh ? UiTheme.Ink : new Color32(0xC9, 0x34, 0x00, 0xFF);
        }

        public bool HasCrank => hasCrank;
    }
}
