using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using System;

namespace LHAN.Tracking
{
    public sealed class KeyboardMouseSource : ITrackingSource
    {
        private readonly TrackingSnapshot simulated = new TrackingSnapshot();
        private readonly bool[] active = new bool[4];
        private readonly double[] lastUsed = new double[4];
        private float crankRpm;
        private double lastTick;
        private Vector2 lastMousePosition;
        private bool hasMousePosition;

        public KeyboardMouseSource()
        {
            for (var i = 0; i < lastUsed.Length; i++) lastUsed[i] = double.NegativeInfinity;
        }

        public event Action<GestureAction> ActionRequested;
        public event Action CalibrationRequested;
        public event Action CrankDashRequested;
        public event Action BackDodgeRequested;
        public string DisplayName => "Keyboard / mouse";
        public TrackingSourceKind Kind => TrackingSourceKind.KeyboardMouse;
        public TrackingChannels Channels => TrackingChannels.Crank | TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands;
        public SourceStatus Status { get; private set; } = SourceStatus.Stopped;
        public string StatusDetail { get; private set; } = "";

        public void Start() { Status = SourceStatus.Running; StatusDetail = "Fallback input ready."; }

        /// <summary>Pedal speed set in the Crank Control window; 0 is off.</summary>
        public float TestRpm;

        public void Poll(double now, TrackingSnapshot snapshot)
        {
            if (Status != SourceStatus.Running) return;
            var keyboard = LHAN.Core.UiInputGate.Keyboard;
            // The pointer still aims while it is over a window, but its buttons belong to the window.
            var buttons = LHAN.Core.UiInputGate.Mouse;
            var mouse = Mouse.current;
            var dt = lastTick <= 0 ? 0 : Mathf.Clamp((float)(now - lastTick), 0, 0.1f);
            lastTick = now;
            var forward = IsPressed(keyboard?.wKey) ? (IsPressed(keyboard?.leftShiftKey) || IsPressed(keyboard?.rightShiftKey) ? 110f : 70f) : 0f;
            forward = Mathf.Max(forward, TestRpm);
            crankRpm = Mathf.MoveTowards(crankRpm, forward, 200f * dt);
            simulated.Crank = new LegCrankFrame { Timestamp = now, Rpm = crankRpm, Revolutions = float.NaN, Valid = true };
            var movingMouse = false;
            if (mouse != null)
            {
                var position = mouse.position.ReadValue();
                movingMouse = hasMousePosition && (position - lastMousePosition).sqrMagnitude > 0.01f;
                lastMousePosition = position;
                hasMousePosition = true;
            }
            if (movingMouse || buttons?.leftButton.wasPressedThisFrame == true || buttons?.rightButton.wasPressedThisFrame == true)
                lastUsed[2] = now;
            if (forward > 0 || IsPressed(keyboard?.zKey)) lastUsed[0] = now;
            if (IsPressed(keyboard?.aKey) || IsPressed(keyboard?.dKey) || IsPressed(keyboard?.qKey) || IsPressed(keyboard?.eKey))
                lastUsed[1] = now;
            simulated.Head = new HeadPoseFrame
            {
                Timestamp = now, YawDeg = (IsPressed(keyboard?.dKey) ? 20 : 0) - (IsPressed(keyboard?.aKey) ? 20 : 0),
                RollDeg = (IsPressed(keyboard?.eKey) ? 20 : 0) - (IsPressed(keyboard?.qKey) ? 20 : 0),
                PitchDeg = 0, Confidence = 1, Valid = true
            };
            var gazeX = Screen.width <= 0 || mouse == null ? 0 : Mathf.Clamp(mouse.position.ReadValue().x / Screen.width * 2f - 1f, -1, 1);
            simulated.Eyes = new EyeGazeFrame
            {
                Timestamp = now, Gaze = new Vector2(gazeX, 0),
                LeftOpen = 1, RightOpen = 1,
                Confidence = 1, Valid = true
            };

            var pose = HandPose.None;
            if (buttons?.leftButton.isPressed == true || IsPressed(keyboard?.jKey)) pose = HandPose.Fist;
            if (buttons?.rightButton.isPressed == true || IsPressed(keyboard?.lKey)) pose = HandPose.Point;
            if (IsPressed(keyboard?.rKey) || IsPressed(keyboard?.oKey)) pose = HandPose.OpenPalm;
            if (IsPressed(keyboard?.fKey)) pose = HandPose.Pinch;
            if (IsPressed(keyboard?.digit1Key)) pose = HandPose.Victory;
            if (IsPressed(keyboard?.digit2Key)) pose = HandPose.ThumbsUp;
            if (IsPressed(keyboard?.digit3Key)) pose = HandPose.Horns;
            if (pose != HandPose.None) lastUsed[3] = now;
            MakeHand(simulated.Right, pose, now, now - lastUsed[3] < 2.0);
            simulated.Left.Valid = false;

            active[0] = TestRpm > 0f || IsPressed(keyboard?.wKey) || IsPressed(keyboard?.leftShiftKey) ||
                IsPressed(keyboard?.rightShiftKey) || IsPressed(keyboard?.zKey);
            active[1] = IsPressed(keyboard?.aKey) || IsPressed(keyboard?.dKey) || IsPressed(keyboard?.qKey) || IsPressed(keyboard?.eKey);
            active[2] = movingMouse || IsPressed(keyboard?.sKey);
            active[3] = pose != HandPose.None;
            if (keyboard?.escapeKey.wasPressedThisFrame == true || keyboard?.pKey.wasPressedThisFrame == true)
                ActionRequested?.Invoke(GestureAction.Pause);
            if (keyboard?.digit0Key.wasPressedThisFrame == true) CalibrationRequested?.Invoke();
            if (keyboard?.zKey.wasPressedThisFrame == true) CrankDashRequested?.Invoke();
            // A key has no "long blink": S dodges on press instead of on release.
            if (keyboard?.sKey.wasPressedThisFrame == true) BackDodgeRequested?.Invoke();
            StatusDetail = (IsPressed(keyboard?.f1Key) ? "Fallback keys: W/Shift+W, A/D, Q/E/S/Z dash, X duck, Space jump, J/L/K/U/I/O or mouse, C block, R/F, 1-3, Esc/P, 0." : "Fallback input ready.");
            snapshot.CopyFrom(simulated);
        }

        public bool IsSimulatedActive(TrackingChannels channel, double now)
        {
            var index = channel == TrackingChannels.Crank ? 0 :
                channel == TrackingChannels.Head ? 1 :
                channel == TrackingChannels.Eyes ? 2 : 3;
            return active[index] || now - lastUsed[index] < 2.0;
        }

        public void Stop() { Status = SourceStatus.Stopped; }
        public void Dispose() => Stop();

        private static bool IsPressed(KeyControl key) => key != null && key.isPressed;

        /// <summary>The hand a key stands for. Public so a test can check that the recogniser reads each one as meant.</summary>
        public static void MakeHand(HandPoseFrame frame, HandPose pose, double now, bool inGrace)
        {
            frame.Timestamp = now;
            frame.Hand = Handedness.Right;
            frame.Confidence = 1;
            frame.Valid = pose != HandPose.None || inGrace;
            if (!frame.Valid) return;
            var points = frame.Points;
            for (var i = 0; i < points.Length; i++) points[i] = Vector2.zero;
            points[0] = new Vector2(0.5f, 0.35f);
            points[9] = new Vector2(0.5f, pose == HandPose.None ? 0.36f : 0.55f);
            var extended = new bool[4];
            var thumb = pose == HandPose.OpenPalm || pose == HandPose.ThumbsUp || pose == HandPose.Pinch;
            switch (pose)
            {
                case HandPose.OpenPalm: extended[0] = extended[1] = extended[2] = extended[3] = true; break;
                case HandPose.Point: extended[0] = true; break;
                case HandPose.Victory: extended[0] = extended[1] = true; break;
                case HandPose.Horns: extended[0] = extended[3] = true; break;
                case HandPose.Pinch: extended[1] = extended[2] = true; break;
                case HandPose.ThumbsUp: break;
            }
            var bases = new[] { 5, 9, 13, 17 };
            var xs = new[] { 0.42f, 0.50f, 0.58f, 0.66f };
            for (var finger = 0; finger < 4; finger++)
            {
                var b = bases[finger];
                var x = xs[finger];
                var rest = pose == HandPose.None ? 0.35f : 0.56f;
                points[b] = new Vector2(x, rest);
                points[b + 1] = new Vector2(x, rest + (pose == HandPose.None ? 0.001f : 0.06f));
                points[b + 2] = new Vector2(x, pose == HandPose.None ? rest + 0.002f : extended[finger] ? 0.69f : 0.60f);
                points[b + 3] = new Vector2(x, pose == HandPose.None ? rest + 0.003f : extended[finger] ? 0.77f : 0.59f);
            }
            points[1] = new Vector2(0.43f, 0.40f);
            points[2] = new Vector2(0.40f, 0.43f);
            points[3] = new Vector2(thumb ? 0.37f : 0.41f, thumb ? 0.47f : 0.44f);
            points[4] = new Vector2(thumb ? 0.35f : 0.42f, thumb ? 0.52f : 0.45f);
            if (pose == HandPose.ThumbsUp)
            {
                points[4] = new Vector2(0.42f, 0.80f);
                points[3] = new Vector2(0.42f, 0.68f);
            }
            if (pose == HandPose.OpenPalm)
            {
                // A thumb this far out is what tells an open palm from four raised fingers.
                points[3] = new Vector2(0.30f, 0.46f);
                points[4] = new Vector2(0.24f, 0.50f);
            }
            if (pose == HandPose.Pinch) points[4] = points[8] + new Vector2(0.025f, 0);
            for (var i = 0; i < frame.JointConfidence.Length; i++) frame.JointConfidence[i] = 1;
        }
    }
}
