using System.Collections.Generic;
using LHAN.Combat;
using LHAN.Tracking;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    /// <summary>LHAN ▸ Tracking ▸ Eye Tracking (§7.2, ⌥⌘3).</summary>
    public sealed class EyeTrackingWindow : EditorWindow
    {
        private const float GraphSeconds = 10f;
        private readonly List<(float time, float left, float right)> opennessHistory = new List<(float, float, float)>();
        private readonly List<Vector2> gazeTrail = new List<Vector2>(64);
        private double lastSample;
        private float closedSince = -1f;
        private string blinkState = "Open";

        [MenuItem("LHAN/Tracking/Eye Tracking %#3")]
        private static void Open() => GetWindow<EyeTrackingWindow>("Eye Tracking");

        private void OnEnable()
        {
            titleContent = new GUIContent("Eye Tracking");
            minSize = new Vector2(760f, 520f);
            var session = EditorTrackingSession.Instance;
            session.SnapshotUpdated += OnSnapshot;
            if (!session.IsRunning) session.Start();
        }

        private void OnDisable()
        {
            EditorTrackingSession.Instance.SnapshotUpdated -= OnSnapshot;
        }

        private static float Now => (float)EditorApplication.timeSinceStartup;

        private void OnSnapshot(TrackingSnapshot snapshot)
        {
            var now = Now;
            if (now - lastSample < 1f / 30f) return;
            lastSample = now;
            var eyes = snapshot.Eyes;
            opennessHistory.Add((now, eyes.LeftOpen, eyes.RightOpen));
            while (opennessHistory.Count > 0 && now - opennessHistory[0].time > GraphSeconds) opennessHistory.RemoveAt(0);
            var smoothed = EditorTrackingSession.Instance.HeadGestures.GazeSmoothed;
            gazeTrail.Add(smoothed);
            if (gazeTrail.Count > 64) gazeTrail.RemoveAt(0);

            bool closed = eyes.Valid && eyes.LeftOpen < 0.25f && eyes.RightOpen < 0.25f;
            if (closed && closedSince < 0f) closedSince = now;
            if (!closed && closedSince >= 0f)
            {
                float duration = now - closedSince;
                blinkState = duration >= 0.35f && duration <= 0.90f ? "LongBlink → BackDodge"
                    : duration >= 0.30f ? "Blink (ignored)" : "Blink (ignored)";
                closedSince = -1f;
            }
            else if (closed)
            {
                float held = now - closedSince;
                blinkState = held > 0.90f ? "LongBlink → BackDodge" : held >= 0.30f ? "LongBlink" : "Closed";
            }
            else blinkState = "Open";
            if (focusedWindow == this) Repaint();
        }

        private void OnGUI()
        {
            var session = EditorTrackingSession.Instance;
            DrawToolbar(session);
            var snapshot = session.Snapshot;
            var eyes = snapshot.Eyes;
            var calibration = TrackingInputHub.Instance != null ? TrackingInputHub.Instance.Calibration : null;
            float gazeX = eyes.Gaze.x - (calibration != null ? calibration.Gaze0.x : 0f);
            float gazeY = eyes.Gaze.y - (calibration != null ? calibration.Gaze0.y : 0f);
            var smoothed = session.HeadGestures.GazeSmoothed;
            float age = eyes.Valid ? Now - (float)eyes.Timestamp : -1f;

            GUILayout.BeginHorizontal();
            DrawPreview(eyes, snapshot.FrameSize);
            GUILayout.BeginVertical(GUILayout.Width(240f));
            GUILayout.Label("Readouts", EditorStyles.boldLabel);
            GUILayout.Label($"Raw gaze: {gazeX:F2} / {gazeY:F2}");
            GUILayout.Label($"Smoothed gaze: {smoothed.x:F2} / {smoothed.y:F2}");
            GUILayout.Label($"Aim yaw offset: {20f * smoothed.x:F1}°");
            GUILayout.Label($"Camera lead: {12f * smoothed.x:F1}°");
            if (Application.isPlaying)
            {
                var resolver = FindFirstObjectByType<AimResolver>();
                var target = resolver != null ? resolver.LockedTarget : null;
                string targetName = target is Component component ? component.name : "none";
                GUILayout.Label($"Lock target: {targetName}");
            }
            else GUILayout.Label("Lock target: (Play mode only)");
            GUILayout.Label($"Mouth open: {eyes.MouthOpen:F2}");
            DrawBar(GUILayoutUtility.GetRect(220f, 10f), eyes.MouthOpen, Color.magenta);
            GUILayout.Label($"Confidence: {eyes.Confidence:F2}");
            GUILayout.Label($"Packet age: {(eyes.Valid ? age.ToString("F2") + " s" : "no data")}");
            GUILayout.Space(8f);
            if (GUILayout.Button("Recalibrate"))
                session.Recognizer.RequestAction(GestureAction.Pause);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            GUILayout.Label($"Eye openness · blink state: {blinkState}", EditorStyles.miniBoldLabel);
            DrawOpennessBars(eyes);
            DrawOpennessGraph(GUILayoutUtility.GetRect(0f, 88f, GUILayout.ExpandWidth(true)));
            GUILayout.EndVertical();
            GUILayout.BeginVertical(GUILayout.Width(210f));
            GUILayout.Label("Gaze plot", EditorStyles.miniBoldLabel);
            DrawGazePlot(GUILayoutUtility.GetRect(200f, 200f, GUILayout.Width(200f), GUILayout.Height(200f)), gazeX, gazeY, smoothed);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void DrawToolbar(EditorTrackingSession session)
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Source", EditorStyles.miniLabel, GUILayout.Width(44f));
            var sources = new[] { "Profile_LiveRig", "Profile_VideoSim", "Profile_Recording", "Profile_KeyboardOnly" };
            var labels = new[] { "Live Camera", "Video", "Recording", "Play Mode Hub" };
            var profileName = session.Profile != null ? session.Profile.ProfileName : "Profile_KeyboardOnly";
            int found = System.Array.IndexOf(sources, profileName);
            int current = found >= 0 ? found : 0;
            int picked = GUILayout.Toolbar(current, labels, EditorStyles.toolbarButton);
            if (picked != current) session.SelectSourceProfile(sources[picked]);
            if (GUILayout.Button(session.IsRunning ? "■ Stop" : "● Start", EditorStyles.toolbarButton,
                    GUILayout.Width(64f)))
            {
                if (session.IsRunning) session.Stop();
                else session.Start();
            }
            if (GUILayout.Button("Recalibrate", EditorStyles.toolbarButton, GUILayout.Width(84f)))
                session.Recognizer.RequestAction(GestureAction.Pause);
            GUILayout.Label(session.IsRunning ? "Running" : "Stopped", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawPreview(EyeGazeFrame eyes, Vector2Int frameSize)
        {
            var rect = GUILayoutUtility.GetRect(480f, 270f, GUILayout.Width(480f), GUILayout.Height(270f));
            EditorGUI.DrawRect(rect, new Color(0.08f, 0.09f, 0.11f));
            GUI.Box(rect, eyes.Valid ? "Preview (eye region ×2 crop)" : "No eye data");
            if (!eyes.Valid) return;
            Handles.BeginGUI();
            // Eye region crop: left and right halves of the upper central band, zoomed ×2.
            float eyeBandHeight = rect.height * 0.25f;
            float eyeBandY = rect.y + rect.height * 0.35f;
            var leftCrop = new Rect(rect.x + 40f, eyeBandY, rect.width * 0.4f, eyeBandHeight);
            var rightCrop = new Rect(rect.x + rect.width * 0.55f, eyeBandY, rect.width * 0.4f, eyeBandHeight);
            Handles.color = Color.grey;
            Handles.DrawSolidRectangleWithOutline(leftCrop, new Color(0.4f, 0.4f, 0.4f, 0.15f), Color.grey);
            Handles.DrawSolidRectangleWithOutline(rightCrop, new Color(0.4f, 0.4f, 0.4f, 0.15f), Color.grey);
            var gaze = new Vector2(Mathf.Clamp(eyes.Gaze.x, -1f, 1f), Mathf.Clamp(eyes.Gaze.y, -1f, 1f));
            foreach (var crop in new[] { leftCrop, rightCrop })
            {
                var pupil = new Vector2(crop.center.x + gaze.x * crop.width * 0.4f,
                    crop.center.y + gaze.y * crop.height * 0.4f);
                Handles.color = Color.white;
                Handles.DrawSolidDisc(pupil, Vector3.forward, 4f);
            }
            Handles.EndGUI();
        }

        private static void DrawOpennessBars(EyeGazeFrame eyes)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"L {eyes.LeftOpen:F2}", GUILayout.Width(56f));
            DrawBar(GUILayoutUtility.GetRect(140f, 10f), eyes.LeftOpen, Color.green);
            GUILayout.Label($"R {eyes.RightOpen:F2}", GUILayout.Width(56f));
            DrawBar(GUILayoutUtility.GetRect(140f, 10f), eyes.RightOpen, Color.green);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawOpennessGraph(Rect rect)
        {
            EditorGUI.DrawRect(rect, new Color(0.08f, 0.09f, 0.11f));
            float now = Now;
            float MapY(float value) => rect.y + (1f - Mathf.Clamp01(value)) * rect.height;
            float MapT(float time) => rect.x + (1f - (now - time) / GraphSeconds) * rect.width;
            EditorGUI.DrawRect(new Rect(rect.x, MapY(0.25f) - 1f, rect.width, 1f), new Color(1f, 0.4f, 0.3f, 0.7f));
            for (int i = 1; i < opennessHistory.Count; i++)
            {
                var previous = opennessHistory[i - 1];
                var current = opennessHistory[i];
                if (now - current.time > GraphSeconds) continue;
                float x0 = MapT(previous.time), x1 = MapT(current.time);
                if (x1 < rect.x || x0 > rect.xMax) continue;
                Handles.BeginGUI();
                Handles.color = Color.green;
                Handles.DrawLine(new Vector2(x0, MapY(previous.left)), new Vector2(x1, MapY(current.left)));
                Handles.color = Color.yellow;
                Handles.DrawLine(new Vector2(x0, MapY(previous.right)), new Vector2(x1, MapY(current.right)));
                Handles.EndGUI();
            }
        }

        private void DrawGazePlot(Rect rect, float rawX, float rawY, Vector2 smoothed)
        {
            EditorGUI.DrawRect(rect, new Color(0.08f, 0.09f, 0.11f));
            var centre = rect.center;
            float radius = Mathf.Min(rect.width, rect.height) * 0.45f;
            Handles.BeginGUI();
            Handles.color = Color.grey;
            Handles.DrawWireDisc(centre, Vector3.forward, radius);
            Handles.DrawLine(centre + Vector2.left * radius, centre + Vector2.right * radius);
            Handles.DrawLine(centre + Vector2.up * radius, centre + Vector2.down * radius);
            for (int i = 1; i < gazeTrail.Count; i++)
            {
                Handles.color = new Color(1f, 0.58f, 0f, 0.5f * i / gazeTrail.Count);
                Handles.DrawLine(centre + Vector2.ClampMagnitude(gazeTrail[i - 1], 1f) * radius,
                    centre + Vector2.ClampMagnitude(gazeTrail[i], 1f) * radius);
            }
            Handles.color = Color.grey;
            Handles.DrawSolidDisc(centre + Vector2.ClampMagnitude(new Vector2(rawX, rawY), 1f) * radius,
                Vector3.forward, 4f);
            Handles.color = new Color(1f, 0.58f, 0f);
            Handles.DrawSolidDisc(centre + Vector2.ClampMagnitude(smoothed, 1f) * radius,
                Vector3.forward, 5f);
            Handles.EndGUI();
        }

        private static void DrawBar(Rect rect, float value, Color colour)
        {
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.17f));
            var fill = rect;
            fill.width *= Mathf.Clamp01(value);
            EditorGUI.DrawRect(fill, colour);
        }
    }
}
