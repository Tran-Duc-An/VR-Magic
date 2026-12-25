using NUnit.Framework;
using LHAN.Player;
using UnityEngine;

namespace LHAN.Tests
{
    public sealed class PlayerLocomotionTests
    {
        [TestCase(0f, 0f)]
        [TestCase(20f, 0.77f)]
        [TestCase(40f, 1.90f)]
        [TestCase(60f, 3.06f)]
        [TestCase(75f, 3.95f)]
        [TestCase(90f, 4.80f)]
        [TestCase(105f, 5.65f)]
        [TestCase(120f, 6.50f)]
        public void LocomotionMatchesNormativeTable(float rpm, float expected)
        {
            Assert.That(CrankLocomotion.SpeedAtRpm(rpm), Is.EqualTo(expected).Within(0.05f));
            Assert.That(PlayerController.LocomotionSpeed(rpm), Is.EqualTo(expected).Within(0.05f));
        }

        [TestCase(0, 0, false, 0f, 0f)]
        [TestCase(0, 1, false, 0f, 3.65f)]
        [TestCase(0, 1, true, 0f, 5.95f)]
        [TestCase(1, 0, false, 3.1025f, 0f)]
        [TestCase(-1, 0, true, -3.1025f, 0f)] // no running sideways
        [TestCase(0, -1, true, 0f, -2.555f)] // or backwards
        public void KeysMoveRelativeToWhereThePlayerFaces(int x, int y, bool run, float right, float forward)
        {
            var v = PlayerController.KeyVelocity(new Vector2(x, y), run);
            Assert.That(v.x, Is.EqualTo(right).Within(0.001f));
            Assert.That(v.y, Is.EqualTo(forward).Within(0.001f));
        }

        [Test]
        public void WalkingDiagonallyIsNotFaster()
            => Assert.That(PlayerController.KeyVelocity(new Vector2(1, 1), false).magnitude, Is.EqualTo(PlayerController.WalkSpeed).Within(0.001f));

        [TestCase(0, 0, DodgeDirection.Back)]
        [TestCase(0, -1, DodgeDirection.Back)]
        [TestCase(0, 1, DodgeDirection.Forward)]
        [TestCase(1, 1, DodgeDirection.Forward)]
        [TestCase(-1, 0, DodgeDirection.Left)]
        [TestCase(1, 0, DodgeDirection.Right)]
        public void DashFollowsTheMovementKeys(int x, int y, DodgeDirection expected)
            => Assert.AreEqual(expected, PlayerController.DashFor(new Vector2(x, y)));

        [Test]
        public void MouseTurnScalesWithSpeedAndHasALimit()
        {
            Assert.That(LHAN.Core.MouseLook.Degrees(new Vector2(100f, 0f), 1f).x, Is.EqualTo(10f).Within(0.001f));
            Assert.That(LHAN.Core.MouseLook.Degrees(new Vector2(100f, 0f), 2.4f).x, Is.EqualTo(24f).Within(0.001f));
            Assert.That(LHAN.Core.MouseLook.Degrees(new Vector2(99999f, 0f), 1f).x, Is.EqualTo(LHAN.Core.MouseLook.MostPerFrame).Within(0.001f));
        }

        [Test]
        public void SteeringAt15DegreesMatches140DegreesPerSecondAtHalfPower()
        {
            Assert.That(PlayerController.SteeringTurnRate(15f), Is.EqualTo(49.497f).Within(0.2f));
        }
    }
}
