using System;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// One reading from a single tracking source (crank, head, eyes, hand). Every source
    /// (live macOS Vision webcam, prerecorded test video, keyboard/mouse fallback) produces
    /// these frames; nothing downstream knows which source provided them.
    /// </summary>
    public interface ITrackingSource
    {
        string Name { get; }
        bool Enabled { get; set; }
        bool Connected { get; }
        /// <summary>True when the source reports fresh data this frame (not coasting).</summary>
        bool Tracked { get; }
        float StaleSeconds { get; }
        void Update();
    }

    /// <summary>Leg-crank reading: cadence (rpm, sign = direction), phase and revolution count.</summary>
    public struct LegCrankFrame
    {
        public bool Tracked;
        public bool Connected;
        public float Rpm;          // signed: negative = pedalling backward
        public float Cadence => Mathf.Abs(Rpm);
        public float Phase;        // 0..1 within the current revolution
        public int Revs;
        public string Device;
        public double Time;
        public float StaleSeconds;
    }

    /// <summary>Head pose reading: yaw/pitch/roll in the user's frame (degrees).</summary>
    public struct HeadPoseFrame
    {
        public bool Tracked;
        public bool Connected;
        public float Yaw;     // + = turned to your right
        public float Pitch;   // + = looking up
        public float Roll;    // + = tilting to your right
        public Vector3 FaceCenter; // 0..1 image space, y down
        public float BoxWidth, BoxHeight;
        public double Time;
        public float StaleSeconds;
    }

    /// <summary>Eye / gaze reading: openness and approximate pupil gaze.</summary>
    public struct EyeGazeFrame
    {
        public bool Tracked;
        public bool Connected;
        public float LeftEye;     // 0 closed .. 1 open
        public float RightEye;    // 0 closed .. 1 open
        public float EyeOpen => (LeftEye + RightEye) * 0.5f;
        public float MouthOpen;   // 0 closed .. 1 wide open
        public float GazeX;       // +x = your right, -1..1
        public float GazeY;       // +y = up, -1..1
        public double Time;
        public float StaleSeconds;
    }

    /// <summary>Single-hand pose reading, source-independent (see HandSample conventions).</summary>
    public struct HandPoseFrame
    {
        public bool Tracked;
        public bool Connected;
        [Range(0f, 1f)] public float Confidence;
        public Vector3 PalmPosition;   // world space
        public Quaternion PalmRotation; // +Z toward fingertips, +Y out of back of hand
        public float ThumbCurl, IndexCurl, MiddleCurl, RingCurl, PinkyCurl;
        public Vector3 PalmNormal => PalmRotation * Vector3.down;
        public Vector3 FingerDirection => PalmRotation * Vector3.forward;
        public float GetCurl(int finger)
        {
            switch (finger)
            {
                case 0: return ThumbCurl;
                case 1: return IndexCurl;
                case 2: return MiddleCurl;
                case 3: return RingCurl;
                default: return PinkyCurl;
            }
        }
        public double Time;
        public float StaleSeconds;
    }
}
