using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>Asks before something that ends the run. The safe button is the default; Left and Right switch, Esc cancels.</summary>
    public sealed class GameAlert : MonoBehaviour
    {
        private TMP_Text title, body, verb;
        private Image cancelImage, verbImage;
        private Action action;
        private bool verbSelected;
        private int openedFrame;

        public bool Visible => gameObject.activeSelf;

        public static GameAlert Create(Transform layer)
        {
            var dim = UiFactory.Image(layer, "Alert", Vector2.zero, Vector2.zero, null, new Color(0f, 0f, 0f, 0.55f));
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
            dim.raycastTarget = true;
            var alert = dim.gameObject.AddComponent<GameAlert>();
            var box = UiFactory.Image(dim.transform, "Box", new Vector2(560f, 270f), Vector2.zero, "panel_iron_dark", UiTheme.Panel, true, true).transform;
            alert.title = UiFactory.Text(box, "Title", "", new Vector2(480f, 40f), new Vector2(0f, 74f), 30, UiTheme.Gold, TextAlignmentOptions.Center, true);
            alert.title.font = UiTheme.TitleFont;
            alert.body = UiFactory.Wrapped(UiFactory.Text(box, "Body", "", new Vector2(460f, 70f), new Vector2(0f, 14f), 22, UiTheme.Ink, TextAlignmentOptions.Center, true));
            var cancel = UiFactory.Button(box, "Cancel", "Cancel", new Vector2(210f, 60f), new Vector2(-118f, -72f), 24);
            var go = UiFactory.Button(box, "Verb", "", new Vector2(210f, 60f), new Vector2(118f, -72f), 24);
            cancel.transition = go.transition = Selectable.Transition.None;
            alert.cancelImage = cancel.GetComponent<Image>();
            alert.verbImage = go.GetComponent<Image>();
            alert.verb = go.GetComponentInChildren<TMP_Text>();
            cancel.onClick.AddListener(() => alert.Finish(false));
            go.onClick.AddListener(() => alert.Finish(true));
            dim.gameObject.SetActive(false);
            return alert;
        }

        public void Ask(string question, string consequence, string verbLabel, Action onConfirm)
        {
            title.text = question;
            body.text = consequence;
            verb.text = verbLabel;
            action = onConfirm;
            openedFrame = Time.frameCount;
            Select(false);
            gameObject.SetActive(true);
        }

        private void Select(bool onVerb)
        {
            verbSelected = onVerb;
            cancelImage.sprite = UiTheme.Sprite(onVerb ? "btn_primary_normal" : "btn_primary_hover");
            verbImage.sprite = UiTheme.Sprite(onVerb ? "btn_crimson_hover" : "btn_crimson_normal");
            cancelImage.transform.localScale = Vector3.one * (onVerb ? 0.96f : 1.04f);
            verbImage.transform.localScale = Vector3.one * (onVerb ? 1.04f : 0.96f);
        }

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys == null || openedFrame == Time.frameCount) return;
            if (keys.leftArrowKey.wasPressedThisFrame) Select(false);
            if (keys.rightArrowKey.wasPressedThisFrame) Select(true);
            if (keys.escapeKey.wasPressedThisFrame) Finish(false);
            else if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) Finish(verbSelected);
        }

        private void Finish(bool confirmed)
        {
            gameObject.SetActive(false);
            var run = action;
            action = null;
            if (confirmed) GameMenuBar.AfterClose(run);
        }
    }
}
