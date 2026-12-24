using System;
using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Tracking
{
    [DefaultExecutionOrder(-900)]
    public sealed class TrackingInputHub : MonoBehaviour
    {
        private sealed class SourceEntry
        {
            public ITrackingSource source;
            public TrackingChannels channels;
            public int priority;
            public readonly TrackingSnapshot sample = new TrackingSnapshot();
            public double restartAt;
            public int failureCount;
        }

        private readonly List<SourceEntry> entries = new List<SourceEntry>();
        private readonly Dictionary<TrackingChannels, ITrackingSource> owners = new Dictionary<TrackingChannels, ITrackingSource>();
        private readonly TrackingSnapshot current = new TrackingSnapshot();
        private readonly TrackingSnapshot merged = new TrackingSnapshot();
        private KeyboardMouseSource keyboard;
        private TrackingCalibration calibration;

        public static TrackingInputHub Instance { get; private set; }
        public TrackingProfile Profile;
        public TrackingSnapshot Current => current;
        public IReadOnlyList<ITrackingSource> Sources
        {
            get
            {
                var result = new List<ITrackingSource>(entries.Count);
                foreach (var entry in entries) result.Add(entry.source);
                return result;
            }
        }
        public GestureRecognizer Gestures { get; } = new GestureRecognizer();
        public HeadGestureDetector HeadGestures { get; } = new HeadGestureDetector();
        public BodyDefenseDetector Defense { get; } = new BodyDefenseDetector();
        public TrackingCalibration Calibration => calibration ?? (calibration = new TrackingCalibration());
        public event Action<ITrackingSource> SourceFailed;
        public event Action CrankDashRequested;
        public event Action BackDodgeRequested;
        public static double Now => Time.realtimeSinceStartupAsDouble;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (Profile == null) Profile = TrackingProfile.CreateKeyboardOnly();
            SetProfile(Profile);
        }

        private void Update()
            => Tick(Now);

        private const string WebcamKey = "LHAN.Webcam.v1";
        private double faceSince = -1;
        private float stillYaw;
        private double lastTick;
        private TrackingSnapshot KeySample => entries.Find(e => e.source is KeyboardMouseSource)?.sample;

        private static HeadPoseFrame WithAngles(HeadPoseFrame face, HeadPoseFrame angles)
        {
            face.YawDeg = angles.YawDeg;
            face.PitchDeg = angles.PitchDeg;
            face.RollDeg = angles.RollDeg;
            return face;
        }

        /// <summary>Game ▸ Play with Webcam. Off frees the camera and leaves keyboard, mouse and crank.</summary>
        public bool WebcamOn
        {
            get => PlayerPrefs.GetInt(WebcamKey, 1) == 1;
            set
            {
                if (value == WebcamOn) return;
                PlayerPrefs.SetInt(WebcamKey, value ? 1 : 0);
                SetProfile(Profile);
            }
        }

        private const string HeadKey = "LHAN.MoveWithHead.v1";

        /// <summary>
        /// Game ▸ Move with Head: the live webcam's head turn, tilt, nod and gaze move the knight. Off by default, because a
        /// head also turns to look at the keyboard or the room. Hand gestures work either way.
        /// </summary>
        public bool MoveWithHead
        {
            get => PlayerPrefs.GetInt(HeadKey, 0) == 1;
            set
            {
                if (value == MoveWithHead) return;
                PlayerPrefs.SetInt(HeadKey, value ? 1 : 0);
                Centred = false;
                faceSince = -1;
            }
        }

        /// <summary>The live camera has the say over this channel; with Move with Head off it never has.</summary>
        private bool CameraMoves(TrackingChannels channel) => FromCamera(channel) && (MoveWithHead || !(OwnerOf(channel) is VisionBridgeSource live) || live.Kind != TrackingSourceKind.VisionCamera);

        public bool ProfileHasWebcam => Profile != null && Array.Exists(Profile.sources ?? Array.Empty<TrackingProfile.Entry>(), e => e.kind == TrackingSourceKind.VisionCamera);
        public VisionBridgeSource Webcam => Source<VisionBridgeSource>();
        public CrankHttpSource CrankFeed => Source<CrankHttpSource>();
        public KeyboardMouseSource Keys => keyboard;
        /// <summary>What the camera sees now, also while the keyboard or mouse has the say. Null without a camera.</summary>
        public TrackingSnapshot WebcamSample => entries.Find(e => e.source is VisionBridgeSource)?.sample;
        private T Source<T>() where T : class, ITrackingSource => entries.Find(e => e.source is T)?.source as T;

        /// <summary>True once this session knows where straight ahead is. Until then the camera does not steer.</summary>
        public bool Centred { get; private set; }

        /// <summary>
        /// At the start of every session: when the camera has seen the player hold still for a second, roughly facing the
        /// screen, that pose becomes straight ahead.
        /// </summary>
        private void CentreOnce(double now)
        {
            var head = current.Head;
            if (Centred)
            {
                // The centre follows slowly, so sitting askew fades out in seconds while a turn of the head still works.
                if (CameraMoves(TrackingChannels.Head) && Mathf.Abs(head.YawDeg) < 40f) Calibration.Follow(head.YawDeg, Mathf.Clamp01((float)(now - lastTick) / 5f));
                return;
            }
            if (!CameraMoves(TrackingChannels.Head) || Mathf.Abs(head.YawDeg) > 35f) { faceSince = -1; return; }
            if (faceSince < 0 || Mathf.Abs(head.YawDeg - stillYaw) > 4f) { faceSince = now; stillYaw = head.YawDeg; }
            if (now - faceSince >= 1.0) Recalibrate();
        }

        public void Tick(double now)
        {
            merged.Crank = default;
            merged.Head = default;
            merged.Eyes = default;
            merged.Left.Valid = merged.Right.Valid = false;
            merged.FrameSize = Vector2Int.zero;
            merged.VideoTime = -1;
            owners.Clear();
            foreach (var entry in entries)
            {
                if (entry.restartAt > 0 && now >= entry.restartAt)
                {
                    if (entry.failureCount < 1)
                    {
                        entry.failureCount++;
                        entry.source.Start();
                        entry.restartAt = 0;
                    }
                    else
                    {
                        SourceFailed?.Invoke(entry.source);
                        entry.restartAt = double.PositiveInfinity;
                        continue;
                    }
                }
                Clear(entry.sample);
                entry.source.Poll(now, entry.sample);
                if (entry.source.Status == SourceStatus.Failed && entry.restartAt == 0)
                {
                    entry.restartAt = now + 2.0;
                    SourceFailed?.Invoke(entry.source);
                }
            }

            MergeCrank(now);
            MergeHead(now);
            MergeEyes(now);
            MergeHands(now);
            current.CopyFrom(merged);
            Gestures.Tick(current, now, DominantHand.Right);
            bool headMoves = CameraMoves(TrackingChannels.Head), eyesMove = CameraMoves(TrackingChannels.Eyes);
            // The face's place in the picture stays, for the hand gestures measured against it; its angles do not.
            if (!headMoves && FromCamera(TrackingChannels.Head)) current.Head = WithAngles(current.Head, KeySample?.Head ?? default);
            if (!eyesMove && FromCamera(TrackingChannels.Eyes)) current.Eyes = KeySample?.Eyes ?? default;
            CentreOnce(now);
            lastTick = now;
            if (!Centred && headMoves) ActiveCalibration.Capture(current, true, eyesMove);
            else ActiveCalibration.Use(Calibration, headMoves, eyesMove);
            HeadGestures.Tick(current, ActiveCalibration, now, headMoves ? HeadGestureDetector.CameraDeadZone : HeadGestureDetector.DeadZone);
            Defense.Tick(current, now, OwnerOf(TrackingChannels.Head) is KeyboardMouseSource, headMoves);
        }

        public void SetProfile(TrackingProfile profile)
        {
            StopSources();
            Profile = profile;
            Centred = false;
            faceSince = -1;
            if (profile == null) return;
            foreach (var definition in profile.sources ?? Array.Empty<TrackingProfile.Entry>())
            {
                if (definition.kind == TrackingSourceKind.VisionCamera && !WebcamOn) continue;
                ITrackingSource source = null;
                switch (definition.kind)
                {
                    case TrackingSourceKind.VisionCamera:
                    case TrackingSourceKind.VisionVideo:
                        source = new VisionBridgeSource(definition.kind, profile.dataPort, profile.controlPort, profile.previewPort, profile.videoPath);
                        break;
                    case TrackingSourceKind.CrankHttp: source = new CrankHttpSource(profile.crankUrl); break;
                    case TrackingSourceKind.Recording: source = new RecordingSource(profile.videoPath, true); break;
                    case TrackingSourceKind.KeyboardMouse:
                        keyboard = source as KeyboardMouseSource ?? new KeyboardMouseSource();
                        source = keyboard;
                        AttachKeyboardEvents(keyboard);
                        break;
                }
                if (source == null) continue;
                var entry = new SourceEntry { source = source, channels = definition.channels, priority = definition.priority };
                entries.Add(entry);
                source.Start();
            }
            if (keyboard == null)
            {
                keyboard = new KeyboardMouseSource();
                entries.Add(new SourceEntry { source = keyboard, channels = keyboard.Channels, priority = 0 });
                AttachKeyboardEvents(keyboard);
                keyboard.Start();
            }
            entries.Sort((a, b) => b.priority.CompareTo(a.priority));
        }

        public void SetSources(ITrackingSource[] sources, int priority = 0)
        {
            if (sources == null) { StopSources(); return; }
            var priorities = new int[sources.Length];
            for (var i = 0; i < priorities.Length; i++) priorities[i] = priority;
            SetSources(sources, priorities);
        }

        public void SetSources(ITrackingSource[] sources, int[] priorities)
        {
            StopSources();
            if (sources == null) return;
            if (priorities == null || priorities.Length != sources.Length)
                throw new ArgumentException("Every tracking source must have a matching priority.", nameof(priorities));
            for (var i = 0; i < sources.Length; i++)
            {
                var source = sources[i];
                if (source == null) continue;
                entries.Add(new SourceEntry { source = source, channels = source.Channels, priority = priorities[i] });
                source.Start();
                if (source is KeyboardMouseSource keyboardSource)
                {
                    keyboard = keyboardSource;
                    AttachKeyboardEvents(keyboardSource);
                }
            }
            entries.Sort((a, b) => b.priority.CompareTo(a.priority));
        }

        public ITrackingSource OwnerOf(TrackingChannels channel)
            => owners.TryGetValue(channel, out var owner) ? owner : null;

        private void MergeCrank(double now)
        {
            SourceEntry winner = null;
            SourceEntry simulated = null;
            foreach (var entry in entries)
            {
                if ((entry.channels & TrackingChannels.Crank) == 0 || !Fresh(entry.sample.Crank.Valid, entry.sample.Crank.Timestamp, now, 0.5)) continue;
                if (entry.source is KeyboardMouseSource) simulated = entry;
                else if (winner == null) winner = entry;
            }
            if (simulated != null && keyboard.IsSimulatedActive(TrackingChannels.Crank, now))
            {
                if (winner != null && Fresh(winner.sample.Crank.Valid, winner.sample.Crank.Timestamp, now, 0.5))
                    merged.Crank = winner.sample.Crank.Rpm >= simulated.sample.Crank.Rpm ? winner.sample.Crank : simulated.sample.Crank;
                else merged.Crank = simulated.sample.Crank;
                owners[TrackingChannels.Crank] = simulated.source;
            }
            else if (winner != null)
            {
                merged.Crank = winner.sample.Crank;
                if (simulated != null && Fresh(simulated.sample.Crank.Valid, simulated.sample.Crank.Timestamp, now, 0.5)
                    && simulated.sample.Crank.Rpm > merged.Crank.Rpm)
                    merged.Crank = simulated.sample.Crank;
                owners[TrackingChannels.Crank] = winner.source;
            }
            else if (simulated != null)
            {
                merged.Crank = simulated.sample.Crank;
                owners[TrackingChannels.Crank] = simulated.source;
            }
        }

        private void MergeHead(double now)
        {
            var winner = FindWinner(TrackingChannels.Head, now, 0.5, e => e.sample.Head.Valid, e => e.sample.Head.Timestamp);
            if (winner == null) return;
            merged.Head = winner.sample.Head;
            owners[TrackingChannels.Head] = winner.source;
        }

        private void MergeEyes(double now)
        {
            var winner = FindWinner(TrackingChannels.Eyes, now, 0.5, e => e.sample.Eyes.Valid, e => e.sample.Eyes.Timestamp);
            if (winner == null) return;
            merged.Eyes = winner.sample.Eyes;
            owners[TrackingChannels.Eyes] = winner.source;
        }

        private void MergeHands(double now)
        {
            var winner = FindWinner(TrackingChannels.Hands, now, 0.25, e => e.sample.Left.Valid || e.sample.Right.Valid,
                e => Math.Max(e.sample.Left.Valid ? e.sample.Left.Timestamp : 0, e.sample.Right.Valid ? e.sample.Right.Timestamp : 0));
            if (winner == null) return;
            if (Fresh(winner.sample.Left.Valid, winner.sample.Left.Timestamp, now, 0.25)) merged.Left.CopyFrom(winner.sample.Left);
            if (Fresh(winner.sample.Right.Valid, winner.sample.Right.Timestamp, now, 0.25)) merged.Right.CopyFrom(winner.sample.Right);
            merged.FrameSize = winner.sample.FrameSize;
            merged.VideoTime = winner.sample.VideoTime;
            owners[TrackingChannels.Hands] = winner.source;
        }

        private SourceEntry FindWinner(TrackingChannels channel, double now, double freshness,
            Func<SourceEntry, bool> valid, Func<SourceEntry, double> timestamp)
        {
            SourceEntry fallback = null;
            foreach (var entry in entries)
            {
                if ((entry.channels & channel) == 0 || !Fresh(valid(entry), timestamp(entry), now, freshness)) continue;
                if (entry.source is KeyboardMouseSource) { fallback = entry; continue; }
                if (keyboard != null && keyboard.IsSimulatedActive(channel, now))
                {
                    continue;
                }
                return entry;
            }
            return fallback;
        }

        private void StopSources()
        {
            foreach (var entry in entries)
            {
                if (entry.source is KeyboardMouseSource keyboardSource)
                {
                    keyboardSource.ActionRequested -= Gestures.RequestAction;
                    keyboardSource.CalibrationRequested -= OnCalibrationRequested;
                    keyboardSource.CrankDashRequested -= OnCrankDashRequested;
                    keyboardSource.BackDodgeRequested -= OnBackDodgeRequested;
                }
                try { entry.source.Stop(); entry.source.Dispose(); } catch { }
            }
            entries.Clear();
            keyboard = null;
        }

        private void AttachKeyboardEvents(KeyboardMouseSource source)
        {
            source.ActionRequested += Gestures.RequestAction;
            source.CalibrationRequested += OnCalibrationRequested;
            source.CrankDashRequested += OnCrankDashRequested;
            source.BackDodgeRequested += OnBackDodgeRequested;
        }

        /// <summary>The saved neutral pose for camera channels, zero for channels the keyboard drives. Read this one in gameplay.</summary>
        public TrackingCalibration ActiveCalibration { get; } = new TrackingCalibration();
        private bool FromCamera(TrackingChannels channel) => OwnerOf(channel) is ITrackingSource source && !(source is KeyboardMouseSource);

        /// <summary>False when no camera sees the player, and then nothing changes.</summary>
        public bool Recalibrate()
        {
            bool seen = Calibration.Capture(current, FromCamera(TrackingChannels.Head), FromCamera(TrackingChannels.Eyes));
            Centred |= seen;
            return seen;
        }
        private void OnCalibrationRequested() => Recalibrate();
        private void OnCrankDashRequested() => CrankDashRequested?.Invoke();
        private void OnBackDodgeRequested() => BackDodgeRequested?.Invoke();

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            StopSources();
        }

        private void OnApplicationQuit() => StopSources();

        private static bool Fresh(bool valid, double timestamp, double now, double age)
            => valid && now - timestamp >= -0.05 && now - timestamp <= age;

        private static void Clear(TrackingSnapshot snapshot)
        {
            snapshot.Crank = default;
            snapshot.Head = default;
            snapshot.Eyes = default;
            snapshot.Left.Valid = snapshot.Right.Valid = false;
            snapshot.FrameSize = Vector2Int.zero;
            snapshot.VideoTime = -1;
        }
    }
}
