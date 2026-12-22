using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Receives face / head / eye numbers from the Mac Vision bridge (scripts/vision_hand: Apple Vision
    /// VNDetectFaceLandmarksRequest) over UDP 5066. A background thread keeps only the newest packet;
    /// Update parses it. Packet layout ("HSF1", little endian) is documented in VisionHands.swift.
    /// Angles are in the user's frame: +yaw = head turned to your right, +pitch = looking up,
    /// +gazeX = eyes look to your right. Eye openness: 0 closed .. 1 open. Mouth: 0 closed .. 1 open.
    /// </summary>
    [DefaultExecutionOrder(-119)]
    public class UdpFaceTracker : MonoBehaviour
    {
        private const int HeaderSize = 25;
        private const int FaceFloats = 28;
        private const int FaceSize = FaceFloats * 4;
        private const int MaxFaces = 2;

        [SerializeField] private int port = 5066;
        [Tooltip("Face data older than this (s) is dropped when packets stop (bridge closed).")]
        [SerializeField] private float staleAfter = 0.5f;
        [Tooltip("Log receive rate every few seconds.")]
        public bool logStats = true;

        private readonly float[][] faces = { new float[FaceFloats], new float[FaceFloats] };
        private readonly object gate = new object();
        private byte[] latest;
        private int latestSeq, consumedSeq;
        private UdpClient client;
        private Thread thread;
        private volatile bool running;

        private int faceCount;
        private float lastPacketTime = -1f;
        private int statPackets, statBad;
        private float statStart = -1f;

        public bool Connected => lastPacketTime >= 0f && Time.unscaledTime - lastPacketTime < 1f;
        /// <summary>A face is in view right now.</summary>
        public bool Tracked => Connected && faceCount > 0;

        /// <summary>Head yaw in degrees: + = turned to your right.</summary>
        public float Yaw { get; private set; }
        /// <summary>Head pitch in degrees: + = looking up.</summary>
        public float Pitch { get; private set; }
        /// <summary>Head roll in degrees: + = tilting to your right.</summary>
        public float Roll { get; private set; }
        /// <summary>Left eye openness: 0 closed .. 1 open.</summary>
        public float LeftEye { get; private set; }
        /// <summary>Right eye openness: 0 closed .. 1 open.</summary>
        public float RightEye { get; private set; }
        /// <summary>Average eye openness: 0 closed .. 1 open.</summary>
        public float EyeOpen => (LeftEye + RightEye) * 0.5f;
        /// <summary>Mouth openness: 0 closed .. 1 wide open.</summary>
        public float MouthOpen { get; private set; }
        /// <summary>Approximate gaze from the pupil position in the eye: +x = your right, +y = up, -1..1.</summary>
        public float GazeX { get; private set; }
        public float GazeY { get; private set; }
        /// <summary>Face box center, 0..1, y down.</summary>
        public Vector2 FaceCenter { get; private set; }
        /// <summary>Face box size, 0..1 of image width / height.</summary>
        public float BoxWidth { get; private set; }
        public float BoxHeight { get; private set; }

        // Eye contours and pupils in image space (0..1, y down) for the debug webcam view.
        public Vector2 LeftEyeCenter { get; private set; }
        public Vector2 LeftEyeSize { get; private set; }
        public Vector2 LeftPupil { get; private set; }
        public Vector2 RightEyeCenter { get; private set; }
        public Vector2 RightEyeSize { get; private set; }
        public Vector2 RightPupil { get; private set; }

        private void OnEnable()
        {
            try
            {
                client = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
                client.Client.ReceiveTimeout = 500;
            }
            catch (SocketException e)
            {
                Debug.LogError($"[HandSpells] UdpFaceTracker: cannot listen on udp {port}: {e.Message}");
                client = null;
                return;
            }
            running = true;
            thread = new Thread(ReceiveLoop) { IsBackground = true, Name = "FaceBridgeUdp" };
            thread.Start();
        }

        private void OnDisable()
        {
            running = false;
            try { client?.Close(); } catch (Exception) { /* closing an already closed socket */ }
            if (thread != null && !thread.Join(1000)) Debug.LogWarning("[HandSpells] UdpFaceTracker: receive thread did not stop in time.");
            thread = null;
            client = null;
            faceCount = 0;
        }

        private void ReceiveLoop()
        {
            var any = new IPEndPoint(IPAddress.Any, 0);
            while (running)
            {
                try
                {
                    byte[] data = client.Receive(ref any);
                    lock (gate) { latest = data; latestSeq++; }
                }
                catch (SocketException) { /* timeout: check running and wait again */ }
                catch (ObjectDisposedException) { break; }
            }
        }

        private void Update()
        {
            byte[] data = null;
            lock (gate)
            {
                if (latestSeq != consumedSeq) { data = latest; consumedSeq = latestSeq; }
            }

            float now = Time.unscaledTime;
            if (data != null)
            {
                if (Parse(data)) { lastPacketTime = now; statPackets++; }
                else statBad++;
            }
            else if (faceCount > 0 && lastPacketTime >= 0f && now - lastPacketTime > staleAfter)
            {
                faceCount = 0;
            }

            if (logStats)
            {
                if (statStart < 0f) statStart = now;
                if (now - statStart >= 5f)
                {
                    Debug.Log($"[CrankKnight] Face udp {port}: {statPackets / (now - statStart):0.0} pkt/s, bad {statBad}, " +
                              $"face {(faceCount > 0 ? $"YES yaw {Yaw:0} pitch {Pitch:0} roll {Roll:0} eyes {EyeOpen:0.00} mouth {MouthOpen:0.00} gaze {GazeX:0.00}" : "no")}");
                    statPackets = 0;
                    statBad = 0;
                    statStart = now;
                }
            }
        }

        private bool Parse(byte[] d)
        {
            if (d == null || d.Length < HeaderSize + 1) return false;
            if (d[0] != (byte)'H' || d[1] != (byte)'S' || d[2] != (byte)'F' || d[3] != (byte)'1') return false;
            int count = d[24];
            if (count < 0 || count > MaxFaces) return false;
            if (d.Length < HeaderSize + count * FaceSize) return false;

            int off = HeaderSize;
            for (int i = 0; i < count; i++)
            {
                for (int f = 0; f < FaceFloats; f++)
                {
                    faces[i][f] = BitConverter.ToSingle(d, off);
                    off += 4;
                }
            }
            faceCount = count;
            if (count > 0)
            {
                float[] a = faces[0];
                Yaw = a[1];
                Pitch = a[2];
                Roll = a[3];
                LeftEye = a[4];
                RightEye = a[5];
                MouthOpen = a[6];
                GazeX = a[7];
                GazeY = a[8];
                FaceCenter = new Vector2(a[9], a[10]);
                BoxHeight = a[11];
                BoxWidth = a[12];
                LeftEyeCenter = new Vector2(a[13], a[14]);
                LeftEyeSize = new Vector2(a[15], a[16]);
                LeftPupil = new Vector2(a[17], a[18]);
                RightEyeCenter = new Vector2(a[19], a[20]);
                RightEyeSize = new Vector2(a[21], a[22]);
                RightPupil = new Vector2(a[23], a[24]);
            }
            else
            {
                LeftEye = RightEye = MouthOpen = GazeX = GazeY = 0f;
            }
            return true;
        }

        /// <summary>Test hook: feed one parsed face (angles/values in the user frame).</summary>
        public void DebugSetFace(float yaw, float pitch, float roll, float eyeOpen, float mouthOpen, float gazeX, float gazeY)
        {
            lastPacketTime = Time.unscaledTime;
            faceCount = 1;
            Yaw = yaw; Pitch = pitch; Roll = roll;
            LeftEye = RightEye = eyeOpen;
            MouthOpen = mouthOpen;
            GazeX = gazeX; GazeY = gazeY;
        }
    }
}
