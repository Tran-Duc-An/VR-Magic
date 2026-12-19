using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Hand source for a flat-screen PC: a single camera (PC webcam, or a phone used as a virtual webcam)
    /// in front of the player. Takes 21-point landmarks from any IHandLandmarkProvider and turns them into
    /// HandSamples: picks left/right, places the hand in 3D through a virtual camera pose, smooths.
    ///
    /// The camera pose is cameraAnchor if set (forward = the way the real camera looks, i.e. toward the
    /// player); otherwise it is derived from the body frame with cameraOffset / cameraPitch.
    /// </summary>
    [DefaultExecutionOrder(-110)]
    public class WebcamHandSource : MonoBehaviour, IHandSource
    {
        [Tooltip("Component implementing IHandLandmarkProvider. Defaults to one on this GameObject.")]
        [SerializeField] private MonoBehaviour landmarkProvider;
        [SerializeField] private HandTrackingHub hub;

        [Header("Camera placement")]
        [Tooltip("Pose of the real camera in the world; forward points toward the player. Optional.")]
        [SerializeField] private Transform cameraAnchor;
        [Tooltip("Camera position in the body frame (+X right, +Y up, +Z forward of the head) when no anchor is set.")]
        [SerializeField] private Vector3 cameraOffset = new Vector3(0f, -0.15f, 0.65f);
        [Tooltip("Camera tilt (degrees). Positive = camera looks down at the player.")]
        [SerializeField] private float cameraPitch = 0f;
        [Tooltip("Scales hand distance from the camera. >1 if hands appear too close (small real hands).")]
        [SerializeField] private float depthScale = 1f;
        [Tooltip("Estimate the camera's distance from the hands themselves: the camera is placed so the hands' " +
                 "average position sits restingHandForward in front of the head. Ignored when cameraAnchor is set.")]
        [SerializeField] private bool autoCameraDistance = true;
        [Tooltip("Average hand distance (m) in front of the head that auto camera distance aims for.")]
        [SerializeField] private float restingHandForward = 0.35f;
        [Tooltip("Time constant (s) of the auto camera distance average. Long = gestures do not move it.")]
        [SerializeField] private float calibrationTime = 4f;

        [Header("Detection")]
        [SerializeField, Range(0f, 1f)] private float minPresence = 0.5f;
        [Tooltip("Lower presence accepted while a hand was seen in the last ~0.25 s (motion blur lowers presence).")]
        [SerializeField, Range(0f, 1f)] private float trackPresence = 0.3f;
        [Tooltip("Keep reporting a lost hand this long (s), fading confidence, to ride over dropped frames.")]
        [SerializeField] private float holdTime = 0.15f;
        [Tooltip("A hand within this distance (m) of where a side was last seen keeps that side when the model's label is unsure.")]
        [SerializeField] private float continuityRadius = 0.2f;
        [Tooltip("Flip the landmark model's left/right label. Off for Unity's BlazeHand ONNX on an unmirrored image " +
                 "(measured: user's right hand -> 0.98 right). Turn on only if the camera feed is mirrored.")]
        [SerializeField] private bool flipModelHandedness = false;
        [Tooltip("How far from 0.5 the model's right-hand probability must be to trust it over position (0..0.5).")]
        [SerializeField, Range(0f, 0.5f)] private float labelMargin = 0.25f;

        [Header("Smoothing (One Euro)")]
        [Tooltip("Palm position is split along the camera->hand ray: direction (what the image measures well) uses " +
                 "positionMinCutoff / positionBeta; distance along the ray (solved from hand size, noisy) uses " +
                 "depthMinCutoff / depthBeta.")]
        [SerializeField] private float positionMinCutoff = 1.5f;
        [SerializeField] private float positionBeta = 0.6f;
        [Tooltip("Distance along the camera->hand ray. Lower = steadier depth, more lag on push / pull moves.")]
        [SerializeField] private float depthMinCutoff = 0.6f;
        [SerializeField] private float depthBeta = 0.5f;
        [SerializeField] private float curlMinCutoff = 2.5f;
        [SerializeField] private float curlBeta = 0.3f;
        [Tooltip("Palm rotation: One Euro on the camera-local forward / up axes. Speed is in rad/s.")]
        [SerializeField] private float rotationMinCutoff = 1.2f;
        [SerializeField] private float rotationBeta = 0.4f;

        [Header("Curl")]
        [SerializeField] private float fingerFullCurlDegrees = LandmarkHandConverter.DefaultFingerFullCurlDegrees;
        [SerializeField] private float thumbFullCurlDegrees = LandmarkHandConverter.DefaultThumbFullCurlDegrees;

        private class Side
        {
            public HandSample sample;
            public double lastSeen = double.NegativeInfinity;
            public bool everSeen;
            public readonly OneEuroFilter direction = new OneEuroFilter(); // camera->hand ray, scaled to meters
            public readonly OneEuroFilter range = new OneEuroFilter();     // distance along that ray (x only)
            public float lastRange = -1f;
            public readonly OneEuroFilter forward = new OneEuroFilter(); // palm axes, camera-local
            public readonly OneEuroFilter up = new OneEuroFilter();
            public readonly OneEuroFilter curlsA = new OneEuroFilter(); // thumb, index, middle
            public readonly OneEuroFilter curlsB = new OneEuroFilter(); // ring, pinky
        }

        private readonly Side[] sides = { new Side(), new Side() };

        [Header("Diagnostics")]
        public bool logStats = true;
        private struct Stats { public int frames, rejectedPresence, rejectedConvert, continuityPicks, labelPicks, positionPicks, twoHands; }
        private Stats stats;
        private float statsStart = -1f;
        private IHandLandmarkProvider provider;
        private int lastFrameId = int.MinValue;

        public string SourceName => "Webcam";
        public IHandLandmarkProvider Provider => provider;

        /// <summary>Current camera pose in world space (forward = toward the player).</summary>
        public Pose CameraPose
        {
            get
            {
                if (cameraAnchor != null) return new Pose(cameraAnchor.position, cameraAnchor.rotation);
                BodyFrame body = hub != null ? hub.Body : BodyFrame.FromHead(Camera.main != null ? Camera.main.transform : null);
                Vector3 offset = cameraOffset;
                if (autoCameraDistance && handDepth > 0f)
                    offset.z = Mathf.Clamp(handDepth + restingHandForward, 0.3f, 4f);
                return new Pose(body.ToWorldPoint(offset), body.Rotation * Quaternion.Euler(cameraPitch, 180f, 0f));
            }
        }

        public float DepthScale { get => depthScale; set => depthScale = Mathf.Max(0.1f, value); }

        /// <summary>Average hand distance from the camera along its view axis (m), -1 until seen.</summary>
        public float HandDepth => handDepth;
        private float handDepth = -1f;

        private void Awake()
        {
            if (hub == null) hub = FindAnyObjectByType<HandTrackingHub>();
            ResolveProvider();
            for (int s = 0; s < 2; s++) sides[s].sample = HandSample.Untracked(SourceName);
        }

        private void OnEnable()
        {
            if (hub != null) hub.AddSource(this);
        }

        private void ResolveProvider()
        {
            if (landmarkProvider is IHandLandmarkProvider p) { provider = p; return; }
            foreach (var mb in GetComponents<MonoBehaviour>())
                if (mb is IHandLandmarkProvider found) { landmarkProvider = mb; provider = found; return; }
        }

        private void LogStats()
        {
            if (!logStats) return;
            float now = Time.unscaledTime;
            if (statsStart < 0f) { statsStart = now; stats = default; return; }
            if (now - statsStart < 3f) return;
            var s = stats;
            Debug.Log($"[HandSpells] Webcam source {now - statsStart:0.0}s: {s.frames} frames, 2 hands in {s.twoHands}, " +
                      $"rejected presence {s.rejectedPresence}, rejected convert {s.rejectedConvert} | " +
                      $"single-hand side by continuity {s.continuityPicks}, label {s.labelPicks}, position {s.positionPicks} | " +
                      $"depthScale {depthScale:0.00}, hand depth {handDepth:0.00} m, camera {(autoCameraDistance && handDepth > 0f ? handDepth + restingHandForward : cameraOffset.z):0.00} m from head");
            statsStart = now;
            stats = default;
        }

        private void Update()
        {
            LogStats();
            if (provider == null) ResolveProvider();
            if (provider == null || provider.FrameId == lastFrameId) return;
            lastFrameId = provider.FrameId;
            ApplyFilterSettings();

            Pose cam = CameraPose;
            int count = Mathf.Min(provider.HandCount, 2);
            HandLandmarkFrame a = null, b = null;
            int found = 0;
            double nowT = Time.unscaledTimeAsDouble;
            bool recentlySeen = (sides[0].everSeen && nowT - sides[0].lastSeen < 0.25) ||
                                (sides[1].everSeen && nowT - sides[1].lastSeen < 0.25);
            float need = recentlySeen ? Mathf.Min(trackPresence, minPresence) : minPresence;
            for (int i = 0; i < count; i++)
            {
                var f = provider.GetHand(i);
                if (f == null) continue;
                if (f.Presence < need) { stats.rejectedPresence++; continue; }
                if (found == 0) a = f; else b = f;
                found++;
            }
            stats.frames++;
            if (found == 2) stats.twoHands++;
            if (found == 0) return;

            // Place both candidates first (position does not depend on handedness), then pick sides.
            bool okA = LandmarkHandConverter.TryConvert(a, true, provider.HorizontalFov, provider.ImageAspect,
                cam.position, cam.rotation, depthScale, out HandSample sa, SourceName);
            HandSample sb = default;
            bool okB = found > 1 && LandmarkHandConverter.TryConvert(b, true, provider.HorizontalFov,
                provider.ImageAspect, cam.position, cam.rotation, depthScale, out sb, SourceName);

            BodyFrame body = hub != null ? hub.Body : BodyFrame.FromHead(Camera.main != null ? Camera.main.transform : null);
            if (hub != null && hub.RightHandOnly)
            {
                // Right hand only: handedness labels are ignored. One hand in view is the right hand;
                // with two, keep the one nearest the right hand's last position, else the more "right" label.
                bool useB = false;
                if (okA && okB)
                {
                    var r = sides[(int)HandSide.Right];
                    if (r.everSeen && nowT - r.lastSeen < 0.5)
                        useB = Vector3.Distance(sb.PalmPosition, r.sample.PalmPosition) <
                               Vector3.Distance(sa.PalmPosition, r.sample.PalmPosition);
                    else useB = RightProbability(b) > RightProbability(a);
                }
                else if (!okA && okB) useB = true;
                if (okA || okB) Accept(HandSide.Right, useB ? b : a, cam);
                return;
            }
            if (okA && okB)
            {
                // 1) The model's labels, when both are sure and disagree (works with crossed hands).
                // 2) Otherwise body-frame X: the hand further right is the right hand.
                float ra = RightProbability(a), rb = RightProbability(b);
                bool aIsRight;
                if (Sure(ra) && Sure(rb) && (ra > 0.5f) != (rb > 0.5f)) aIsRight = ra > 0.5f;
                else aIsRight = body.ToBodyPoint(sa.PalmPosition).x >= body.ToBodyPoint(sb.PalmPosition).x;
                Accept(aIsRight ? HandSide.Right : HandSide.Left, a, cam);
                Accept(aIsRight ? HandSide.Left : HandSide.Right, b, cam);
            }
            else if (okA)
            {
                Accept(PickSingleSide(a, sa.PalmPosition, body), a, cam);
            }
        }

        private float RightProbability(HandLandmarkFrame frame) =>
            flipModelHandedness ? 1f - frame.RightHandedness : frame.RightHandedness;

        private bool Sure(float rightProbability) => Mathf.Abs(rightProbability - 0.5f) >= labelMargin;

        /// <summary>
        /// One hand in view. The model's label wins when it is sure: position alone cannot tell which hand
        /// stayed when the other one leaves the frame. Unsure label: nearest recent side, then body-frame X.
        /// </summary>
        private HandSide PickSingleSide(HandLandmarkFrame frame, Vector3 palm, BodyFrame body)
        {
            // 1) Continuity: a hand right where one side was a moment ago is that side. The model's label
            //    flickers on fists and edge-on hands, and a wrong label drops the real side ("lost" in frame).
            //    When the other hand leaves the frame, the remaining one is still near its own last position.
            double now = Time.unscaledTimeAsDouble;
            int near = -1;
            float nearest = continuityRadius;
            for (int s = 0; s < 2; s++)
            {
                var side = sides[s];
                if (!side.everSeen || now - side.lastSeen > 0.3) continue;
                float d = Vector3.Distance(side.sample.PalmPosition, palm);
                if (d < nearest) { nearest = d; near = s; }
            }
            if (near >= 0) { stats.continuityPicks++; return (HandSide)near; }

            // 2) The model's label when it is sure.
            float right = RightProbability(frame);
            if (Sure(right)) { stats.labelPicks++; return right > 0.5f ? HandSide.Right : HandSide.Left; }

            float best = continuityRadius;
            int pick = -1;
            for (int s = 0; s < 2; s++)
            {
                var side = sides[s];
                if (!side.everSeen || now - side.lastSeen > 1.0) continue;
                float d = Vector3.Distance(side.sample.PalmPosition, palm);
                if (d < best) { best = d; pick = s; }
            }
            if (pick >= 0) return (HandSide)pick;

            stats.positionPicks++;
            return body.ToBodyPoint(palm).x >= 0f ? HandSide.Right : HandSide.Left;
        }

        private void Accept(HandSide which, HandLandmarkFrame frame, Pose cam)
        {
            if (!LandmarkHandConverter.TryConvert(frame, which == HandSide.Right, provider.HorizontalFov,
                    provider.ImageAspect, cam.position, cam.rotation, depthScale, out HandSample raw, SourceName,
                    fingerFullCurlDegrees, thumbFullCurlDegrees))
            {
                stats.rejectedConvert++;
                return;
            }

            // Auto camera distance: slow average of the hands' depth along the camera's view axis.
            float depth = Vector3.Dot(raw.PalmPosition - cam.position, cam.rotation * Vector3.forward);
            if (depth > 0.05f)
            {
                float a = 1f - Mathf.Exp(-Mathf.Max(Time.unscaledDeltaTime, 1e-3f) / Mathf.Max(calibrationTime, 0.1f));
                handDepth = handDepth < 0f ? depth : Mathf.Lerp(handDepth, depth, a);
            }

            var side = sides[(int)which];
            double now = Time.unscaledTimeAsDouble;
            bool fresh = !side.everSeen || now - side.lastSeen > 0.5;
            if (fresh)
            {
                side.direction.Reset();
                side.range.Reset();
                side.lastRange = -1f;
                side.forward.Reset();
                side.up.Reset();
                side.curlsA.Reset();
                side.curlsB.Reset();
            }

            HandSample s = raw;
            // Sample time = the frame's own time stamp (capture time from the bridge): filters and gesture
            // velocity then see the real spacing between camera frames, not Unity's frame timing.
            double t = frame.Time > 0 ? frame.Time : now;
            s.Time = t;
            s.PalmPosition = FilterAlongRay(side, raw.PalmPosition, cam, t);
            s.PalmRotation = FilterRotation(side, raw.PalmRotation, cam, t);
            Vector3 ca = side.curlsA.Filter(new Vector3(raw.ThumbCurl, raw.IndexCurl, raw.MiddleCurl), t);
            Vector3 cb = side.curlsB.Filter(new Vector3(raw.RingCurl, raw.PinkyCurl, 0f), t);
            s.SetCurl(0, ca.x); s.SetCurl(1, ca.y); s.SetCurl(2, ca.z);
            s.SetCurl(3, cb.x); s.SetCurl(4, cb.y);

            side.sample = s;
            side.lastSeen = now;
            side.everSeen = true;
        }

        /// <summary>
        /// Depth from one camera is solved from the hand's apparent size, so its error lies along the ray from
        /// the camera through the hand, not along the camera's fixed forward axis. Filter in ray coordinates:
        /// direction lightly (image-accurate), distance along the ray heavily. Camera-local, so slow camera
        /// pose changes (auto distance) are not smoothed into lag.
        /// </summary>
        private static Vector3 FilterAlongRay(Side side, Vector3 palmWorld, Pose cam, double t)
        {
            Quaternion inv = Quaternion.Inverse(cam.rotation);
            Vector3 local = inv * (palmWorld - cam.position);
            float dist = local.magnitude;
            if (dist < 1e-4f) return palmWorld;
            Vector3 dir = local / dist;

            // Direction scaled by the current distance: the filter sees sideways motion in m/s, so beta has
            // the same meaning as for a position. Its radial part is dropped by the normalize.
            float scale = side.lastRange > 0f ? side.lastRange : dist;
            Vector3 fd = side.direction.Filter(dir * scale, t);
            if (fd.sqrMagnitude < 1e-8f) fd = dir;
            float fr = Mathf.Max(side.range.Filter(new Vector3(dist, 0f, 0f), t).x, LandmarkHandConverter.MinDepth);
            side.lastRange = fr;
            return cam.position + cam.rotation * (fd.normalized * fr);
        }

        /// <summary>
        /// One Euro on the palm's forward and up axes (camera-local, so head / body turns add no lag): steady
        /// when the hand holds a seal, little lag on fast turns. Up is re-orthogonalized by LookRotation.
        /// </summary>
        private static Quaternion FilterRotation(Side side, Quaternion palmWorld, Pose cam, double t)
        {
            Quaternion local = Quaternion.Inverse(cam.rotation) * palmWorld;
            Vector3 f = side.forward.Filter(local * Vector3.forward, t);
            Vector3 u = side.up.Filter(local * Vector3.up, t);
            if (f.sqrMagnitude < 1e-8f || u.sqrMagnitude < 1e-8f || Vector3.Cross(f, u).sqrMagnitude < 1e-8f)
                return palmWorld;
            return cam.rotation * Quaternion.LookRotation(f, u);
        }

        private void ApplyFilterSettings()
        {
            foreach (var side in sides)
            {
                side.direction.MinCutoff = positionMinCutoff; side.direction.Beta = positionBeta;
                side.range.MinCutoff = depthMinCutoff; side.range.Beta = depthBeta;
                side.forward.MinCutoff = rotationMinCutoff; side.forward.Beta = rotationBeta;
                side.up.MinCutoff = rotationMinCutoff; side.up.Beta = rotationBeta;
                side.curlsA.MinCutoff = curlMinCutoff; side.curlsA.Beta = curlBeta;
                side.curlsB.MinCutoff = curlMinCutoff; side.curlsB.Beta = curlBeta;
            }
        }

        public bool TryGetHand(HandSide which, out HandSample sample)
        {
            var side = sides[(int)which];
            double age = Time.unscaledTimeAsDouble - side.lastSeen;
            if (!isActiveAndEnabled || !side.everSeen || age > holdTime)
            {
                sample = HandSample.Untracked(SourceName);
                return false;
            }
            sample = side.sample;
            float fade = holdTime > 0f ? 1f - (float)(age / holdTime) * 0.5f : 1f;
            sample.Confidence *= Mathf.Clamp01(fade);
            return true;
        }
    }
}
