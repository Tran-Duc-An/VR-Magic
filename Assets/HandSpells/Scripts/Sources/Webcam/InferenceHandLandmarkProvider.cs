#if HANDSPELLS_INFERENCE
using System.Collections.Generic;
using Unity.InferenceEngine;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Runs MediaPipe's two hand models inside Unity with Inference Engine:
    /// palm detector (finds hands, 192x192) -> rotated ROI crop -> hand landmark model (21 points, 224x224).
    /// While both hands are tracked, the next ROI comes from the previous landmarks and the detector is skipped.
    ///
    /// Crops are sampled on the CPU from ICameraFrameSource pixels (simple, fast enough at 640x480 / 30 fps).
    /// </summary>
    [DefaultExecutionOrder(-120)]
    public class InferenceHandLandmarkProvider : MonoBehaviour, IHandLandmarkProvider
    {
        public enum InputRange { ZeroToOne, MinusOneToOne }

        [Tooltip("Camera: WebcamCapture or MjpegCapture (any ICameraFrameSource). Defaults to an enabled one on this GameObject.")]
        [SerializeField] private MonoBehaviour capture;

        [Header("Models (ONNX, MediaPipe)")]
        [SerializeField] private ModelAsset palmDetector;
        [SerializeField] private ModelAsset handLandmark;
        [SerializeField] private BackendType backend = BackendType.GPUCompute;
        [Tooltip("Unity's ONNX conversion (Models/hand_detector.onnx) takes [0, 1]. The raw MediaPipe tflite takes [-1, 1].")]
        [SerializeField] private InputRange palmInputRange = InputRange.ZeroToOne;
        [Tooltip("Original MediaPipe hand landmark model expects [0, 1].")]
        [SerializeField] private InputRange landmarkInputRange = InputRange.ZeroToOne;

        [Header("Detection")]
        [SerializeField, Range(1, 2)] private int maxHands = 2;
        [SerializeField, Range(0f, 1f)] private float minPalmScore = 0.5f;
        [SerializeField, Range(0f, 1f)] private float nmsIou = 0.3f;
        [SerializeField, Range(0f, 1f)] private float minPresence = 0.5f;
        [Tooltip("Run the palm detector at least every N frames even while tracking, to pick up a second hand.")]
        [SerializeField] private int redetectEveryFrames = 10;

        [Header("Tracking continuity")]
        [Tooltip("Lower presence accepted for a hand continued from last frame's ROI (hysteresis): " +
                 "motion blur lowers presence, and dropping the ROI means waiting for the palm detector.")]
        [SerializeField, Range(0f, 1f)] private float trackPresence = 0.3f;
        [Tooltip("Shift the tracked ROI by the hand's last image motion (1 = full constant-velocity lead).")]
        [SerializeField, Range(0f, 1.5f)] private float roiLead = 1f;
        [Tooltip("Max ROI growth from fast motion (0.5 = up to 1.5x), so a fast hand stays inside the crop.")]
        [SerializeField, Range(0f, 1f)] private float roiMotionGrow = 0.5f;

        [Header("Diagnostics")]
        [Tooltip("Log pipeline stats every few seconds: camera / processed fps, detector hits, landmark rejections.")]
        public bool logStats = true;
        [SerializeField] private float statsInterval = 3f;

        private struct Stats
        {
            public int unityFrames, camFrames, processed, detectorRuns, palmsFound;
            public int trackedRuns, trackedKept, detectedRuns, detectedKept, lowPresence;
            public float presenceSumKept, presenceSumRejected, ms;
            public int hands0, hands1, hands2;
        }
        private Stats stats;
        private float statsStart = -1f;
        private int lastStatsCamFrame = -1;
        private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        private float lastPresence;

        private Worker palmWorker, landmarkWorker;
        private int palmSize = 192, landmarkSize = 224;
        private bool palmNchw, landmarkNchw;
        private Vector2[] anchors;
        private float[] palmInput, landmarkInput;
        private readonly List<PalmDetection.Palm> decoded = new List<PalmDetection.Palm>();
        private readonly List<HandRoi> rois = new List<HandRoi>();
        private readonly HandLandmarkFrame[] hands = { new HandLandmarkFrame(), new HandLandmarkFrame() };
        private readonly Vector2[][] lastPixels = { new Vector2[HandLandmarkFrame.Count], new Vector2[HandLandmarkFrame.Count] };
        private readonly Vector2[] roiPrev = new Vector2[2], roiCur = new Vector2[2];
        private readonly bool[] roiHasPrev = new bool[2], roiHasCur = new bool[2];
        private int handCount, frameId, lastCaptureFrame = -1, framesSinceDetect;
        private bool failed;

        public string ProviderName => "Inference Engine (MediaPipe hands)";
        public float HorizontalFov => Cam != null ? Cam.HorizontalFov : 65f;
        public float ImageAspect => Cam != null && Cam.Height > 0 ? (float)Cam.Width / Cam.Height : 4f / 3f;
        public int FrameId => frameId;
        public int HandCount => handCount;
        public HandLandmarkFrame GetHand(int index) => index >= 0 && index < handCount ? hands[index] : null;
        public bool IsReady => palmWorker != null && landmarkWorker != null;
        public ICameraFrameSource Capture => Cam;
        private ICameraFrameSource Cam => capture != null && capture.isActiveAndEnabled ? capture as ICameraFrameSource : null;

        private void Awake()
        {
            if (Cam == null) capture = CameraFrameSources.FindOn(gameObject) ?? capture;
        }

        private void OnEnable() => CreateWorkers();

        private void OnDisable() => DisposeWorkers();

        private void CreateWorkers()
        {
            DisposeWorkers();
            if (palmDetector == null || handLandmark == null)
            {
                if (!failed) Debug.LogWarning("[HandSpells] InferenceHandLandmarkProvider: assign the palm detector and hand landmark models.");
                failed = true;
                return;
            }

            var palmModel = ModelLoader.Load(palmDetector);
            var landmarkModel = ModelLoader.Load(handLandmark);
            ReadInputShape(palmModel, ref palmSize, out palmNchw);
            ReadInputShape(landmarkModel, ref landmarkSize, out landmarkNchw);
            palmWorker = new Worker(palmModel, backend);
            landmarkWorker = new Worker(landmarkModel, backend);
            anchors = PalmDetection.BuildAnchors(palmSize);
            palmInput = new float[palmSize * palmSize * 3];
            landmarkInput = new float[landmarkSize * landmarkSize * 3];
            failed = false;
        }

        private static void ReadInputShape(Model model, ref int size, out bool nchw)
        {
            nchw = false;
            if (model.inputs.Count == 0) return;
            var shape = model.inputs[0].shape;
            if (shape.rank != 4) return;
            int d1 = shape.Get(1), d3 = shape.Get(3);
            nchw = d1 == 3 && d3 != 3;
            int s = nchw ? shape.Get(2) : d1;
            if (s > 0) size = s;
        }

        private void DisposeWorkers()
        {
            palmWorker?.Dispose();
            landmarkWorker?.Dispose();
            palmWorker = landmarkWorker = null;
        }

        private void Update()
        {
            if (Cam == null) capture = CameraFrameSources.FindOn(gameObject) ?? capture;
            var cam = Cam;
            UpdateStats(cam);
            if (!IsReady || cam == null || !cam.IsRunning || cam.Pixels == null) return;
            if (cam.FrameId == lastCaptureFrame) return;
            lastCaptureFrame = cam.FrameId;

            int w = cam.Width, h = cam.Height;
            Color32[] px = cam.Pixels;
            if (px.Length != w * h) return;
            watch.Restart();

            // ROIs: from last frame's landmarks while tracking; palm detector when hands are missing.
            rois.Clear();
            for (int i = 0; i < handCount; i++) rois.Add(PredictRoi(i));
            int trackedRois = rois.Count;
            framesSinceDetect++;
            if (rois.Count < maxHands || framesSinceDetect >= redetectEveryFrames)
            {
                framesSinceDetect = 0;
                int before = rois.Count;
                DetectPalms(px, w, h);
                stats.detectorRuns++;
                stats.palmsFound += rois.Count - before;
            }

            int found = 0;
            double now = Time.unscaledTimeAsDouble;
            for (int r = 0; r < rois.Count; r++)
            {
                var roi = rois[r];
                if (found >= maxHands) break;
                bool tracked = r < trackedRois;
                float need = tracked ? Mathf.Min(trackPresence, minPresence) : minPresence;
                if (tracked) stats.trackedRuns++; else stats.detectedRuns++;
                bool ok = RunLandmarks(px, w, h, roi, hands[found], lastPixels[found], need);
                if (!ok) { stats.lowPresence++; stats.presenceSumRejected += lastPresence; }
                if (ok)
                {
                    if (tracked) stats.trackedKept++; else stats.detectedKept++;
                    stats.presenceSumKept += lastPresence;
                    hands[found].Time = now;
                    // Same hand found twice: a fresh detection of a tracked hand, or a stale ROI (its hand just
                    // left the frame) that slid onto the other hand. Keep the more confident one.
                    if (found == 1 && SameHand(lastPixels[0], lastPixels[1]))
                    {
                        if (hands[1].Presence > hands[0].Presence)
                        {
                            hands[0].CopyFrom(hands[1]);
                            System.Array.Copy(lastPixels[1], lastPixels[0], HandLandmarkFrame.Count);
                        }
                        continue;
                    }
                    found++;
                }
            }
            handCount = found;
            stats.processed++;
            if (found == 0) stats.hands0++; else if (found == 1) stats.hands1++; else stats.hands2++;
            stats.ms += (float)watch.Elapsed.TotalMilliseconds;
            for (int i = 0; i < 2; i++)
            {
                roiPrev[i] = roiCur[i];
                roiHasPrev[i] = roiHasCur[i];
                roiHasCur[i] = i < found;
                if (i < found) roiCur[i] = PalmDetection.FromLandmarks(lastPixels[i]).Center;
                else roiHasPrev[i] = false;
            }
            frameId++;
        }

        private void UpdateStats(ICameraFrameSource cam)
        {
            if (!logStats) return;
            float now = Time.unscaledTime;
            if (statsStart < 0f) { statsStart = now; stats = default; }
            stats.unityFrames++;
            if (cam != null && cam.FrameId != lastStatsCamFrame) { stats.camFrames++; lastStatsCamFrame = cam.FrameId; }
            float span = now - statsStart;
            if (span < statsInterval) return;
            var s = stats;
            int runs = s.trackedRuns + s.detectedRuns;
            Debug.Log($"[HandSpells] Webcam stats {span:0.0}s: unity {s.unityFrames / span:0} fps, camera {s.camFrames / span:0} fps, " +
                      $"processed {s.processed / span:0} fps ({(s.processed > 0 ? s.ms / s.processed : 0f):0.0} ms/frame) | " +
                      $"hands 0/1/2: {s.hands0}/{s.hands1}/{s.hands2} | detector {s.detectorRuns} runs, {s.palmsFound} new palms | " +
                      $"landmark tracked {s.trackedKept}/{s.trackedRuns}, detected {s.detectedKept}/{s.detectedRuns}, " +
                      $"rejected {s.lowPresence} (avg presence kept {(runs - s.lowPresence > 0 ? s.presenceSumKept / (runs - s.lowPresence) : 0f):0.00}, " +
                      $"rejected {(s.lowPresence > 0 ? s.presenceSumRejected / s.lowPresence : 0f):0.00})");
            statsStart = now;
            stats = default;
        }

        /// <summary>
        /// ROI for tracked hand i from its last landmarks, led by its last image motion and grown with speed,
        /// so a fast swing stays inside the crop instead of falling back to the palm detector.
        /// </summary>
        private HandRoi PredictRoi(int i)
        {
            var roi = PalmDetection.FromLandmarks(lastPixels[i]);
            if (i < 2 && roiHasCur[i] && roiHasPrev[i])
            {
                Vector2 v = roiCur[i] - roiPrev[i];
                // A jump larger than the ROI is an index swap or glitch, not motion.
                if (v.magnitude < roi.Size)
                {
                    roi.Center += v * roiLead;
                    roi.Size *= 1f + Mathf.Min(roiMotionGrow, v.magnitude / Mathf.Max(roi.Size, 1f));
                }
            }
            return roi;
        }

        private void DetectPalms(Color32[] px, int w, int h)
        {
            PalmDetection.Letterbox(w, h, palmSize, out float scale, out Vector2 offset);
            int n = palmSize;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c = Sample(px, w, h, (x + 0.5f - offset.x) / scale, (y + 0.5f - offset.y) / scale);
                Write(palmInput, n, palmNchw, x, y, c, palmInputRange);
            }

            float[] boxes = null, scores = null;
            using (var input = new Tensor<float>(Shape(n, palmNchw), palmInput))
            {
                palmWorker.Schedule(input);
                for (int i = 0; i < 2; i++)
                {
                    float[] data = Download(palmWorker, i);
                    if (data == null) continue;
                    if (data.Length == anchors.Length) scores = data; else boxes = data;
                }
            }
            if (boxes == null || scores == null) return;

            PalmDetection.Decode(boxes, scores, anchors, palmSize, minPalmScore, decoded);
            var kept = PalmDetection.Suppress(decoded, nmsIou, maxHands);
            foreach (var palm in kept)
            {
                var roi = PalmDetection.ToRoi(palm, scale, offset);
                bool dup = false;
                foreach (var r in rois)
                    if (Vector2.Distance(r.Center, roi.Center) < 0.5f * Mathf.Min(r.Size, roi.Size)) { dup = true; break; }
                if (!dup) rois.Add(roi);
            }
        }

        private bool RunLandmarks(Color32[] px, int w, int h, HandRoi roi, HandLandmarkFrame frame, Vector2[] pixelsOut, float needPresence)
        {
            int n = landmarkSize;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = roi.ToImage((x + 0.5f) / n, (y + 0.5f) / n);
                Write(landmarkInput, n, landmarkNchw, x, y, Sample(px, w, h, p.x, p.y), landmarkInputRange);
            }

            // Outputs (MediaPipe order): 63 image landmarks, presence, handedness, 63 world landmarks.
            float[] screen = null, world = null;
            float presence = 0f, handedness = 0.5f;
            int ones = 0;
            using (var input = new Tensor<float>(Shape(n, landmarkNchw), landmarkInput))
            {
                landmarkWorker.Schedule(input);
                for (int i = 0; i < 4; i++)
                {
                    float[] data = Download(landmarkWorker, i);
                    if (data == null) continue;
                    if (data.Length >= 63) { if (screen == null) screen = data; else world = data; }
                    else if (data.Length >= 1) { if (ones++ == 0) presence = Probability(data[0]); else handedness = Probability(data[0]); }
                }
            }
            lastPresence = presence;
            if (screen == null || world == null || presence < needPresence) return false;

            for (int i = 0; i < HandLandmarkFrame.Count; i++)
            {
                Vector2 img = roi.ToImage(screen[i * 3] / n, screen[i * 3 + 1] / n);
                pixelsOut[i] = img;
                frame.Image[i] = new Vector2(img.x / w, img.y / h);
                frame.World[i] = roi.RotateToImage(new Vector3(world[i * 3], world[i * 3 + 1], world[i * 3 + 2]));
            }
            frame.Presence = presence;
            frame.RightHandedness = handedness;
            return true;
        }

        /// <summary>
        /// Two landmark sets are the same hand when their palm joints (wrist + 4 MCPs) lie, on average,
        /// closer than a third of the palm length.
        /// </summary>
        private static bool SameHand(Vector2[] a, Vector2[] b)
        {
            int[] palm = { HandLandmarkFrame.Wrist, HandLandmarkFrame.IndexMcp, HandLandmarkFrame.MiddleMcp,
                           HandLandmarkFrame.RingMcp, HandLandmarkFrame.PinkyMcp };
            float d = 0f;
            foreach (int i in palm) d += Vector2.Distance(a[i], b[i]);
            d /= palm.Length;
            float palmLength = Mathf.Max(
                Vector2.Distance(a[HandLandmarkFrame.Wrist], a[HandLandmarkFrame.MiddleMcp]),
                Vector2.Distance(b[HandLandmarkFrame.Wrist], b[HandLandmarkFrame.MiddleMcp]));
            return d < palmLength / 3f;
        }

        // Accept probabilities or logits.
        private static float Probability(float v) => v < 0f || v > 1f ? PalmDetection.Sigmoid(v) : v;

        private static TensorShape Shape(int n, bool nchw) => nchw ? new TensorShape(1, 3, n, n) : new TensorShape(1, n, n, 3);

        private static float[] Download(Worker worker, int index)
        {
            Tensor t;
            try { t = worker.PeekOutput(index); }
            catch (System.Exception) { return null; }
            if (t is not Tensor<float> ft) return null;
            using var cpu = ft.ReadbackAndClone();
            return cpu.DownloadToArray();
        }

        private static void Write(float[] buf, int n, bool nchw, int x, int y, Color c, InputRange range)
        {
            float r = c.r, g = c.g, b = c.b;
            if (range == InputRange.MinusOneToOne) { r = r * 2f - 1f; g = g * 2f - 1f; b = b * 2f - 1f; }
            if (nchw)
            {
                int plane = n * n, i = y * n + x;
                buf[i] = r; buf[plane + i] = g; buf[2 * plane + i] = b;
            }
            else
            {
                int i = (y * n + x) * 3;
                buf[i] = r; buf[i + 1] = g; buf[i + 2] = b;
            }
        }

        /// <summary>Bilinear sample at image pixel coords (y down); black outside.</summary>
        private static Color Sample(Color32[] px, int w, int h, float fx, float fy)
        {
            fx -= 0.5f; fy -= 0.5f;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            Color a = At(px, w, h, x0, y0), b = At(px, w, h, x0 + 1, y0);
            Color c = At(px, w, h, x0, y0 + 1), d = At(px, w, h, x0 + 1, y0 + 1);
            return Color.LerpUnclamped(Color.LerpUnclamped(a, b, tx), Color.LerpUnclamped(c, d, tx), ty);
        }

        private static Color At(Color32[] px, int w, int h, int x, int y) =>
            x < 0 || y < 0 || x >= w || y >= h ? Color.black : (Color)px[y * w + x];

        /// <summary>Latest landmarks in image pixels, for drawing a skeleton over the camera preview.</summary>
        public Vector2[] GetPixels(int index) => index >= 0 && index < handCount ? lastPixels[index] : null;
    }
}
#endif
