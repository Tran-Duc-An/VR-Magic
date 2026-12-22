using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Solved arm pose (shoulder / elbow / wrist) inferred from the tracked wrist and head
    /// position using two-bone inverse kinematics. Works on any laptop with a webcam: the wrist
    /// comes from Apple Vision (Mac) or MediaPipe (other laptops) through the same HandPoseFrame,
    /// and the shoulder is placed relative to the headset. No extra hardware required.
    /// </summary>
    public struct ArmPose
    {
        public Vector3 ShoulderPosition;
        public Vector3 ElbowPosition;
        public Vector3 WristPosition;
        public Quaternion ShoulderRotation;
        public Quaternion ElbowRotation;
        public bool Tracked;
        public float StaleSeconds;
    }

    /// <summary>
    /// Runs after TrackingInputHub (execution order 150 vs hub -100) so the latest hand/head
    /// frame is already available. Exposes CurrentPose for the player camera, gesture system or
    /// VFX to consume.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class ArmTracker : MonoBehaviour
    {
        [SerializeField] private TrackingInputHub hub;
        [SerializeField] private Transform head;

        [Header("Arm proportions (meters)")]
        [SerializeField, Range(0.15f, 0.4f)] private float upperArmLength = 0.28f;
        [SerializeField, Range(0.15f, 0.4f)] private float forearmLength = 0.28f;
        [SerializeField, Range(0.3f, 0.9f)] private float maxReach = 0.55f;

        [Header("Shoulder offset from headset (head-local space)")]
        [SerializeField] private Vector3 shoulderOffset = new Vector3(0.18f, -0.12f, 0.02f);

        [Header("Elbow bend direction (head-local space, normalized-ish)")]
        [Tooltip("Pole hint that picks which side the elbow bends toward. Back/down keeps the elbow natural.")]
        [SerializeField] private Vector3 poleHint = new Vector3(0f, -0.2f, -1f);

        public ArmPose CurrentPose { get; private set; }
        public bool Tracked => CurrentPose.Tracked;

        private void Update() => Compute();

        private void Compute()
        {
            var pose = new ArmPose { Tracked = false };
            if (hub == null || head == null) { CurrentPose = pose; return; }

            var hand = hub.Hand;
            if (!hand.Tracked) { CurrentPose = pose; return; }

            Vector3 wrist = hand.PalmPosition;
            Vector3 shoulder = head.position + head.rotation * shoulderOffset;
            Vector3 dir = wrist - shoulder;
            float dist = dir.magnitude;
            if (dist < 0.01f) { CurrentPose = pose; return; }

            float reach = upperArmLength + forearmLength;
            if (dist > maxReach) dist = maxReach;

            Vector3 axis = dir / dist;

            // Clamp wrist distance to the reachable triangle (shoulder-elbow-wrist).
            float a = upperArmLength, b = forearmLength, c = dist;
            float minC = Mathf.Abs(a - b) + 0.001f;
            float maxC = a + b - 0.001f;
            c = Mathf.Clamp(c, minC, maxC);

            // Law of cosines: how far the elbow projects onto the shoulder->wrist axis,
            // and how far it sits off that axis.
            float proj = (a * a + c * c - b * b) / (2f * c);
            float h = Mathf.Sqrt(Mathf.Max(0f, a * a - proj * proj));

            // Perpendicular direction chosen by the pole hint so the elbow bends naturally.
            Vector3 poleWorld = (head.rotation * poleHint).normalized;
            Vector3 perp = Vector3.Cross(axis, poleWorld);
            if (perp.sqrMagnitude < 1e-6f) perp = Vector3.Cross(axis, Vector3.up);
            perp.Normalize();

            Vector3 elbow = shoulder + axis * proj + perp * h;

            Quaternion shoulderRot = Quaternion.LookRotation(elbow - shoulder, poleWorld);
            Quaternion elbowRot = Quaternion.LookRotation(wrist - elbow, poleWorld);

            pose.Tracked = true;
            pose.ShoulderPosition = shoulder;
            pose.ElbowPosition = elbow;
            pose.WristPosition = wrist;
            pose.ShoulderRotation = shoulderRot;
            pose.ElbowRotation = elbowRot;
            pose.StaleSeconds = hand.StaleSeconds;
            CurrentPose = pose;
        }
    }
}
