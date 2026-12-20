using NUnit.Framework;
using LHAN.Core;
using LHAN.UI;
using System.Reflection;

namespace LHAN.Tests
{
    public sealed class CoreGoldenTests
    {
        [Test]
        public void RngDeriveSeedOneFloorOneLayoutMatchesGolden()
        {
            Assert.That(Rng.Derive(1, 1, RngStream.Layout), Is.EqualTo(274627525));
        }

        [Test]
        public void StringsContainDocumentedPublicIds()
        {
            var type = typeof(Strings);
            var names = new[]
            {
                "HubTitle", "HubSubtitle", "HubPrompt", "HubCalibrate", "HubCalibrated",
                "HubNoCrank", "HubNoCamera", "HubBestRun", "HubWins", "PauseTitle",
                "PauseResume", "PauseRecalibrate", "PauseRestart", "PauseQuit",
                "AutoPauseNoFace", "TrackingLostHand", "BuffTitle", "BuffHint",
                "PortalPrompt", "ChestPrompt", "PickupPrompt", "ShopPrompt", "ShopBroke",
                "RoomCleared", "DoorsLocked", "FloorLabel", "LowEnergy", "SkillReady",
                "FloorName1", "FloorName2", "FloorName3", "BossA_Name", "BossA_Quip",
                "BossB_Name", "BossB_Quip", "VictoryTitle", "DeathTitle", "RestartPrompt"
            };
            foreach (var name in names)
                Assert.That(type.GetField(name, BindingFlags.Public | BindingFlags.Static), Is.Not.Null, name);
        }
    }
}
