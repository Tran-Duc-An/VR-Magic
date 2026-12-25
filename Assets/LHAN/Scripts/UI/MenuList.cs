using LHAN.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>A set of buttons chosen by keys, mouse, head or hand. Every menu screen is one of these (docs/UX_FLOW.md §3).</summary>
    public abstract class MenuList : MonoBehaviour
    {
        private Button[] rows = new Button[0];
        private Image[] rings = new Image[0];
        private UiPoseNavigator navigator;
        private static int backFrame = -1;
        /// <summary>The pointer jumps to the middle when the game lets go of it. That is not the player choosing a row.</summary>
        private const float HoverDelay = 0.4f;
        private float hoverFrom;
        public int Selected { get; private set; }

        /// <summary>Rows on a <see cref="UiSelectionAxis.StepRows"/> screen also take left and right.</summary>
        protected virtual UiSelectionAxis Axis => UiSelectionAxis.Vertical;
        protected abstract int FirstRow { get; }
        protected abstract void Activate(int row);
        protected virtual void Step(int row, int direction) { }
        /// <summary>Enter on a StepRows screen. The other screens confirm the chosen row.</summary>
        protected virtual void GoOn() => Confirm();
        protected virtual void Back() { }
        protected virtual void Chosen(int row) { }
        protected virtual void Paint(Button row, bool selected) => UiTheme.Highlight(row.GetComponent<Image>(), selected);

        /// <summary>May be called again with other rows; a row left out should be inactive.</summary>
        protected void SetRows(params Button[] buttons)
        {
            rows = buttons;
            rings = new Image[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                var row = rows[i];
                var ring = row.transform.Find("HoldRing");
                var size = ((RectTransform)row.transform).sizeDelta;
                rings[i] = ring != null ? ring.GetComponent<Image>()
                    : UiFactory.Image(row.transform, "HoldRing", new Vector2(size.x - 70f, 6f), new Vector2(0f, -size.y * 0.5f + 14f), null, UiTheme.Ember, true);
                UiFactory.SetFill(rings[i], 0f);
                if (!row.TryGetComponent(out HoverRow hover)) hover = row.gameObject.AddComponent<HoverRow>();
                hover.Moved = () => { if (navigator != null && Selected != index && Time.unscaledTime > hoverFrom) navigator.SetSelection(index); };
                row.transition = Selectable.Transition.None; // the list itself shows what is chosen, or a resting mouse lights a second row
                row.onClick.RemoveAllListeners();
                row.onClick.AddListener(() =>
                {
                    Focus(index);
                    if (navigator != null) Confirm();
                });
            }
        }

        /// <summary>A clicked button keeps the focus, and Enter would then press it a second time.</summary>
        protected void Focus(int index)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            navigator?.SetSelection(index);
        }

        /// <param name="row">Where to start; the screen decides when it is left out.</param>
        public void BindNavigator(UiPoseNavigator value, int row = -1)
        {
            if (navigator != null)
            {
                navigator.SelectionChanged -= Select;
                navigator.Confirmed -= Confirm;
                navigator.HoldProgressChanged -= SetHoldProgress;
                navigator.Stepped -= StepSelected;
                navigator.Continued -= ContinueOn;
            }
            navigator = value;
            if (navigator == null) return;
            navigator.SelectionChanged += Select;
            navigator.Confirmed += Confirm;
            navigator.HoldProgressChanged += SetHoldProgress;
            navigator.Stepped += StepSelected;
            navigator.Continued += ContinueOn;
            hoverFrom = Time.unscaledTime + HoverDelay;
            int first = FirstRow; // refreshes the words on some screens
            if (row >= 0 && row < rows.Length) first = row;
            navigator.Configure(rows.Length, Axis, first);
            Select(first);
            for (int i = 0; i < rows.Length; i++) rows[i].transform.localScale = Vector3.one * Size(i);
        }

        protected virtual void OnDestroy() => BindNavigator(null);

        protected virtual void Update()
        {
            for (int i = 0; i < rows.Length; i++)
                rows[i].transform.localScale = Vector3.one * Mathf.Lerp(rows[i].transform.localScale.x, Size(i), 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            var keyboard = UiInputGate.Keyboard;
            if (navigator == null || SceneFlow.Busy || keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
            // One press goes one step back, also when that uncovers another screen.
            if (backFrame == Time.frameCount) return;
            backFrame = Time.frameCount;
            Back();
        }

        private float Size(int row) => row == Selected ? 1.035f : 0.98f;

        private void Select(int index)
        {
            if (rows.Length == 0) return;
            Selected = Mathf.Clamp(index, 0, rows.Length - 1);
            for (int i = 0; i < rows.Length; i++)
            {
                UiFactory.SetFill(rings[i], 0f);
                Paint(rows[i], i == Selected);
            }
            Chosen(Selected);
        }

        private void SetHoldProgress(float progress) { if (rings.Length > 0) UiFactory.SetFill(rings[Selected], progress); }
        private void StepSelected(int direction) { if (!SceneFlow.Busy) Step(Selected, direction); }
        private void ContinueOn() { if (!SceneFlow.Busy) GoOn(); }

        private void Confirm()
        {
            if (SceneFlow.Busy) return;
            LHAN.Audio.AudioManager.Instance?.Play(LHAN.Combat.SfxId.UiConfirm);
            Activate(Selected);
        }
    }

    /// <summary>The mouse chooses a row by moving over it. A screen that opens under a resting mouse keeps its own first row.</summary>
    public sealed class HoverRow : MonoBehaviour, IPointerMoveHandler
    {
        public System.Action Moved;
        public void OnPointerMove(PointerEventData data) { if (data.delta.sqrMagnitude > 0.5f) Moved?.Invoke(); }
    }
}
