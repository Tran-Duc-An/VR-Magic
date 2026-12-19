using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Receives hand landmarks from the external tracker (scripts/hand_bridge/bridge.py: native MediaPipe
    /// HandLandmarker) over UDP. Same output as the in-Unity model, so WebcamHandSource places the hands
    /// in 3D unchanged. A background thread keeps only the newest packet; Update parses it.
    ///
    /// Packet layout (little endian) is documented in bridge.py.
    /// </summary>
    [DefaultExecutionOrder(-120)]
    public class UdpHandLandmarkProvider : MonoBehaviour, IHandLandmarkProvider
    {
        private const int HeaderSize = 25;
        private const int HandSize = 8 + HandLandmarkFrame.Count * 2 * 4 + HandLandmarkFrame.Count * 3 * 4;

        [SerializeField] private int port = 5065;
        [Tooltip("Used until the first packet arrives (the bridge sends the FOV it was started with).")]
        [SerializeField] private float horizontalFov = 65f;
        [Tooltip("If set, overrides the FOV sent by the bridge.")]
        [SerializeField] private bool overrideFov;
        [Tooltip("Hands older than this (s) are dropped when packets stop (bridge closed).")]
        [SerializeField] private float staleAfter = 0.5f;
        [Tooltip("Log receive rate every few seconds.")]
        public bool logStats = true;

        private readonly HandLandmarkFrame[] hands = { new HandLandmarkFrame(), new HandLandmarkFrame() };
        private readonly object gate = new object();
        private byte[] latest;
        private int latestSeq, consumedSeq;
        private UdpClient client;
        private Thread thread;
        private volatile bool running;

        private int handCount, frameId;
        private float fov, aspect = 4f / 3f;
        private float lastPacketTime = -1f;
        private int statPackets, statBad;
        private float statStart = -1f;
        private uint lastBridgeSeq;
        private int statGaps;
        private double clockOffset;      // Unity unscaled time - bridge capture time (smallest seen = least latency)
        private bool hasClockOffset;
        private double lastFrameTime;

        public string ProviderName => Connected ? $"MediaPipe bridge (udp {port})" : $"MediaPipe bridge: waiting on udp {port}";
        public float HorizontalFov => overrideFov || fov <= 0f ? horizontalFov : fov;
        public float ImageAspect => aspect;
        public int FrameId => frameId;
        public int HandCount => handCount;
        public bool Connected => lastPacketTime >= 0f && Time.unscaledTime - lastPacketTime < 1f;
        public HandLandmarkFrame GetHand(int index) => index >= 0 && index < handCount ? hands[index] : null;

        private void OnEnable()
        {
            try
            {
                client = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
                client.Client.ReceiveTimeout = 500;
            }
            catch (SocketException e)
            {
                Debug.LogError($"[HandSpells] UdpHandLandmarkProvider: cannot listen on udp {port}: {e.Message}");
                client = null;
                return;
            }
            running = true;
            thread = new Thread(ReceiveLoop) { IsBackground = true, Name = "HandBridgeUdp" };
            thread.Start();
        }

        private void OnDisable()
        {
            running = false;
            try { client?.Close(); } catch (Exception) { /* closing an already closed socket */ }
            if (thread != null && !thread.Join(1000)) Debug.LogWarning("[HandSpells] UdpHandLandmarkProvider: receive thread did not stop in time.");
            thread = null;
            client = null;
            handCount = 0;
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
                if (Parse(data)) { lastPacketTime = now; statPackets++; frameId++; }
                else statBad++;
            }
            else if (handCount > 0 && lastPacketTime >= 0f && now - lastPacketTime > staleAfter)
            {
                handCount = 0;
                frameId++;
            }

            if (!logStats) return;
            if (statStart < 0f) statStart = now;
            if (now - statStart >= 3f)
            {
                float span = now - statStart;
                Debug.Log($"[HandSpells] Bridge {statPackets / span:0} packets/s, {statGaps} dropped, {statBad} bad, " +
                          $"hands now {handCount}, fov {HorizontalFov:0}, aspect {aspect:0.00}" +
                          (Connected ? "" : " - NOT CONNECTED: run scripts/hand_bridge/run.sh"));
                statStart = now;
                statPackets = statBad = statGaps = 0;
            }
        }

        private bool Parse(byte[] d)
        {
            if (d.Length < HeaderSize || d[0] != 'H' || d[1] != 'S' || d[2] != 'B' || d[3] != '1') return false;
            uint seq = BitConverter.ToUInt32(d, 4);
            int w = BitConverter.ToUInt16(d, 16);
            int h = BitConverter.ToUInt16(d, 18);
            float packetFov = BitConverter.ToSingle(d, 20);
            int count = Mathf.Min(d[24], hands.Length);
            if (d.Length < HeaderSize + count * HandSize) return false;

            if (seq > lastBridgeSeq + 1 && lastBridgeSeq != 0) statGaps += (int)Mathf.Min(seq - lastBridgeSeq - 1, 1000);
            lastBridgeSeq = seq;
            if (w > 0 && h > 0) aspect = (float)w / h;
            fov = packetFov;

            // Frame time = camera capture time mapped onto Unity's clock, not packet arrival: arrival jitter
            // (UDP, bridge scheduling) would otherwise become velocity noise. The offset follows the
            // lowest-latency packet and relaxes slowly upward so clock drift cannot pin it.
            double now = Time.unscaledTimeAsDouble;
            double capture = BitConverter.ToDouble(d, 8);
            double frameTime = now;
            if (capture > 0)
            {
                double off = now - capture;
                if (!hasClockOffset || off < clockOffset || off - clockOffset > 1.0) clockOffset = off;
                else clockOffset += (off - clockOffset) * 0.002;
                hasClockOffset = true;
                frameTime = Math.Min(capture + clockOffset, now);
            }
            if (frameTime <= lastFrameTime) frameTime = lastFrameTime + 1e-4;
            lastFrameTime = frameTime;
            int o = HeaderSize;
            for (int i = 0; i < count; i++)
            {
                var f = hands[i];
                f.Presence = BitConverter.ToSingle(d, o); o += 4;
                f.RightHandedness = BitConverter.ToSingle(d, o); o += 4;
                for (int k = 0; k < HandLandmarkFrame.Count; k++)
                {
                    f.Image[k] = new Vector2(BitConverter.ToSingle(d, o), BitConverter.ToSingle(d, o + 4));
                    o += 8;
                }
                for (int k = 0; k < HandLandmarkFrame.Count; k++)
                {
                    f.World[k] = new Vector3(BitConverter.ToSingle(d, o), BitConverter.ToSingle(d, o + 4), BitConverter.ToSingle(d, o + 8));
                    o += 12;
                }
                f.Time = frameTime;
            }
            handCount = count;
            return true;
        }
    }
}
