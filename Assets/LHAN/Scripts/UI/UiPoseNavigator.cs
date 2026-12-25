using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LHAN.UI
{
    public enum UiSelectionAxis { Horizontal, Vertical, BoonYaw, PauseRows, RunEndYaw, StepRows }

    public sealed class UiPoseNavigator : MonoBehaviour
    {
        public event Action<int> SelectionChanged;
        public event Action<float> HoldProgressChanged;
        public event Action Confirmed;
        /// <summary>Left or right on a <see cref="UiSelectionAxis.StepRows"/> screen: change the selected row.</summary>
        public event Action<int> Stepped;
        /// <summary>Enter on a <see cref="UiSelectionAxis.StepRows"/> screen: go on, whichever row is selected.</summary>
        public event Action Continued;

        private int count;
        private int selected;
        private int pending = -1;
        private float stableTime;
        private float pinchTime;
        private float bothPalmsTime;
        private float headYaw;
        private float headPitch;
        private Vector2 handPosition;
        private bool pinch;
        private bool bothPalms;
        private float lastPoseTime = -1f;
        private float lastHeadInputTime = -1f;
        private float lastHandInputTime = -1f;
        private float keyboardInputTime = -1f;
        private float priorYaw;
        private float priorPitch;
        private Vector2 priorHand;
        private bool keysLead, anchored;
        private float anchorYaw, anchorPitch;
        private Vector2 anchorHand;
        private bool pinchReleased;
        private UiSelectionAxis axis;

        public int SelectedIndex => selected;

        public void Configure(int selectionCount, UiSelectionAxis selectionAxis)
        {
            count = Mathf.Max(0, selectionCount);
            axis = selectionAxis;
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, count - 1));
            pending = selected;
            stableTime = 0f;
            keyboardInputTime = Time.unscaledTime;
            keysLead = false;
            // A pinch already held when a screen opens must be released before it can confirm.
            pinchReleased = false;
            pinchTime = 0f;
        }

        /// <summary>Configure with an explicit preselected entry.</summary>
        public void Configure(int selectionCount, UiSelectionAxis selectionAxis, int initial)
        {
            Configure(selectionCount, selectionAxis);
            selected = pending = Mathf.Clamp(initial, 0, Mathf.Max(0, count - 1));
            SelectionChanged?.Invoke(selected);
        }

        public void FeedPose(float yawDegrees, float pitchDegrees, Vector2 activeHandNormalized,
            bool pinchHeld, bool palmsTogether)
        {
            float now = Time.unscaledTime;
            if (keysLead)
            {
                // Tracking jitter must not take the selection back from the keys; a deliberate move does.
                if (!anchored || now - lastPoseTime > 0.25f)
                {
                    anchored = true;
                    anchorYaw = yawDegrees;
                    anchorPitch = pitchDegrees;
                    anchorHand = activeHandNormalized;
                }
                else if (Mathf.Abs(yawDegrees - anchorYaw) > TakeOverDegrees || Mathf.Abs(pitchDegrees - anchorPitch) > TakeOverDegrees ||
                    Vector2.Distance(activeHandNormalized, anchorHand) > TakeOverHand)
                    keysLead = false;
            }
            if (Mathf.Abs(yawDegrees - priorYaw) > 0.5f || Mathf.Abs(pitchDegrees - priorPitch) > 0.5f)
                lastHeadInputTime = now;
            if (Vector2.Distance(activeHandNormalized, priorHand) > 0.01f)
                lastHandInputTime = now;
            headYaw = yawDegrees;
            headPitch = pitchDegrees;
            handPosition = activeHandNormalized;
            pinch = pinchHeld;
            bothPalms = palmsTogether;
            priorYaw = yawDegrees;
            priorPitch = pitchDegrees;
            priorHand = activeHandNormalized;
            lastPoseTime = now;
        }

        private const float TakeOverDegrees = 8f, TakeOverHand = 0.12f;

        /// <summary>True from a key press until the player clearly moves the head or hand.</summary>
        public bool KeysLead => keysLead;

        /// <summary>Up or down (or left and right on a one-row screen). Acts at once, so quick presses all count.</summary>
        public void MoveByKey(int direction)
        {
            if (count == 0) return;
            LetKeysLead();
            selected = pending = Wrap(selected + direction);
            stableTime = 0f;
            SelectionChanged?.Invoke(selected);
            LHAN.Audio.AudioManager.Instance?.Play(LHAN.Combat.SfxId.UiTick);
        }

        public void StepByKey(int direction)
        {
            LetKeysLead();
            Stepped?.Invoke(direction);
        }

        public void ConfirmByKey()
        {
            LetKeysLead();
            if (axis == UiSelectionAxis.StepRows) Continued?.Invoke();
            else Confirmed?.Invoke();
        }

        private void LetKeysLead()
        {
            keysLead = true;
            anchored = false;
            keyboardInputTime = Time.unscaledTime;
        }

        /// <summary>A mouse click chose this entry: the keys go on from here.</summary>
        public void SetSelection(int index)
        {
            if (count == 0) return;
            LetKeysLead();
            selected = pending = Mathf.Clamp(index, 0, count - 1);
            SelectionChanged?.Invoke(selected);
        }

        private void Update()
        {
            if (count == 0 || LHAN.Core.SceneFlow.Busy) return;
            var keyboard = LHAN.Core.UiInputGate.Keyboard;
            if (keyboard != null)
            {
                bool steps = axis == UiSelectionAxis.StepRows;
                bool left = keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame;
                bool right = keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame;
                if (steps && (left || right)) StepByKey(left ? -1 : 1);
                if (keyboard.upArrowKey.wasPressedThisFrame || !steps && left) MoveByKey(-1);
                if (keyboard.downArrowKey.wasPressedThisFrame || !steps && right) MoveByKey(1);
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) ConfirmByKey();
                if (keyboard.escapeKey.wasPressedThisFrame && axis == UiSelectionAxis.PauseRows)
                {
                    selected = 0;
                    Confirmed?.Invoke();
                }
            }

            int target = GestureSelection();
            if (target != pending)
            {
                pending = target;
                stableTime = 0f;
            }
            else if (pending != selected)
            {
                stableTime += Time.unscaledDeltaTime;
                if (stableTime >= 0.2f)
                {
                    selected = pending;
                    SelectionChanged?.Invoke(selected);
                    LHAN.Audio.AudioManager.Instance?.Play(LHAN.Combat.SfxId.UiTick);
                }
            }

            bool poseFresh = lastPoseTime >= 0f && Time.unscaledTime - lastPoseTime <= 0.25f;
            if (!poseFresh) { pinch = false; bothPalms = false; }
            if (!pinch) pinchReleased = true;
            if (pinch && pinchReleased) pinchTime += Time.unscaledDeltaTime;
            else pinchTime = 0f;
            HoldProgressChanged?.Invoke(Mathf.Clamp01(pinchTime / 0.8f));
            if (pinchTime >= 0.8f)
            {
                pinchTime = 0f;
                pinchReleased = false;
                Confirmed?.Invoke();
                LHAN.Audio.AudioManager.Instance?.Play(LHAN.Combat.SfxId.UiConfirm);
            }
            if (bothPalms) bothPalmsTime += Time.unscaledDeltaTime;
            else bothPalmsTime = 0f;
            if (bothPalmsTime >= 1f && axis == UiSelectionAxis.PauseRows)
            {
                bothPalmsTime = 0f;
                selected = 0;
                Confirmed?.Invoke();
            }
        }

        private int GestureSelection()
        {
            if (lastPoseTime < 0f || Time.unscaledTime - lastPoseTime > 0.25f)
                return selected;
            if (keysLead || keyboardInputTime >= Mathf.Max(lastHeadInputTime, lastHandInputTime))
                return selected;
            bool handLastMoved = lastHandInputTime > lastHeadInputTime;
            if (axis == UiSelectionAxis.BoonYaw)
            {
                if (!handLastMoved)
                    return headYaw < -8f ? 0 : headYaw > 8f ? Mathf.Min(2, count - 1) : Mathf.Min(1, count - 1);
                return Mathf.Clamp(Mathf.FloorToInt((1f - handPosition.x) * count), 0, count - 1);
            }
            if (axis == UiSelectionAxis.RunEndYaw)
            {
                if (!handLastMoved)
                    return headYaw < -8f ? 0 : headYaw > 8f ? 1 : selected;
                float mirroredX = 1f - handPosition.x;
                return mirroredX < 0.5f ? 0 : 1;
            }
            bool upright = axis == UiSelectionAxis.PauseRows || axis == UiSelectionAxis.StepRows || axis == UiSelectionAxis.Vertical;
            if (upright && !handLastMoved)
                return Mathf.Clamp(Mathf.FloorToInt(Mathf.InverseLerp(20f, -20f, headPitch) * count), 0, count - 1);
            float value = upright
                ? Mathf.InverseLerp(0.85f, 0.25f, handPosition.y)
                : 1f - handPosition.x;
            return Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(value) * count), 0, count - 1);
        }

        private int Wrap(int value) => (value % count + count) % count;
    }
}
