using System;
using System.Collections.Generic;
using LHAN.Tracking;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    public sealed class HandPoseTrackingWindow : EditorWindow
    {
        private static HandPoseTrackingWindow instance;
        private Rect previewRect;
        private Texture2D previewTexture;
        private readonly List<float> confidenceHistory = new List<float>(300);
        private string statusText = "Stopped";
        private Color statusColor = Color.gray;
        private float lastRepaint;
        private Vector2 scroll;

        [MenuItem("LHAN/Tracking/Hand Pose Tracking %#1")]
        private static void Open() => GetWindow<HandPoseTrackingWindow>("Hand Pose");

        private void OnEnable()
        {
            instance = this;
            titleContent = new GUIContent("Hand Pose");
            EditorTrackingSession.Instance.SnapshotUpdated += OnSnapshot;
            if (!EditorTrackingSession.Instance.IsRunning)
                EditorTrackingSession.Instance.Start();
            Repaint();
        }

        private void OnDisable()
        {
            if (instance == this) instance = null;
            EditorTrackingSession.Instance.SnapshotUpdated -= OnSnapshot;
        }

        private void OnSnapshot(TrackingSnapshot snapshot)
        {
            if (snapshot.Right.Valid)
                confidenceHistory.Add(snapshot.Right.Confidence);
            else confidenceHistory.Add(0f);
            if (confidenceHistory.Count > 300) confidenceHistory.RemoveAt(0);
            UpdateStatus(snapshot);
            if (Time.realtimeSinceStartup - lastRepaint > 0.033f) Repaint();
        }

        private void UpdateStatus(TrackingSnapshot snapshot)
        {
            var bridge = EditorTrackingSession.Instance;
            if (!bridge.IsRunning) { statusText = "Stopped"; statusColor = Color.gray; return; }
            if (!snapshot.Right.Valid && !snapshot.Left.Valid) { statusText = "No hand data"; statusColor = Color.yellow; return; }
            statusText = $"Bridge running · {snapshot.Right.Confidence:F2} conf · {snapshot.FrameSize.x}×{snapshot.FrameSize.y}";
            statusColor = Color.green;
        }

        private void OnGUI()
        {
            DrawToolbar();
            GUILayout.BeginHorizontal();
            DrawPreview();
            DrawInspector();
            GUILayout.EndHorizontal();
            DrawTimeline();
            DrawLog();
            DrawBottomBar();
        }

        private void DrawToolbar()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            var profile = EditorTrackingSession.Instance.Profile;
            var sourceNames = new[] { "Live Camera", "Video", "Recording", "Play Mode Hub" };
            var idx = Mathf.Clamp(Array.IndexOf(sourceNames, profile?.ProfileName ?? "Live Camera"), 0, sourceNames.Length - 1);
            idx = GUILayout.SelectionGrid(idx, sourceNames, 4, EditorStyles.toolbarButton) ;
            if (GUILayout.Button(EditorTrackingSession.Instance.IsRunning ? "■ Stop" : "● Start", EditorStyles.toolbarButton, GUILayout.Width(70)))
            {
                if (EditorTrackingSession.Instance.IsRunning) EditorTrackingSession.Instance.Stop();
                else EditorTrackingSession.Instance.Start();
            }
            if (GUILayout.Button("Recalibrate", EditorStyles.toolbarButton, GUILayout.Width(80)))
                EditorTrackingSession.Instance.Recognizer.RequestAction(GestureAction.Pause);
            GUILayout.Label(statusText, EditorStyles.toolbarButton);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawPreview()
        {
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(640), GUILayout.Height(360));
            GUILayout.Label("Preview", EditorStyles.boldLabel);
            previewRect = GUILayoutUtility.GetRect(640, 360);
            if (previewTexture != null)
                GUI.DrawTexture(previewRect, previewTexture, ScaleMode.ScaleToFit);
            else
            {
                GUI.Box(previewRect, "No preview");
            }
            // Draw hand landmarks overlay if available
            var snapshot = EditorTrackingSession.Instance.Snapshot;
            if (snapshot.Right.Valid)
                DrawHandOverlay(snapshot.Right, previewRect, snapshot.FrameSize);
            GUILayout.EndVertical();
        }

        private void DrawHandOverlay(HandPoseFrame hand, Rect rect, Vector2Int frameSize)
        {
            var points = new List<Vector2>();
            var scaleX = rect.width / 1280f;
            var scaleY = rect.height / 720f;
            foreach (var p in hand.Points)
                points.Add(new Vector2(rect.x + p.x * rect.width, rect.y + (1f - p.y) * rect.height));
            TrackingDrawing.DrawHand(points, TrackingDrawing.ConfidenceColor(hand.Confidence));
            var result = HandPoseClassifier.Classify(hand, frameSize, false);
            TrackingDrawing.DrawPoseLabel(points[0], result.Pose, result.Confidence, "R · ");
        }

        private void DrawInspector()
        {
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(240));
            GUILayout.Label("Inspector", EditorStyles.boldLabel);
            var snapshot = EditorTrackingSession.Instance.Snapshot;
            var hand = snapshot.Right.Valid ? snapshot.Right : snapshot.Left;
            if (hand.Valid)
            {
                GUILayout.Label($"Active hand: {hand.Hand}");
                GUILayout.Label($"Confidence: {hand.Confidence:F2}");
                GUILayout.Space(6);
                GUILayout.Label("Extensions:", EditorStyles.boldLabel);
                var result = HandPoseClassifier.Classify(hand, snapshot.FrameSize, false);
                GUILayout.Label($"Thumb: {result.ExtThumb:F2}");
                GUILayout.Label($"Index: {result.ExtIndex:F2}");
                GUILayout.Label($"Middle: {result.ExtMiddle:F2}");
                GUILayout.Label($"Ring: {result.ExtRing:F2}");
                GUILayout.Label($"Little: {result.ExtLittle:F2}");
                GUILayout.Label($"Pinch dist: {result.PinchDistance:F2}");
                GUILayout.Space(6);
                GUILayout.Label($"Raw pose: {result.Pose}");
                GUILayout.Label($"Hand size: {result.HandSize:F3}");
                GUILayout.Label($"Stable: {EditorTrackingSession.Instance.Recognizer.Right.StablePose}");
            }
            else GUILayout.Label("No hand tracked");
            GUILayout.Space(10);
            if (GUILayout.Button("Advanced")) { }
            GUILayout.EndVertical();
        }

        private void DrawTimeline()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Timeline (last 10 s)", EditorStyles.boldLabel);
            var timelineRect = GUILayoutUtility.GetRect(0, 100);
            if (confidenceHistory.Count > 1)
            {
                Handles.BeginGUI();
                Handles.color = Color.cyan;
                for (int i = 1; i < confidenceHistory.Count; i++)
                {
                    var x0 = timelineRect.x + (i - 1) * timelineRect.width / (confidenceHistory.Count - 1);
                    var x1 = timelineRect.x + i * timelineRect.width / (confidenceHistory.Count - 1);
                    var y0 = timelineRect.y + timelineRect.height * (1f - confidenceHistory[i - 1]);
                    var y1 = timelineRect.y + timelineRect.height * (1f - confidenceHistory[i]);
                    Handles.DrawLine(new Vector3(x0, y0), new Vector3(x1, y1));
                }
                Handles.EndGUI();
            }
            GUILayout.EndVertical();
        }

        private void DrawLog()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Actions log", EditorStyles.boldLabel);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(100));
            GUILayout.Label("12:04:31.220  RangedHoldStart (Right)");
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private void DrawBottomBar()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("● Record .lhtrec", EditorStyles.toolbarButton, GUILayout.Width(110))) { }
            if (GUILayout.Button("Open Recording…", EditorStyles.toolbarButton, GUILayout.Width(100))) { }
            if (GUILayout.Button("Clear Log", EditorStyles.toolbarButton, GUILayout.Width(80))) { }
            GUILayout.FlexibleSpace();
            GUILayout.Label("Keys: R record, L clear");
            GUILayout.EndHorizontal();
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup - lastRepaint > 0.033f)
            {
                lastRepaint = Time.realtimeSinceStartup;
                Repaint();
            }
        }
    }
}
