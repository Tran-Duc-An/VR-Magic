using System.Collections.Generic;
using LHAN.UI;
using NUnit.Framework;
using UnityEngine;

namespace LHAN.Tests
{
    /// <summary>Keyboard use of the menus, first found broken on the "Arm Yourself" screen.</summary>
    public sealed class UiNavigatorTests
    {
        private GameObject host;
        private UiPoseNavigator navigator;

        [SetUp] public void SetUp() { host = new GameObject("Navigator"); navigator = host.AddComponent<UiPoseNavigator>(); }
        [TearDown] public void TearDown() => Object.DestroyImmediate(host);

        [Test]
        public void QuickPressesAllCount()
        {
            navigator.Configure(4, UiSelectionAxis.StepRows, 0);
            navigator.MoveByKey(1);
            navigator.MoveByKey(1);
            Assert.AreEqual(2, navigator.SelectedIndex);
        }

        [Test]
        public void KeysGoOnFromAClickedRow()
        {
            navigator.Configure(4, UiSelectionAxis.StepRows, 0);
            navigator.SetSelection(2);
            navigator.MoveByKey(-1);
            Assert.AreEqual(1, navigator.SelectedIndex);
        }

        [Test]
        public void EnterOnAStepRowGoesOnInsteadOfChangingIt()
        {
            var seen = new List<string>();
            navigator.Confirmed += () => seen.Add("confirmed");
            navigator.Continued += () => seen.Add("continued");
            navigator.Configure(4, UiSelectionAxis.StepRows, 1);
            navigator.ConfirmByKey();
            navigator.Configure(3, UiSelectionAxis.Horizontal, 1);
            navigator.ConfirmByKey();
            CollectionAssert.AreEqual(new[] { "continued", "confirmed" }, seen);
        }

        [Test]
        public void SmallTrackingMovementLeavesTheKeysInCharge()
        {
            navigator.Configure(4, UiSelectionAxis.StepRows, 0);
            navigator.StepByKey(1);
            navigator.FeedPose(0f, 0f, new Vector2(0.5f, 0.5f), false, false);
            navigator.FeedPose(3f, -4f, new Vector2(0.53f, 0.52f), false, false);
            Assert.IsTrue(navigator.KeysLead);
            navigator.FeedPose(3f, -4f, new Vector2(0.5f, 0.75f), false, false);
            Assert.IsFalse(navigator.KeysLead, "a clear hand move takes over");
        }
    }
}
