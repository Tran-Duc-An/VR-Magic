using System.Collections.Generic;
using LHAN.Tracking;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    public static class TrackingDrawing
    {
        private static readonly Color[] PoseColours =
        {
            Color.gray, new Color(0.298f, 0.765f, 1f), new Color(1f, 0.353f, 0.235f),
            new Color(1f, 0.824f, 0.235f), Color.white, new Color(0.424f, 1f, 0.478f),
            new Color(1f, 0.435f, 0.694f), new Color(0.690f, 0.424f, 1f)
        };

        public static void DrawHand(List<Vector2> points, Color colour, float jointRadius = 5f, float lineWidth = 2f)
        {
            if (points == null || points.Count < HandPoseFrame.JointCount) return;
            var connections = new[]
            {
                (0, 1), (1, 2), (2, 3), (3, 4), (0, 5), (5, 6), (6, 7), (7, 8),
                (0, 9), (9, 10), (10, 11), (11, 12), (0, 13), (13, 14), (14, 15), (15, 16),
                (0, 17), (17, 18), (18, 19), (19, 20)
            };
            Handles.color = colour;
            foreach (var (a, b) in connections)
                Handles.DrawLine(points[a], points[b], lineWidth);
            foreach (var p in points)
                Handles.DrawSolidDisc(p, Vector3.forward, jointRadius);
        }

        public static void DrawPoseLabel(Vector2 wrist, HandPose pose, float confidence, string labelPrefix = "")
        {
            Handles.color = PoseColours[(int)Mathf.Clamp((int)pose, 0, PoseColours.Length - 1)];
            var text = $"{labelPrefix}{pose} ({confidence:F2})";
            var size = GUI.skin.label.CalcSize(new GUIContent(text));
            Handles.Label(wrist + Vector2.right * 8f, text);
        }

        public static void DrawFaceRect(Rect rect, Color colour)
        {
            Handles.color = colour;
            Handles.DrawSolidRectangleWithOutline(rect, new Color(colour.r, colour.g, colour.b, 0.15f), colour);
        }

        public static void DrawArrow(Vector2 from, Vector2 to, Color colour, float headSize = 12f)
        {
            Handles.color = colour;
            Handles.DrawLine(from, to);
            var dir = (to - from).normalized;
            var perp = new Vector2(-dir.y, dir.x);
            Handles.DrawLine(to, to - dir * headSize + perp * headSize * 0.5f);
            Handles.DrawLine(to, to - dir * headSize - perp * headSize * 0.5f);
        }

        public static Color ConfidenceColor(float c)
            => Color.Lerp(Color.red, Color.green, Mathf.Clamp01(c));

        public static void DrawGaze(Vector2 centre, Vector2 gaze, float scale, Color colour)
        {
            Handles.color = colour;
            var end = centre + gaze * scale;
            Handles.DrawLine(centre, end);
            Handles.DrawSolidDisc(end, Vector3.forward, 4f);
        }
    }
}
