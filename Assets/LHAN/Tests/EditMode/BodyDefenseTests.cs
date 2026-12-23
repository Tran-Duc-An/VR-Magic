using System.Collections.Generic;
using LHAN.Tracking;
using NUnit.Framework;
using UnityEngine;

namespace LHAN.Tests
{
    /// <summary>GDD §2.5: quick head down = duck, quick head up = jump, both hands up = block; slow moves do nothing.</summary>
    public sealed class BodyDefenseTests
    {
        private static TrackingSnapshot Pose(double t, float faceY, float handsY = -1f)
        {
            var s = new TrackingSnapshot
            {
                Head = new HeadPoseFrame { Timestamp = t, FaceCenter = new Vector2(0.5f, faceY), FaceSize = new Vector2(0.12f, 0.2f), Confidence = 1f, Valid = true }
            };
            foreach (var hand in new[] { s.Left, s.Right })
            {
                hand.Valid = handsY >= 0f;
                hand.Confidence = 1f;
                hand.Points[0] = new Vector2(0.5f, handsY);
            }
            return s;
        }

        private static List<BodyDefense> Move(float change, double seconds)
        {
            var fired = new List<BodyDefense>();
            var detector = new BodyDefenseDetector();
            detector.Requested += fired.Add;
            double t = 0;
            for (; t < 0.5; t += 1 / 30.0) detector.Tick(Pose(t, 0.7f), t, false);
            for (double end = t + seconds, start = t; t < end; t += 1 / 30.0) detector.Tick(Pose(t, 0.7f + change * (float)((t - start) / seconds)), t, false);
            for (double end = t + 0.3; t < end; t += 1 / 30.0) detector.Tick(Pose(t, 0.7f + change), t, false);
            return fired;
        }

        [Test] public void AQuickDropDucksOnce() => Assert.That(Move(-0.12f, 0.15), Is.EqualTo(new[] { BodyDefense.Duck }));
        [Test] public void AQuickRiseJumpsOnce() => Assert.That(Move(0.12f, 0.15), Is.EqualTo(new[] { BodyDefense.Jump }));
        [Test] public void SlowLeaningDoesNothing() => Assert.That(Move(-0.12f, 1.5), Is.Empty);
        [Test] public void NoddingDoesNothing() => Assert.That(Move(-0.04f, 0.15), Is.Empty);

        [Test]
        public void BothHandsAtTheFaceBlock()
        {
            var detector = new BodyDefenseDetector();
            detector.Tick(Pose(0, 0.7f, 0.68f), 0, false);
            Assert.That(detector.BlockHeld, Is.False, "never on a single frame");
            for (double t = 0; t < 0.2; t += 1 / 30.0) detector.Tick(Pose(t, 0.7f, 0.68f), t, false);
            Assert.That(detector.BlockHeld, Is.True);
            for (double t = 0.2; t < 0.5; t += 1 / 30.0) detector.Tick(Pose(t, 0.7f, 0.3f), t, false);
            Assert.That(detector.BlockHeld, Is.False);
        }

        [Test]
        public void KeyboardHeadsNeverTrigger()
        {
            var detector = new BodyDefenseDetector();
            int fired = 0;
            detector.Requested += _ => fired++;
            for (int i = 0; i < 20; i++) detector.Tick(Pose(i * 0.03, i % 2 == 0 ? 0.7f : 0.4f), i * 0.03, true);
            Assert.That(fired, Is.Zero);
        }
    }
}
