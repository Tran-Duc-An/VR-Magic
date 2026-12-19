using System;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    [Serializable]
    public class HandContinuitySettings
    {
        [Tooltip("Smooth over short tracking gaps and reject single-frame glitches.")]
        public bool enabled = true;

        [Header("Coasting (hand lost)")]
        [Tooltip("Keep reporting a lost hand this long (s): extrapolated position, held shape, Predicted = true.")]
        public float coastTime = 0.45f;
        [Tooltip("Time constant (s) of the extrapolation: velocity decays as exp(-t / this). Small = stops sooner.")]
        public float velocityDecay = 0.18f;
        [Tooltip("Extrapolation never moves the hand further than this (m) from where it was last seen.")]
        public float maxCoastDistance = 0.35f;
        [Tooltip("Confidence multiplier reached at the end of the coast.")]
        [Range(0f, 1f)] public float coastConfidence = 0.6f;

        [Header("Glitch rejection (hand tracked)")]
        [Tooltip("Samples below this confidence count as lost.")]
        [Range(0f, 1f)] public float minConfidence = 0.15f;
        [Tooltip("Fastest plausible hand speed (m/s). Velocity is clamped to it.")]
        public float maxHandSpeed = 7f;
        [Tooltip("A jump larger than this (m) beyond what maxHandSpeed allows is a glitch (e.g. hands swapped)...")]
        public float teleportDistance = 0.25f;
        [Tooltip("...unless it stays at the new place for this many frames.")]
        public int teleportConfirmFrames = 3;
    }

    /// <summary>
    /// Per-hand continuity heuristics between the raw sources and the gesture engine:
    ///  - Coast: when a source drops the hand (fast swing, motion blur, occlusion), keep it alive for a
    ///    short time, moving along its last velocity with exponential decay. Shape (curls, rotation) is held.
    ///  - Glitch rejection: a position that jumps further than a hand can move in that time is ignored
    ///    until it is confirmed over several frames (covers hand swaps and single bad frames).
    ///  - Velocity is clamped and reset after long gaps, so reacquiring never produces a fake flick.
    /// </summary>
    public class HandContinuity
    {
        private HandSample lastReal;
        private bool hasReal;
        private double lastRealTime;
        private double lastSampleTime; // source time stamp of lastReal: velocity only advances on a new sample
        private Vector3 velocity;
        private Vector3 pendingPos;
        private int pendingFrames;

        public bool Coasting { get; private set; }
        public Vector3 Velocity => velocity;

        public void Reset()
        {
            hasReal = false;
            velocity = Vector3.zero;
            pendingFrames = 0;
            Coasting = false;
        }

        public HandSample Process(HandSample raw, double now, HandContinuitySettings s)
        {
            if (s == null || !s.enabled)
            {
                Reset();
                raw.Predicted = false;
                return raw;
            }

            bool real = raw.Tracked && raw.Confidence >= s.minConfidence;
            bool teleported = false;

            if (real && hasReal)
            {
                float dt = Mathf.Max((float)(now - lastRealTime), 1f / 120f);
                float allowed = s.teleportDistance + s.maxHandSpeed * dt;
                if (Vector3.Distance(raw.PalmPosition, lastReal.PalmPosition) > allowed)
                {
                    if (pendingFrames > 0 && Vector3.Distance(raw.PalmPosition, pendingPos) < s.teleportDistance) pendingFrames++;
                    else pendingFrames = 1;
                    pendingPos = raw.PalmPosition;
                    if (pendingFrames < Mathf.Max(1, s.teleportConfirmFrames)) real = false; // treat as a dropped frame
                    else teleported = true;
                }
                else pendingFrames = 0;
            }

            if (real)
            {
                // Velocity is measured between source samples, not render frames: a camera source repeats
                // the same sample for several frames, which per frame reads as 0, 0, 3v... and drags the
                // coasting velocity toward zero.
                double sampleTime = raw.Time > 0 ? raw.Time : now;
                if (hasReal && !teleported)
                {
                    if (sampleTime != lastSampleTime)
                    {
                        float dt = (float)(sampleTime - lastSampleTime);
                        if (dt > 1e-4f && dt < 0.25f)
                        {
                            Vector3 v = Vector3.ClampMagnitude((raw.PalmPosition - lastReal.PalmPosition) / dt, s.maxHandSpeed);
                            velocity = Vector3.Lerp(velocity, v, 1f - Mathf.Exp(-dt / 0.02f));
                        }
                        else if (dt >= 0.25f) velocity = Vector3.zero;
                    }
                }
                else velocity = Vector3.zero;
                lastSampleTime = sampleTime;

                pendingFrames = 0;
                lastReal = raw;
                lastReal.Predicted = false;
                lastRealTime = now;
                hasReal = true;
                Coasting = false;
                return lastReal;
            }

            float gap = (float)(now - lastRealTime);
            if (!hasReal || gap > s.coastTime)
            {
                Coasting = false;
                var lost = raw;
                lost.Tracked = false;
                lost.Predicted = false;
                lost.Confidence = 0f;
                if (hasReal)
                {
                    // Keep last known pose for visuals that read untracked samples.
                    lost.PalmPosition = lastReal.PalmPosition;
                    lost.PalmRotation = lastReal.PalmRotation;
                }
                if (lost.PalmRotation == default) lost.PalmRotation = Quaternion.identity;
                return lost;
            }

            float tau = Mathf.Max(s.velocityDecay, 1e-3f);
            Vector3 offset = Vector3.ClampMagnitude(velocity * tau * (1f - Mathf.Exp(-gap / tau)), s.maxCoastDistance);

            var p = lastReal;
            p.Tracked = true;
            p.Predicted = true;
            p.Time = now;
            p.PalmPosition = lastReal.PalmPosition + offset;
            p.Confidence = lastReal.Confidence * Mathf.Lerp(1f, s.coastConfidence, gap / Mathf.Max(s.coastTime, 1e-3f));
            Coasting = true;
            return p;
        }
    }
}
