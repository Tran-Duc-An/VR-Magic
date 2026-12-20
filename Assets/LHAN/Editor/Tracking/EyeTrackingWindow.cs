using LHAN.Tracking;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    public sealed class EyeTrackingWindow : EditorWindow
    {
        [MenuItem("LHAN/Tracking/Eye Tracking %#3")]
        private static void Open() => GetWindow<EyeTrackingWindow>("Eye Tracking");

        private void OnEnable()
        {
            titleContent = new GUIContent("Eye Tracking");
            var session = EditorTrackingSession.Instance;
            if (!session.IsRunning) session.Start();
        }

        private void OnGUI()
        {
            GUILayout.Label("Eye Tracking", EditorStyles.boldLabel);
            var snapshot = EditorTrackingSession.Instance.Snapshot;
            var eyes = snapshot.Eyes;
            GUILayout.Label($"Gaze: {eyes.Gaze.x:F2} / {eyes.Gaze.y:F2}");
            GUILayout.Label($"Openness: {eyes.LeftOpen:F2} / {eyes.RightOpen:F2}");
            GUILayout.Label($"Mouth open: {eyes.MouthOpen:F2}");
            GUILayout.Label($"Valid: {eyes.Valid}");
            GUILayout.Space(10);
            if (GUILayout.Button("Recalibrate"))
                EditorTrackingSession.Instance.Recognizer.RequestAction(GestureAction.Pause);
        }
    }
}
