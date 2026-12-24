using System;
using UnityEngine;

namespace LHAN.Tracking
{
    public sealed class HeadGestureDetector
    {
        private float yawEma, gazeX, gazeY;
        private double lastTick, lastLowRoll, blinkStarted = -1, lastSideDodge = -10, lastBackDodge = -10, lastFace;
        private bool hasYaw, wasClosed, noFacePauseSent;

        public event Action<int> SideDodge;
        public event Action BackDodge;
        public event Action AutoPauseNoFace;
        public float SteeringTurnRate { get; private set; }
        public Vector2 GazeSmoothed => new Vector2(gazeX, gazeY);

        /// <summary>Degrees the head may turn before the knight does. A real head wanders while it reads the screen.</summary>
        public const float DeadZone = 5f, CameraDeadZone = 10f;

        public void Tick(TrackingSnapshot snapshot, TrackingCalibration calibration, double now, float deadZone = DeadZone)
        {
            if (snapshot == null) return;
            if (calibration == null) calibration = new TrackingCalibration();
            var dt = lastTick <= 0 ? 1f / 60f : Mathf.Clamp((float)(now - lastTick), 0.001f, 0.25f);
            lastTick = now;
            var headValid = snapshot.Head.Valid && now - snapshot.Head.Timestamp <= 0.5;
            var eyesValid = snapshot.Eyes.Valid;
            if (headValid)
            {
                lastFace = now;
                noFacePauseSent = false;
                var targetYaw = snapshot.Head.YawDeg - calibration.Yaw0;
                var alpha = 1 - Mathf.Exp(-dt / 0.12f);
                yawEma = hasYaw ? Mathf.Lerp(yawEma, targetYaw, alpha) : targetYaw;
                hasYaw = true;
                var n = Mathf.Clamp01((Mathf.Abs(yawEma) - deadZone) / 20f);
                SteeringTurnRate = 140f * Mathf.Sign(yawEma) * Mathf.Pow(n, 1.5f);

                var roll = snapshot.Head.RollDeg - calibration.Roll0;
                if (Mathf.Abs(roll) <= 8) lastLowRoll = now;
                if (Mathf.Abs(roll) >= 18 && now - lastLowRoll <= 0.25 && now - lastSideDodge >= 0.35)
                {
                    SideDodge?.Invoke(roll < 0 ? -1 : 1);
                    lastSideDodge = now;
                    lastLowRoll = double.NegativeInfinity;
                }
            }
            else if (now - lastFace > 0.5)
            {
                var fade = Mathf.Clamp01((float)((now - lastFace - 0.5) / 0.3));
                SteeringTurnRate = Mathf.Lerp(SteeringTurnRate, 0, fade);
                if (lastFace > 0 && now - lastFace > 3.0 && !noFacePauseSent)
                {
                    noFacePauseSent = true;
                    AutoPauseNoFace?.Invoke();
                }
            }

            if (eyesValid && now - snapshot.Eyes.Timestamp <= 0.5)
            {
                gazeX = Mathf.Lerp(gazeX, Mathf.Clamp(snapshot.Eyes.Gaze.x - calibration.Gaze0.x, -1, 1), 1 - Mathf.Exp(-dt / 0.15f));
                gazeY = Mathf.Lerp(gazeY, Mathf.Clamp(snapshot.Eyes.Gaze.y - calibration.Gaze0.y, -1, 1), 1 - Mathf.Exp(-dt / 0.15f));
                var closed = snapshot.Eyes.LeftOpen < 0.25f && snapshot.Eyes.RightOpen < 0.25f;
                if (closed && !wasClosed) { blinkStarted = now; wasClosed = true; }
                if (!closed && wasClosed)
                {
                    var duration = now - blinkStarted;
                    if (snapshot.Eyes.LeftOpen > 0.5f && snapshot.Eyes.RightOpen > 0.5f &&
                        duration >= 0.35 && duration <= 0.90 && now - lastBackDodge >= 0.8)
                    {
                        BackDodge?.Invoke();
                        lastBackDodge = now;
                    }
                    wasClosed = false;
                    blinkStarted = -1;
                }
                if (wasClosed && now - blinkStarted > 0.90) { wasClosed = false; blinkStarted = -1; }
            }
            else
            {
                gazeX = gazeY = 0;
                wasClosed = false;
                blinkStarted = -1;
            }
        }
    }
}
