using System;
using System.IO;
using LHAN.Tracking;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    public sealed class VideoSimulatorWindow : EditorWindow
    {
        private static VideoSimulatorWindow instance;
        private string selectedClip;
        private string[] clips = { "gestures_woman_1080p.mp4", "gestures_man_suit_1080p.mp4" };
        private string customPath;
        private bool isPlaying;
        private float time;
        private float duration;
        private bool loop;
        private float rate = 1f;
        private bool applyToPlayMode;
        private Vector2 scroll;
        private string status = "Idle";
        private float lastUpdate;

        [MenuItem("LHAN/Simulation/Video Simulator %#4")]
        private static void Open() => GetWindow<VideoSimulatorWindow>("Video Simulator");

        private void OnEnable()
        {
            instance = this;
            titleContent = new GUIContent("Video Sim");
            selectedClip = clips.Length > 0 ? clips[0] : null;
            RefreshStatus();
        }

        private void OnGUI()
        {
            scroll = GUILayout.BeginScrollView(scroll);
            DrawClipSelection();
            DrawControls();
            DrawPreview();
            DrawTimeline();
            DrawBottomBar();
            GUILayout.EndScrollView();
        }

        private void DrawClipSelection()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Clips", EditorStyles.boldLabel, GUILayout.Width(50));
            selectedClip = GUILayout.SelectionGrid(Array.IndexOf(clips, selectedClip), clips, clips.Length, EditorStyles.toolbarButton) >= 0
                ? clips[Mathf.Clamp(GUILayout.SelectionGrid(0, clips, clips.Length, EditorStyles.toolbarButton), 0, clips.Length - 1)]
                : selectedClip;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Open Custom Video…"))
            {
                var path = EditorUtility.OpenFilePanel("Choose a video", EditorPrefs.GetString("LHAN.Sim.LastDir", Application.dataPath), "mp4,mov,m4v");
                if (!string.IsNullOrEmpty(path))
                {
                    customPath = path;
                    EditorPrefs.SetString("LHAN.Sim.LastDir", Path.GetDirectoryName(path));
                }
            }
            if (GUILayout.Button("Use Live Camera"))
            {
                SendControl(7);
                status = "Using live camera";
            }
            if (GUILayout.Button("Apply to Play Mode"))
            {
                applyToPlayMode = !applyToPlayMode;
                status = applyToPlayMode ? "Apply to Play Mode: ON" : "Apply to Play Mode: OFF";
            }
            GUILayout.EndHorizontal();
        }

        private void DrawControls()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            var playLabel = isPlaying ? "❚❚ Pause" : "▶ Play";
            if (GUILayout.Button(playLabel, EditorStyles.toolbarButton, GUILayout.Width(70)))
            {
                isPlaying = !isPlaying;
                SendControl(isPlaying ? 1 : 2);
            }
            if (GUILayout.Button("⏮ -1f", EditorStyles.toolbarButton, GUILayout.Width(50))) SendControl(10, (sbyte)-1);
            if (GUILayout.Button("+1f ⏭", EditorStyles.toolbarButton, GUILayout.Width(50))) SendControl(10, (sbyte)1);
            loop = GUILayout.Toggle(loop, "Loop", EditorStyles.toolbarButton);
            if (loop) SendControl(4, (sbyte)(loop ? 1 : 0));
            rate = GUILayout.HorizontalSlider(rate, 0.25f, 2f, GUILayout.Width(120));
            GUILayout.Label($"Rate {rate:0.00}x", EditorStyles.toolbarButton, GUILayout.Width(60));
            GUILayout.EndHorizontal();
        }

        private void DrawPreview()
        {
            var rect = GUILayoutUtility.GetRect(640, 360, GUILayout.ExpandWidth(true));
            GUI.Box(rect, "Preview (LHP1 JPEG)");
        }

        private void DrawTimeline()
        {
            GUILayout.BeginHorizontal();
            time = GUILayout.HorizontalSlider(time, 0f, Mathf.Max(duration, 1f));
            GUILayout.Label($"{time:F2} / {duration:F2} s", EditorStyles.toolbarButton, GUILayout.Width(100));
            GUILayout.EndHorizontal();
            GUILayout.Label(status, EditorStyles.wordWrappedLabel);
        }

        private void DrawBottomBar()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("Record to .lhtrec", EditorStyles.toolbarButton, GUILayout.Width(110))) { }
            if (GUILayout.Button("Play Recording…", EditorStyles.toolbarButton, GUILayout.Width(100))) { }
            GUILayout.FlexibleSpace();
            GUILayout.Label("Space play/pause · ←/→ step · L loop · O open");
            GUILayout.EndHorizontal();
        }

        private void RefreshStatus()
        {
            var session = EditorTrackingSession.Instance;
            status = session.IsRunning ? "Video · bridge running" : "Video · bridge stopped";
        }

        private void SendControl(int command, sbyte direction = 0)
        {
            // Control is sent via the active VisionBridgeSource through TrackingInputHub
            // This window coordinates with the bridge via TrackingInputHub
            RefreshStatus();
        }

        private void Update()
        {
            RefreshStatus();
            if (isPlaying && Time.realtimeSinceStartup - lastUpdate > 0.033f)
            {
                lastUpdate = Time.realtimeSinceStartup;
                time += Time.deltaTime * rate;
                if (time > duration && loop) time = 0;
                Repaint();
            }
        }
    }
}
