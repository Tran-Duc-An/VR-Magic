using LHAN.Tracking;
using NUnit.Framework;
using UnityEngine;
using System;

namespace LHAN.Tests
{
    public sealed class TrackingRecognitionTests
    {
        [TestCase(HandPose.OpenPalm)]
        [TestCase(HandPose.Fist)]
        [TestCase(HandPose.Point)]
        [TestCase(HandPose.Pinch)]
        [TestCase(HandPose.Victory)]
        [TestCase(HandPose.ThumbsUp)]
        [TestCase(HandPose.Horns)]
        [TestCase(HandPose.None)]
        public void ClassifierRecognizesCanonicalLandmarks(HandPose expected)
        {
            var hand = CanonicalHand(expected);
            var result = HandPoseClassifier.Classify(hand, new Vector2Int(1000, 1000), false);
            Assert.AreEqual(expected, result.Pose, result.RejectReason);
        }

        [Test]
        public void DebouncerUsesThreeEnterFourChangeAndSixReleaseFrames()
        {
            var debouncer = new PoseDebouncer();
            var started = 0;
            var ended = 0;
            debouncer.PoseStarted += (_, __) => started++;
            debouncer.PoseEnded += (_, __) => ended++;
            var fist = new PoseResult { Pose = HandPose.Fist, Confidence = 1 };
            debouncer.Push(fist, 0);
            debouncer.Push(fist, 0.033);
            Assert.AreEqual(HandPose.None, debouncer.StablePose);
            debouncer.Push(fist, 0.066);
            Assert.AreEqual(HandPose.Fist, debouncer.StablePose);
            Assert.AreEqual(1, started);

            var point = new PoseResult { Pose = HandPose.Point, Confidence = 1 };
            for (var i = 0; i < 3; i++) debouncer.Push(point, 0.1 + i * 0.033);
            Assert.AreEqual(HandPose.Fist, debouncer.StablePose);
            debouncer.Push(point, 0.199);
            Assert.AreEqual(HandPose.Point, debouncer.StablePose);
            Assert.AreEqual(1, ended);

            var none = new PoseResult { Pose = HandPose.None, Confidence = 0 };
            for (var i = 0; i < 5; i++) debouncer.Push(none, 0.25 + i * 0.033);
            Assert.AreEqual(HandPose.Point, debouncer.StablePose);
            debouncer.Push(none, 0.415);
            Assert.AreEqual(HandPose.None, debouncer.StablePose);
            Assert.AreEqual(2, ended);
        }

        [Test]
        public void EveryBridgePacketRoundTripsWithoutChangingBytes()
        {
            var left = new BridgeHand(Handedness.Left) { Confidence = 0.91f };
            var right = new BridgeHand(Handedness.Right) { Confidence = 0.82f };
            for (var i = 0; i < HandPoseFrame.JointCount; i++)
            {
                left.Points[i] = new Vector2(i * 0.01f, i * 0.02f);
                left.JointConfidence[i] = 0.5f + i * 0.01f;
                right.Points[i] = new Vector2(i * 0.03f, i * 0.04f);
                right.JointConfidence[i] = 0.4f + i * 0.01f;
            }
            var data = new BridgeDataPacket
            {
                Flags = 3, Sequence = 42, Timestamp = 123.456, VideoTime = 4.5f,
                Width = 1280, Height = 720, Yaw = 2, Pitch = -3, Roll = 4,
                FaceRect = new Vector4(0.1f, 0.2f, 0.3f, 0.4f), FaceConfidence = 0.9f,
                LeftOpen = 0.8f, RightOpen = 0.7f, GazeX = -0.2f, GazeY = 0.3f,
                MouthOpen = 0.1f, Hands = new[] { left, right }
            };
            AssertRoundTrip<BridgeDataPacket>(BridgeProtocol.Build(data), BridgeProtocol.TryParseData);

            foreach (BridgeCommand command in System.Enum.GetValues(typeof(BridgeCommand)))
            {
                var control = new BridgeControlPacket
                {
                    Command = command, FloatValue = 1.25f, BoolValue = true, Direction = -1, Path = "/clip/one.mov"
                };
                AssertRoundTrip<BridgeControlPacket>(BridgeProtocol.Build(control), BridgeProtocol.TryParseControl);
            }

            var status = new BridgeStatusPacket
            {
                Mode = 1, Playing = 1, Loop = 1, Duration = 10, Time = 5, Rate = 1.25f,
                Fps = 29.5f, Path = "/clip.mov", Error = ""
            };
            AssertRoundTrip<BridgeStatusPacket>(BridgeProtocol.Build(status), BridgeProtocol.TryParseStatus);
            var preview = new BridgePreviewPacket { Sequence = 9, VideoTime = 1.5f, Jpeg = new byte[] { 0xff, 0xd8, 0x11, 0xd9 } };
            AssertRoundTrip<BridgePreviewPacket>(BridgeProtocol.Build(preview), BridgeProtocol.TryParsePreview);
        }

        [TestCase("{\"rpm\":72}", 72f, false)]
        [TestCase("{\"cadence\":81}", 81f, false)]
        [TestCase("{\"data\":{\"rpm\":66}}", 66f, false)]
        [TestCase("{\"revolutions\":12.5}", 0f, true)]
        public void CrankFeedParsesSupportedJsonShapes(string json, float rpm, bool hasRevolutions)
        {
            Assert.IsTrue(CrankHttpSource.TryParseJson(json, 1, out var value));
            Assert.AreEqual(rpm, value.rpm);
            Assert.AreEqual(hasRevolutions, value.hasRevolutions);
        }

        [Test]
        public void CalibrationConstructorDefersPlayerPrefsReadUntilLoad()
        {
            const string key = TrackingCalibration.PlayerPrefsKey;
            var hadValue = PlayerPrefs.HasKey(key);
            var previous = hadValue ? PlayerPrefs.GetString(key) : null;
            try
            {
                PlayerPrefs.SetString(key, "{\"yaw0\":17,\"pitch0\":2,\"roll0\":-3,\"gazeX\":0.2,\"gazeY\":-0.1,\"handScale0\":0.9}");
                var calibration = new TrackingCalibration();
                Assert.AreEqual(0, calibration.Yaw0);
                calibration.Load();
                Assert.AreEqual(17, calibration.Yaw0);
            }
            finally
            {
                if (hadValue) PlayerPrefs.SetString(key, previous);
                else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void HubUsesHighestPriorityFreshSourcePerChannel()
        {
            var gameObject = new GameObject("TrackingHubPriorityTest");
            try
            {
                var hub = gameObject.AddComponent<TrackingInputHub>();
                var now = TrackingInputHub.Now;
                var fallback = new FakeHeadSource("fallback", 5);
                var preferred = new FakeHeadSource("preferred", 20);
                hub.SetSources(new ITrackingSource[] { fallback, preferred }, new[] { 0, 20 });
                hub.Tick(now);
                Assert.AreSame(preferred, hub.OwnerOf(TrackingChannels.Head));
                Assert.AreEqual(20, hub.Current.Head.YawDeg);
            }
            finally { UnityEngine.Object.DestroyImmediate(gameObject); }
        }

        private static HandPoseFrame CanonicalHand(HandPose pose)
        {
            var frame = new HandPoseFrame { Valid = true, Hand = Handedness.Right, Confidence = 1 };
            for (var i = 0; i < frame.JointConfidence.Length; i++) frame.JointConfidence[i] = 1;
            frame.Points[0] = new Vector2(0.5f, 0.2f);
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
            frame.Points[9] = new Vector2(0.5f, 0.4f);
            frame.Points[1] = new Vector2(0.52f, 0.28f);
            frame.Points[2] = new Vector2(0.54f, 0.32f);
            frame.Points[3] = new Vector2(0.56f, 0.36f);
            frame.Points[4] = new Vector2(0.58f, 0.4f);
            if (pose == HandPose.OpenPalm) frame.Points[4] = new Vector2(0.78f, 0.42f);
            if (pose == HandPose.ThumbsUp) frame.Points[4] = new Vector2(0.58f, 0.58f);
            if (pose == HandPose.Pinch) frame.Points[4] = frame.Points[8];
            if (pose == HandPose.Fist) { }
            return frame;
        }

        private delegate bool Parser<T>(byte[] bytes, int length, out T parsed);

        private sealed class FakeHeadSource : ITrackingSource
        {
            private readonly float yaw;
            public FakeHeadSource(string displayName, float yaw) { DisplayName = displayName; this.yaw = yaw; }
            public string DisplayName { get; }
            public TrackingSourceKind Kind => TrackingSourceKind.Recording;
            public TrackingChannels Channels => TrackingChannels.Head;
            public SourceStatus Status { get; private set; }
            public string StatusDetail => "";
            public void Start() => Status = SourceStatus.Running;
            public void Stop() => Status = SourceStatus.Stopped;
            public void Dispose() => Stop();
            public void Poll(double now, TrackingSnapshot snapshot)
            {
                snapshot.Head = new HeadPoseFrame { Timestamp = now, YawDeg = yaw, Confidence = 1, Valid = true };
            }
        }

        private static void AssertRoundTrip<T>(byte[] bytes, Parser<T> parser)
        {
            Assert.IsTrue(parser(bytes, bytes.Length, out _));
            Assert.IsTrue(parser(bytes, bytes.Length, out var parsed));
            var rebuilt = parsed is BridgeDataPacket data ? BridgeProtocol.Build(data) :
                parsed is BridgeControlPacket control ? BridgeProtocol.Build(control) :
                parsed is BridgeStatusPacket status ? BridgeProtocol.Build(status) :
                parsed is BridgePreviewPacket preview ? BridgeProtocol.Build(preview) : null;
            CollectionAssert.AreEqual(bytes, rebuilt);
        }

        [Test]
        public void CameraCalibrationNeverTurnsAKeyboardPlayer()
        {
            string key = TrackingCalibration.PlayerPrefsKey, before = UnityEngine.PlayerPrefs.GetString(key, null);
            bool had = UnityEngine.PlayerPrefs.HasKey(key);
            try
            {
                var saved = new TrackingCalibration();
                var turned = new TrackingSnapshot { Head = new HeadPoseFrame { YawDeg = -20f, Valid = true } };
                Assert.IsFalse(saved.Capture(turned, false, false), "A held on the keyboard is not a neutral pose");
                Assert.AreEqual(0f, saved.Yaw0);
                Assert.IsTrue(saved.Capture(turned));
                var active = new TrackingCalibration();
                active.Use(saved, false, false);
                var head = new HeadGestureDetector();
                for (int i = 1; i <= 60; i++)
                    head.Tick(new TrackingSnapshot { Head = new HeadPoseFrame { Timestamp = i / 60.0, Valid = true } }, active, i / 60.0);
                Assert.AreEqual(0f, head.SteeringTurnRate, 0.001f);
                active.Use(saved, true, true);
                Assert.AreEqual(-20f, active.Yaw0, "the camera keeps its neutral pose");
            }
            finally
            {
                if (had) UnityEngine.PlayerPrefs.SetString(key, before); else UnityEngine.PlayerPrefs.DeleteKey(key);
            }
        }

        [TestCase(HandPose.Fist)]
        [TestCase(HandPose.Point)]
        [TestCase(HandPose.OpenPalm)]
        [TestCase(HandPose.Pinch)]
        [TestCase(HandPose.Victory)]
        [TestCase(HandPose.ThumbsUp)]
        [TestCase(HandPose.Horns)]
        public void EveryKeyboardHandIsReadAsMeant(HandPose pose)
        {
            var hand = new HandPoseFrame();
            KeyboardMouseSource.MakeHand(hand, pose, 1.0, true);
            var read = HandPoseClassifier.Classify(hand, UnityEngine.Vector2Int.zero, false);
            Assert.AreEqual(pose, read.Pose, read.RejectReason);
            Assert.Greater(read.Confidence, 0.6f);
        }
    }
}
