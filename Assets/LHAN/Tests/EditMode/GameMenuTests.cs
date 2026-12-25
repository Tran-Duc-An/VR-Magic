using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LHAN.Combat;
using LHAN.UI;
using NUnit.Framework;
using UnityEditor;

namespace LHAN.Tests
{
    public sealed class GameMenuTests
    {
        private static MenuModel Model(System.Action run = null) => new MenuModel(new[]
        {
            GameMenuItem.Menu("Game", GameMenuItem.Command("Grey", () => { }, "", () => false), GameMenuItem.Line(), GameMenuItem.Command("Pause", run ?? (() => { }))),
            GameMenuItem.Menu("Window", GameMenuItem.Command("Skins", () => { }), GameMenuItem.Menu("Debug", GameMenuItem.Command("Keys", run ?? (() => { }))))
        });

        [Test]
        public void ArrowsSkipGreyRowsAndSeparators()
        {
            var m = Model();
            m.OpenMenu(0);
            m.Vertical(1);
            Assert.AreEqual("Pause", m.Current.Text);
            m.Vertical(1);
            Assert.AreEqual("Pause", m.Current.Text);
            m.Point(0);
            Assert.IsNull(m.Choose(), "a grey row cannot be chosen");
        }

        [Test]
        public void RightEntersTheSubmenuAndLeftLeavesIt()
        {
            int ran = 0;
            var m = Model(() => ran++);
            m.OpenMenu(1);
            m.Vertical(-1);
            Assert.AreEqual("Debug", m.Current.Text, "Up starts at the bottom");
            m.Horizontal(1);
            m.Choose().Run();
            Assert.AreEqual(1, ran);
            m.Horizontal(-1);
            Assert.IsFalse(m.SubOpen);
            Assert.AreEqual(1, m.Open, "still in the same menu");
            m.Horizontal(-1);
            Assert.AreEqual(0, m.Open);
        }

        [Test]
        public void MenusFollowMacRules()
        {
            var menus = GameMenus.Build(null);
            CollectionAssert.AreEqual(new[] { "Relic Run", "Game", "View", "Window", "Help" }, menus.Select(m => m.Text));
            var window = menus[3].Children;
            Assert.IsTrue(window.Any(i => i.Label == "Domestic Skins"));
            Assert.IsTrue(window.Single(i => i.Label == "Debug").Children.Any(i => i.Label == "View Keyboard Control"));
        }

        [Test]
        public void EveryKeyTheGameReadsIsExplained()
        {
            var read = new HashSet<string>();
            foreach (var file in new[] { "Scripts/Tracking/KeyboardMouseSource.cs", "Scripts/Player/PlayerDefense.cs", "Scripts/UI/Menu/GameMenuBar.cs", "Scripts/UI/HudController.cs" })
                foreach (Match m in Regex.Matches(File.ReadAllText("Assets/LHAN/" + file), @"\.(\w+)Key\b"))
                    read.Add(m.Groups[1].Value.ToLowerInvariant());
            var explained = new HashSet<string>(KeyGuide.Keys.Keys.Select(k => k.ToString().ToLowerInvariant())) { "numpadenter" };
            CollectionAssert.IsEmpty(read.Except(explained));
            var drawn = KeyGuide.Rows.SelectMany(r => r).Select(k => k.key).ToList();
            CollectionAssert.IsEmpty(KeyGuide.Keys.Keys.Except(drawn), "every explained key is on the drawn keyboard");
            CollectionAssert.AllItemsAreUnique(drawn);
            foreach (var row in KeyGuide.Rows) Assert.AreEqual(15f, row.Sum(k => k.width), 0.01f, row[0].cap);
        }

        [Test]
        public void DomesticSkinsAreTheTwentyFiveVietnameseFighters()
        {
            var all = AssetDatabase.FindAssets("t:SkinDef", new[] { "Assets/LHAN/ScriptableObjects" })
                .Select(g => AssetDatabase.LoadAssetAtPath<SkinDef>(AssetDatabase.GUIDToAssetPath(g)));
            var list = DomesticSkinsWindow.Domestic(all);
            CollectionAssert.AreEqual(new[] { "v_dinh", "v_ly", "v_ly_ungchau", "v_ly_scale", "v_tran", "v_tran_tiger", "v_tran_archer", "v_tran_shield", "v_tran_polearm", "v_tran_oarsman", "v_le_commander", "v_giaochi", "v_letrunghung", "v_le_guard", "v_le_armour", "v_le_tomb", "v_le_mace", "v_trinh_spear", "v_trinh_musket", "v_trinh", "v_trinh_lord", "v_nguyen", "v_ng_musket", "v_ng_officer", "v_bau" }, list.Select(s => s.id));
            Assert.IsTrue(list.All(s => s.modelPrefab != null));
        }

        [Test]
        public void TrackingViewsAreInTheMenusWithTheirOwnKeys()
        {
            var host = new UnityEngine.GameObject("Bar test");
            try
            {
                var types = new[] { typeof(KeyboardWindow), typeof(DomesticSkinsWindow), typeof(WebcamWindow), typeof(CrankWindow), typeof(HandPoseWindow), typeof(HeadPoseWindow), typeof(EyePoseWindow) };
                var keys = types.Select(t => ((GameWindow)host.AddComponent(t)).Shortcut).ToList();
                CollectionAssert.AllItemsAreUnique(keys);
                CollectionAssert.IsSubsetOf(keys, KeyGuide.Keys.Keys.ToList());
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
            string menus = File.ReadAllText("Assets/LHAN/Scripts/UI/Menu/GameMenus.cs");
            foreach (var name in new[] { "Webcam", "Crank Control", "Hand Pose", "Head Pose", "Eye Pose" }) StringAssert.Contains("\"" + name + "\"", menus);
        }

        [Test]
        public void ALargeWebcamPictureStillArrives()
        {
            var bytes = LHAN.Tracking.BridgeProtocol.Build(new LHAN.Tracking.BridgePreviewPacket { Sequence = 7, Jpeg = new byte[45000] });
            Assert.IsTrue(LHAN.Tracking.BridgeProtocol.TryParsePreview(bytes, bytes.Length, out var packet));
            Assert.AreEqual(45000, packet.Jpeg.Length);
        }
    }
}
