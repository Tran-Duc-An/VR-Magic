using UnityEngine;

namespace LHAN.Player
{
    public static class TwoBoneIK
    {
        public static bool Solve(Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 target, Vector3 pole,
            out Vector3 solvedElbow, out Vector3 solvedWrist)
        {
            solvedElbow = elbow;
            solvedWrist = wrist;
            var upper = elbow - shoulder;
            var lower = wrist - elbow;
            var upperLen = upper.magnitude;
            var lowerLen = lower.magnitude;
            if (upperLen <= 0f || lowerLen <= 0f) return false;

            var toTarget = target - shoulder;
            var dist = toTarget.magnitude;
            var maxReach = upperLen + lowerLen;
            if (dist > maxReach * 0.999f) dist = maxReach * 0.999f;
            if (dist < 0.001f) return false;

            var cosA = (upperLen * upperLen + dist * dist - lowerLen * lowerLen) / (2f * upperLen * dist);
            cosA = Mathf.Clamp(cosA, -1f, 1f);
            var angleA = Mathf.Acos(cosA);

            var axis = Vector3.Cross(toTarget, pole - shoulder);
            if (axis.sqrMagnitude < 0.0001f) axis = Vector3.Cross(toTarget, Vector3.up);
            if (axis.sqrMagnitude < 0.0001f) axis = Vector3.forward;
            axis.Normalize();

            var rotUpper = Quaternion.AngleAxis(angleA * Mathf.Rad2Deg, axis);
            var dirUpper = rotUpper * toTarget.normalized * upperLen;
            solvedElbow = shoulder + dirUpper;

            var toWrist = target - solvedElbow;
            if (toWrist.sqrMagnitude < 0.0001f) solvedWrist = target;
            else solvedWrist = solvedElbow + toWrist.normalized * lowerLen;
            return true;
        }
    }
}
