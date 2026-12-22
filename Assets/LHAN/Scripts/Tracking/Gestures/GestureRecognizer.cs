using System;
using UnityEngine;

namespace LHAN.Tracking
{
    public enum GestureAction
    {
        MeleeHoldStart, MeleeHoldEnd, RangedHoldStart, RangedHoldEnd, ChargeStart, ChargeRelease, ChargeCancel,
        InteractTap, ConfirmHold, SwapWeapon, UsePotion, UseSkill, Pause
    }

    public sealed class GestureRecognizer
    {
        private readonly double[] lastSeen = { double.NegativeInfinity, double.NegativeInfinity };
        private readonly bool[] lostHoldStopped = new bool[2];
        private Handedness activeHand = Handedness.Right;
        private double fallbackSince = double.NaN, dominantSince = double.NaN;
        private HandPose lastActionPose;
        private bool charging, confirmFired, swapFired, potionFired, skillFired;
        private double chargeStarted, activeLostAt = double.NaN, bothPalmsSince = double.NaN;
        private float frozenCharge;
        private bool lossPaused, trackedForGestures;

        public Handedness ActiveHand => activeHand;
        public PoseDebouncer Left { get; } = new PoseDebouncer();
        public PoseDebouncer Right { get; } = new PoseDebouncer();
        public float ChargeSeconds { get; private set; }
        public float ConfirmProgress { get; private set; }
        public float HoldProgress { get; private set; }
        public event Action<GestureAction> ActionFired;

        public GestureRecognizer()
        {
            Left.PoseEnded += (pose, held) => OnPoseEnded(Handedness.Left, pose, held);
            Right.PoseEnded += (pose, held) => OnPoseEnded(Handedness.Right, pose, held);
        }

        public void RequestAction(GestureAction action) => Fire(action);

        public void Tick(TrackingSnapshot snapshot, double now, DominantHand setting)
        {
            var preferred = setting == DominantHand.Right ? Handedness.Right : Handedness.Left;
            var alternate = preferred == Handedness.Right ? Handedness.Left : Handedness.Right;
            var preferredFrame = GetHand(snapshot, preferred);
            var alternateFrame = GetHand(snapshot, alternate);
            var preferredTracked = IsTracked(preferredFrame);
            var alternateTracked = IsTracked(alternateFrame);
            if (preferredTracked) lastSeen[Index(preferred)] = now;
            if (alternateTracked) lastSeen[Index(alternate)] = now;

            if (activeHand != preferred && preferredTracked)
            {
                if (double.IsNaN(dominantSince)) dominantSince = now;
                if (now - dominantSince >= 0.5) SwitchHand(preferred, now);
            }
            else dominantSince = double.NaN;

            if (activeHand == preferred)
            {
                if (!preferredTracked && alternateTracked)
                {
                    if (double.IsNaN(fallbackSince)) fallbackSince = now;
                    if (now - fallbackSince >= 0.3) SwitchHand(alternate, now);
                }
                else fallbackSince = double.NaN;
            }
            else if (!IsTracked(GetHand(snapshot, activeHand)) && preferredTracked)
            {
                if (double.IsNaN(dominantSince)) dominantSince = now;
                if (now - dominantSince >= 0.5) SwitchHand(preferred, now);
            }

            var activeFrame = GetHand(snapshot, activeHand);
            var activeTracked = IsTracked(activeFrame);
            trackedForGestures = activeTracked;
            var activeDebouncer = activeHand == Handedness.Right ? Right : Left;
            var activeIndex = Index(activeHand);
            if (activeTracked)
            {
                if (lossPaused && !double.IsNaN(activeLostAt))
                {
                    var pauseDuration = Math.Max(0, now - (activeLostAt + 0.25));
                    activeDebouncer.PauseHeld(pauseDuration);
                    if (charging) chargeStarted += pauseDuration;
                    frozenCharge = 0;
                }
                lossPaused = false;
                activeLostAt = double.NaN;
                lostHoldStopped[activeIndex] = false;
                var result = HandPoseClassifier.Classify(activeFrame, snapshot.FrameSize, activeDebouncer.StablePose == HandPose.Pinch);
                activeDebouncer.Push(result, now);
            }
            else
            {
                if (double.IsNaN(activeLostAt)) activeLostAt = lastSeen[activeIndex];
                var loss = double.IsNegativeInfinity(activeLostAt) ? double.PositiveInfinity : now - activeLostAt;
                if (loss > 0.25 && loss <= 1.0 && !lostHoldStopped[activeIndex])
                {
                    EndHeldAction(activeDebouncer.StablePose);
                    if (activeDebouncer.StablePose == HandPose.Fist || activeDebouncer.StablePose == HandPose.Point)
                        lastActionPose = HandPose.None;
                    if (charging) frozenCharge = Mathf.Clamp((float)(activeLostAt + 0.25 - chargeStarted), 0, 1.5f);
                    lostHoldStopped[activeIndex] = true;
                    lossPaused = true;
                }
                if (loss > 1.0)
                {
                    if (charging) { charging = false; ChargeSeconds = 0; Fire(GestureAction.ChargeCancel); }
                    frozenCharge = 0;
                    activeDebouncer.ForceNone(now);
                    lastActionPose = HandPose.None;
                }
            }

            var inactiveHand = activeHand == Handedness.Right ? Handedness.Left : Handedness.Right;
            var inactiveFrame = GetHand(snapshot, inactiveHand);
            var inactiveDebouncer = inactiveHand == Handedness.Right ? Right : Left;
            if (IsTracked(inactiveFrame))
            {
                var inactiveResult = HandPoseClassifier.Classify(inactiveFrame, snapshot.FrameSize,
                    inactiveDebouncer.StablePose == HandPose.Pinch);
                inactiveDebouncer.Push(inactiveResult, now);
            }
            else
            {
                var inactiveLastSeen = lastSeen[Index(inactiveHand)];
                if (!double.IsNegativeInfinity(inactiveLastSeen) && now - inactiveLastSeen > 1.0)
                    inactiveDebouncer.ForceNone(now);
            }

            var pose = activeDebouncer.StablePose;
            var lostFor = double.IsNaN(activeLostAt) ? 0 : now - activeLostAt;
            if (activeTracked || lostFor <= 0.25 || lostFor > 1.0)
                UpdateActions(pose, activeDebouncer, now, activeTracked);
            else
            {
                ChargeSeconds = charging ? Mathf.Min(1.5f, frozenCharge) : 0;
                HoldProgress = 0;
            }
            var bothOpen = Right.StablePose == HandPose.OpenPalm && Left.StablePose == HandPose.OpenPalm &&
                IsTracked(snapshot.Right) && IsTracked(snapshot.Left);
            if (bothOpen)
            {
                if (double.IsNaN(bothPalmsSince)) bothPalmsSince = now;
                if (now - bothPalmsSince >= 1.0)
                {
                    if (charging) { charging = false; ChargeSeconds = 0; Fire(GestureAction.ChargeCancel); }
                    Fire(GestureAction.Pause);
                    bothPalmsSince = double.PositiveInfinity;
                }
            }
            else bothPalmsSince = double.NaN;
        }

        private void UpdateActions(HandPose pose, PoseDebouncer debouncer, double now, bool tracking)
        {
            if (pose != lastActionPose)
            {
                EndHeldAction(lastActionPose);
                lastActionPose = pose;
                swapFired = potionFired = skillFired = confirmFired = false;
                if (pose == HandPose.Fist) Fire(GestureAction.MeleeHoldStart);
                else if (pose == HandPose.Point) Fire(GestureAction.RangedHoldStart);
                else if (pose == HandPose.OpenPalm) { charging = false; frozenCharge = 0; }
            }
            var held = frozenCharge > 0 ? frozenCharge : debouncer.HeldSeconds(now);
            if (pose == HandPose.OpenPalm)
            {
                if (!charging && held >= 0.25f)
                {
                    charging = true;
                    chargeStarted = now - held;
                    Fire(GestureAction.ChargeStart);
                }
                ChargeSeconds = charging ? Mathf.Min(1.5f, Math.Max(frozenCharge, (float)(now - chargeStarted))) : 0;
                if (charging && held >= 4.0f)
                {
                    charging = false;
                    Fire(GestureAction.ChargeRelease);
                    ChargeSeconds = 0;
                }
            }
            else if (charging)
            {
                var duration = frozenCharge > 0 ? frozenCharge : Math.Max(0, (float)(now - chargeStarted));
                charging = false;
                if (duration >= 0.60f) Fire(GestureAction.ChargeRelease);
                else Fire(GestureAction.ChargeCancel);
                ChargeSeconds = 0;
                frozenCharge = 0;
            }
            if (pose == HandPose.Pinch)
            {
                ConfirmProgress = Mathf.Clamp01(held / 0.8f);
                if (!confirmFired && held >= 0.8f) { confirmFired = true; Fire(GestureAction.ConfirmHold); }
            }
            else ConfirmProgress = 0;

            HoldProgress = pose == HandPose.Victory ? Mathf.Clamp01(held / 0.30f) :
                pose == HandPose.ThumbsUp ? Mathf.Clamp01(held / 0.50f) :
                pose == HandPose.Horns ? Mathf.Clamp01(held / 0.40f) : 0;
            if (tracking && pose == HandPose.Victory && !swapFired && held >= 0.30f) { swapFired = true; Fire(GestureAction.SwapWeapon); }
            if (tracking && pose == HandPose.ThumbsUp && !potionFired && held >= 0.50f) { potionFired = true; Fire(GestureAction.UsePotion); }
            if (tracking && pose == HandPose.Horns && !skillFired && held >= 0.40f) { skillFired = true; Fire(GestureAction.UseSkill); }
        }

        private void EndHeldAction(HandPose pose)
        {
            if (pose == HandPose.Fist) Fire(GestureAction.MeleeHoldEnd);
            if (pose == HandPose.Point) Fire(GestureAction.RangedHoldEnd);
        }

        private void OnPoseEnded(Handedness hand, HandPose pose, float heldSeconds)
        {
            if (trackedForGestures && hand == activeHand && pose == HandPose.Pinch && heldSeconds >= 0.10f && heldSeconds <= 0.70f)
                Fire(GestureAction.InteractTap);
        }

        private void SwitchHand(Handedness hand, double now)
        {
            if (activeHand == hand) return;
            var old = activeHand == Handedness.Right ? Right : Left;
            EndHeldAction(old.StablePose);
            activeHand = hand;
            lastActionPose = HandPose.None;
            activeLostAt = double.NaN;
            lossPaused = false;
            fallbackSince = dominantSince = double.NaN;
            frozenCharge = 0;
            if (charging) { charging = false; ChargeSeconds = 0; Fire(GestureAction.ChargeCancel); }
        }

        private void Fire(GestureAction action) => ActionFired?.Invoke(action);
        private static int Index(Handedness hand) => hand == Handedness.Right ? 1 : 0;
        private static HandPoseFrame GetHand(TrackingSnapshot snapshot, Handedness hand)
            => hand == Handedness.Right ? snapshot.Right : snapshot.Left;
        private static bool IsTracked(HandPoseFrame frame) => frame.Valid && frame.Confidence >= 0.5f;
    }
}
