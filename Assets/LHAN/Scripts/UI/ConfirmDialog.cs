using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>One question before something is lost. It always opens on the safe answer, and Esc is the safe answer too.</summary>
    public sealed class ConfirmDialog : MenuList
    {
        private TMP_Text question, line;
        private Button safe, act;
        private Action action;

        protected override UiSelectionAxis Axis => UiSelectionAxis.Horizontal;
        protected override int FirstRow => 0;

        private void Awake()
        {
            UiFactory.Shade(transform, new Color(0f, 0f, 0f, 0.6f));
            var box = UiFactory.Image(transform, "Box", new Vector2(860f, 400f), Vector2.zero, "panel_stone_ornate", UiTheme.Panel, true, true).transform;
            question = UiFactory.Text(box, "Question", string.Empty, new Vector2(760f, 60f), new Vector2(0f, 104f), 40, UiTheme.Gold, TextAlignmentOptions.Center, true);
            line = UiFactory.Wrapped(UiFactory.Text(box, "Line", string.Empty, new Vector2(700f, 80f), new Vector2(0f, 28f), 26, UiTheme.Ink, TextAlignmentOptions.Center, true));
            safe = UiFactory.Button(box, "Safe", Strings.AskSafe, new Vector2(320f, 84f), new Vector2(-176f, -90f), 28);
            act = UiFactory.Button(box, "Act", string.Empty, new Vector2(320f, 84f), new Vector2(176f, -90f), 28);
            SetRows(safe, act);
        }

        public void Set(string ask, string consequence, string verb, Action then)
        {
            question.text = ask;
            line.text = consequence;
            act.transform.Find("Label").GetComponent<TMP_Text>().text = verb;
            action = then;
        }

        protected override void Activate(int row)
        {
            HudController.Current.CloseOverlay();
            if (row == 1) action?.Invoke();
        }

        protected override void Back() => HudController.Current.CloseOverlay();
    }
}
