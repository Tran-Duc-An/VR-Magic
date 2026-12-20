using System;
using System.IO;
using UnityEngine;

namespace LHAN.Tracking
{
    public sealed class RecordingSource : ITrackingSource
    {
        private readonly string path;
        private readonly bool loop;
        private readonly TrackingSnapshot decoded = new TrackingSnapshot();
        private byte[][] packets = Array.Empty<byte[]>();
        private double[] times = Array.Empty<double>();
        private double startedAt;
        private int index;

        public RecordingSource(string path, bool loop = false) { this.path = path; this.loop = loop; }
        public string DisplayName => "Recording";
        public TrackingSourceKind Kind => TrackingSourceKind.Recording;
        public TrackingChannels Channels => TrackingChannels.Crank | TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands;
        public SourceStatus Status { get; private set; } = SourceStatus.Stopped;
        public string StatusDetail { get; private set; } = "";

        public void Start()
        {
            try
            {
                using (var reader = new BinaryReader(File.OpenRead(path)))
                {
                    if (reader.ReadByte() != 'L' || reader.ReadByte() != 'H' || reader.ReadByte() != 'R' ||
                        reader.ReadByte() != '1' || reader.ReadByte() != 1) throw new InvalidDataException("Invalid LHT recording header.");
                    var count = reader.ReadUInt32();
                    if (count > 1000000) throw new InvalidDataException("Recording contains too many frames.");
                    packets = new byte[(int)count][];
                    times = new double[(int)count];
                    for (var i = 0; i < (int)count; i++)
                    {
                        times[i] = reader.ReadDouble();
                        var length = reader.ReadUInt16();
                        packets[i] = reader.ReadBytes(length);
                        if (packets[i].Length != length) throw new EndOfStreamException();
                    }
                }
                index = 0;
                startedAt = 0;
                Status = packets.Length == 0 ? SourceStatus.Stopped : SourceStatus.Running;
                StatusDetail = packets.Length + " frames";
            }
            catch (Exception exception)
            {
                Status = SourceStatus.Failed;
                StatusDetail = exception.Message;
            }
        }

        public void Poll(double now, TrackingSnapshot snapshot)
        {
            if (Status != SourceStatus.Running || packets.Length == 0) return;
            if (startedAt == 0) startedAt = now;
            var elapsed = now - startedAt;
            if (elapsed < times[index]) { snapshot.CopyFrom(decoded); return; }
            var safety = packets.Length;
            while (safety-- > 0 && elapsed >= times[index])
            {
                if (BridgeProtocol.TryParseData(packets[index], packets[index].Length, out var data))
                    CopyPacket(data, now, decoded);
                index++;
                if (index >= packets.Length)
                {
                    if (!loop) { Status = SourceStatus.Stopped; return; }
                    index = 0;
                    startedAt = now;
                    elapsed = 0;
                }
            }
            snapshot.CopyFrom(decoded);
        }

        public void Seek(double seconds)
        {
            index = 0;
            while (index < times.Length && times[index] < seconds) index++;
            startedAt = 0;
        }

        public void Stop() => Status = SourceStatus.Stopped;
        public void Dispose() => Stop();

        internal static void CopyPacket(BridgeDataPacket packet, double now, TrackingSnapshot snapshot)
        {
            snapshot.FrameSize = new Vector2Int(packet.Width, packet.Height);
            snapshot.VideoTime = packet.VideoTime;
            var faceCenter = new Vector2(1f - (packet.FaceRect.x + packet.FaceRect.z * 0.5f),
                packet.FaceRect.y + packet.FaceRect.w * 0.5f);
            snapshot.Head = new HeadPoseFrame
            {
                Timestamp = now, YawDeg = packet.Yaw, PitchDeg = packet.Pitch, RollDeg = packet.Roll,
                FaceCenter = faceCenter, FaceSize = new Vector2(packet.FaceRect.z, packet.FaceRect.w),
                Confidence = packet.FaceConfidence, Valid = (packet.Flags & 1) != 0
            };
            snapshot.Eyes = new EyeGazeFrame
            {
                Timestamp = now, Gaze = new Vector2(packet.GazeX, packet.GazeY),
                LeftOpen = packet.LeftOpen, RightOpen = packet.RightOpen, MouthOpen = packet.MouthOpen,
                Confidence = packet.FaceConfidence, Valid = (packet.Flags & 1) != 0
            };
            snapshot.Left.Valid = snapshot.Right.Valid = false;
            foreach (var source in packet.Hands)
            {
                var target = source.Hand == Handedness.Left ? snapshot.Left :
                    source.Hand == Handedness.Right ? snapshot.Right : null;
                if (target == null) continue;
                target.Timestamp = now;
                target.Valid = true;
                target.Confidence = source.Confidence;
                for (var joint = 0; joint < HandPoseFrame.JointCount; joint++)
                {
                    target.Points[joint] = new Vector2(1f - source.Points[joint].x, source.Points[joint].y);
                    target.JointConfidence[joint] = source.JointConfidence[joint];
                }
            }
        }
    }
}
