using LHAN.Tracking;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    public sealed class HeadTrackingWindow : EditorWindow
    {
        [MenuItem("LHAN/Tracking/Head Tracking %#2")]
        private static void Open() => GetWindow<HeadTrackingWindow>("Head Tracking");

        private void OnEnable()
        {
            titleContent = new GUIContent("Head Tracking");
            var session = EditorTrackingSession.Instance;
            if (!session.IsRunning) session.Start();
        }

        private void OnGUI()
        {
            GUILayout.Label("Head Tracking", EditorStyles.boldLabel);
            var snapshot = EditorTrackingSession.Instance.Snapshot;
            var head = snapshot.Head;
            GUILayout.Label($"Yaw: {head.YawDeg:F1}°  Pitch: {head.PitchDeg:F1}°  Roll: {head.RollDeg:F1}°");
            GUILayout.Label($"Confidence: {head.Confidence:F2}");
            GUILayout.Label($"Valid: {head.Valid}");
            GUILayout.Space(10);
            if (GUILayout.Button("Recalibrate"))
                EditorTrackingSession.Instance.Recognizer.RequestAction(GestureAction.Pause);
        }
    }
}
