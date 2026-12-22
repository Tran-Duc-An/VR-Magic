using TMPro;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class HandPoseChip : MonoBehaviour
    {
        private static readonly int[] FingerBases = { 5, 9, 13, 17 };
        private static readonly int[] FingerTips = { 8, 12, 16, 20 };
        private TMP_Text pose;
        private TMP_Text hand;
        private Image trackingDot;
        private Image holdRing;
        private readonly Image[] joints = new Image[21];

        private void Awake()
        {
            pose = transform.Find("Pose")?.GetComponent<TMP_Text>();
            hand = transform.Find("Hand")?.GetComponent<TMP_Text>();
            trackingDot = transform.Find("TrackingDot")?.GetComponent<Image>();
            holdRing = transform.Find("HoldRing")?.GetComponent<Image>();
            for (int i = 0; i < joints.Length; i++)
                joints[i] = transform.Find("Skeleton/Joint" + i)?.GetComponent<Image>();
            SetPose(Strings.HandLost, false, 0f, 0f, false, null, 2f);
        }

        public void SetPose(string poseName, bool tracked, float confidence, float holdProgress,
            bool leftHand, Vector2[] normalizedJoints = null, float lostForSeconds = 0f)
        {
            if (pose != null) pose.text = tracked ? poseName : Strings.HandLost;
            if (hand != null) hand.text = leftHand ? Strings.HandLeft : Strings.HandRight;
            var dotColor = !tracked && lostForSeconds > 1f ? UiTheme.Hp
                : !tracked || confidence < 0.7f ? UiTheme.Ember : new Color32(0x34, 0xC7, 0x59, 0xFF);
            if (trackingDot != null) trackingDot.color = dotColor;
            if (holdRing != null)
            {
                holdRing.gameObject.SetActive(holdProgress > 0f);
                holdRing.fillAmount = Mathf.Clamp01(holdProgress);
            }
            if (normalizedJoints == null) return;
            for (int i = 0; i < Mathf.Min(joints.Length, normalizedJoints.Length); i++)
            {
                if (joints[i] == null) continue;
                joints[i].gameObject.SetActive(true);
                joints[i].rectTransform.anchoredPosition = new Vector2(
                    Mathf.Clamp01(normalizedJoints[i].x) * 64f - 32f,
                    Mathf.Clamp01(normalizedJoints[i].y) * 64f - 32f);
            }
        }

        public static string GuessPose(Vector2[] points)
        {
            if (points == null || points.Length < 21) return Strings.HandFist;
            if (Vector2.Distance(points[4], points[8]) < 0.055f) return Strings.HandPinch;
            int extended = 0;
            bool indexExtended = false;
            for (int i = 0; i < 4; i++)
            {
                bool isExtended = points[FingerTips[i]].y - points[FingerBases[i]].y > 0.10f;
                if (i == 0) indexExtended = isExtended;
                if (isExtended) extended++;
            }
            if (extended >= 3) return Strings.HandOpen;
            if (indexExtended && extended == 1) return Strings.HandPoint;
            return Strings.HandFist;
        }
    }
}
