using System.Collections.Generic;
using LHAN.Tracking;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    /// <summary>LHAN ▸ Tracking ▸ Head Tracking (§7.2, ⌥⌘2).</summary>
    public sealed class HeadTrackingWindow : EditorWindow
    {
        private const float GraphSeconds = 10f;
        private const float GraphRange = 45f;
        private readonly List<(float time, float value)> yawHistory = new List<(float, float)>();
        private readonly List<(float time, float value)> pitchHistory = new List<(float, float)>();
        private readonly List<(float time, float value)> rollHistory = new List<(float, float)>();
        private readonly List<float> dodgeMarkers = new List<float>(16);
        private double lastSample;

        [MenuItem("LHAN/Tracking/Head Tracking %#2")]
        private static void Open() => GetWindow<HeadTrackingWindow>("Head Tracking");

        private void OnEnable()
        {
            titleContent = new GUIContent("Head Tracking");
            minSize = new Vector2(760f, 520f);
            var session = EditorTrackingSession.Instance;
            session.SnapshotUpdated += OnSnapshot;
            session.HeadGestures.SideDodge += OnSideDodge;
            if (!session.IsRunning) session.Start();
        }

        private void OnDisable()
        {
            var session = EditorTrackingSession.Instance;
            session.SnapshotUpdated -= OnSnapshot;
            session.HeadGestures.SideDodge -= OnSideDodge;
        }

        private void OnSideDodge(int direction)
        {
            dodgeMarkers.Add(Now);
        }

        private static float Now => (float)EditorApplication.timeSinceStartup;

        private void OnSnapshot(TrackingSnapshot snapshot)
        {
            var now = Now;
            if (now - lastSample < 1f / 60f) return;
            lastSample = now;
            Append(yawHistory, now, snapshot.Head.YawDeg);
            Append(pitchHistory, now, snapshot.Head.PitchDeg);
            Append(rollHistory, now, snapshot.Head.RollDeg);
            dodgeMarkers.RemoveAll(t => now - t > GraphSeconds);
            if (focusedWindow == this) Repaint();
        }

        private static void Append(List<(float time, float value)> history, float now, float value)
        {
            history.Add((now, value));
            while (history.Count > 0 && now - history[0].time > GraphSeconds) history.RemoveAt(0);
        }

        private void OnGUI()
        {
            var session = EditorTrackingSession.Instance;
            DrawToolbar(session);
            var snapshot = session.Snapshot;
            var head = snapshot.Head;
            var calibration = TrackingInputHub.Instance != null ? TrackingInputHub.Instance.Calibration : null;
            float yaw0 = calibration != null ? calibration.Yaw0 : 0f;
            float pitch0 = calibration != null ? calibration.Pitch0 : 0f;
            float roll0 = calibration != null ? calibration.Roll0 : 0f;

            GUILayout.BeginHorizontal();
            DrawPreview(head, snapshot.FrameSize);
            GUILayout.BeginVertical(GUILayout.Width(240f));
            var now = Now;
            float yawRel = head.YawDeg - yaw0;
            float pitchRel = head.PitchDeg - pitch0;
            float rollRel = head.RollDeg - roll0;
            float cameraPitch = 26f + Mathf.Clamp(pitchRel, -15f, 15f) * 0.6f;
            float age = head.Valid ? now - (float)head.Timestamp : -1f;
            GUILayout.Label("Readouts", EditorStyles.boldLabel);
            GUILayout.Label($"Raw yaw/pitch/roll: {head.YawDeg:F1} / {head.PitchDeg:F1} / {head.RollDeg:F1}°");
            GUILayout.Label($"Relative yaw/pitch/roll: {yawRel:F1} / {pitchRel:F1} / {rollRel:F1}°");
            GUILayout.Label($"Turn rate: {session.HeadGestures.SteeringTurnRate:F1} °/s");
            DrawBar(GUILayoutUtility.GetRect(220f, 14f), session.HeadGestures.SteeringTurnRate, -140f, 140f,
                Color.cyan);
            GUILayout.Label($"Camera pitch: {cameraPitch:F1}°");
            GUILayout.Label($"Face confidence: {head.Confidence:F2}");
            GUILayout.Label($"Packet age: {(head.Valid ? age.ToString("F2") + " s" : "no data")}");
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Recalibrate"))
                session.Recognizer.RequestAction(GestureAction.Pause);
            if (GUILayout.Button("Reset Graphs"))
            {
                yawHistory.Clear();
                pitchHistory.Clear();
                rollHistory.Clear();
                dodgeMarkers.Clear();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            GUILayout.Label("Yaw (°)", EditorStyles.miniBoldLabel);
            DrawGraph(GUILayoutUtility.GetRect(0f, 88f, GUILayout.ExpandWidth(true)), yawHistory, yaw0,
                deadZone: true, fullTurn: true);
            GUILayout.Label("Pitch (°)", EditorStyles.miniBoldLabel);
            DrawGraph(GUILayoutUtility.GetRect(0f, 88f, GUILayout.ExpandWidth(true)), pitchHistory, pitch0,
                deadZone: false, fullTurn: false);
            GUILayout.Label("Roll (°)", EditorStyles.miniBoldLabel);
            DrawGraph(GUILayoutUtility.GetRect(0f, 88f, GUILayout.ExpandWidth(true)), rollHistory, roll0,
                deadZone: false, fullTurn: false, markers: dodgeMarkers);
        }

        private void DrawToolbar(EditorTrackingSession session)
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Source", EditorStyles.miniLabel, GUILayout.Width(44f));
            var sources = new[] { "Profile_LiveRig", "Profile_VideoSim", "Profile_Recording", "Profile_KeyboardOnly" };
            var labels = new[] { "Live Camera", "Video", "Recording", "Play Mode Hub" };
            int current = 0;
            var profileName = session.Profile != null ? session.Profile.ProfileName : "Profile_KeyboardOnly";
            int found = System.Array.IndexOf(sources, profileName);
            if (found >= 0) current = found;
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
            var vision = session.VisionSource;
            string status = !session.IsRunning ? "Stopped"
                : vision != null && vision.Status == SourceStatus.Failed ? "Bridge exited: " + vision.StatusDetail
                : vision != null ? "Bridge running · " + vision.StatusDetail
                : "Running · " + (session.Profile != null ? session.Profile.ProfileName : "profile");
            GUILayout.Label(status, EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawPreview(HeadPoseFrame head, Vector2Int frameSize)
        {
            var rect = GUILayoutUtility.GetRect(480f, 270f, GUILayout.Width(480f), GUILayout.Height(270f));
            EditorGUI.DrawRect(rect, new Color(0.08f, 0.09f, 0.11f));
            GUI.Box(rect, head.Valid ? $"Preview (face {(head.Valid ? head.Confidence.ToString("F2") : "0")})" : "No face data");
            if (!head.Valid) return;
            var centre = new Vector2(rect.x + (1f - head.FaceCenter.x) * rect.width,
                rect.y + (1f - head.FaceCenter.y) * rect.height);
            var size = new Vector2(head.FaceSize.x * rect.width, head.FaceSize.y * rect.height);
            var faceRect = new Rect(centre.x - size.x * 0.5f, centre.y - size.y * 0.5f, size.x, size.y);
            Handles.BeginGUI();
            TrackingDrawing.DrawFaceRect(faceRect, Color.grey);
            var direction = new Vector2(Mathf.Sin(head.YawDeg * Mathf.Deg2Rad),
                -Mathf.Sin(head.PitchDeg * Mathf.Deg2Rad));
            TrackingDrawing.DrawArrow(centre, centre + direction * 70f, Color.cyan);
            Handles.EndGUI();
        }

        private static void DrawGraph(Rect rect, List<(float time, float value)> history, float neutral,
            bool deadZone, bool fullTurn, List<float> markers = null)
        {
            EditorGUI.DrawRect(rect, new Color(0.08f, 0.09f, 0.11f));
            float now = Now;
            float MapY(float value) => rect.y + Mathf.InverseLerp(GraphRange, -GraphRange, value) * rect.height;
            float MapT(float time) => rect.x + (1f - (now - time) / GraphSeconds) * rect.width;
            if (deadZone)
            {
                EditorGUI.DrawRect(new Rect(rect.x, MapY(neutral + 5f), rect.width, MapY(neutral - 5f) - MapY(neutral + 5f)),
                    new Color(0.3f, 0.5f, 0.3f, 0.15f));
            }
            if (fullTurn)
            {
                EditorGUI.DrawRect(new Rect(rect.x, MapY(neutral + 25f) - 1f, rect.width, 1f), new Color(1f, 0.6f, 0f, 0.5f));
                EditorGUI.DrawRect(new Rect(rect.x, MapY(neutral - 25f) - 1f, rect.width, 1f), new Color(1f, 0.6f, 0f, 0.5f));
            }
            if (neutral >= -GraphRange && neutral <= GraphRange)
                EditorGUI.DrawRect(new Rect(rect.x, MapY(neutral) - 1f, rect.width, 1f), new Color(1f, 1f, 1f, 0.35f));
            for (int i = 1; i < history.Count; i++)
            {
                var previous = history[i - 1];
                var current = history[i];
                if (now - current.time > GraphSeconds) continue;
                float x0 = MapT(previous.time), x1 = MapT(current.time);
                if (x1 < rect.x || x0 > rect.xMax) continue;
                float y0 = MapY(Mathf.Clamp(previous.value, -GraphRange, GraphRange));
                float y1 = MapY(Mathf.Clamp(current.value, -GraphRange, GraphRange));
                Vector2 a = new Vector2(x0, y0), b = new Vector2(x1, y1);
                Handles.BeginGUI();
                Handles.DrawLine(a, b);
                Handles.EndGUI();
                GUI.color = Color.cyan;
                EditorGUI.DrawRect(new Rect(Mathf.Min(x0, x1), Mathf.Min(y0, y1), 1f, Mathf.Abs(y1 - y0) + 1f), Color.cyan);
                GUI.color = Color.white;
            }
            if (markers == null) return;
            foreach (var marker in markers)
            {
                float x = MapT(marker);
                if (x < rect.x || x > rect.xMax) continue;
                Handles.BeginGUI();
                Handles.color = new Color(1f, 0.4f, 0.2f, 0.8f);
                Handles.DrawSolidDisc(new Vector2(x, rect.yMax - 8f), Vector3.forward, 5f);
                Handles.EndGUI();
            }
        }

        private static void DrawBar(Rect rect, float value, float min, float max, Color colour)
        {
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.17f));
            float mid = (min + max) * 0.5f;
            float fraction = Mathf.Clamp01((value - min) / (max - min));
            float midFraction = Mathf.Clamp01((mid - min) / (max - min));
            float from = Mathf.Min(fraction, midFraction);
            float width = Mathf.Abs(fraction - midFraction);
            EditorGUI.DrawRect(new Rect(rect.x + from * rect.width, rect.y, width * rect.width, rect.height), colour);
            EditorGUI.DrawRect(new Rect(rect.x + midFraction * rect.width - 1f, rect.y, 1f, rect.height), Color.white);
        }
    }
}
