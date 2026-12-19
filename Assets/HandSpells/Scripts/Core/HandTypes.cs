using System;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    public enum HandSide { Left = 0, Right = 1 }

    public enum Finger { Thumb = 0, Index = 1, Middle = 2, Ring = 3, Pinky = 4 }

    /// <summary>
    /// One hand, one frame, in a source-independent form. Every hand source (Quest XR Hands,
    /// phone camera, simulator, replay) produces this; nothing downstream knows which source it was.
    ///
    /// Conventions:
    ///  - PalmPosition / PalmRotation are in WORLD space.
    ///  - PalmRotation: +Z (forward) points from the palm toward the fingertips,
    ///    +Y (up) points out of the BACK of the hand. So the palm normal is -Y.
    ///  - Curl: 0 = finger straight, 1 = fully curled.
    /// </summary>
    [Serializable]
    public struct HandSample
    {
        public const int FingerCount = 5;

        public bool Tracked;
        /// <summary>
        /// True when the source lost the hand and HandContinuity is coasting it (extrapolated position,
        /// held shape). Motion may use it; shape decisions (arming, transitions) must not.
        /// </summary>
        public bool Predicted;
        [Range(0f, 1f)] public float Confidence;
        public double Time;
        public Vector3 PalmPosition;
        public Quaternion PalmRotation;

        public float ThumbCurl, IndexCurl, MiddleCurl, RingCurl, PinkyCurl;

        public string SourceName;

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

        public void SetCurl(int finger, float value)
        {
            value = Mathf.Clamp01(value);
            switch (finger)
            {
                case 0: ThumbCurl = value; break;
                case 1: IndexCurl = value; break;
                case 2: MiddleCurl = value; break;
                case 3: RingCurl = value; break;
                default: PinkyCurl = value; break;
            }
        }

        public static HandSample Untracked(string source) => new HandSample
        {
            Tracked = false,
            Confidence = 0f,
            PalmRotation = Quaternion.identity,
            SourceName = source
        };
    }

    /// <summary>Body-relative reference frame: origin at the head, yaw-only rotation.</summary>
    public struct BodyFrame
    {
        public Vector3 Origin;
        public Quaternion Rotation;

        public Vector3 ToBodyPoint(Vector3 world) => Quaternion.Inverse(Rotation) * (world - Origin);
        public Vector3 ToBodyDir(Vector3 world) => Quaternion.Inverse(Rotation) * world;
        public Vector3 ToWorldPoint(Vector3 body) => Origin + Rotation * body;
        public Vector3 ToWorldDir(Vector3 body) => Rotation * body;

        public static BodyFrame FromHead(Transform head)
        {
            if (head == null) return new BodyFrame { Origin = Vector3.zero, Rotation = Quaternion.identity };
            Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(head.up, Vector3.up);
            return new BodyFrame { Origin = head.position, Rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up) };
        }
    }
}
