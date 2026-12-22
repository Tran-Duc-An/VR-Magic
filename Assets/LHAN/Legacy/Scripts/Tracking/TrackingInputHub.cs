using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Single entry point for all tracking input. Resolves sources in priority order, keeps the
    /// latest frame of each kind, and exposes normalized values the player, camera and gesture
    /// systems consume. Live macOS Vision webcam data and video-file simulation are hot-swappable.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class TrackingInputHub : MonoBehaviour
    {
        [Header("Sources (in priority order, first wins ties)")]
        [SerializeField] private List<MonoBehaviour> sources = new List<MonoBehaviour>();

        [Header("Dead zones & smoothing")]
        [Tooltip("Crank cadence below this is treated as stopped.")]
        [SerializeField] private float crankDeadzone = 2f;
        [Tooltip("Seconds-ish smoothing applied to crank cadence.")]
        [SerializeField] private float crankSmooth = 0.15f;
        [Tooltip("Look deadzone applied to head/eye gaze (0..1).")]
        [SerializeField] private float lookDeadzone = 0.12f;
        [Tooltip("Seconds-ish smoothing for gaze/head look.")]
        [SerializeField] private float lookSmooth = 0.10f;
        [Tooltip("How far the camera swings toward where the player looks (degrees).")]
        [SerializeField] private float cameraLeadDegrees = 14f;
        [Tooltip("Camera tilt range from head/eye pitch (degrees).")]
        [SerializeField] private float cameraPitchDegrees = 14f;

        private readonly List<ITrackingSource> resolved = new List<ITrackingSource>();

        private LegCrankFrame crank;
        private HeadPoseFrame head;
        private EyeGazeFrame eyes;
        private HandPoseFrame hand;

        private float smoothCrank;
        private float lookX, lookY;

        public LegCrankFrame Crank => crank;
        public HeadPoseFrame Head => head;
        public EyeGazeFrame Eyes => eyes;
        public HandPoseFrame Hand => hand;

        /// <summary>Smoothed signed rpm (0 when the crank is off / below deadzone).</summary>
        public float CrankRpm => smoothCrank;
        /// <summary>Smoothed cadence (>= 0).</summary>
        public float CrankCadence => Mathf.Abs(smoothCrank);
        /// <summary>-1..1 look left/right (smoothed, after deadzone) from head + eye gaze.</summary>
        public float LookX => lookX;
        /// <summary>-1..1 look down/up (smoothed, after deadzone) from head + eye gaze.</summary>
        public float LookY => lookY;
        /// <summary>Camera yaw lead in degrees toward the look direction.</summary>
        public float CameraLead => cameraLeadDegrees * lookX;
        /// <summary>Camera look pitch offset in degrees (positive = look up).</summary>
        public float CameraPitch => cameraPitchDegrees * lookY;
        /// <summary>True when the crank is being pedalled with real hardware.</summary>
        public bool CrankConnected => crank.Connected;
        /// <summary>True when head/eye tracking is live.</summary>
        public bool FaceTracked => head.Tracked || eyes.Tracked;
        /// <summary>True when a hand is tracked.</summary>
        public bool HandTracked => hand.Tracked;

        public void AddSource(MonoBehaviour source)
        {
            if (source is ITrackingSource && !sources.Contains(source)) sources.Add(source);
            ResolveSources();
        }

        public void RemoveSource(MonoBehaviour source)
        {
            sources.Remove(source);
            ResolveSources();
        }

        private void Awake()
        {
            ResolveSources();
            crank = new LegCrankFrame();
            head = new HeadPoseFrame();
            eyes = new EyeGazeFrame();
            hand = new HandPoseFrame();
        }

        private void ResolveSources()
        {
            resolved.Clear();
            foreach (var mb in sources)
                if (mb is ITrackingSource src && mb.isActiveAndEnabled) resolved.Add(src);
        }

        private void Update()
        {
            ResolveSources();
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);

            // Sources run their own Update via Unity's execution order (earlier than this hub).
            // Just pick the latest frame each source produced this frame.
            PickCrank();
            PickHeadEyes();
            PickHand();

            float k = 1f - Mathf.Exp(-dt / Mathf.Max(crankSmooth, 0.01f));
            smoothCrank = Mathf.Lerp(smoothCrank, ApplyCrankDeadzone(crank), k);

            float kx = 1f - Mathf.Exp(-dt / Mathf.Max(lookSmooth, 0.01f));
            lookX = Mathf.Lerp(lookX, LookXFrom(head, eyes), kx);
            lookY = Mathf.Lerp(lookY, LookYFrom(head, eyes), kx);
        }

        private void PickCrank()
        {
            crank = new LegCrankFrame { Tracked = false, Connected = false };
            foreach (var src in resolved)
            {
                // Crank sources expose rpm via reflection-free polling: check the frame type by trying
                // the dedicated cast. Sources that don't produce crank frames return default.
                if (src is ILegCrankSource cs && cs.HasFrame)
                {
                    var f = cs.CrankFrame;
                    if (f.Connected && (!crank.Connected || f.Time > crank.Time)) crank = f;
                }
            }
        }

        private void PickHeadEyes()
        {
            head = new HeadPoseFrame { Tracked = false, Connected = false };
            eyes = new EyeGazeFrame { Tracked = false, Connected = false };
            foreach (var src in resolved)
            {
                if (src is IHeadEyeSource hs && hs.HasFrame)
                {
                    var h = hs.HeadFrame;
                    var e = hs.EyeFrame;
                    if (h.Connected && (!head.Connected || h.Time > head.Time)) head = h;
                    if (e.Connected && (!eyes.Connected || e.Time > eyes.Time)) eyes = e;
                }
            }
        }

        private void PickHand()
        {
            hand = new HandPoseFrame { Tracked = false, Connected = false };
            foreach (var src in resolved)
            {
                if (src is IHandPoseSource hs2 && hs2.HasFrame)
                {
                    var f = hs2.HandFrame;
                    if (f.Connected && (!hand.Connected || f.Time > hand.Time)) hand = f;
                }
            }
        }

        private static float ApplyCrankDeadzone(LegCrankFrame f)
        {
            if (!f.Tracked || Mathf.Abs(f.Rpm) < 1f) return 0f;
            return f.Rpm;
        }

        private static float LookXFrom(HeadPoseFrame h, EyeGazeFrame e)
        {
            float gx = e.Tracked ? e.GazeX : 0f;
            float hy = h.Tracked ? Mathf.Clamp(h.Yaw / 26f, -1f, 1f) : 0f;
            float raw = Mathf.Clamp(hy * 0.7f + gx * 0.7f, -1f, 1f);
            return Deadzone(raw, 0.12f);
        }

        private static float LookYFrom(HeadPoseFrame h, EyeGazeFrame e)
        {
            float gy = e.Tracked ? e.GazeY : 0f;
            float hp = h.Tracked ? Mathf.Clamp(h.Pitch / 16f, -1f, 1f) : 0f;
            float raw = Mathf.Clamp(hp * 0.8f + gy * 0.5f, -1f, 1f);
            return Deadzone(raw, 0.12f);
        }

        private static float Deadzone(float v, float dz)
        {
            float a = Mathf.Abs(v);
            if (a <= dz) return 0f;
            return Mathf.Sign(v) * Mathf.Min(1f, (a - dz) / (1f - dz));
        }
    }

    /// <summary>A source that produces crank frames.</summary>
    public interface ILegCrankSource : ITrackingSource
    {
        bool HasFrame { get; }
        LegCrankFrame CrankFrame { get; }
    }

    /// <summary>A source that produces head and eye frames together.</summary>
    public interface IHeadEyeSource : ITrackingSource
    {
        bool HasFrame { get; }
        HeadPoseFrame HeadFrame { get; }
        EyeGazeFrame EyeFrame { get; }
    }

    /// <summary>A source that produces hand frames.</summary>
    public interface IHandPoseSource : ITrackingSource
    {
        bool HasFrame { get; }
        HandPoseFrame HandFrame { get; }
    }
}
