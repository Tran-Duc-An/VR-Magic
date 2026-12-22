using UnityEngine;

namespace LHAN.Tracking
{
    public sealed class TrackingSnapshot
    {
        public LegCrankFrame Crank;
        public HeadPoseFrame Head;
        public EyeGazeFrame Eyes;
        public readonly HandPoseFrame Left = new HandPoseFrame { Hand = Handedness.Left };
        public readonly HandPoseFrame Right = new HandPoseFrame { Hand = Handedness.Right };
        public Vector2Int FrameSize;
        public float VideoTime = -1;

        public void CopyFrom(TrackingSnapshot other)
        {
            Crank = other.Crank;
            Head = other.Head;
            Eyes = other.Eyes;
            Left.CopyFrom(other.Left);
            Right.CopyFrom(other.Right);
            FrameSize = other.FrameSize;
            VideoTime = other.VideoTime;
        }
    }
}
