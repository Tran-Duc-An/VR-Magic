using LHAN.Core;
using LHAN.Tracking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>GDD §6.6: every option in one place, from the main menu and from pause. A change works at once and is saved.</summary>
    public sealed class SettingsScreen : MenuList
    {
        private const int Webcam = 0, Head = 1, Centre = 2, Mouse = 3, Full = 4, Hud = 5, Tips = 6, Done = 7;
        private static readonly float[] Speeds = { 0.5f, 1f, 1.6f, 2.4f };
        private readonly TMP_Text[] values = new TMP_Text[Done];
        private TMP_Text about;

        protected override UiSelectionAxis Axis => UiSelectionAxis.StepRows;
        private static TrackingInputHub Hub => TrackingInputHub.Instance;
        private static bool HasCamera => Hub != null && Hub.ProfileHasWebcam;

        private void Awake()
        {
            UiFactory.Shade(transform, new Color(0.03f, 0.03f, 0.04f, 0.9f));
            UiFactory.Text(transform, "Title", Strings.SettingsTitle, new Vector2(900f, 90f), new Vector2(0f, 440f), UiTheme.TitleSize, UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Image(transform, "Divider", new Vector2(640f, 24f), new Vector2(0f, 386f), "divider_ornate_gold", null, true);
            var names = Strings.SettingNames;
            var rows = new Button[Done + 1];
            for (int i = 0; i < Done; i++)
            {
                int index = i;
                rows[i] = UiFactory.StepRow(transform, "Row" + i, new Vector2(760f, 78f), new Vector2(-420f, 306f - i * 86f), direction => { Focus(index); Step(index, direction); });
                UiFactory.Text(rows[i].transform, "Name", names[i], new Vector2(340f, 40f), new Vector2(-130f, 0f), 26, UiTheme.Ink, TextAlignmentOptions.Left, true);
                values[i] = UiFactory.Text(rows[i].transform, "Value", string.Empty, new Vector2(240f, 40f), new Vector2(190f, 0f), 26, UiTheme.Gold, TextAlignmentOptions.Center, true);
            }
            rows[Done] = UiFactory.Button(transform, "Done", Strings.SettingsDone, new Vector2(420f, 84f), new Vector2(-420f, -330f), 32);
            SetRows(rows);
            about = UiFactory.Wrapped(UiFactory.Text(transform, "About", string.Empty, new Vector2(1500f, 70f), new Vector2(0f, -424f), 24, UiTheme.Ink, TextAlignmentOptions.Center, true));

            var card = UiFactory.Image(transform, "Controls", new Vector2(780f, 740f), new Vector2(424f, -25f), "panel_iron_dark", UiTheme.Panel, true, true).transform;
            UiFactory.Text(card, "Heading", Strings.HelpTitle, new Vector2(600f, 44f), new Vector2(0f, 318f), 30, UiTheme.Gold, TextAlignmentOptions.Center, true);
            for (int i = 0; i < Strings.ControlList.GetLength(0); i++)
            {
                float y = 264f - i * 42f;
                UiFactory.Text(card, "Does" + i, Strings.ControlList[i, 0], new Vector2(210f, 36f), new Vector2(-240f, y), 23, UiTheme.Ink, TextAlignmentOptions.Left, true);
                UiFactory.Text(card, "Keys" + i, Strings.ControlList[i, 1], new Vector2(430f, 36f), new Vector2(110f, y), 23, UiTheme.Muted, TextAlignmentOptions.Left, true);
            }
            UiFactory.Text(transform, "Hint", Strings.SettingsHint, new Vector2(1500f, 34f), new Vector2(0f, -490f), 22, UiTheme.Muted, TextAlignmentOptions.Center, true);
        }

        protected override int FirstRow { get { Refresh(); return HasCamera ? Webcam : Mouse; } }

        protected override void Paint(Button row, bool selected)
        {
            if (row.name == "Done") base.Paint(row, selected);
            else UiTheme.Highlight(row.GetComponent<Image>(), selected, true);
        }

        protected override void Chosen(int row) => about.text = row < Done ? Strings.SettingLines[row] : Strings.SettingsNoSound;

        protected override void Activate(int row)
        {
            if (row == Done) Back();
            else Step(row, 1);
        }

        protected override void Step(int row, int direction)
        {
            switch (row)
            {
                case Webcam: if (HasCamera) Hub.WebcamOn = !Hub.WebcamOn; break;
                case Head: if (HasCamera && Hub.WebcamOn) Hub.MoveWithHead = !Hub.MoveWithHead; break;
                case Centre:
                    if (Hub != null && Hub.Webcam != null) Toasts.Show(Hub.Recalibrate() ? Strings.Recalibrated : Strings.RecalibrateFailed);
                    break;
                case Mouse: MouseLook.Speed = Speeds[(SpeedIndex + direction + Speeds.Length) % Speeds.Length]; break;
                case Full: if (!Application.isEditor) Screen.fullScreen = !Screen.fullScreen; break;
                case Hud: HudController.HudHidden = !HudController.HudHidden; break;
                case Tips: ControlTips.On = !ControlTips.On; break;
            }
            PlayerPrefs.Save();
            Refresh();
        }

        protected override void Back() => HudController.Current.CloseOverlay();

        private static int SpeedIndex
        {
            get
            {
                int nearest = 0;
                for (int i = 1; i < Speeds.Length; i++) if (Mathf.Abs(Speeds[i] - MouseLook.Speed) < Mathf.Abs(Speeds[nearest] - MouseLook.Speed)) nearest = i;
                return nearest;
            }
        }

        private void Refresh()
        {
            bool camera = HasCamera && Hub.WebcamOn;
            Set(Webcam, HasCamera ? OnOff(Hub.WebcamOn) : Strings.SettingNoCamera, HasCamera);
            Set(Head, OnOff(camera && Hub.MoveWithHead), camera);
            Set(Centre, Strings.SettingCentreNow, camera);
            Set(Mouse, Strings.SpeedNames[SpeedIndex], true);
            Set(Full, Application.isEditor ? Strings.SettingNotHere : OnOff(Screen.fullScreen), !Application.isEditor);
            Set(Hud, OnOff(!HudController.HudHidden), true);
            Set(Tips, OnOff(ControlTips.On), true);
        }

        private static string OnOff(bool on) => on ? Strings.SettingOn : Strings.SettingOff;
        private void Set(int row, string value, bool works) { values[row].text = value; values[row].color = works ? UiTheme.Gold : UiTheme.Muted; }

        /// <summary>Full screen changes a frame later.</summary>
        protected override void Update() { base.Update(); if (!Application.isEditor) values[Full].text = OnOff(Screen.fullScreen); }
    }
}
