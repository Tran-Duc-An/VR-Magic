using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Head / eye / face source: reads the Mac Vision bridge (scripts/vision_hand) over UDP 5066
    /// via UdpFaceTracker and exposes HeadPoseFrame + EyeGazeFrame.
    /// </summary>
    [DefaultExecutionOrder(-119)]
    public class MacVisionHeadEyeSource : MonoBehaviour, IHeadEyeSource
    {
        [SerializeField] private UdpFaceTracker tracker;
        [Tooltip("If looking moves the camera the wrong way, tick this.")]
        [SerializeField] private bool flipYaw;
        [Tooltip("If looking up tilts the camera down, tick this.")]
        [SerializeField] private bool flipPitch;

        public string Name => "Mac Vision Face (udp 5066)";
        public bool Enabled { get; set; } = true;
        public bool Connected => tracker != null && tracker.Connected;
        public bool Tracked => tracker != null && tracker.Tracked;
        public float StaleSeconds => tracker != null ? Mathf.Max(0f, Time.unscaledTime - (float)trackerLastPacket) : 999f;

        private HeadPoseFrame head;
        private EyeGazeFrame eyes;
        private double trackerLastPacket;

        public bool HasFrame => head.Tracked || eyes.Tracked;
        public HeadPoseFrame HeadFrame => head;
        public EyeGazeFrame EyeFrame => eyes;

        private void OnEnable()
        {
            if (tracker == null) tracker = FindAnyObjectByType<UdpFaceTracker>();
        }

        public void Update()
        {
            head = new HeadPoseFrame { Tracked = false, Connected = false };
            eyes = new EyeGazeFrame { Tracked = false, Connected = false };
            if (!Enabled || tracker == null) return;

            head.Connected = tracker.Connected;
            eyes.Connected = tracker.Connected;
            head.Tracked = tracker.Tracked;
            eyes.Tracked = tracker.Tracked;
            if (!tracker.Tracked) return;

            head.Yaw = flipYaw ? -tracker.Yaw : tracker.Yaw;
            head.Pitch = flipPitch ? -tracker.Pitch : tracker.Pitch;
            head.Roll = tracker.Roll;
            head.FaceCenter = tracker.FaceCenter;
            head.BoxWidth = tracker.BoxWidth;
            head.BoxHeight = tracker.BoxHeight;
            head.Time = Time.unscaledTimeAsDouble;

            eyes.LeftEye = tracker.LeftEye;
            eyes.RightEye = tracker.RightEye;
            eyes.MouthOpen = tracker.MouthOpen;
            eyes.GazeX = flipYaw ? -tracker.GazeX : tracker.GazeX;
            eyes.GazeY = flipPitch ? -tracker.GazeY : tracker.GazeY;
            eyes.Time = Time.unscaledTimeAsDouble;

            trackerLastPacket = Time.unscaledTimeAsDouble;
        }
    }
}
