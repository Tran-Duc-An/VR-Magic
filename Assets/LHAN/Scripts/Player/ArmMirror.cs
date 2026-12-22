using System;
using System.Collections.Generic;
using LHAN.Tracking;
using UnityEngine;

namespace LHAN.Player
{
    public sealed class ArmMirror : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private Transform rightShoulder, leftShoulder;
        [SerializeField] private Transform rightUpperarm, rightLowerarm, rightWrist, rightHand;
        [SerializeField] private Transform leftUpperarm, leftLowerarm, leftWrist, leftHand;
        [SerializeField] private Transform rightHandSlot, leftHandSlot;
        [SerializeField] private Transform handGlowRight, handGlowLeft;

        private static readonly Color[] PoseColours =
        {
            new Color(1f, 0.353f, 0.235f),  // None
            new Color(0.298f, 0.765f, 1f),  // OpenPalm #4CC3FF
            new Color(1f, 0.353f, 0.235f),  // Fist #FF5A3C
            new Color(1f, 0.824f, 0.235f),  // Point #FFD23C
            new Color(1f, 1f, 1f),          // Pinch #FFFFFF
            new Color(0.424f, 1f, 0.478f),  // Victory #6CFF7A
            new Color(1f, 0.435f, 0.694f),  // ThumbsUp #FF6FB1
            new Color(0.690f, 0.424f, 1f)   // Horns #B06CFF
        };

        private readonly OneEuroFilter rightFilter = new OneEuroFilter(1.2f, 0.02f, 1f);
        private readonly OneEuroFilter leftFilter = new OneEuroFilter(1.2f, 0.02f, 1f);
        private float rightIkWeight, leftIkWeight;
        private double rightWeightSince, leftWeightSince;
        private HandPose lastRightPose, lastLeftPose;
        private bool rightWasPinching, leftWasPinching;
        private double glowStartRight, glowStartLeft;

        public float RightIkWeight => rightIkWeight;

        /// <summary>Rebinds to a swapped hero model (same Rig_Medium bone names).</summary>
        public void Bind(Animator value, Transform model)
        {
            animator = value;
            rightUpperarm = rightShoulder = HeroRig.Find(model, "upperarm.r");
            rightLowerarm = HeroRig.Find(model, "lowerarm.r");
            rightWrist = HeroRig.Find(model, "wrist.r");
            rightHand = HeroRig.Find(model, "hand.r");
            rightHandSlot = HeroRig.Find(model, "handslot.r");
            leftUpperarm = leftShoulder = HeroRig.Find(model, "upperarm.l");
            leftLowerarm = HeroRig.Find(model, "lowerarm.l");
            leftWrist = HeroRig.Find(model, "wrist.l");
            leftHand = HeroRig.Find(model, "hand.l");
            leftHandSlot = HeroRig.Find(model, "handslot.l");
            if (handGlowRight != null && rightHandSlot != null) handGlowRight.SetParent(rightHandSlot, false);
            if (handGlowLeft != null && leftHandSlot != null) handGlowLeft.SetParent(leftHandSlot, false);
        }
        public float LeftIkWeight => leftIkWeight;

        private void LateUpdate()
        {
            var now = TrackingInputHub.Now;
            var snapshot = TrackingInputHub.Instance?.Current;
            if (snapshot == null) return;

            UpdateArm(Handedness.Right, snapshot.Right, rightFilter, ref rightIkWeight, ref rightWeightSince,
                rightShoulder, rightUpperarm, rightLowerarm, rightWrist, rightHand, rightHandSlot, handGlowRight,
                ref lastRightPose, ref rightWasPinching, ref glowStartRight);
            UpdateArm(Handedness.Left, snapshot.Left, leftFilter, ref leftIkWeight, ref leftWeightSince,
                leftShoulder, leftUpperarm, leftLowerarm, leftWrist, leftHand, leftHandSlot, handGlowLeft,
                ref lastLeftPose, ref leftWasPinching, ref glowStartLeft);
        }

        private void UpdateArm(Handedness handedness, HandPoseFrame frame, OneEuroFilter filter,
            ref float ikWeight, ref double weightSince, Transform shoulder, Transform upperarm, Transform lowerarm,
            Transform wrist, Transform hand, Transform handSlot, Transform glow, ref HandPose lastPose,
            ref bool wasPinching, ref double glowStart)
        {
            var targetWeight = GetIkWeight(handedness, frame, ref lastPose, ref wasPinching, ref glowStart, glow);
            ikWeight = Mathf.MoveTowards(ikWeight, targetWeight, (float)((TrackingInputHub.Now - weightSince) *
                (targetWeight > ikWeight ? 1f / 0.15f : 1f / 0.30f)));
            weightSince = TrackingInputHub.Now;

            if (ikWeight <= 0f)
            {
                if (animator != null)
                {
                    var layerMask = handedness == Handedness.Right ? AvatarMaskGoal.RightHand : AvatarMaskGoal.LeftHand;
                    // Handled by animator; nothing to drive procedurally
                }
                return;
            }

            if (!frame.Valid || frame.Points == null || upperarm == null || wrist == null) return;
            var face = GetFaceCentre(handedness);
            var fw = GetFaceWidth(handedness);
            var wristPt = frame.Points[0];
            var size = ComputeHandSize(frame) > 0 ? ComputeHandSize(frame) : 0.085f;            var r0 = TrackingInputHub.Instance.Calibration.HandScale0;
            var r = size / fw;
            var z = Mathf.Clamp(0.55f + 0.6f * (r / r0 - 1f), 0.20f, 0.95f);

            var shoulderPos = shoulder != null ? shoulder.position : transform.position + Vector3.up * 1.3f;
            var forward = transform.forward;
            var right = transform.right;
            var up = transform.up;

            var ux = Mathf.Clamp((wristPt.x - face.x) / (2.2f * fw), -1f, 1f);
            var uy = Mathf.Clamp((wristPt.y - face.y) / (2.2f * fw), -1f, 1f);
            var side = handedness == Handedness.Right ? 1f : -1f;
            var target = shoulderPos +
                L * (0.9f * ux * right + 0.9f * uy * up + z * forward);
            var dir = target - shoulderPos;
            var maxReach = 0.98f * L;
            if (dir.magnitude > maxReach) target = shoulderPos + dir.normalized * maxReach;

            var filtered = filter.Filter(target, TrackingInputHub.Now);
            var pole = shoulderPos + new Vector3(side * 0.5f, -0.6f, -0.3f) * L;

            if (TwoBoneIK.Solve(shoulderPos, upperarm.position, wrist.position, filtered, pole,
                out var solvedElbow, out var solvedWrist))
            {
                upperarm.position = solvedElbow;
                wrist.position = solvedWrist;
                if (hand != null) hand.position = solvedWrist;
                if (handSlot != null) handSlot.position = solvedWrist;
            }
        }

        private const float L = 0.55f;

        private static float ComputeHandSize(HandPoseFrame frame)
        {
            if (frame == null || frame.Points == null || frame.Points.Length < 10) return 0f;
            var p0 = frame.Points[0];
            var p9 = frame.Points[9];
            var dx = (p9.x - p0.x) * (Screen.width / (float)Screen.height);
            var dy = p9.y - p0.y;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private float GetIkWeight(Handedness handedness, HandPoseFrame frame, ref HandPose lastPose,
            ref bool wasPinching, ref double glowStart, Transform glow)
        {
            var now = TrackingInputHub.Now;
            bool tracked = frame.Valid && frame.Confidence >= 0.5f;
            var pose = tracked ? frame.Confidence >= 0.55f ? lastPose : HandPose.None : HandPose.None;
            var target = 0f;

            if (!tracked || TrackingInputHub.Now - frame.Timestamp > 0.25)
            {
                target = 0f;
            }
            else
            {
                var p = ClassifyPose(frame, ref wasPinching);
                if (p == HandPose.Point)
                    target = 1f;
                else if (p == HandPose.Fist)
                    target = 0.25f;
                else
                    target = 1f;
                pose = p;
            }

            if (pose != lastPose)
            {
                glowStart = now;
                lastPose = pose;
            }

            if (glow != null && now - glowStart < 0.6)
            {
                var glowColour = tracked ? PoseColours[(int)pose] : Color.white;
                var mrr = glow.GetComponent<MeshRenderer>();
                if (mrr != null && mrr.material.HasProperty("_BaseColor"))
                    mrr.material.SetColor("_BaseColor", glowColour);
                glow.localScale = Vector3.one * (0.12f + 0.04f * Mathf.Sin((float)(now - glowStart) * 10f));
                glow.gameObject.SetActive(true);
            }
            else if (glow != null)
            {
                if (tracked)
                {
                    var glowColour = PoseColours[(int)pose];
                    glowColour.a = 0.3f;
                    var mrr = glow.GetComponent<MeshRenderer>();
                    if (mrr != null && mrr.material.HasProperty("_BaseColor"))
                        mrr.material.SetColor("_BaseColor", glowColour);
                    glow.localScale = Vector3.one * 0.12f;
                    glow.gameObject.SetActive(true);
                }
                else glow.gameObject.SetActive(false);
            }

            return target;
        }

        private static HandPose ClassifyPose(HandPoseFrame frame, ref bool wasPinching)
        {
            var result = HandPoseClassifier.Classify(frame, new Vector2Int(Screen.width, Screen.height), wasPinching);
            wasPinching = result.Pose == HandPose.Pinch;
            return result.Pose;
        }

        private static Vector2 GetFaceCentre(Handedness handedness)
        {
            var hub = TrackingInputHub.Instance;
            if (hub == null) return new Vector2(0.5f, 0.72f);
            var head = hub.Current.Head;
            if (head.Valid && head.FaceSize.x > 0)
                return head.FaceCenter;
            return new Vector2(0.5f, 0.72f);
        }

        private static float GetFaceWidth(Handedness handedness)
        {
            var hub = TrackingInputHub.Instance;
            if (hub == null) return 0.12f;
            var head = hub.Current.Head;
            if (head.Valid && head.FaceSize.x > 0) return head.FaceSize.x;
            return 0.12f;
        }

        private enum AvatarMaskGoal { LeftHand, RightHand }
    }
}
