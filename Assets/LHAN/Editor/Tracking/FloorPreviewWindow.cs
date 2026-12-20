using LHAN.Tracking;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    public sealed class FloorPreviewWindow : EditorWindow
    {
        private Texture2D previewTexture;

        [MenuItem("LHAN/Dungeon/Floor Preview %#5")]
        private static void Open() => GetWindow<FloorPreviewWindow>("Floor Preview");

        private void OnEnable() => titleContent = new GUIContent("Floor Preview");

        private void OnGUI()
        {
            GUILayout.Label("Floor Preview", EditorStyles.boldLabel);
            var rect = GUILayoutUtility.GetRect(400, 300);
            if (previewTexture != null)
                GUI.DrawTexture(rect, previewTexture, ScaleMode.ScaleToFit);
            else GUI.Box(rect, "No floor data");
            GUILayout.Space(10);
            if (GUILayout.Button("Refresh Preview"))
                Repaint();
        }
    }
}
