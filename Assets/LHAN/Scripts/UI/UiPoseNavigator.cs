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
        private bool keyboardTarget;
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
            // A pinch already held when a screen opens must be released before it can confirm.
            pinchReleased = false;
            pinchTime = 0f;
        }

        /// <summary>Configure with an explicit preselected entry.</summary>
        public void Configure(int selectionCount, UiSelectionAxis selectionAxis, int initial)
        {
            Configure(selectionCount, selectionAxis);
            selected = pending = Mathf.Clamp(initial, 0, Mathf.Max(0, count - 1));
            keyboardTarget = false;
            SelectionChanged?.Invoke(selected);
        }

        public void FeedPose(float yawDegrees, float pitchDegrees, Vector2 activeHandNormalized,
            bool pinchHeld, bool palmsTogether)
        {
            float now = Time.unscaledTime;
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

        public void SetSelection(int index)
        {
            if (count == 0) return;
            pending = Mathf.Clamp(index, 0, count - 1);
        }

        private void Update()
        {
            if (count == 0 || LHAN.Core.SceneFlow.Busy) return;
            int target = GestureSelection();
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                bool steps = axis == UiSelectionAxis.StepRows;
                bool left = keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame;
                bool right = keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame;
                if (steps && (left || right)) Stepped?.Invoke(left ? -1 : 1);
                if (keyboard.upArrowKey.wasPressedThisFrame || !steps && left)
                {
                    target = Wrap(selected - 1);
                    keyboardTarget = true;
                    keyboardInputTime = Time.unscaledTime;
                }
                if (keyboard.downArrowKey.wasPressedThisFrame || !steps && right)
                {
                    target = Wrap(selected + 1);
                    keyboardTarget = true;
                    keyboardInputTime = Time.unscaledTime;
                }
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                    Confirmed?.Invoke();
                if (keyboard.escapeKey.wasPressedThisFrame && axis == UiSelectionAxis.PauseRows)
                {
                    selected = 0;
                    Confirmed?.Invoke();
                }
            }

            if (keyboardTarget && pending != selected)
                target = pending;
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
                    keyboardTarget = false;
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
            if (keyboardInputTime >= Mathf.Max(lastHeadInputTime, lastHandInputTime))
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
            if ((axis == UiSelectionAxis.PauseRows || axis == UiSelectionAxis.StepRows) && !handLastMoved)
                return Mathf.Clamp(Mathf.FloorToInt(Mathf.InverseLerp(20f, -20f, headPitch) * count), 0, count - 1);
            float value = axis == UiSelectionAxis.PauseRows || axis == UiSelectionAxis.StepRows
                ? Mathf.InverseLerp(0.85f, 0.25f, handPosition.y)
                : 1f - handPosition.x;
            return Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(value) * count), 0, count - 1);
        }

        private int Wrap(int value) => (value % count + count) % count;
    }
}
