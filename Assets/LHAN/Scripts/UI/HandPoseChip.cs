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
            Layout();
            SetPose(Strings.HandLost, false, 0f, 0f, false, null, 2f);
        }

        /// <summary>Skeleton on the left, pose name in the middle, status dot and hand letter on the right.</summary>
        private void Layout()
        {
            ((RectTransform)transform).sizeDelta = new Vector2(360f, 92f);
            UiTheme.PlainPanel(GetComponent<Image>());
            UiTheme.Place(transform.Find("Skeleton") as RectTransform, new Vector2(-128f, 0f), new Vector2(64f, 64f));
            UiTheme.Place(pose != null ? pose.rectTransform : null, Vector2.zero, new Vector2(180f, 40f));
            UiTheme.Place(trackingDot != null ? trackingDot.rectTransform : null, new Vector2(112f, 0f), new Vector2(16f, 16f));
            UiTheme.Place(hand != null ? hand.rectTransform : null, new Vector2(142f, 0f), new Vector2(28f, 36f));
            if (holdRing == null) return;
            UiTheme.Place(holdRing.rectTransform, new Vector2(-128f, 0f), new Vector2(64f, 64f));
            holdRing.sprite = UiTheme.Ring();
            holdRing.type = Image.Type.Filled;
            holdRing.fillMethod = Image.FillMethod.Radial360;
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
            var skeleton = transform.Find("Skeleton");
            bool drawable = tracked && normalizedJoints != null && normalizedJoints.Length >= joints.Length;
            if (skeleton != null) skeleton.gameObject.SetActive(drawable);
            if (!drawable) return;
            // Fit the hand's own bounding box into the 64 px slot, wherever it is in the camera frame.
            Vector2 min = normalizedJoints[0], max = min;
            for (int i = 1; i < joints.Length; i++)
            {
                min = Vector2.Min(min, normalizedJoints[i]);
                max = Vector2.Max(max, normalizedJoints[i]);
            }
            float scale = 46f / Mathf.Max(0.001f, Mathf.Max(max.x - min.x, max.y - min.y));
            for (int i = 0; i < joints.Length; i++)
                if (joints[i] != null)
                    UiTheme.Place(joints[i].rectTransform, (normalizedJoints[i] - (min + max) * 0.5f) * scale,
                        new Vector2(6f, 6f));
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
