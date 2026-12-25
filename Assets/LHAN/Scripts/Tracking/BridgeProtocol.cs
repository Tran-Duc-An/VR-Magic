using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace LHAN.Tracking
{
    public struct BridgeHand
    {
        public Handedness Hand;
        public float Confidence;
        public readonly Vector2[] Points;
        public readonly float[] JointConfidence;

        public BridgeHand(Handedness hand)
        {
            Hand = hand;
            Confidence = 0;
            Points = new Vector2[HandPoseFrame.JointCount];
            JointConfidence = new float[HandPoseFrame.JointCount];
        }
    }

    public sealed class BridgeDataPacket
    {
        public byte Version = 1, Flags;
        public uint Sequence;
        public double Timestamp;
        public float VideoTime = -1;
        public ushort Width, Height;
        public float Yaw, Pitch, Roll;
        public Vector4 FaceRect;
        public float FaceConfidence, LeftOpen, RightOpen, GazeX, GazeY, MouthOpen;
        public BridgeHand[] Hands = Array.Empty<BridgeHand>();
    }

    public sealed class BridgeStatusPacket
    {
        public byte Mode, Playing, Loop;
        public float Duration, Time, Rate, Fps;
        public string Path = "", Error = "";
    }

    public sealed class BridgePreviewPacket
    {
        public uint Sequence;
        public float VideoTime;
        public byte[] Jpeg = Array.Empty<byte>();
    }

    public enum BridgeCommand : byte
    {
        Play = 1, Pause = 2, Seek = 3, SetLoop = 4, SetRate = 5,
        OpenVideo = 6, UseCamera = 7, Quit = 8, Ping = 9, StepFrame = 10
    }

    public sealed class BridgeControlPacket
    {
        public BridgeCommand Command;
        public float FloatValue;
        public bool BoolValue;
        public sbyte Direction;
        public string Path = "";
    }

    public static class BridgeProtocol
    {
        public const int MaxDataPacketBytes = 600, MaxPreviewPacketBytes = 60000;

        public static byte[] Build(BridgeDataPacket packet)
        {
            using (var stream = new MemoryStream(593))
            using (var writer = new BinaryWriter(stream))
            {
                WriteMagic(writer, "LHT1");
                writer.Write(packet.Version);
                writer.Write(packet.Flags);
                writer.Write(packet.Sequence);
                writer.Write(packet.Timestamp);
                writer.Write(packet.VideoTime);
                writer.Write(packet.Width);
                writer.Write(packet.Height);
                writer.Write(packet.Yaw); writer.Write(packet.Pitch); writer.Write(packet.Roll);
                writer.Write(packet.FaceRect.x); writer.Write(packet.FaceRect.y);
                writer.Write(packet.FaceRect.z); writer.Write(packet.FaceRect.w);
                writer.Write(packet.FaceConfidence);
                writer.Write(packet.LeftOpen); writer.Write(packet.RightOpen);
                writer.Write(packet.GazeX); writer.Write(packet.GazeY);
                writer.Write(packet.MouthOpen);
                var hands = packet.Hands ?? Array.Empty<BridgeHand>();
                if (hands.Length > 2) throw new ArgumentOutOfRangeException(nameof(packet), "LHT1 supports at most two hands.");
                writer.Write((byte)hands.Length);
                for (var h = 0; h < hands.Length; h++)
                {
                    var hand = hands[h];
                    writer.Write((byte)hand.Hand);
                    writer.Write(hand.Confidence);
                    for (var i = 0; i < HandPoseFrame.JointCount; i++)
                    {
                        writer.Write(hand.Points[i].x);
                        writer.Write(hand.Points[i].y);
                        writer.Write(hand.JointConfidence[i]);
                    }
                }
                return stream.ToArray();
            }
        }

        public static bool TryParseData(byte[] bytes, int length, out BridgeDataPacket packet)
        {
            packet = null;
            if (!HasMagic(bytes, length, "LHT1") || length < 79 || length > MaxDataPacketBytes) return false;
            try
            {
                using (var reader = Reader(bytes, length))
                {
                    ReadMagic(reader, "LHT1");
                    var result = new BridgeDataPacket
                    {
                        Version = reader.ReadByte(), Flags = reader.ReadByte(),
                        Sequence = reader.ReadUInt32(), Timestamp = reader.ReadDouble(),
                        VideoTime = reader.ReadSingle(), Width = reader.ReadUInt16(), Height = reader.ReadUInt16(),
                        Yaw = reader.ReadSingle(), Pitch = reader.ReadSingle(), Roll = reader.ReadSingle(),
                        FaceRect = new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                        FaceConfidence = reader.ReadSingle(), LeftOpen = reader.ReadSingle(),
                        RightOpen = reader.ReadSingle(), GazeX = reader.ReadSingle(), GazeY = reader.ReadSingle(),
                        MouthOpen = reader.ReadSingle()
                    };
                    var count = reader.ReadByte();
                    if (count > 2 || length != 79 + count * 257) return false;
                    result.Hands = new BridgeHand[count];
                    for (var h = 0; h < count; h++)
                    {
                        var hand = new BridgeHand((Handedness)reader.ReadByte()) { Confidence = reader.ReadSingle() };
                        for (var i = 0; i < HandPoseFrame.JointCount; i++)
                        {
                            hand.Points[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                            hand.JointConfidence[i] = reader.ReadSingle();
                        }
                        result.Hands[h] = hand;
                    }
                    packet = result;
                    return true;
                }
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }

        public static byte[] Build(BridgeControlPacket packet)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                WriteMagic(writer, "LHC1");
                writer.Write((byte)packet.Command);
                switch (packet.Command)
                {
                    case BridgeCommand.Seek:
                    case BridgeCommand.SetRate: writer.Write(packet.FloatValue); break;
                    case BridgeCommand.SetLoop: writer.Write((byte)(packet.BoolValue ? 1 : 0)); break;
                    case BridgeCommand.OpenVideo:
                        WriteString(writer, packet.Path);
                        break;
                    case BridgeCommand.StepFrame: writer.Write(packet.Direction); break;
                }
                return stream.ToArray();
            }
        }

        public static bool TryParseControl(byte[] bytes, int length, out BridgeControlPacket packet)
        {
            packet = null;
            if (!HasMagic(bytes, length, "LHC1") || length < 5) return false;
            try
            {
                using (var reader = Reader(bytes, length))
                {
                    ReadMagic(reader, "LHC1");
                    var result = new BridgeControlPacket { Command = (BridgeCommand)reader.ReadByte() };
                    switch (result.Command)
                    {
                        case BridgeCommand.Seek:
                        case BridgeCommand.SetRate: result.FloatValue = reader.ReadSingle(); break;
                        case BridgeCommand.SetLoop: result.BoolValue = reader.ReadByte() != 0; break;
                        case BridgeCommand.OpenVideo: result.Path = ReadString(reader); break;
                        case BridgeCommand.StepFrame: result.Direction = reader.ReadSByte(); break;
                        case BridgeCommand.Play:
                        case BridgeCommand.Pause:
                        case BridgeCommand.UseCamera:
                        case BridgeCommand.Quit:
                        case BridgeCommand.Ping: break;
                        default: return false;
                    }
                    if (reader.BaseStream.Position != length) return false;
                    packet = result;
                    return true;
                }
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }

        public static byte[] Build(BridgeStatusPacket packet)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                WriteMagic(writer, "LHS1");
                writer.Write(packet.Mode); writer.Write(packet.Playing); writer.Write(packet.Loop);
                writer.Write(packet.Duration); writer.Write(packet.Time); writer.Write(packet.Rate); writer.Write(packet.Fps);
                WriteString(writer, packet.Path); WriteString(writer, packet.Error);
                return stream.ToArray();
            }
        }

        public static bool TryParseStatus(byte[] bytes, int length, out BridgeStatusPacket packet)
        {
            packet = null;
            if (!HasMagic(bytes, length, "LHS1") || length < 23) return false;
            try
            {
                using (var reader = Reader(bytes, length))
                {
                    ReadMagic(reader, "LHS1");
                    var result = new BridgeStatusPacket
                    {
                        Mode = reader.ReadByte(), Playing = reader.ReadByte(), Loop = reader.ReadByte(),
                        Duration = reader.ReadSingle(), Time = reader.ReadSingle(), Rate = reader.ReadSingle(),
                        Fps = reader.ReadSingle(), Path = ReadString(reader), Error = ReadString(reader)
                    };
                    if (reader.BaseStream.Position != length) return false;
                    packet = result;
                    return true;
                }
            }
            catch (EndOfStreamException) { return false; }
            catch (IOException) { return false; }
        }

        public static byte[] Build(BridgePreviewPacket packet)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                WriteMagic(writer, "LHP1");
                writer.Write(packet.Sequence); writer.Write(packet.VideoTime);
                writer.Write(packet.Jpeg ?? Array.Empty<byte>());
                return stream.ToArray();
            }
        }

        public static bool TryParsePreview(byte[] bytes, int length, out BridgePreviewPacket packet)
        {
            packet = null;
            if (!HasMagic(bytes, length, "LHP1") || length < 12 || length > MaxPreviewPacketBytes) return false;
            try
            {
                using (var reader = Reader(bytes, length))
                {
                    ReadMagic(reader, "LHP1");
                    var sequence = reader.ReadUInt32();
                    var time = reader.ReadSingle();
                    var jpeg = reader.ReadBytes(length - 12);
                    packet = new BridgePreviewPacket { Sequence = sequence, VideoTime = time, Jpeg = jpeg };
                    return jpeg.Length == length - 12;
                }
            }
            catch (EndOfStreamException) { return false; }
        }

        private static BinaryReader Reader(byte[] bytes, int length)
            => new BinaryReader(new MemoryStream(bytes, 0, length, false));

        private static bool HasMagic(byte[] bytes, int length, string magic)
        {
            if (bytes == null || length < magic.Length || length > bytes.Length) return false;
            for (var i = 0; i < magic.Length; i++) if (bytes[i] != (byte)magic[i]) return false;
            return true;
        }

        private static void WriteMagic(BinaryWriter writer, string magic) => writer.Write(Encoding.ASCII.GetBytes(magic));

        private static void ReadMagic(BinaryReader reader, string magic)
        {
            for (var i = 0; i < magic.Length; i++)
                if (reader.ReadByte() != (byte)magic[i]) throw new IOException("Invalid bridge packet magic.");
        }

        private static void WriteString(BinaryWriter writer, string value)
        {
            var bytes = Encoding.UTF8.GetBytes(value ?? "");
            if (bytes.Length > ushort.MaxValue) throw new ArgumentOutOfRangeException(nameof(value));
            writer.Write((ushort)bytes.Length);
            writer.Write(bytes);
        }

        private static string ReadString(BinaryReader reader)
        {
            var length = reader.ReadUInt16();
            var bytes = reader.ReadBytes(length);
            if (bytes.Length != length) throw new EndOfStreamException();
            return Encoding.UTF8.GetString(bytes);
        }
    }
}
