using System;
using System.Collections.Generic;
using System.IO;
using LHAN.Tracking;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    /// <summary>LHAN ▸ Simulation ▸ Video Simulator (§7.3, ⌥⌘4).</summary>
    public sealed class VideoSimulatorWindow : EditorWindow
    {
        private static readonly string[] BundledClips =
        {
            "gestures_woman_1080p.mp4", "gestures_man_suit_1080p.mp4"
        };
        private static readonly float[] RateOptions = { 0.25f, 0.5f, 1f, 1.5f, 2f };
        private static readonly string[] RateLabels = { "0.25×", "0.5×", "1.0×", "1.5×", "2.0×" };
        private const string RecentKey = "LHAN.Sim.Recent";
        private const string ApplyKey = "LHAN.Sim.ApplyToPlayMode";
        private const string LastVideoKey = "LHAN.Sim.LastVideo";

        private static int rateIndex = 2;
        private static TrackingProfile savedProfile;
        private bool loop;
        private float scrubTime;
        private float lastSeekSent;
        private float lastUserSeekAt = -10f;
        private float duration;
        private float rate = 1f;
        private bool applyToPlayMode;
        private string status = "Idle";
        private bool recording;
        private string recordingPath;
        private FileStream recordingStream;
        private BinaryWriter recordingWriter;
        private VisionBridgeSource recordingSource;
        private int recordedFrames;
        private double recordingStart;
        private readonly List<string> recent = new List<string>();

        [MenuItem("LHAN/Simulation/Video Simulator %#4")]
        private static void Open() => GetWindow<VideoSimulatorWindow>("Video Simulator");

        private void OnEnable()
        {
            titleContent = new GUIContent("Video Simulator");
            minSize = new Vector2(820f, 600f);
            applyToPlayMode = EditorPrefs.GetBool(ApplyKey, false);
            recent.Clear();
            var stored = EditorPrefs.GetString(RecentKey, string.Empty);
            if (!string.IsNullOrEmpty(stored))
                foreach (var item in stored.Split('|'))
                    if (!string.IsNullOrEmpty(item) && !recent.Contains(item)) recent.Add(item);
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            RefreshStatus();
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            StopRecording();
        }

        private void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (!applyToPlayMode) return;
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                var hub = FindFirstObjectByType<TrackingInputHub>(FindObjectsInactive.Include);
                if (hub == null) return;
                var path = EditorPrefs.GetString(LastVideoKey, string.Empty);
                if (string.IsNullOrEmpty(path)) return;
                savedProfile = hub.Profile;
                hub.Profile = TrackingProfile.CreateVideoSim(path);
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                var hub = FindFirstObjectByType<TrackingInputHub>(FindObjectsInactive.Include);
                if (hub != null && savedProfile != null) hub.Profile = savedProfile;
                savedProfile = null;
            }
        }

        private void Update()
        {
            var session = EditorTrackingSession.Instance;
            var vision = session.VisionSource;
            if (vision != null)
            {
                var packet = vision.LatestStatus;
                if (packet != null && EditorApplication.timeSinceStartup - lastUserSeekAt > 0.3)
                {
                    if (packet.Duration > 0f) duration = packet.Duration;
                    scrubTime = packet.Time;
                    loop = packet.Loop != 0;
                    if (packet.Rate > 0f) rate = packet.Rate;
                }
            }
            RefreshStatus();
            if (focusedWindow == this) Repaint();
        }

        private void RefreshStatus()
        {
            var session = EditorTrackingSession.Instance;
            var vision = session.VisionSource;
            if (vision != null && vision.LatestStatus != null)
            {
                var packet = vision.LatestStatus;
                status = $"Video · bridge {packet.Fps:F1} fps · {Path.GetFileName(packet.Path)}";
                if (!string.IsNullOrEmpty(packet.Error)) status = "Bridge error: " + packet.Error;
            }
            else if (!session.IsRunning) status = "Stopped";
            else if (vision == null) status = "Source: " + (session.Profile != null ? session.Profile.ProfileName : "none");
            else status = "Bridge running · " + vision.StatusDetail;
        }

        private void OnGUI()
        {
            var session = EditorTrackingSession.Instance;
            HandleKeys(session);
            DrawClipSelection(session);
            DrawControls(session);
            DrawPreview(session);
            DrawTimeline(session);
            DrawClassificationStrip(session);
            DrawBottomBar(session);
        }

        private void HandleKeys(EditorTrackingSession session)
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            switch (e.keyCode)
            {
                case KeyCode.Space:
                    session.SetPlaying(!session.IsPlaying);
                    e.Use();
                    break;
                case KeyCode.LeftArrow:
                    StepFrame(session, -1);
                    e.Use();
                    break;
                case KeyCode.RightArrow:
                    StepFrame(session, 1);
                    e.Use();
                    break;
                case KeyCode.L:
                    loop = !loop;
                    session.SendControl(BridgeCommand.SetLoop, boolValue: loop);
                    e.Use();
                    break;
                case KeyCode.O:
                    OpenCustomVideo(session);
                    e.Use();
                    break;
            }
        }

        private void DrawClipSelection(EditorTrackingSession session)
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("Clips", EditorStyles.boldLabel, GUILayout.Width(44f));
            foreach (var clip in BundledClips)
            {
                if (GUILayout.Button(clip, EditorStyles.toolbarButton, GUILayout.Width(190f)))
                {
                    EditorPrefs.SetString(LastVideoKey, BundledPath(clip));
                    session.OpenVideo(BundledPath(clip));
                }
            }
            if (GUILayout.Button("Recent ▾", EditorStyles.toolbarButton, GUILayout.Width(70f)))
            {
                var menu = new GenericMenu();
                if (recent.Count == 0) menu.AddDisabledItem(new GUIContent("(empty)"));
                foreach (var item in recent)
                {
                    var path = item;
                    menu.AddItem(new GUIContent(Path.GetFileName(path)), false,
                        () => OpenCustomVideoPath(session, path));
                }
                menu.ShowAsContext();
            }
            if (GUILayout.Button("Custom…", EditorStyles.toolbarButton, GUILayout.Width(70f)))
                OpenCustomVideo(session);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Open Custom Video…")) OpenCustomVideo(session);
            if (GUILayout.Button("Use Live Camera"))
            {
                status = "Using live camera";
                session.UseLiveCamera();
            }
            bool nextApply = GUILayout.Toggle(applyToPlayMode, " Apply to Play Mode");
            if (nextApply != applyToPlayMode)
            {
                applyToPlayMode = nextApply;
                EditorPrefs.SetBool(ApplyKey, applyToPlayMode);
            }
            GUILayout.EndHorizontal();
        }

        private static string BundledPath(string clip)
            => Path.GetFullPath(Path.Combine(Application.dataPath, "../scripts/vision_hand/test_videos/" + clip));

        private void OpenCustomVideo(EditorTrackingSession session)
        {
            var path = EditorUtility.OpenFilePanel("Choose a video",
                EditorPrefs.GetString("LHAN.Sim.LastDir", Application.dataPath), "mp4,mov,m4v");
            if (string.IsNullOrEmpty(path)) return;
            EditorPrefs.SetString("LHAN.Sim.LastDir", Path.GetDirectoryName(path));
            OpenCustomVideoPath(session, path);
        }

        private void OpenCustomVideoPath(EditorTrackingSession session, string path)
        {
            if (!File.Exists(path))
            {
                status = "File not found: " + path;
                return;
            }
            EditorPrefs.SetString(LastVideoKey, path);
            recent.Remove(path);
            recent.Insert(0, path);
            while (recent.Count > 8) recent.RemoveAt(recent.Count - 1);
            EditorPrefs.SetString(RecentKey, string.Join("|", recent));
            session.OpenVideo(path);
        }

        private void DrawControls(EditorTrackingSession session)
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            var playLabel = session.IsPlaying ? "❚❚ Pause" : "▶ Play";
            if (GUILayout.Button(playLabel, EditorStyles.toolbarButton, GUILayout.Width(74f)))
                session.SetPlaying(!session.IsPlaying);
            if (GUILayout.Button("⏮ -1f", EditorStyles.toolbarButton, GUILayout.Width(52f))) StepFrame(session, -1);
            if (GUILayout.Button("+1f ⏭", EditorStyles.toolbarButton, GUILayout.Width(52f))) StepFrame(session, 1);
            bool nextLoop = GUILayout.Toggle(loop, "Loop", EditorStyles.toolbarButton);
            if (nextLoop != loop)
            {
                loop = nextLoop;
                session.SendControl(BridgeCommand.SetLoop, boolValue: loop);
            }
            int pickedRate = GUILayout.Toolbar(rateIndex, RateLabels, EditorStyles.toolbarButton, GUILayout.Width(220f));
            if (pickedRate != rateIndex)
            {
                rateIndex = pickedRate;
                rate = RateOptions[rateIndex];
                session.SendControl(BridgeCommand.SetRate, floatValue: rate);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private static void StepFrame(EditorTrackingSession session, sbyte direction)
        {
            session.SetPlaying(false);
            session.SendControl(BridgeCommand.StepFrame, direction: direction);
        }

        private void DrawPreview(EditorTrackingSession session)
        {
            var rect = GUILayoutUtility.GetRect(640f, 360f, GUILayout.Width(640f), GUILayout.Height(360f));
            EditorGUI.DrawRect(rect, new Color(0.08f, 0.09f, 0.11f));
            GUI.Box(rect, "Preview (LHP1 JPEG) · " + (session.IsRunning ? "bridge streaming" : "stopped"));
            var snapshot = session.Snapshot;
            if (!snapshot.Right.Valid && !snapshot.Left.Valid && !snapshot.Head.Valid) return;
            Handles.BeginGUI();
            foreach (var hand in new[] { snapshot.Left, snapshot.Right })
            {
                if (!hand.Valid) continue;
                var points = new List<Vector2>(hand.Points.Length);
                foreach (var p in hand.Points)
                    points.Add(new Vector2(rect.x + p.x * rect.width, rect.y + (1f - p.y) * rect.height));
                TrackingDrawing.DrawHand(points, TrackingDrawing.ConfidenceColor(hand.Confidence), 4f, 2f);
            }
            if (snapshot.Head.Valid)
            {
                var centre = new Vector2(rect.x + (1f - snapshot.Head.FaceCenter.x) * rect.width,
                    rect.y + (1f - snapshot.Head.FaceCenter.y) * rect.height);
                var size = new Vector2(snapshot.Head.FaceSize.x * rect.width, snapshot.Head.FaceSize.y * rect.height);
                TrackingDrawing.DrawFaceRect(new Rect(centre.x - size.x * 0.5f, centre.y - size.y * 0.5f,
                    size.x, size.y), Color.grey);
            }
            Handles.EndGUI();
        }

        private void DrawTimeline(EditorTrackingSession session)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Scrub", GUILayout.Width(40f));
            float next = GUILayout.HorizontalSlider(scrubTime, 0f, Mathf.Max(duration, 0.01f), GUILayout.ExpandWidth(true));
            if (Mathf.Abs(next - scrubTime) > 0.001f)
            {
                scrubTime = next;
                lastUserSeekAt = (float)EditorApplication.timeSinceStartup;
                if (lastUserSeekAt - lastSeekSent >= 0.1f)
                {
                    lastSeekSent = lastUserSeekAt;
                    session.SendControl(BridgeCommand.Seek, floatValue: scrubTime);
                }
            }
            GUILayout.Label($"{scrubTime:00.00} / {duration:00.00} s", EditorStyles.toolbarButton, GUILayout.Width(110f));
            GUILayout.EndHorizontal();
            GUILayout.Label(status, EditorStyles.wordWrappedLabel);
        }

        private void DrawClassificationStrip(EditorTrackingSession session)
        {
            var snapshot = session.Snapshot;
            string right = snapshot.Right.Valid
                ? session.Recognizer.Right.StablePose + $" ({snapshot.Right.Confidence:F2})" : "lost";
            string left = snapshot.Left.Valid
                ? session.Recognizer.Left.StablePose + $" ({snapshot.Left.Confidence:F2})" : "lost";
            string line = $"Stable pose L: {left} · R: {right} · Head yaw: {snapshot.Head.YawDeg:F1}° · " +
                $"Gaze x: {snapshot.Eyes.Gaze.x:F2} · Crank: {snapshot.Crank.Rpm:F0} RPM";
            GUILayout.Label(line, EditorStyles.helpBox);
        }

        private void DrawBottomBar(EditorTrackingSession session)
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button(recording ? "■ Stop Recording" : "● Record to .lhtrec",
                    EditorStyles.toolbarButton, GUILayout.Width(130f)))
            {
                if (recording) StopRecording();
                else StartRecording(session);
            }
            if (GUILayout.Button("Play Recording…", EditorStyles.toolbarButton, GUILayout.Width(110f)))
            {
                var path = EditorUtility.OpenFilePanel("Choose a recording", Application.dataPath, "lhtrec");
                if (!string.IsNullOrEmpty(path)) session.OpenRecording(path);
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label("Space play/pause · ←/→ step · L loop · O open");
            GUILayout.EndHorizontal();
        }

        private void StartRecording(EditorTrackingSession session)
        {
            var vision = session.VisionSource;
            if (vision == null)
            {
                status = "Recording needs a Vision source (Video or Live Camera).";
                return;
            }
            var defaultName = "Assets/LHAN/Tests/Recordings/" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".lhtrec";
            var path = EditorUtility.SaveFilePanel("Save recording", Path.GetDirectoryName(defaultName),
                Path.GetFileName(defaultName), "lhtrec");
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                recordingStream = File.Open(path, FileMode.Create, FileAccess.ReadWrite);
                recordingWriter = new BinaryWriter(recordingStream);
                recordingWriter.Write(new[] { (byte)'L', (byte)'H', (byte)'R', (byte)'1', (byte)1 });
                recordingWriter.Write((uint)0);
                recordingPath = path;
                recordedFrames = 0;
                recordingStart = EditorApplication.timeSinceStartup;
                recordingSource = vision;
                recordingSource.PacketReceived += OnPacketReceived;
                recording = true;
                status = "Recording to " + Path.GetFileName(path);
            }
            catch (Exception exception)
            {
                status = "Recording failed: " + exception.Message;
                StopRecording();
            }
        }

        private void OnPacketReceived(BridgeDataPacket packet)
        {
            if (!recording || recordingWriter == null || packet == null) return;
            var bytes = BridgeProtocol.Build(packet);
            double time = EditorApplication.timeSinceStartup - recordingStart;
            recordingWriter.Write(time);
            recordingWriter.Write((ushort)bytes.Length);
            recordingWriter.Write(bytes);
            recordedFrames++;
        }

        private void StopRecording()
        {
            if (recordingSource != null) recordingSource.PacketReceived -= OnPacketReceived;
            recordingSource = null;
            if (!recording && recordingWriter == null) return;
            recording = false;
            try
            {
                if (recordingWriter != null)
                {
                    recordingWriter.Flush();
                    recordingStream.Seek(5, SeekOrigin.Begin);
                    recordingWriter.Write((uint)recordedFrames);
                    recordingWriter.Flush();
                    recordingWriter.Dispose();
                }
                status = $"Saved {recordedFrames} frames to {Path.GetFileName(recordingPath)}";
            }
            catch (Exception exception)
            {
                status = "Recording save failed: " + exception.Message;
            }
            recordingWriter = null;
            recordingStream = null;
            recordingPath = null;
        }
    }
}
