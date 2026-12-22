using System;

namespace LHAN.Tracking
{
    public sealed class PoseDebouncer
    {
        private const float MinConfidence = 0.55f;
        private HandPose candidate;
        private int candidateFrames, otherPoseFrames, noneFrames;
        private double stableSince;

        public HandPose StablePose { get; private set; }
        public double StableSince => stableSince;
        public event Action<HandPose, double> PoseStarted;
        public event Action<HandPose, float> PoseEnded;

        public float HeldSeconds(double now) => StablePose == HandPose.None ? 0 : Math.Max(0, (float)(now - stableSince));

        public void PauseHeld(double seconds)
        {
            if (StablePose != HandPose.None && seconds > 0) stableSince += seconds;
        }

        public void Push(PoseResult result, double now)
        {
            var incoming = result.Confidence >= MinConfidence ? result.Pose : HandPose.None;
            if (StablePose == HandPose.None)
            {
                if (incoming == HandPose.None) { candidate = HandPose.None; candidateFrames = 0; return; }
                AccumulateCandidate(incoming);
                if (candidateFrames >= 3) ChangeTo(incoming, now);
                return;
            }

            if (incoming == HandPose.None)
            {
                noneFrames++;
                otherPoseFrames = 0;
                candidate = HandPose.None;
                candidateFrames = 0;
                if (noneFrames >= 6) ChangeTo(HandPose.None, now);
                return;
            }

            noneFrames = 0;
            if (incoming == StablePose)
            {
                otherPoseFrames = 0;
                candidate = HandPose.None;
                candidateFrames = 0;
                return;
            }
            if (candidate != incoming)
            {
                candidate = incoming;
                candidateFrames = 1;
                otherPoseFrames = 1;
            }
            else
            {
                candidateFrames++;
                otherPoseFrames++;
            }
            if (otherPoseFrames >= 4) ChangeTo(incoming, now);
        }

        public void ForceNone(double now)
        {
            candidate = HandPose.None;
            candidateFrames = otherPoseFrames = noneFrames = 0;
            if (StablePose != HandPose.None) ChangeTo(HandPose.None, now);
        }

        private void AccumulateCandidate(HandPose incoming)
        {
            if (candidate != incoming) { candidate = incoming; candidateFrames = 1; }
            else candidateFrames++;
        }

        private void ChangeTo(HandPose pose, double now)
        {
            if (StablePose != HandPose.None)
                PoseEnded?.Invoke(StablePose, Math.Max(0, (float)(now - stableSince)));
            StablePose = pose;
            stableSince = pose == HandPose.None ? 0 : now;
            candidate = HandPose.None;
            candidateFrames = otherPoseFrames = noneFrames = 0;
            if (pose != HandPose.None) PoseStarted?.Invoke(pose, now);
        }
    }
}
