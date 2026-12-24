using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

namespace LHAN.Tracking
{
    public sealed class VisionBridgeSource : ITrackingSource
    {
        private readonly TrackingSourceKind kind;
        private readonly int dataPort, controlPort, previewPort;
        private readonly string videoPath;
        private readonly BridgeProcess process = new BridgeProcess();
        private UdpClient receiver, control;
        private Thread receiveThread;
        private readonly object gate = new object();
        private BridgeDataPacket latest;
        private BridgeStatusPacket status;
        private double lastPacket, nextPing;
        private uint lastSequence;
        private bool hasSequence;
        private volatile bool receiving;

        public VisionBridgeSource(TrackingSourceKind kind, int dataPort, int controlPort, int previewPort, string videoPath)
        {
            this.kind = kind;
            this.dataPort = dataPort;
            this.controlPort = controlPort;
            this.previewPort = previewPort;
            this.videoPath = videoPath;
        }

        public int PreviewPort => previewPort;
        /// <summary>True once the camera has delivered a picture that was read for poses.</summary>
        public bool HasPicture => hasSequence;

        public string DisplayName => kind == TrackingSourceKind.VisionVideo ? "Vision video" : "Vision camera";
        public TrackingSourceKind Kind => kind;
        public TrackingChannels Channels => TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands;
        public SourceStatus Status { get; private set; } = SourceStatus.Stopped;
        public string StatusDetail { get; private set; } = "";
        public BridgeStatusPacket LatestStatus { get { lock (gate) return status; } }
        public event Action<BridgeDataPacket> PacketReceived;

        public void Start()
        {
            if (Status == SourceStatus.Running || Status == SourceStatus.Starting) return;
            Status = SourceStatus.Starting;
            lock (gate) { latest = null; status = null; }
            hasSequence = false;
            if (!process.Start(dataPort, controlPort, previewPort, kind == TrackingSourceKind.VisionVideo ? videoPath : null))
            {
                Status = SourceStatus.Failed;
                StatusDetail = "Unable to start lhan-vision.";
                return;
            }
            try
            {
                // NFR-SEC-03: accept packets from this machine only.
                receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, dataPort));
                receiver.Client.ReceiveTimeout = 250;
                control = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                receiving = true;
                receiveThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "LHAN Vision UDP" };
                receiveThread.Start();
                Status = SourceStatus.Running;
                StatusDetail = "Listening on UDP " + dataPort;
            }
            catch (Exception exception)
            {
                Status = SourceStatus.Failed;
                StatusDetail = exception.Message;
                Stop();
            }
        }

        public void Poll(double now, TrackingSnapshot snapshot)
        {
            // Stale only means "no fresh picture yet": the camera needs a moment to start, so keep asking.
            if (Status != SourceStatus.Running && Status != SourceStatus.Stale) return;
            if (now >= nextPing)
            {
                SendControl(new BridgeControlPacket { Command = BridgeCommand.Ping });
                nextPing = now + 2.0;
            }
            BridgeDataPacket packet;
            lock (gate) packet = latest;
            if (packet == null)
            {
                if (!process.IsRunning)
                {
                    Status = SourceStatus.Failed;
                    StatusDetail = "Vision bridge process exited.";
                }
                else if (now - lastPacket > 0.75) Status = SourceStatus.Stale;
                return;
            }
            if (!hasSequence || packet.Sequence != lastSequence)
            {
                lastSequence = packet.Sequence;
                lastPacket = now;
                hasSequence = true;
            }
            if (now - lastPacket > 0.25)
            {
                Status = now - lastPacket > 0.75 ? SourceStatus.Stale : SourceStatus.Running;
                return;
            }
            Status = SourceStatus.Running;
            snapshot.FrameSize = new Vector2Int(packet.Width, packet.Height);
            snapshot.VideoTime = packet.VideoTime;
            var faceCenter = new Vector2(1f - (packet.FaceRect.x + packet.FaceRect.z * 0.5f),
                packet.FaceRect.y + packet.FaceRect.w * 0.5f);
            if ((packet.Flags & 1) != 0)
            {
                snapshot.Head = new HeadPoseFrame
                {
                    Timestamp = lastPacket, YawDeg = packet.Yaw, PitchDeg = packet.Pitch, RollDeg = packet.Roll,
                    FaceCenter = faceCenter, FaceSize = new Vector2(packet.FaceRect.z, packet.FaceRect.w),
                    Confidence = packet.FaceConfidence, Valid = true
                };
                snapshot.Eyes = new EyeGazeFrame
                {
                    Timestamp = lastPacket, Gaze = new Vector2(packet.GazeX, packet.GazeY),
                    LeftOpen = packet.LeftOpen, RightOpen = packet.RightOpen, MouthOpen = packet.MouthOpen,
                    Confidence = packet.FaceConfidence, Valid = true
                };
            }
            ClearHand(snapshot.Left);
            ClearHand(snapshot.Right);
            for (var i = 0; i < packet.Hands.Length; i++)
            {
                var hand = packet.Hands[i];
                var target = hand.Hand == Handedness.Left ? snapshot.Left :
                    hand.Hand == Handedness.Right ? snapshot.Right : null;
                if (target == null) continue;
                target.Timestamp = lastPacket;
                target.Valid = true;
                target.Confidence = hand.Confidence;
                for (var joint = 0; joint < HandPoseFrame.JointCount; joint++)
                {
                    target.Points[joint] = new Vector2(1f - hand.Points[joint].x, hand.Points[joint].y);
                    target.JointConfidence[joint] = hand.JointConfidence[joint];
                }
            }
            PacketReceived?.Invoke(packet);
        }

        public void SendControl(BridgeControlPacket command)
        {
            if (control == null) return;
            try
            {
                var bytes = BridgeProtocol.Build(command);
                control.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Loopback, controlPort));
            }
            catch (ObjectDisposedException) { }
            catch (SocketException) { }
        }

        public void Stop()
        {
            receiving = false;
            try { receiver?.Close(); } catch { }
            try { control?.Close(); } catch { }
            if (receiveThread != null && receiveThread.IsAlive) receiveThread.Join(500);
            receiver = null;
            control = null;
            receiveThread = null;
            process.Stop();
            Status = SourceStatus.Stopped;
        }

        public void Dispose()
        {
            Stop();
            process.Dispose();
        }

        private void ReceiveLoop()
        {
            var endpoint = new IPEndPoint(IPAddress.Any, 0);
            while (receiving)
            {
                try
                {
                    var bytes = receiver.Receive(ref endpoint);
                    if (BridgeProtocol.TryParseData(bytes, bytes.Length, out var data))
                    {
                        lock (gate) latest = data;
                    }
                    else if (BridgeProtocol.TryParseStatus(bytes, bytes.Length, out var nextStatus))
                    {
                        lock (gate) status = nextStatus;
                    }
                }
                catch (SocketException) { }
                catch (ObjectDisposedException) { break; }
            }
        }

        private static void ClearHand(HandPoseFrame frame)
        {
            frame.Valid = false;
            frame.Confidence = 0;
        }
    }
}
