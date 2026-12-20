using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Hand source for the macOS Vision webcam bridge (scripts/vision_hand). Takes 21 landmarks from
    /// UdpHandLandmarkProvider (UDP 5065, HSB1 packet) and converts them into a single right-hand
    /// HandPoseFrame (right hand only: webcam maps any detected hand to Right). Uses
    /// LandmarkHandConverter for curl + palm rotation, with the hand placed in front of the main camera.
    /// </summary>
    [DefaultExecutionOrder(-110)]
    public class MacVisionHandSource : MonoBehaviour, IHandPoseSource
    {
        [SerializeField] private UdpHandLandmarkProvider provider;
        [Tooltip("Camera used to place the hand in world space. Defaults to Camera.main.")]
        [SerializeField] private Transform cameraAnchor;
        [Tooltip("Hand rest distance in front of the camera (m).")]
        [SerializeField] private float handDistance = 0.7f;
        [Tooltip("Presence below this is treated as no hand.")]
        [SerializeField, Range(0f, 1f)] private float minPresence = 0.5f;

        public string Name => "Mac Vision Hand (udp 5065)";
        public bool Enabled { get; set; } = true;
        public bool Connected => provider != null && provider.Connected;
        public bool Tracked => hand.Tracked;
        public float StaleSeconds => provider != null ? Mathf.Max(0f, (float)(Time.unscaledTime - lastPacket)) : 999f;

        private HandPoseFrame hand;
        public bool HasFrame => hand.Tracked;
        public HandPoseFrame HandFrame => hand;

        private double lastPacket;
        private IHandLandmarkProvider prov;

        private void OnEnable()
        {
            if (provider == null) provider = FindAnyObjectByType<UdpHandLandmarkProvider>();
            prov = provider;
        }

        public void Update()
        {
            hand = new HandPoseFrame { Tracked = false, Connected = false };
            if (!Enabled || prov == null) return;
            if (prov.FrameId == lastFrameId) return;
            lastFrameId = prov.FrameId;

            var cam = cameraAnchor != null ? cameraAnchor : (Camera.main != null ? Camera.main.transform : null);
            if (cam == null) return;

            int count = Mathf.Min(prov.HandCount, 2);
            HandLandmarkFrame best = null;
            for (int i = 0; i < count; i++)
            {
                var f = prov.GetHand(i);
                if (f == null || f.Presence < minPresence) continue;
                if (best == null || f.Presence > best.Presence) best = f;
            }
            if (best == null) return;

            hand.Connected = true;
            hand.Tracked = true;

            // Place the detected hand in front of the camera, right-hand convention.
            Vector3 camForward = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
            if (camForward.sqrMagnitude < 1e-4f) camForward = Vector3.forward;
            Vector3 palmWorld = cam.position + camForward * handDistance + Vector3.up * 0.1f;

            // Curls from landmarks (rotation-invariant).
            var curls = new float[5];
            LandmarkHandConverter.ComputeCurls(best.World, curls);

            // Palm rotation: fingers +Z, back of hand +Y, pointing from camera toward the player.
            Quaternion palmRot = Quaternion.LookRotation(camForward, Vector3.up);

            hand.PalmPosition = palmWorld;
            hand.PalmRotation = palmRot;
            hand.ThumbCurl = curls[0];
            hand.IndexCurl = curls[1];
            hand.MiddleCurl = curls[2];
            hand.RingCurl = curls[3];
            hand.PinkyCurl = curls[4];
            hand.Confidence = Mathf.Clamp01(best.Presence);
            hand.Time = best.Time > 0 ? best.Time : Time.unscaledTimeAsDouble;
            lastPacket = Time.unscaledTimeAsDouble;
        }

        private int lastFrameId = int.MinValue;
    }
}
