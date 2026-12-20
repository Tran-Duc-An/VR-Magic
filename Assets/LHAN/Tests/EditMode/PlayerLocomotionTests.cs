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

        [Test]
        public void SteeringAt15DegreesMatches140DegreesPerSecondAtHalfPower()
        {
            Assert.That(PlayerController.SteeringTurnRate(15f), Is.EqualTo(49.497f).Within(0.2f));
        }
    }
}
