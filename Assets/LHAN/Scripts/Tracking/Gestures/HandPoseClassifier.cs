using UnityEngine;

namespace LHAN.Tracking
{
    public enum HandPose { None, OpenPalm, Fist, Point, Pinch, Victory, ThumbsUp, Horns }

    public struct PoseResult
    {
        public HandPose Pose;
        public float Confidence, HandSize, PinchDistance;
        public float ExtThumb, ExtIndex, ExtMiddle, ExtRing, ExtLittle;
        public string RejectReason;
    }

    public static class HandPoseClassifier
    {
        private static readonly int[] Tips = { 8, 12, 16, 20 };
        private static readonly int[] Pips = { 6, 10, 14, 18 };
        private static readonly int[] PinchJoints = { 0, 4, 8, 10, 12, 14, 16, 18, 20 };
        private static readonly int[] CurlJoints = { 0, 6, 8, 10, 12, 14, 16, 18, 20 };
        private static readonly int[] ThumbJoints = { 0, 4, 5, 6, 8, 10, 12, 14, 16, 18, 20 };

        public static PoseResult Classify(HandPoseFrame frame, Vector2Int frameSize, bool wasPinching)
        {
            var result = new PoseResult { Pose = HandPose.None, RejectReason = "untracked" };
            if (frame == null || !frame.Valid || frame.Points == null || frame.JointConfidence == null) return result;
            var aspect = frameSize.y > 0 && frameSize.x > 0 ? (float)frameSize.x / frameSize.y : 1f;
            var size = Distance(frame.Points[0], frame.Points[9], aspect);
            result.HandSize = size;
            if (size < 0.035f)
            {
                result.RejectReason = "hand too small";
                return result;
            }

            var extIndex = Extension(frame, 0, aspect);
            var extMiddle = Extension(frame, 1, aspect);
            var extRing = Extension(frame, 2, aspect);
            var extLittle = Extension(frame, 3, aspect);
            var thumbRatio = Distance(frame.Points[4], frame.Points[5], aspect) / size;
            result.ExtThumb = SmoothStep(0.45f, 0.80f, thumbRatio);
            result.ExtIndex = extIndex;
            result.ExtMiddle = extMiddle;
            result.ExtRing = extRing;
            result.ExtLittle = extLittle;
            result.PinchDistance = Distance(frame.Points[4], frame.Points[8], aspect) / size;

            if ((wasPinching ? result.PinchDistance <= 0.40f : result.PinchDistance <= 0.28f) &&
                ((E(extMiddle) ? 1 : 0) + (E(extRing) ? 1 : 0) + (E(extLittle) ? 1 : 0) >= 2))
                return Match(frame, result, HandPose.Pinch, 1f - result.PinchDistance / 0.40f,
                    PinchJoints);
            if (E(extIndex) && E(extLittle) && C(extMiddle) && C(extRing))
                return Match(frame, result, HandPose.Horns, Min4(extIndex, extLittle, 1 - extMiddle, 1 - extRing), CurlJoints);
            if (E(extIndex) && E(extMiddle) && C(extRing) && C(extLittle))
                return Match(frame, result, HandPose.Victory, Min4(extIndex, extMiddle, 1 - extRing, 1 - extLittle), CurlJoints);
            if (E(extIndex) && C(extMiddle) && C(extRing) && C(extLittle))
                return Match(frame, result, HandPose.Point, Min4(extIndex, 1 - extMiddle, 1 - extRing, 1 - extLittle), CurlJoints);
            var thumbUp = frame.Points[4].y - frame.Points[5].y >= 0.30f * size;
            if (result.ExtThumb >= 0.6f && C(extIndex) && C(extMiddle) && C(extRing) && C(extLittle) && thumbUp)
                return Match(frame, result, HandPose.ThumbsUp,
                    Min5(result.ExtThumb, 1 - extIndex, 1 - extMiddle, 1 - extRing, 1 - extLittle), ThumbJoints);
            if (C(extIndex) && C(extMiddle) && C(extRing) && C(extLittle))
                return Match(frame, result, HandPose.Fist,
                    Min4(1 - extIndex, 1 - extMiddle, 1 - extRing, 1 - extLittle), CurlJoints);
            if (E(extIndex) && E(extMiddle) && E(extRing) && E(extLittle) && result.ExtThumb >= 0.5f)
                return Match(frame, result, HandPose.OpenPalm,
                    Min5(extIndex, extMiddle, extRing, extLittle, result.ExtThumb), ThumbJoints);
            result.RejectReason = "no pose rule matched";
            return result;
        }

        private static PoseResult Match(HandPoseFrame frame, PoseResult result, HandPose pose, float score, int[] joints)
        {
            var confidence = frame.Confidence;
            foreach (var joint in joints) confidence = Mathf.Min(confidence, frame.JointConfidence[joint]);
            result.Pose = pose;
            result.Confidence = Mathf.Clamp01(score) * Mathf.Clamp01(confidence);
            result.RejectReason = result.Confidence <= 0 ? "low confidence" : "";
            return result;
        }

        private static float Extension(HandPoseFrame frame, int finger, float aspect)
        {
            var tipDistance = Distance(frame.Points[Tips[finger]], frame.Points[0], aspect);
            var pipDistance = Distance(frame.Points[Pips[finger]], frame.Points[0], aspect);
            return SmoothStep(1.05f, 1.30f, pipDistance <= 0.00001f ? 0f : tipDistance / pipDistance);
        }

        private static bool E(float extension) => extension >= 0.6f;
        private static bool C(float extension) => extension <= 0.4f;
        private static float Distance(Vector2 a, Vector2 b, float aspect)
        {
            var dx = (a.x - b.x) * aspect;
            var dy = a.y - b.y;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static float SmoothStep(float low, float high, float value)
        {
            var t = Mathf.Clamp01((value - low) / (high - low));
            return t * t * (3 - 2 * t);
        }

        private static float Min4(float a, float b, float c, float d) => Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d));
        private static float Min5(float a, float b, float c, float d, float e) => Mathf.Min(Min4(a, b, c, d), e);
    }
}
