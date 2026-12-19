using System;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    [Serializable]
    public class HandDisplaySettings
    {
        [Tooltip("Smooth the hand for visuals between source samples (a 30 Hz camera on a 60-120 Hz display).")]
        public bool enabled = true;
        [Tooltip("Longest extrapolation (s) past the last sample, along the sample velocity. ~1-1.5 camera frames.")]
        public float maxPredict = 0.05f;
        [Tooltip("Time constant (s) over which the mismatch between prediction and a new sample is blended out.")]
        public float correctionTime = 0.05f;
        [Tooltip("Time constant (s) of rotation and finger curl smoothing.")]
        public float shapeTime = 0.035f;
        [Tooltip("A correction larger than this (m) is a jump (reacquire, glitch): snap instead of sliding.")]
        public float snapDistance = 0.3f;
    }

    /// <summary>
    /// Render-rate view of one hand, for visuals only (gestures keep reading the real samples).
    /// Between samples the palm moves on along the sample velocity (capped by maxPredict); when a new sample
    /// arrives, the jump from the prediction to it is not shown at once but blended out over correctionTime.
    /// With an every-frame source (Quest) the prediction is zero and this is a pass-through plus a tiny blend.
    /// </summary>
    public class HandDisplaySmoother
    {
        private HandSample shown;
        private bool hasShown;
        private double lastSampleTime = double.NaN;
        private double arrivedAt;
        private HandSample latest;
        private Vector3 offset; // shown - sample, at arrival; decays to zero

        public HandSample Process(HandSample s, Vector3 velocity, double now, float dt, HandDisplaySettings cfg)
        {
            if (cfg == null || !cfg.enabled || !s.Tracked)
            {
                hasShown = false;
                offset = Vector3.zero;
                lastSampleTime = double.NaN;
                return s;
            }

            bool fresh = !hasShown || s.Time != lastSampleTime;
            if (fresh)
            {
                if (hasShown)
                {
                    offset = shown.PalmPosition - s.PalmPosition;
                    if (offset.magnitude > cfg.snapDistance) offset = Vector3.zero;
                }
                else offset = Vector3.zero;
                latest = s;
                lastSampleTime = s.Time;
                arrivedAt = now;
            }
            else
            {
                // Confidence / Predicted can change while the sample time does not.
                latest.Confidence = s.Confidence;
                latest.Predicted = s.Predicted;
                latest.Tracked = s.Tracked;
            }

            // Predicted (coasting) samples already move every frame: no extra extrapolation.
            float ahead = s.Predicted ? 0f : Mathf.Clamp((float)(now - arrivedAt), 0f, Mathf.Max(cfg.maxPredict, 0f));
            offset *= Mathf.Exp(-dt / Mathf.Max(cfg.correctionTime, 1e-3f));

            var o = latest;
            o.PalmPosition = latest.PalmPosition + velocity * ahead + offset;
            if (hasShown)
            {
                float a = 1f - Mathf.Exp(-dt / Mathf.Max(cfg.shapeTime, 1e-3f));
                o.PalmRotation = Quaternion.Slerp(shown.PalmRotation, latest.PalmRotation, a);
                for (int f = 0; f < HandSample.FingerCount; f++)
                    o.SetCurl(f, Mathf.Lerp(shown.GetCurl(f), latest.GetCurl(f), a));
            }

            shown = o;
            hasShown = true;
            return o;
        }
    }
}
