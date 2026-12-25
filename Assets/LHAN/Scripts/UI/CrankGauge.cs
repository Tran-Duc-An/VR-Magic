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
        private float crankSeen = -100f;
        private bool? full;

        private void Awake()
        {
            readout = transform.Find("Readout")?.GetComponent<TMP_Text>();
            dodge = transform.Find("Dodge")?.GetComponent<TMP_Text>();
            needle = transform.Find("Needle") as RectTransform;
            sprintArc = transform.Find("SprintArc")?.GetComponent<Image>();
            Layout();
        }

        /// <summary>Arranges the baked children: one 270 degree dial with the text clear of it.</summary>
        private void Layout()
        {
            var panel = (RectTransform)transform;
            panel.sizeDelta = new Vector2(280f, 232f);
            panel.anchoredPosition = new Vector2(24f, -824f);
            UiTheme.PlainPanel(GetComponent<Image>());
            var centre = new Vector2(0f, 16f);
            UiTheme.Place(transform.Find("GaugeTitle") as RectTransform, new Vector2(0f, 88f), new Vector2(240f, 28f));
            UiTheme.Place(readout != null ? readout.rectTransform : null, new Vector2(0f, -52f), new Vector2(260f, 30f));
            UiTheme.Place(dodge != null ? dodge.rectTransform : null, new Vector2(0f, -80f), new Vector2(260f, 26f));
            var hub = transform.Find("NeedleHub") as RectTransform;
            UiTheme.Place(hub, centre, new Vector2(12f, 12f));
            if (needle != null)
            {
                UiTheme.Place(needle, centre, new Vector2(5f, 38f));
                needle.pivot = new Vector2(0.5f, 0f);
                needle.SetAsLastSibling();
                if (hub != null) hub.SetAsLastSibling();
            }
            if (sprintArc == null) return;
            var track = Instantiate(sprintArc, transform);
            track.name = "Track";
            SetArc(track, centre);
            track.fillAmount = 0.75f;
            track.color = new Color(1f, 1f, 1f, 0.14f);
            SetArc(sprintArc, centre);
            sprintArc.transform.SetSiblingIndex(track.transform.GetSiblingIndex() + 1);
        }

        /// <summary>The dial is for people who pedal. With keys only the two dodge pips stay.</summary>
        private void ShowDial(bool on)
        {
            if (full == on) return;
            full = on;
            foreach (Transform child in transform) if (dodge == null || child != dodge.transform) child.gameObject.SetActive(on);
            var panel = (RectTransform)transform;
            panel.sizeDelta = on ? new Vector2(280f, 232f) : new Vector2(190f, 52f);
            panel.anchoredPosition = new Vector2(24f, on ? -824f : -1004f);
            if (dodge != null) dodge.rectTransform.anchoredPosition = new Vector2(0f, on ? -80f : 0f);
        }

        private static void SetArc(Image arc, Vector2 centre)
        {
            UiTheme.Place(arc.rectTransform, centre, new Vector2(104f, 104f));
            // Starts at the bottom; turned 45 degrees so the dial runs from lower left to lower right.
            arc.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            arc.sprite = UiTheme.Ring();
            arc.type = Image.Type.Filled;
            arc.fillMethod = Image.FillMethod.Radial360;
            arc.fillOrigin = (int)Image.Origin360.Bottom;
            arc.fillClockwise = true;
        }

        public void SetReadings(float rpm, float speed, bool crankFresh, int dodgeCharges = 2,
            float dodgeRecharge = 1f)
        {
            hasCrank = crankFresh;
            if (crankFresh) crankSeen = Time.unscaledTime;
            ShowDial(Time.unscaledTime - crankSeen < 6f);
            smoothedRpm = Mathf.MoveTowards(smoothedRpm, crankFresh ? Mathf.Clamp(rpm, 0f, 140f) : 0f,
                Time.unscaledDeltaTime * 1400f);
            if (needle != null) needle.localRotation = Quaternion.Euler(0f, 0f, 135f - smoothedRpm / 140f * 270f);
            if (readout != null)
            {
                if (!crankFresh) readout.text = Strings.NoCrank;
                else readout.SetText(Strings.CrankReadout, smoothedRpm, speed);
            }
            if (dodge != null) dodge.text = $"{Strings.DodgeLabel}  {(dodgeCharges > 0 ? "●" : "○")} {(dodgeCharges > 1 ? "●" : "○")}";
            if (sprintArc != null)
            {
                sprintArc.color = smoothedRpm >= 100f ? UiTheme.Ember : new Color(0.38f, 0.72f, 0.43f);
                sprintArc.fillAmount = smoothedRpm / 140f * 0.75f;
            }
            if (readout != null) readout.color = crankFresh ? UiTheme.Ink : UiTheme.Muted;
        }

        public bool HasCrank => hasCrank;
    }
}
