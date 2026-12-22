using System;
using System.Collections.Generic;
using System.IO;
using LHAN.Tracking;
using NUnit.Framework;
using UnityEngine;

namespace LHAN.Tests
{
    public sealed class GoldenRecordingTests
    {
        [Test]
        public void GestureRecognizerReplayProducesExpectedGestures()
        {
            var frames = new List<(double time, HandPose pose)>();

            var t = 0.0;
            // OpenPalm for 30 frames (~1.0s) -> ChargeStart fires at ~0.316s
            for (int i = 0; i < 30; i++) { frames.Add((t, HandPose.OpenPalm)); t += 0.033; }
            // Fist for 20 frames (~0.66s) -> MeleeHoldStart fires on pose change
            for (int i = 0; i < 20; i++) { frames.Add((t, HandPose.Fist)); t += 0.033; }
            // Pinch for 15 frames (~0.5s) -> InteractTap fires on release (hold 0.10-0.70s)
            for (int i = 0; i < 15; i++) { frames.Add((t, HandPose.Pinch)); t += 0.033; }
            // None for remaining -> MeleeHoldEnd after >1.0s loss
            for (int i = 0; i < 40; i++) { frames.Add((t, HandPose.None)); t += 0.033; }

            var fired = new List<GestureAction>();
            var recognizer = new GestureRecognizer();
            recognizer.ActionFired += a => fired.Add(a);

            foreach (var (time, pose) in frames)
            {
                var snapshot = MakeSnapshot(pose);
                recognizer.Tick(snapshot, time, DominantHand.Right);
            }

            // OpenPalm was held past the 0.60 s minimum charge, so the pose change must cast (ChargeRelease, §2.3).
            Assert.Contains(GestureAction.ChargeStart, fired);
            Assert.Contains(GestureAction.ChargeRelease, fired);
            Assert.Contains(GestureAction.MeleeHoldStart, fired);
            Assert.Contains(GestureAction.InteractTap, fired);
            Assert.Contains(GestureAction.MeleeHoldEnd, fired);
        }

        [Test]
        public void RecordingSourceReadsValidLht1Header()
        {
            var packets = new List<(double, byte[])>
            {
                (0.0, BuildDataPacket(HandPose.OpenPalm, Handedness.Right)),
                (0.033, BuildDataPacket(HandPose.Fist, Handedness.Right))
            };
            var tmpPath = Path.Combine(Application.temporaryCachePath, "header_test.lhtrec");
            WriteLht1(tmpPath, packets.ToArray());

            var source = new RecordingSource(tmpPath, loop: false);
            source.Start();

            Assert.AreEqual(SourceStatus.Running, source.Status);
            Assert.AreEqual("2 frames", source.StatusDetail);

            File.Delete(tmpPath);
        }

        [Test]
        public void RecordingSourceRejectsInvalidHeader()
        {
            var tmpPath = Path.Combine(Application.temporaryCachePath, "bad_test.lhtrec");
            File.WriteAllBytes(tmpPath, new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00 });

            var source = new RecordingSource(tmpPath, loop: false);
            source.Start();

            Assert.AreEqual(SourceStatus.Failed, source.Status);

            File.Delete(tmpPath);
        }

        [Serializable]
        public sealed class GoldenExpectation
        {
            public string name;
            public int frames;
            public float duration;
            public GoldenAction[] actions;
            public GoldenPose[] poses;
        }

        [Serializable]
        public sealed class GoldenAction
        {
            public float time;
            public string action;
        }

        [Serializable]
        public sealed class GoldenPose
        {
            public float time;
            public string pose;
        }

        /// <summary>P2.6: each golden recording replays to the stored stable-pose/action timeline without the bridge.</summary>
        [Test]
        public void GoldenRecordingsMatchStoredExpectation()
        {
            const string folder = "Assets/LHAN/Tests/Recordings";
            var files = Directory.GetFiles(folder, "*.lhtrec");
            Assert.That(files.Length, Is.GreaterThanOrEqualTo(2), "Golden recordings are missing.");
            foreach (var file in files)
            {
                var expectedPath = Path.ChangeExtension(file, ".expected.json");
                Assert.That(File.Exists(expectedPath), Is.True, "Missing expectation JSON: " + expectedPath);
                var expected = JsonUtility.FromJson<GoldenExpectation>(File.ReadAllText(expectedPath));
                var actual = ReplayRecording(file, Path.GetFileNameWithoutExtension(file));
                Assert.That(actual.frames, Is.EqualTo(expected.frames), Path.GetFileName(file));
                Assert.That(actual.actions.Length, Is.EqualTo(expected.actions.Length),
                    Path.GetFileName(file) + " action count");
                for (int i = 0; i < expected.actions.Length; i++)
                {
                    Assert.That(actual.actions[i].action, Is.EqualTo(expected.actions[i].action), $"action {i}");
                    Assert.That(actual.actions[i].time, Is.EqualTo(expected.actions[i].time).Within(0.002f), $"action {i} time");
                }
                Assert.That(actual.poses.Length, Is.EqualTo(expected.poses.Length), Path.GetFileName(file) + " pose count");
                for (int i = 0; i < expected.poses.Length; i++)
                {
                    Assert.That(actual.poses[i].pose, Is.EqualTo(expected.poses[i].pose), $"pose {i}");
                    Assert.That(actual.poses[i].time, Is.EqualTo(expected.poses[i].time).Within(0.002f), $"pose {i} time");
                }
            }
        }

        public static GoldenExpectation ReplayRecording(string path, string name)
        {
            var times = ReadFrameTimes(path);
            var source = new RecordingSource(path, loop: false);
            source.Start();
            Assert.AreEqual(SourceStatus.Running, source.Status, source.StatusDetail);
            var recognizer = new GestureRecognizer();
            var actions = new List<GoldenAction>();
            var poses = new List<GoldenPose>();
            double currentTime = 0;
            recognizer.ActionFired += action =>
                actions.Add(new GoldenAction { time = (float)currentTime, action = action.ToString() });
            var snapshot = new TrackingSnapshot();
            var lastPose = HandPose.None;
            foreach (var time in times)
            {
                currentTime = time;
                source.Poll(time + 0.000001, snapshot);
                recognizer.Tick(snapshot, time, DominantHand.Right);
                var stable = recognizer.Right.StablePose;
                if (stable != lastPose)
                {
                    poses.Add(new GoldenPose { time = (float)time, pose = stable.ToString() });
                    lastPose = stable;
                }
            }
            return new GoldenExpectation
            {
                name = name,
                frames = times.Length,
                duration = times.Length > 0 ? (float)times[times.Length - 1] : 0f,
                actions = actions.ToArray(),
                poses = poses.ToArray()
            };
        }

        private static double[] ReadFrameTimes(string path)
        {
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                if (reader.ReadByte() != 'L' || reader.ReadByte() != 'H' || reader.ReadByte() != 'R' ||
                    reader.ReadByte() != '1' || reader.ReadByte() != 1) throw new InvalidDataException("Invalid LHT recording header.");
                var count = (int)reader.ReadUInt32();
                var times = new double[count];
                for (int i = 0; i < count; i++)
                {
                    times[i] = reader.ReadDouble();
                    var length = reader.ReadUInt16();
                    reader.ReadBytes(length);
                }
                return times;
            }
        }

        private static TrackingSnapshot MakeSnapshot(HandPose pose)
        {
            var snapshot = new TrackingSnapshot();
            var frame = snapshot.Right;
            frame.Valid = true;
            frame.Confidence = 1;
            frame.Hand = Handedness.Right;
            for (var j = 0; j < frame.JointConfidence.Length; j++) frame.JointConfidence[j] = 1;

            var bases = new[] { 5, 9, 13, 17 };
            var xs = new[] { 0.58f, 0.66f, 0.74f, 0.82f };
            var extended = new bool[4];
            switch (pose)
            {
                case HandPose.OpenPalm: extended[0] = extended[1] = extended[2] = extended[3] = true; break;
                case HandPose.Point: extended[0] = true; break;
                case HandPose.Victory: extended[0] = extended[1] = true; break;
                case HandPose.Horns: extended[0] = extended[3] = true; break;
                case HandPose.Pinch: extended[1] = extended[2] = extended[3] = true; break;
                case HandPose.Fist: break;
                case HandPose.None: extended[0] = extended[1] = extended[3] = true; break;
            }
            for (var i = 0; i < 4; i++)
            {
                var b = bases[i];
                frame.Points[b] = new Vector2(xs[i], 0.4f);
                frame.Points[b + 1] = new Vector2(xs[i], 0.5f);
                frame.Points[b + 2] = new Vector2(xs[i], extended[i] ? 0.65f : 0.45f);
                frame.Points[b + 3] = new Vector2(xs[i], extended[i] ? 0.8f : 0.35f);
            }

            if (pose == HandPose.OpenPalm) frame.Points[4] = new Vector2(0.78f, 0.42f);
            if (pose == HandPose.ThumbsUp) frame.Points[4] = new Vector2(0.58f, 0.58f);
            if (pose == HandPose.Pinch) frame.Points[4] = frame.Points[8];

            snapshot.FrameSize = new Vector2Int(1280, 720);
            frame.Points[0] = new Vector2(0.7f, 0.3f);
            return snapshot;
        }

        private static byte[] BuildDataPacket(HandPose pose, Handedness hand)
        {
            var left = new BridgeHand(Handedness.Left);
            var right = new BridgeHand(Handedness.Right);
            var target = hand == Handedness.Left ? left : right;
            target.Confidence = 1;
            if (hand == Handedness.Left) left = target; else right = target;

            var frame = new HandPoseFrame { Valid = true, Hand = hand, Confidence = 1 };
            for (var i = 0; i < frame.JointConfidence.Length; i++) frame.JointConfidence[i] = 1;

            var bases = new[] { 5, 9, 13, 17 };
            var xs = new[] { 0.58f, 0.66f, 0.74f, 0.82f };
            var extended = new bool[4];
            switch (pose)
            {
                case HandPose.OpenPalm: extended[0] = extended[1] = extended[2] = extended[3] = true; break;
                case HandPose.Point: extended[0] = true; break;
                case HandPose.Victory: extended[0] = extended[1] = true; break;
                case HandPose.Horns: extended[0] = extended[3] = true; break;
                case HandPose.Pinch: extended[1] = extended[2] = extended[3] = true; break;
                case HandPose.Fist: break;
                case HandPose.None: extended[0] = extended[1] = extended[3] = true; break;
            }
            for (var i = 0; i < 4; i++)
            {
                var b = bases[i];
                frame.Points[b] = new Vector2(xs[i], 0.4f);
                frame.Points[b + 1] = new Vector2(xs[i], 0.5f);
                frame.Points[b + 2] = new Vector2(xs[i], extended[i] ? 0.65f : 0.45f);
                frame.Points[b + 3] = new Vector2(xs[i], extended[i] ? 0.8f : 0.35f);
            }

            if (pose == HandPose.OpenPalm) frame.Points[4] = new Vector2(0.78f, 0.42f);
            if (pose == HandPose.ThumbsUp) frame.Points[4] = new Vector2(0.58f, 0.58f);
            if (pose == HandPose.Pinch) frame.Points[4] = frame.Points[8];

            for (var j = 0; j < HandPoseFrame.JointCount; j++)
            {
                target.Points[j] = frame.Points[j];
                target.JointConfidence[j] = frame.JointConfidence[j];
            }
            target.Points[0] = new Vector2(0.7f, 0.3f);

            var data = new BridgeDataPacket
            {
                Flags = 1, Sequence = 0, Timestamp = 0, VideoTime = 0,
                Width = 1280, Height = 720, Yaw = 0, Pitch = 0, Roll = 0,
                FaceRect = new Vector4(0, 0, 0, 0), FaceConfidence = 1,
                LeftOpen = 0, RightOpen = 0, GazeX = 0, GazeY = 0, MouthOpen = 0,
                Hands = new[] { left, right }
            };

            return BridgeProtocol.Build(data);
        }

        private static void WriteLht1(string path, (double timestamp, byte[] data)[] frames)
        {
            using var writer = new BinaryWriter(File.OpenWrite(path));
            writer.Write(new byte[] { (byte)'L', (byte)'H', (byte)'R', (byte)'1', 1 });
            writer.Write((uint)frames.Length);
            foreach (var (ts, data) in frames)
            {
                writer.Write(ts);
                writer.Write((ushort)data.Length);
                writer.Write(data);
            }
        }
    }
}
