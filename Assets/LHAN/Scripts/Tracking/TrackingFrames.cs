using UnityEngine;

namespace LHAN.Tracking
{
    public enum Handedness { Unknown = 0, Left = 1, Right = 2 }
    public enum TrackingSourceKind { VisionCamera, VisionVideo, Recording, KeyboardMouse, CrankHttp }
    [System.Flags]
    public enum TrackingChannels { None = 0, Crank = 1, Head = 2, Eyes = 4, Hands = 8 }
    public enum SourceStatus { Stopped, Starting, Running, Stale, Failed }
    public enum DominantHand { Left, Right }

    public struct LegCrankFrame
    {
        public double Timestamp;
        public float Rpm;
        public float Revolutions;
        public bool Valid;
    }

    public struct HeadPoseFrame
    {
        public double Timestamp;
        public float YawDeg, PitchDeg, RollDeg;
        public Vector2 FaceCenter, FaceSize;
        public float Confidence;
        public bool Valid;
    }

    public struct EyeGazeFrame
    {
        public double Timestamp;
        public Vector2 Gaze;
        public float LeftOpen, RightOpen, MouthOpen, Confidence;
        public bool Valid;
    }

    public sealed class HandPoseFrame
    {
        public const int JointCount = 21;
        public double Timestamp;
        public Handedness Hand;
        public bool Valid;
        public float Confidence;
        public readonly Vector2[] Points = new Vector2[JointCount];
        public readonly float[] JointConfidence = new float[JointCount];

        public void CopyFrom(HandPoseFrame other)
        {
            if (other == null) return;
            Timestamp = other.Timestamp;
            Hand = other.Hand;
            Valid = other.Valid;
            Confidence = other.Confidence;
            System.Array.Copy(other.Points, Points, JointCount);
            System.Array.Copy(other.JointConfidence, JointConfidence, JointCount);
        }
    }
}
