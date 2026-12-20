using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Simulation source that starts the macOS Vision bridge (scripts/vision_hand/run.sh) on a
    /// prerecorded test video or a custom local video file, then reads the same HSB1 (hand, udp 5065)
    /// and HSF1 (face, udp 5066) packets the live bridge emits. Hot-swappable with live webcam:
    /// just point this source at a different video or stop it to fall back to the live camera.
    /// </summary>
    [DefaultExecutionOrder(-105)]
    public class VideoSimSource : MonoBehaviour, ILegCrankSource, IHeadEyeSource, IHandPoseSource
    {
        [Header("Video")]
        [SerializeField] private string videoPath;
        [Tooltip("Folder containing the Vision bridge run.sh. Defaults to scripts/vision_hand at the project root.")]
        [SerializeField] private string bridgeFolder = "scripts/vision_hand";
        [SerializeField] private bool loop = true;
        [SerializeField] private bool showDebug = false;
        [Tooltip("Extra reference videos to offer in the simulator window (online URLs opened by the Editor window, not decoded here).")]
        public string[] referenceVideos = Array.Empty<string>();

        [Header("Dead zones")]
        [SerializeField, Range(0f, 1f)] private float handPresenceFloor = 0.4f;

        public string Name => "Video Simulator";
        public bool Enabled { get; set; } = true;

        // ---- crank (no crank in video: simulated from video progress) ----
        private LegCrankFrame crank;
        public bool HasFrame => crank.Tracked;
        public LegCrankFrame CrankFrame => crank;
        public bool Connected => simRunning;
        public bool Tracked => crank.Tracked;
        public float StaleSeconds => simRunning ? 0f : 999f;

        // ---- head/eyes ----
        private HeadPoseFrame head;
        private EyeGazeFrame eyes;
        public bool HeadHasFrame => head.Tracked || eyes.Tracked;
        public bool EyeHasFrame => head.Tracked || eyes.Tracked;
        public HeadPoseFrame HeadFrame => head;
        public EyeGazeFrame EyeFrame => eyes;

        // ---- hand ----
        private HandPoseFrame hand;
        public bool HandHasFrame => hand.Tracked;
        public HandPoseFrame HandFrame => hand;

        private Process bridge;
        private bool simRunning;
        private int lastFrameId;
        private double lastPacket;
        private double simStart;

        public bool SimRunning => simRunning;
        public string VideoPath => videoPath;

        private void OnEnable()
        {
            if (!string.IsNullOrEmpty(videoPath)) StartSim(videoPath);
        }

        private void OnDisable()
        {
            StopSim();
        }

        public void Update()
        {
            if (!simRunning) return;
            if (bridge != null && bridge.HasExited)
            {
                simRunning = false;
                bridge = null;
            }

            // Crank: gentle simulated pedalling tied to video progress so the player can move while
            // the video plays. Falls to zero when the sim is paused/not running.
            float progress = simRunning ? Mathf.PingPong(Time.unscaledTime * 0.5f, 1f) : 0f;
            crank = new LegCrankFrame
            {
                Tracked = true,
                Connected = simRunning,
                Rpm = 60f + 20f * Mathf.Sin(Time.unscaledTime * 2f) * progress,
                Phase = progress,
                Revs = (int)(Time.unscaledTime * 0.5f),
                Device = "Video Sim",
                Time = Time.unscaledTimeAsDouble,
            };

            // UDP packets are read by the dedicated provider/source components (MacVisionHeadEyeSource,
            // MacVisionHandSource) on ports 5066/5065 while this source runs the bridge. Keep this
            // component's own frames stale unless a provider delivered fresh data this frame.
            bool fresh = lastPacket > 0 && Time.unscaledTime - lastPacket < 0.5f;
            if (!fresh)
            {
                hand = new HandPoseFrame { Tracked = false, Connected = false };
                head = new HeadPoseFrame { Tracked = false, Connected = false };
                eyes = new EyeGazeFrame { Tracked = false, Connected = false };
            }
        }

        /// <summary>Start the bridge on the given video file.</summary>
        public void StartSim(string path)
        {
            StopSim();
            if (string.IsNullOrEmpty(path)) return;
            videoPath = path;
            var runSh = ResolveRunSh();
            if (!File.Exists(runSh))
            {
                Debug.LogError($"[LHAN] Video simulator: run.sh not found at {runSh}");
                return;
            }
            var args = $"--video \"{path}\"";
            if (loop) args += " --loop";
            if (showDebug) args += " --show-debug";
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "bash",
                    Arguments = $"{Quote(runSh)} {args}",
                    WorkingDirectory = ResolveProjectRoot(),
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                bridge = Process.Start(psi);
                simRunning = true;
                simStart = Time.unscaledTime;
                Debug.Log($"[LHAN] Video simulator started bridge on {path}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[LHAN] Video simulator: failed to start bridge: {e.Message}");
            }
        }

        public void StopSim()
        {
            try { bridge?.CloseMainWindow(); } catch (Exception) { }
            try { bridge?.Kill(); } catch (Exception) { }
            bridge = null;
            simRunning = false;
        }

        /// <summary>Hook for providers: mark a packet as received this frame so frames stay fresh.</summary>
        public void MarkPacketReceived() => lastPacket = Time.unscaledTime;

        private static string ResolveRunSh()
        {
            var root = ResolveProjectRoot();
            var candidates = new[]
            {
                Path.Combine(root, "scripts", "vision_hand", "run.sh"),
                Path.Combine(root, "scripts", "hand_bridge", "run.sh"),
            };
            foreach (var c in candidates) if (File.Exists(c)) return c;
            return candidates[0];
        }

        private static string ResolveProjectRoot()
        {
            var root = Directory.GetParent(Application.dataPath).FullName;
            return root;
        }

        private static string Quote(string s) => s.Contains(" ") ? $"\"{s}\"" : s;
    }
}
