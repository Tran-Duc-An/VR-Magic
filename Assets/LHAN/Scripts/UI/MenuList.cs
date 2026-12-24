using LHAN.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>A column of buttons chosen by keys, mouse, head or hand: title, campaign map and briefing.</summary>
    public abstract class MenuList : MonoBehaviour
    {
        private Button[] rows = new Button[0];
        private Image[] rings = new Image[0];
        private UiPoseNavigator navigator;
        protected int Selected { get; private set; }

        protected abstract int FirstRow { get; }
        protected abstract void Activate(int row);
        protected virtual void Back() { }
        protected virtual void Chosen(int row) { }

        protected void SetRows(params Button[] buttons)
        {
            rows = buttons;
            rings = new Image[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                var size = ((RectTransform)rows[i].transform).sizeDelta;
                rings[i] = UiFactory.Image(rows[i].transform, "HoldRing", new Vector2(size.x - 70f, 6f), new Vector2(0f, -size.y * 0.5f + 16f), null, UiTheme.Ember, true);
                UiFactory.SetFill(rings[i], 0f);
                rows[i].onClick.AddListener(() =>
                {
                    // A clicked button keeps the focus, and Enter would then press it a second time.
                    UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
                    navigator?.SetSelection(index);
                    Select(index);
                    Confirm();
                });
            }
        }

        public void BindNavigator(UiPoseNavigator value)
        {
            if (navigator != null)
            {
                navigator.SelectionChanged -= Select;
                navigator.Confirmed -= Confirm;
                navigator.HoldProgressChanged -= SetHoldProgress;
            }
            navigator = value;
            if (navigator == null) return;
            navigator.SelectionChanged += Select;
            navigator.Confirmed += Confirm;
            navigator.HoldProgressChanged += SetHoldProgress;
            int first = FirstRow;
            navigator.Configure(rows.Length, UiSelectionAxis.Vertical, first);
            Select(first);
        }

        protected virtual void OnDestroy() => BindNavigator(null);

        private void Update()
        {
            var keyboard = UiInputGate.Keyboard;
            if (navigator != null && !SceneFlow.Busy && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Back();
        }

        private void Select(int index)
        {
            if (rows.Length == 0) return;
            Selected = Mathf.Clamp(index, 0, rows.Length - 1);
            for (int i = 0; i < rows.Length; i++)
            {
                UiFactory.SetFill(rings[i], 0f);
                rows[i].transform.localScale = Vector3.one * (i == Selected ? 1.04f : 0.97f);
                UiTheme.Highlight(rows[i].GetComponent<Image>(), i == Selected);
            }
            Chosen(Selected);
        }

        private void SetHoldProgress(float progress) { if (rings.Length > 0) UiFactory.SetFill(rings[Selected], progress); }

        private void Confirm()
        {
            if (SceneFlow.Busy) return;
            LHAN.Audio.AudioManager.Instance?.Play(LHAN.Combat.SfxId.UiConfirm);
            Activate(Selected);
        }
    }
}
