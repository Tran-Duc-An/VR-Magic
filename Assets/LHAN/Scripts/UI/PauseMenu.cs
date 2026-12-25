using LHAN.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>GDD §6.6: where you are, what you carry, and every way on. Anything that loses progress asks first.</summary>
    public sealed class PauseMenu : MenuList
    {
        private Button resume, settings, restart, leave, title;
        private TMP_Text place, boonNames;
        private RectTransform box, panel;
        private bool hub;

        private static RunManager Run => RunManager.Instance;
        private static bool War => Run != null && Run.Context.War != null;

        private void Awake()
        {
            UiFactory.Shade(transform, new Color(0.02f, 0.02f, 0.03f, 0.62f));
            box = UiFactory.Rect(transform, "Box", new Vector2(760f, 900f), Vector2.zero, true);
            panel = UiFactory.Image(box, "Panel", new Vector2(760f, 900f), Vector2.zero, "panel_stone_ornate", UiTheme.Panel, true, true).rectTransform;
            UiFactory.Text(box, "Title", Strings.PauseTitle, new Vector2(640f, 80f), new Vector2(0f, 340f), UiTheme.TitleSize - 6, UiTheme.Gold, TextAlignmentOptions.Center, true);
            place = UiFactory.Text(box, "Place", string.Empty, new Vector2(620f, 36f), new Vector2(0f, 280f), 25, UiTheme.Ink, TextAlignmentOptions.Center, true);
            resume = Row(box, "Resume", Strings.PauseResume, 0);
            settings = Row(box, "Settings", Strings.SettingsTitle, 1);
            restart = Row(box, "Restart", Strings.PauseRestart, 2);
            leave = Row(box, "Leave", Strings.PauseQuit, 3);
            title = Row(box, "MainMenu", Strings.PauseMainMenu, 4);
            boonNames = UiFactory.Wrapped(UiFactory.Text(box, "Boons", string.Empty, new Vector2(600f, 70f), new Vector2(0f, -314f), 22, UiTheme.Muted, TextAlignmentOptions.Center, true));
        }

        private static Button Row(Transform box, string name, string label, int index)
            => UiFactory.Button(box, name, label, new Vector2(520f, 84f), new Vector2(0f, 196f - index * 98f), 29);

        protected override int FirstRow
        {
            get
            {
                hub = Run != null && Run.PausedInHub;
                restart.gameObject.SetActive(!hub);
                leave.gameObject.SetActive(!hub);
                SetLabel(restart, War ? Strings.WarPauseRestart : Strings.PauseRestart);
                SetLabel(leave, War ? Strings.WarPauseQuit : Strings.PauseQuit);
                ((RectTransform)title.transform).anchoredPosition = new Vector2(0f, 196f - (hub ? 2 : 4) * 98f);
                float height = hub ? 580f : 900f; // the courtyard has fewer rows
                panel.sizeDelta = new Vector2(760f, height);
                panel.anchoredPosition = new Vector2(0f, 450f - height * 0.5f);
                box.anchoredPosition = -panel.anchoredPosition;
                if (hub) SetRows(resume, settings, title);
                else SetRows(resume, settings, restart, leave, title);
                place.text = Place();
                var boons = Run != null ? Run.Context.Boons : null;
                boonNames.text = hub || boons == null || boons.Length == 0 ? string.Empty
                    : Strings.PauseBoons + "  " + string.Join(", ", System.Array.ConvertAll(boons, b => b.displayName));
                return 0;
            }
        }

        private static void SetLabel(Button row, string value) => row.transform.Find("Label").GetComponent<TMP_Text>().text = value;

        private string Place()
        {
            if (Run == null || hub) return Strings.PlaceCourtyard;
            string time = UiFactory.Clock(Run.Context.Stats.Duration);
            var war = LHAN.Campaign.WarDirector.Current;
            if (War) return (war != null ? war.ProgressText + "   " : string.Empty) + time;
            return string.Format(Strings.FloorLabel, Run.Context.FloorIndex, 0, Strings.FloorName(Run.Context.FloorIndex)) + "   " + time;
        }

        protected override void Activate(int row)
        {
            if (row == 0) { Back(); return; }
            if (row == 1) { HudController.Current.OpenSettings(); return; }
            var ask = HudController.Current;
            string lost = War ? Strings.WarLost : Strings.RunLost;
            if (hub) Run.ReturnToTitle();
            else if (row == 2) ask.Ask(War ? Strings.WarRestartConfirm : Strings.RestartConfirmTitle, War ? Strings.WarRestartLine : Strings.RestartLine, War ? Strings.AskGoBack : Strings.AskRestart, Run.RestartRun);
            else if (row == 3) ask.Ask(War ? Strings.LeaveWar : Strings.LeaveRun, lost, Strings.AskLeave, Run.BackToHub);
            else ask.Ask(Strings.LeaveToTitle, lost, Strings.AskLeave, Run.ReturnToTitle);
        }

        protected override void Back() => Run?.Resume();
    }
}
