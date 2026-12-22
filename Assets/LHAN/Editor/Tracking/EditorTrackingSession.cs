using System;
using System.Collections.Generic;
using LHAN.Tracking;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    public sealed class EditorTrackingSession : ScriptableSingleton<EditorTrackingSession>
    {
        public static EditorTrackingSession Instance => ScriptableSingleton<EditorTrackingSession>.instance;

        [SerializeField] private TrackingProfile profile;
        private readonly List<ITrackingSource> sources = new List<ITrackingSource>();
        private readonly TrackingSnapshot snapshot = new TrackingSnapshot();
        private readonly GestureRecognizer recognizer = new GestureRecognizer();
        private readonly HeadGestureDetector headGestures = new HeadGestureDetector();
        private bool isRunning;
        private double lastUpdate;

        public TrackingProfile Profile => profile;
        public IReadOnlyList<ITrackingSource> Sources => sources;
        public TrackingSnapshot Snapshot => snapshot;
        public GestureRecognizer Recognizer => recognizer;
        public HeadGestureDetector HeadGestures => headGestures;
        public bool IsRunning => isRunning;
        public event Action<TrackingSnapshot> SnapshotUpdated;

        public void SetProfile(TrackingProfile newProfile)
        {
            Stop();
            profile = newProfile;
        }

        public void Start()
        {
            if (isRunning) return;
            Stop();
            if (profile == null)
            {
                profile = TrackingProfile.CreateKeyboardOnly();
            }
            foreach (var entry in profile.sources)
            {
                ITrackingSource source = null;
                switch (entry.kind)
                {
                    case TrackingSourceKind.VisionCamera:
                    case TrackingSourceKind.VisionVideo:
                        source = new VisionBridgeSource(entry.kind, profile.dataPort, profile.controlPort,
                            profile.previewPort, profile.videoPath);
                        break;
                    case TrackingSourceKind.CrankHttp:
                        source = new CrankHttpSource(profile.crankUrl);
                        break;
                    case TrackingSourceKind.Recording:
                        source = new RecordingSource(profile.videoPath, true);
                        break;
                    case TrackingSourceKind.KeyboardMouse:
                        source = new KeyboardMouseSource();
                        break;
                }
                if (source == null) continue;
                source.Start();
                sources.Add(source);
            }
            isRunning = true;
            lastUpdate = TrackingInputHub.Now;
            EditorApplication.update += OnEditorUpdate;
        }

        public void Stop()
        {
            if (!isRunning) return;
            EditorApplication.update -= OnEditorUpdate;
            foreach (var source in sources)
            {
                try { source.Stop(); source.Dispose(); } catch { }
            }
            sources.Clear();
            snapshot.Left.Valid = snapshot.Right.Valid = false;
            snapshot.Head.Valid = snapshot.Eyes.Valid = false;
            snapshot.Crank.Valid = false;
            isRunning = false;
        }

        public void RequestRestart()
        {
            Start();
        }

        public VisionBridgeSource VisionSource
        {
            get
            {
                foreach (var source in sources)
                    if (source is VisionBridgeSource vision) return vision;
                return null;
            }
        }

        /// <summary>Sends a bridge control packet (LHC1) through the active Vision source.</summary>
        public bool SendControl(BridgeCommand command, float floatValue = 0f, bool boolValue = false,
            sbyte direction = 0, string path = "")
        {
            var packet = new BridgeControlPacket
            {
                Command = command, FloatValue = floatValue, BoolValue = boolValue,
                Direction = direction, Path = path ?? string.Empty
            };
            bool sent = false;
            foreach (var source in sources)
            {
                if (!(source is VisionBridgeSource vision)) continue;
                vision.SendControl(packet);
                sent = true;
            }
            return sent;
        }

        /// <summary>Switches the shared source profile (Live Camera / Video / Recording / Play Mode Hub / Keyboard).</summary>
        public void SelectSourceProfile(string profileName)
        {
            var asset = AssetDatabase.LoadAssetAtPath<TrackingProfile>(
                "Assets/LHAN/ScriptableObjects/Tracking/" + profileName + ".asset");
            TrackingProfile next;
            if (asset != null)
            {
                next = Instantiate(asset);
                next.ProfileName = profileName;
            }
            else if (profileName == "Profile_KeyboardOnly") next = TrackingProfile.CreateKeyboardOnly();
            else if (profileName == "Profile_VideoSim") next = TrackingProfile.CreateVideoSim(null);
            else if (profileName == "Profile_Recording") next = TrackingProfile.CreateRecording(null);
            else next = TrackingProfile.CreateLiveRig();
            SetProfile(next);
            Start();
        }

        public void OpenVideo(string path)
        {
            SetProfile(TrackingProfile.CreateVideoSim(path));
            Start();
            SendControl(BridgeCommand.OpenVideo, path: path);
            SendControl(BridgeCommand.Play);
            if (IsRunning) isPlaying = true;
        }

        public void OpenRecording(string path)
        {
            SetProfile(TrackingProfile.CreateRecording(path));
            Start();
            if (IsRunning) isPlaying = true;
        }

        public void UseLiveCamera()
        {
            SetProfile(TrackingProfile.CreateLiveRig());
            Start();
            SendControl(BridgeCommand.UseCamera);
        }

        public bool IsPlaying => isPlaying;
        private bool isPlaying;

        public void SetPlaying(bool playing)
        {
            isPlaying = playing;
            SendControl(playing ? BridgeCommand.Play : BridgeCommand.Pause);
        }

        private void OnEditorUpdate()
        {
            if (!isRunning) return;
            var now = TrackingInputHub.Now;
            snapshot.Crank = default;
            snapshot.Head = default;
            snapshot.Eyes = default;
            snapshot.Left.Valid = snapshot.Right.Valid = false;
            snapshot.FrameSize = new Vector2Int(1280, 720);
            snapshot.VideoTime = -1;
            foreach (var source in sources)
            {
                var sample = new TrackingSnapshot();
                source.Poll(now, sample);
                if (sample.Crank.Valid) snapshot.Crank = sample.Crank;
                if (sample.Head.Valid) snapshot.Head = sample.Head;
                if (sample.Eyes.Valid) snapshot.Eyes = sample.Eyes;
                if (sample.Left.Valid) snapshot.Left.CopyFrom(sample.Left);
                if (sample.Right.Valid) snapshot.Right.CopyFrom(sample.Right);
                if (sample.FrameSize != Vector2Int.zero) snapshot.FrameSize = sample.FrameSize;
                if (sample.VideoTime >= 0) snapshot.VideoTime = sample.VideoTime;
            }
            recognizer.Tick(snapshot, now, DominantHand.Right);
            headGestures.Tick(snapshot, TrackingInputHub.Instance != null
                ? TrackingInputHub.Instance.Calibration : new TrackingCalibration(), now);
            SnapshotUpdated?.Invoke(snapshot);
        }
    }
}
