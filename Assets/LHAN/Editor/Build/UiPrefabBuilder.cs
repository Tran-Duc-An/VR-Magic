using System;
using System.IO;
using LHAN.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LHAN.EditorTools
{
    public static class UiPrefabBuilder
    {
        private const string Folder = "Assets/LHAN/Prefabs/UI";
        private const string RootPath = Folder + "/RelicRun_UI.prefab";
        private const string FontPath = "Assets/LHAN/Imported/Resources/LHAN/Fonts/LHAN_Pixel SDF.asset";
        private const string BuiltInFontPath =
            "Assets/Text Mesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string SpriteFolder = "Assets/LHAN/Imported/Resources/LHAN/Sprites";
        private const string SproutFolder = "Assets/LHAN/Legacy/Resources/SproutUI";

        [MenuItem("LHAN/Build/Build UI Prefabs and Attach to Scene")]
        public static void BuildAndAttachToCurrentScene()
        {
            EnsureFolder(Folder);
            EnsureFolder("Assets/LHAN/Imported/Resources/LHAN/Fonts");
            EnsureFolder(SpriteFolder);
            EnsurePixelFont();
            EnsureSproutSprites();
            var root = BuildUiRoot();
            SaveStandalonePanelPrefabs(root.transform);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, RootPath);
            UnityEngine.Object.DestroyImmediate(root);
            if (prefab == null)
            {
                Debug.LogError("[LHAN] Could not save the Relic Run UI prefab.");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            var previous = GameObject.Find("RelicRunUI");
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous);
            var oldUi = GameObject.Find("UI");
            if (oldUi != null) UnityEngine.Object.DestroyImmediate(oldUi);
            PrefabUtility.InstantiatePrefab(prefab, scene);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[LHAN] Built Sprout UI prefabs and attached a Canvas/HUD instance.");
        }

        private static GameObject BuildUiRoot()
        {
            var root = new GameObject("RelicRunUI", typeof(RectTransform), typeof(HudController));
            var hud = UiFactory.CanvasLayer(root.transform, "HUD", 0);
            var world = UiFactory.CanvasLayer(root.transform, "WorldOverlay", 1);
            var screens = UiFactory.CanvasLayer(root.transform, "Screens", 10);
            var toasts = UiFactory.CanvasLayer(root.transform, "Toasts", 20);
            UiFactory.CanvasLayer(root.transform, "Fader", 100);
            AddEventSystem(root.transform);
            BuildHud(hud.transform);
            BuildWorldOverlay(world.transform);
            BuildScreens(screens.transform);
            toasts.AddComponent<Toasts>();
            var toast = UiFactory.Image(toasts.transform, "Toast", new Vector2(620f, 64f),
                Vector2.zero, "dialog_medium", UiTheme.Panel, true, true).gameObject;
            UiFactory.Text(toast.transform, "Message", Strings.RoomCleared,
                new Vector2(576f, 52f), Vector2.zero, UiTheme.BodySize,
                UiTheme.Ink, TextAlignmentOptions.Center, true);
            toast.SetActive(false);
            var bossCard = UiFactory.Image(toasts.transform, "BossTitleCard", new Vector2(760f, 200f),
                new Vector2(0f, 260f), "dialog_big", UiTheme.Dark, true, true).gameObject;
            UiFactory.Text(bossCard.transform, "Name", Strings.BossA_Name, new Vector2(680f, 72f),
                new Vector2(0f, 42f), 48, UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Text(bossCard.transform, "Quip", Strings.BossA_Quip, new Vector2(680f, 52f),
                new Vector2(0f, -38f), 28, Color.white, TextAlignmentOptions.Center, true);
            bossCard.SetActive(false);
            var helpOverlay = UiFactory.Image(toasts.transform, "HelpOverlay", new Vector2(1000f, 380f),
                new Vector2(0f, -160f), "dialog_big", UiTheme.Dark, true, true).gameObject;
            UiFactory.Text(helpOverlay.transform, "Title", Strings.HelpTitle, new Vector2(920f, 50f),
                new Vector2(0f, 130f), 42, UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Text(helpOverlay.transform, "Body", Strings.InputHelp, new Vector2(920f, 240f),
                Vector2.zero, 28, Color.white, TextAlignmentOptions.Center, true);
            helpOverlay.SetActive(false);
            var controller = root.GetComponent<HudController>();
            controller.PixelFont = UiTheme.Font;
            return root;
        }

        private static void BuildHud(Transform hud)
        {
            var vitals = Panel(hud, "HUD_Vitals", new Vector2(456f, 168f),
                new Vector2(24f, 24f), "dialog_big", typeof(HudVitals));
            UiFactory.Text(vitals, "Hearts", "♥♥♥♥♥♥", new Vector2(400f, 54f),
                new Vector2(24f, 12f), 42, UiTheme.Hp);
            UiFactory.Text(vitals, "HPText", "HP  6/6", new Vector2(186f, 36f),
                new Vector2(24f, 80f), 28);
            UiFactory.Text(vitals, "ArmorText", "ARMOR  4/4", new Vector2(170f, 36f),
                new Vector2(24f, 122f), 28, UiTheme.Armor);
            UiFactory.Text(vitals, "EnergyText", "ENERGY  180/180", new Vector2(226f, 36f),
                new Vector2(206f, 122f), 28, UiTheme.Energy);
            AddBar(vitals, "HP", new Vector2(408f, 14f), new Vector2(24f, 68f), UiTheme.Hp);
            AddBar(vitals, "Armor", new Vector2(150f, 12f), new Vector2(24f, 112f), UiTheme.Armor);
            AddBar(vitals, "Energy", new Vector2(210f, 12f), new Vector2(206f, 112f), UiTheme.Energy);

            var gold = Panel(hud, "HUD_Gold", new Vector2(176f, 56f),
                new Vector2(24f, 200f), "dialog_small", null);
            UiFactory.Text(gold, "Coin", "$", new Vector2(44f, 48f), new Vector2(20f, 4f),
                42, UiTheme.Gold, TextAlignmentOptions.Center);
            UiFactory.Text(gold, "Amount", "0", new Vector2(96f, 48f), new Vector2(64f, 4f),
                42, UiTheme.Gold, TextAlignmentOptions.Left);

            var floor = Panel(hud, "HUD_FloorLabel", new Vector2(560f, 72f),
                new Vector2(680f, 24f), "dialog_medium", null);
            UiFactory.Text(floor, "Label", string.Format(Strings.FloorLabel, 1, 1, Strings.FloorName1),
                new Vector2(520f, 60f), new Vector2(20f, 4f), 32, UiTheme.Ink,
                TextAlignmentOptions.Center);

            var minimap = Panel(hud, "HUD_Minimap", new Vector2(312f, 312f),
                new Vector2(1584f, 24f), "dialog_big", typeof(Minimap));
            var content = UiFactory.Rect(minimap, "MapContents", new Vector2(280f, 280f),
                Vector2.zero, true);
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
            UiFactory.Text(minimap, "MapTitle", Strings.MapTitle, new Vector2(280f, 28f),
                new Vector2(16f, 22f), 22, UiTheme.Ink, TextAlignmentOptions.Center);

            var crank = Panel(hud, "HUD_CrankGauge", new Vector2(312f, 184f),
                new Vector2(24f, 872f), "dialog_big", typeof(CrankGauge));
            UiFactory.Text(crank, "GaugeTitle", Strings.CrankTitle, new Vector2(260f, 30f),
                new Vector2(24f, 12f), 22, UiTheme.Ink, TextAlignmentOptions.Center);
            UiFactory.Image(crank, "SprintArc", new Vector2(168f, 168f), new Vector2(72f, 48f),
                color: new Color(0.38f, 0.72f, 0.43f, 0.65f), centered: true);
            var needle = UiFactory.Image(crank, "Needle", new Vector2(5f, 74f),
                new Vector2(0f, -6f), color: UiTheme.Ember, centered: true);
            needle.rectTransform.pivot = new Vector2(0.5f, 0.08f);
            UiFactory.Image(crank, "NeedleHub", new Vector2(18f, 18f), new Vector2(0f, -6f),
                color: UiTheme.Ink, centered: true);
            UiFactory.Text(crank, "Readout", "0 RPM · 0.0 m/s", new Vector2(276f, 36f),
                new Vector2(18f, 126f), 24, UiTheme.Ink, TextAlignmentOptions.Center);
            UiFactory.Text(crank, "Dodge", "DODGE  ● ●", new Vector2(276f, 28f),
                new Vector2(18f, 154f), 20, UiTheme.Ink, TextAlignmentOptions.Center);

            var hand = Panel(hud, "HUD_HandChip", new Vector2(360f, 96f),
                new Vector2(780f, 960f), "dialog_medium", typeof(HandPoseChip));
            UiFactory.Text(hand, "Pose", Strings.HandFist, new Vector2(132f, 40f),
                new Vector2(18f, 26f), UiTheme.BodySize, UiTheme.Ink, TextAlignmentOptions.Center);
            UiFactory.Text(hand, "Hand", Strings.HandRight, new Vector2(28f, 36f),
                new Vector2(322f, 24f), 24, UiTheme.Ink, TextAlignmentOptions.Center);
            UiFactory.Image(hand, "TrackingDot", new Vector2(14f, 14f), new Vector2(300f, 36f),
                color: new Color32(0x34, 0xC7, 0x59, 0xFF));
            var skeleton = UiFactory.Rect(hand, "Skeleton", new Vector2(72f, 72f),
                new Vector2(176f, 12f));
            for (int i = 0; i < 21; i++)
            {
                var p = HandPoint(i);
                UiFactory.Image(skeleton, "Joint" + i, new Vector2(6f, 6f), p,
                    color: UiTheme.Ember, centered: true);
            }
            var ring = UiFactory.Image(hand, "HoldRing", new Vector2(52f, 52f),
                new Vector2(248f, 22f), color: UiTheme.Ember, centered: true);
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillAmount = 0f;
            ring.gameObject.SetActive(false);

            var loadout = Panel(hud, "HUD_Loadout", new Vector2(392f, 248f),
                new Vector2(1504f, 808f), "dialog_big", typeof(HudLoadout));
            Slot(loadout, "ActiveSlot", new Vector2(156f, 156f), new Vector2(24f, 24f),
                "slot_big_0", Strings.WeaponGlyph, 128);
            UiFactory.Text(loadout, "WeaponName", Strings.ActiveWeapon, new Vector2(152f, 26f),
                new Vector2(26f, 182f), 16, UiTheme.Ink, TextAlignmentOptions.Center);
            UiFactory.Text(loadout, "EnergyCost", "E 2", new Vector2(70f, 24f),
                new Vector2(67f, 206f), 18, UiTheme.Energy, TextAlignmentOptions.Center);
            Slot(loadout, "SecondarySlot", new Vector2(96f, 96f), new Vector2(232f, 24f),
                "slot_0", Strings.SecondaryGlyph, 64);
            UiFactory.Text(loadout, "SecondaryHint", Strings.SwapHint, new Vector2(176f, 24f),
                new Vector2(192f, 124f), 18, UiTheme.Muted, TextAlignmentOptions.Center);
            Slot(loadout, "SpellSlot", new Vector2(56f, 56f), new Vector2(192f, 152f),
                "slot_0", Strings.SpellGlyph, 25);
            Slot(loadout, "PotionSlot", new Vector2(56f, 56f), new Vector2(252f, 152f),
                "slot_0", Strings.PotionGlyph, 25);
            Slot(loadout, "SkillSlot", new Vector2(56f, 56f), new Vector2(312f, 152f),
                "slot_0", Strings.RallyGlyph, 25);
            var spellRing = UiFactory.Image(loadout, "SpellCooldown", new Vector2(60f, 60f),
                new Vector2(190f, 150f), color: new Color(0.04f, 0.52f, 1f, 0.45f));
            spellRing.type = Image.Type.Filled;
            spellRing.fillMethod = Image.FillMethod.Radial360;
            var skillRing = UiFactory.Image(loadout, "SkillCooldown", new Vector2(60f, 60f),
                new Vector2(310f, 150f), color: new Color(1f, 0.58f, 0f, 0.45f));
            skillRing.type = Image.Type.Filled;
            skillRing.fillMethod = Image.FillMethod.Radial360;
            UiFactory.Text(loadout, "PotionCount", "1", new Vector2(24f, 22f),
                new Vector2(288f, 190f), 18, UiTheme.Ink, TextAlignmentOptions.Center);
            UiFactory.Text(loadout, "SkillCaption", "RALLY · HORNS", new Vector2(176f, 22f),
                new Vector2(192f, 210f), 16, UiTheme.Ink, TextAlignmentOptions.Center);

            var boss = Panel(hud, "HUD_BossBar", new Vector2(900f, 48f),
                new Vector2(510f, 108f), "bar_frame_alt", typeof(BossBar));
            UiFactory.Text(boss, "BossName", Strings.BossSirRattlebones, new Vector2(560f, 36f),
                new Vector2(170f, -42f), UiTheme.BodySize, UiTheme.Ink, TextAlignmentOptions.Center);
            var bar = UiFactory.Image(boss, "Bar", new Vector2(820f, 24f),
                new Vector2(40f, 12f), color: UiTheme.Hp);
            var fill = UiFactory.Image(bar.transform, "Fill", new Vector2(820f, 24f),
                Vector2.zero, color: UiTheme.Hp);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            UiFactory.Image(boss, "PhaseOne", new Vector2(10f, 32f), new Vector2(536f, 8f),
                color: Color.white);
            UiFactory.Image(boss, "PhaseTwo", new Vector2(10f, 32f), new Vector2(740f, 8f),
                color: Color.white);
            UiFactory.Text(boss, "PhaseLabel", "PHASE 1", new Vector2(112f, 28f),
                new Vector2(780f, 8f), 18, UiTheme.Ink, TextAlignmentOptions.Center);
        }

        private static Vector2 HandPoint(int index)
        {
            if (index == 0) return new Vector2(34f, 7f);
            int finger = (index - 1) / 4;
            int joint = (index - 1) % 4;
            float[] x = { 12f, 26f, 39f, 52f, 65f };
            float[] tipY = { 46f, 60f, 66f, 61f, 49f };
            float y = Mathf.Lerp(14f, tipY[finger], (joint + 1) / 4f);
            return new Vector2(x[finger], y);
        }

        private static Transform Panel(Transform parent, string name, Vector2 size,
            Vector2 position, string sprite, Type component)
        {
            var image = UiFactory.Image(parent, name, size, position, sprite, UiTheme.Panel, false, true);
            if (component != null) image.gameObject.AddComponent(component);
            return image.transform;
        }

        private static void AddBar(Transform parent, string name, Vector2 size, Vector2 position, Color color)
        {
            var back = UiFactory.Image(parent, name + "Bar", size, position,
                "bar_frame", new Color(0.18f, 0.13f, 0.12f, 1f), false, true);
            var fill = UiFactory.Image(back.transform, name + "Fill", size - new Vector2(8f, 4f),
                new Vector2(4f, -2f), color: color);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;
        }

        private static void Slot(Transform parent, string name, Vector2 size, Vector2 pos,
            string sprite, string icon, int iconSize)
        {
            var slot = UiFactory.Image(parent, name, size, pos, sprite, UiTheme.Panel, false, true);
            UiFactory.Text(slot.transform, "Icon", icon, new Vector2(iconSize, iconSize),
                Vector2.zero, 28, UiTheme.Ink, TextAlignmentOptions.Center, true);
        }

        private static void BuildWorldOverlay(Transform world)
        {
            var reticle = new GameObject("WorldReticle", typeof(RectTransform), typeof(WorldReticle));
            reticle.transform.SetParent(world, false);
            var reticleRect = reticle.GetComponent<RectTransform>();
            reticleRect.anchorMin = reticleRect.anchorMax = new Vector2(0.5f, 0.5f);
            reticleRect.pivot = new Vector2(0.5f, 0.5f);
            reticleRect.sizeDelta = new Vector2(64f, 64f);
            UiFactory.Image(reticle.transform, "Ring", new Vector2(48f, 48f), Vector2.zero,
                color: new Color(1f, 1f, 1f, 0.8f), centered: true);

            var prompt = Panel(world, "WorldPrompt", new Vector2(420f, 80f),
                Vector2.zero, "dialog_medium", typeof(Prompt));
            var promptRect = prompt.GetComponent<RectTransform>();
            promptRect.anchorMin = promptRect.anchorMax = new Vector2(0.5f, 0.5f);
            promptRect.pivot = new Vector2(0.5f, 0.5f);
            UiFactory.Text(prompt, "Label", Strings.PortalPrompt, new Vector2(360f, 60f),
                Vector2.zero, UiTheme.BodySize, UiTheme.Ink, TextAlignmentOptions.Center, true);
            var ring = UiFactory.Image(prompt, "HoldRing", new Vector2(44f, 44f),
                new Vector2(180f, 0f), color: UiTheme.Ember, centered: true);
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            var damage = new GameObject("DamageNumbers", typeof(RectTransform), typeof(DamageNumbers));
            damage.transform.SetParent(world, false);
            var damageRect = damage.GetComponent<RectTransform>();
            damageRect.anchorMin = Vector2.zero;
            damageRect.anchorMax = Vector2.one;
            damageRect.offsetMin = damageRect.offsetMax = Vector2.zero;
        }

        private static void BuildScreens(Transform screens)
        {
            var navigatorObject = new GameObject("UiPoseNavigator", typeof(RectTransform), typeof(UiPoseNavigator));
            navigatorObject.transform.SetParent(screens, false);

            var hub = ScreenPanel(screens, "HubScreen", typeof(HubScreen));
            UiFactory.Text(hub, "Title", Strings.HubTitle, new Vector2(900f, 130f),
                new Vector2(0f, 90f), UiTheme.HeroSize, UiTheme.Ink, TextAlignmentOptions.Center, true);
            UiFactory.Text(hub, "Subtitle", Strings.HubSubtitle, new Vector2(760f, 64f),
                new Vector2(0f, 205f), UiTheme.NumberSize, UiTheme.Ink, TextAlignmentOptions.Center, true);
            var status = UiFactory.Image(hub, "StatusCard", new Vector2(720f, 200f),
                new Vector2(0f, -84f), "dialog_big", UiTheme.Panel, true, true);
            UiFactory.Text(status.transform, "Calibration", Strings.HubCalibrate,
                new Vector2(660f, 42f), new Vector2(0f, -22f), UiTheme.BodySize,
                UiTheme.Ink, TextAlignmentOptions.Center, true);
            UiFactory.Text(status.transform, "Tracking", Strings.CameraOk + " · " + Strings.CrankOk,
                new Vector2(660f, 42f), new Vector2(0f, -68f), UiTheme.BodySize,
                new Color32(0x24, 0x8A, 0x3D, 0xFF), TextAlignmentOptions.Center, true);
            UiFactory.Text(status.transform, "Prompt", Strings.HubPrompt,
                new Vector2(660f, 42f), new Vector2(0f, -118f), UiTheme.BodySize,
                UiTheme.Ink, TextAlignmentOptions.Center, true);
            UiFactory.Text(hub, "BestRun", string.Format(Strings.HubBestRun, "--:--"),
                new Vector2(260f, 48f), new Vector2(1640f, 28f), UiTheme.BodySize,
                UiTheme.Gold, TextAlignmentOptions.Center);
            UiFactory.Text(hub, "Wins", string.Format(Strings.HubWins, 0),
                new Vector2(260f, 48f), new Vector2(1640f, 80f), UiTheme.BodySize,
                UiTheme.Gold, TextAlignmentOptions.Center);
            var startButton = UiFactory.Button(hub, "StartButton", Strings.HubPrompt, new Vector2(460f, 100f),
                new Vector2(0f, -224f), UiTheme.BodySize);
            var hubRing = UiFactory.Image(startButton.transform, "HoldRing", new Vector2(48f, 48f),
                new Vector2(-186f, 0f), color: new Color(1f, 0.58f, 0f, 0.5f), centered: true);
            hubRing.type = Image.Type.Filled;
            hubRing.fillMethod = Image.FillMethod.Radial360;
            hubRing.fillAmount = 0f;

            var boon = ScreenPanel(screens, "BoonChoiceScreen", typeof(BoonChoiceScreen));
            UiFactory.Text(boon, "Title", Strings.BuffTitle, new Vector2(760f, 72f),
                new Vector2(0f, 132f), UiTheme.TitleSize, UiTheme.Ink, TextAlignmentOptions.Center, true);
            var labels = new[] { Strings.BoonThickBones, Strings.BoonSparkStep, Strings.BoonBigSword };
            var details = new[] { Strings.BoonHpEffect, Strings.BoonDodgeEffect, Strings.BoonDamageEffect };
            var flavor = new[] { Strings.BoonBonesFlavor, Strings.BoonSparkFlavor, Strings.BoonSwordFlavor };
            var x = new[] { -488f, 0f, 488f };
            for (int i = 0; i < 3; i++)
            {
                var card = UiFactory.Image(boon, "Card" + i, new Vector2(440f, 600f),
                    new Vector2(x[i], 32f), "dialog_big", UiTheme.Panel, true, true);
                card.raycastTarget = true;
                var button = card.gameObject.AddComponent<Button>();
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                UiFactory.Image(card.transform, "BoonIcon", new Vector2(128f, 128f),
                    new Vector2(0f, 194f), "icons", new Color(1f, 1f, 1f, 0.5f), true);
                UiFactory.Text(card.transform, "Name", labels[i], new Vector2(380f, 60f),
                    new Vector2(0f, 94f), UiTheme.NumberSize, UiTheme.Ink, TextAlignmentOptions.Center, true);
                UiFactory.Text(card.transform, "Rarity", i == 2 ? Strings.BoonRare : Strings.BoonCommon,
                    new Vector2(340f, 40f), new Vector2(0f, 42f), UiTheme.BodySize,
                    UiTheme.Muted, TextAlignmentOptions.Center, true);
                UiFactory.Text(card.transform, "Effect", details[i], new Vector2(360f, 116f),
                    new Vector2(0f, -40f), UiTheme.BodySize, UiTheme.Ink, TextAlignmentOptions.Center, true);
                UiFactory.Text(card.transform, "Flavor", flavor[i], new Vector2(360f, 72f),
                    new Vector2(0f, -176f), UiTheme.BodySize, UiTheme.Muted, TextAlignmentOptions.Center, true);
                var holdRing = UiFactory.Image(card.transform, "HoldRing", new Vector2(52f, 52f),
                    new Vector2(0f, -254f), color: new Color(1f, 0.58f, 0f, 0.5f), centered: true);
                holdRing.type = Image.Type.Filled;
                holdRing.fillMethod = Image.FillMethod.Radial360;
                holdRing.fillAmount = 0f;
                button.targetGraphic = card;
            }
            UiFactory.Text(boon, "Hint", Strings.BuffHint, new Vector2(1000f, 44f),
                new Vector2(0f, -430f), UiTheme.BodySize, UiTheme.Ink, TextAlignmentOptions.Center, true);
            UiFactory.Button(boon, "Confirm", Strings.Confirm, new Vector2(300f, 72f),
                new Vector2(0f, -500f), UiTheme.BodySize);

            var pause = ScreenPanel(screens, "PauseMenu", typeof(PauseMenu));
            UiFactory.Text(pause, "Title", Strings.PauseTitle, new Vector2(520f, 70f),
                new Vector2(0f, 255f), UiTheme.TitleSize, UiTheme.Ink, TextAlignmentOptions.Center, true);
            var labelsPause = new[] { Strings.PauseResume, Strings.PauseRecalibrate,
                Strings.PauseRestart, Strings.PauseQuit };
            var names = new[] { "Resume", "Recalibrate", "Restart", "BackToHub" };
            for (int i = 0; i < labelsPause.Length; i++)
            {
                var button = UiFactory.Button(pause, names[i], labelsPause[i], new Vector2(480f, 72f),
                    new Vector2(0f, 160f - i * 86f), UiTheme.BodySize);
                var holdRing = UiFactory.Image(button.transform, "HoldRing", new Vector2(44f, 44f),
                    new Vector2(-190f, 0f), color: new Color(1f, 0.58f, 0f, 0.5f), centered: true);
                holdRing.type = Image.Type.Filled;
                holdRing.fillMethod = Image.FillMethod.Radial360;
                holdRing.fillAmount = 0f;
            }
            UiFactory.Text(pause, "Settings", Strings.PauseSettings,
                new Vector2(520f, 40f), new Vector2(0f, -212f), 20, UiTheme.Ink,
                TextAlignmentOptions.Center, true);
            UiFactory.Text(pause, "Help", string.Format(Strings.PauseHelp, 0),
                new Vector2(520f, 40f), new Vector2(0f, -258f), 18, UiTheme.Muted,
                TextAlignmentOptions.Center, true);
            var confirm = UiFactory.Image(pause, "RestartConfirm", new Vector2(520f, 220f),
                Vector2.zero, "dialog_big", UiTheme.Panel, true, true);
            UiFactory.Text(confirm.transform, "Question", Strings.RestartConfirmTitle,
                new Vector2(460f, 70f), new Vector2(0f, 42f), UiTheme.BodySize,
                UiTheme.Ink, TextAlignmentOptions.Center, true);
            UiFactory.Button(confirm.transform, "Confirm", Strings.Confirm, new Vector2(200f, 64f),
                new Vector2(-120f, -55f), UiTheme.BodySize);
            UiFactory.Button(confirm.transform, "Cancel", Strings.Cancel, new Vector2(200f, 64f),
                new Vector2(120f, -55f), UiTheme.BodySize);

            var end = ScreenPanel(screens, "RunEndScreen", typeof(RunEndScreen));
            ((RectTransform)end.Find("Panel")).sizeDelta = new Vector2(920f, 840f);
            UiFactory.Text(end, "Title", Strings.VictoryTitle, new Vector2(1000f, 112f),
                new Vector2(0f, 190f), UiTheme.HeroSize, UiTheme.Ink, TextAlignmentOptions.Center, true);
            UiFactory.Text(end, "Quip", Strings.VictoryQuips[0], new Vector2(880f, 56f),
                new Vector2(0f, 294f), UiTheme.NumberSize, UiTheme.Ink, TextAlignmentOptions.Center, true);
            var statsPanel = UiFactory.Image(end, "StatsPanel", new Vector2(720f, 320f),
                new Vector2(0f, -34f), "dialog_big", UiTheme.Panel, true, true);
            UiFactory.Text(statsPanel.transform, "Stats",
                $"{Strings.TimeLabel}  0:00\n{Strings.FloorStatLabel}  1\n{Strings.RoomsLabel}  0\n{Strings.KillsLabel}  0\n{Strings.GoldLabel}  0\n{Strings.SeedLabel}  0",
                new Vector2(660f, 290f), Vector2.zero, UiTheme.BodySize, UiTheme.Ink,
                TextAlignmentOptions.Left, true);
            var boonRow = UiFactory.Rect(end, "Boons", new Vector2(320f, 64f),
                new Vector2(0f, -236f), true);
            for (int i = 0; i < 3; i++)
                UiFactory.Text(boonRow, "Boon" + i, Strings.BoonIconFallback,
                    new Vector2(64f, 64f), new Vector2((i - 1) * 80f, 0f),
                    UiTheme.NumberSize, UiTheme.Ember, TextAlignmentOptions.Center, true);
            var restart = UiFactory.Button(end, "Restart", Strings.RunItBack, new Vector2(340f, 100f),
                new Vector2(-200f, -350f), UiTheme.BodySize);
            var restartRing = UiFactory.Image(restart.transform, "HoldRing", new Vector2(48f, 48f),
                new Vector2(-130f, 0f), color: new Color(1f, 0.58f, 0f, 0.5f), centered: true);
            restartRing.type = Image.Type.Filled;
            restartRing.fillMethod = Image.FillMethod.Radial360;
            restartRing.fillAmount = 0f;
            UiFactory.Button(end, "Hub", Strings.BackToHub, new Vector2(340f, 100f),
                new Vector2(200f, -350f), UiTheme.BodySize);
            UiFactory.Text(end, "Credit", Strings.VictoryCredit, new Vector2(800f, 40f),
                new Vector2(0f, -510f), UiTheme.BodySize, UiTheme.Muted,
                TextAlignmentOptions.Center, true);

            hub.gameObject.SetActive(false);
            boon.gameObject.SetActive(false);
            pause.gameObject.SetActive(false);
            end.gameObject.SetActive(false);
        }

        private static Transform ScreenPanel(Transform screens, string name, Type component)
        {
            var group = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            group.transform.SetParent(screens, false);
            var rect = group.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var shade = UiFactory.Image(group.transform, "Shade", Vector2.zero, Vector2.zero,
                color: new Color(0f, 0f, 0f, 0.48f));
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            var panel = UiFactory.Image(group.transform, "Panel", new Vector2(760f, 680f),
                Vector2.zero, "dialog_big", UiTheme.Panel, true, true);
            panel.raycastTarget = false;
            if (component != null) group.AddComponent(component);
            return group.transform;
        }

        private static void AddEventSystem(Transform root)
        {
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            eventSystem.transform.SetParent(root, false);
        }

        private static void SaveStandalonePanelPrefabs(Transform root)
        {
            var hud = root.Find("HUD");
            SavePanel(hud, "HUD_Vitals");
            SavePanel(hud, "HUD_Gold");
            SavePanel(hud, "HUD_FloorLabel");
            SavePanel(hud, "HUD_Minimap");
            SavePanel(hud, "HUD_CrankGauge");
            SavePanel(hud, "HUD_HandChip");
            SavePanel(hud, "HUD_Loadout");
            SavePanel(hud, "HUD_BossBar");
            var screens = root.Find("Screens");
            SavePanel(screens, "HubScreen");
            SavePanel(screens, "BoonChoiceScreen");
            SavePanel(screens, "PauseMenu");
            SavePanel(screens, "RunEndScreen");
            SavePanel(root.Find("WorldOverlay"), "WorldReticle", "World_Reticle");
            SavePanel(root.Find("WorldOverlay"), "WorldPrompt", "World_Prompt");
            SavePanel(root.Find("Toasts"), "Toast");
            SavePanel(root.Find("WorldOverlay"), "DamageNumbers", "World_DamageNumber");
        }

        private static void SavePanel(Transform parent, string childName, string prefabName = null)
        {
            if (parent == null) return;
            var item = parent.Find(childName);
            if (item == null) return;
            PrefabUtility.SaveAsPrefabAsset(item.gameObject, Folder + "/" + (prefabName ?? childName) + ".prefab");
        }

        private static void EnsurePixelFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (existing != null && existing.atlasTexture != null)
            {
                UiTheme.SetFont(existing);
                return;
            }
            if (existing != null)
            {
                // Broken font asset without a persisted atlas: rebuild it from the TTF.
                AssetDatabase.DeleteAsset(FontPath);
            }
            var fallback = EnsureFallbackFont();
            var source = AssetDatabase.LoadAssetAtPath<Font>(
                "Assets/LHAN/Legacy/Resources/SproutUI/pixelFont.ttf");
            if (source == null)
            {
                UiTheme.SetFont(fallback);
                Debug.LogWarning("[LHAN] Sprout pixel TTF unavailable; using the LHAN fallback SDF font.");
                return;
            }
            var generated = TMP_FontAsset.CreateFontAsset(source, 56, 4, GlyphRenderMode.RASTER_HINTED,
                512, 512, AtlasPopulationMode.Dynamic, true);
            if (generated == null)
            {
                UiTheme.SetFont(fallback);
                Debug.LogWarning("[LHAN] Could not create the Sprout TMP font asset; using the LHAN fallback.");
                return;
            }
            generated.name = "LHAN_Pixel SDF";
            generated.fallbackFontAssetTable = fallback == null
                ? new System.Collections.Generic.List<TMP_FontAsset>()
                : new System.Collections.Generic.List<TMP_FontAsset> { fallback };
            generated.TryAddCharacters("·…");
            PersistFont(generated, FontPath, FilterMode.Point);
            AssetDatabase.SaveAssets();
            UiTheme.SetFont(generated);
        }

        private static TMP_FontAsset EnsureFallbackFont()
        {
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BuiltInFontPath);
            if (fallback != null) return fallback;

            fallback = TMP_Settings.defaultFontAsset;
            if (fallback == null)
                throw new InvalidOperationException(
                    "[LHAN] TextMesh Pro font resources are unavailable. Import TMP Essential Resources.");
            return fallback;
        }

        private static void PersistFont(TMP_FontAsset font, string path, FilterMode filterMode)
        {
            AssetDatabase.CreateAsset(font, path);
            if (font.material != null) AssetDatabase.AddObjectToAsset(font.material, font);
            if (font.atlasTexture != null)
            {
                font.atlasTexture.filterMode = filterMode;
                AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
            }
        }

        [MenuItem("LHAN/Build/Crop Button Sprites")]
        public static void CropButtonSprites()
        {
            foreach (var key in UiTheme.SpriteKeys)
            {
                string path = SpriteFolder + "/" + key + ".asset";
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null) CropButtonSheet(sprite, path);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// The Sprout art has wide transparent margins (and button_wide is a sheet of eight buttons), so content
        /// landed outside the visible frame. Keep only the painted area, under the same GUID.
        /// </summary>
        private static void CropButtonSheet(Sprite sprite, string path)
        {
            if (sprite.texture == null) return;
            Rect area;
            switch (sprite.texture.name)
            {
                case "button_wide": area = new Rect(11f, 103f, 26f, 19f); break;
                case "dialog_big": area = new Rect(6f, 6f, 168f, 35f); break;
                case "dialog_medium": area = new Rect(6f, 6f, 120f, 35f); break;
                case "dialog_small": area = new Rect(6f, 6f, 104f, 35f); break;
                case "dialog_box": area = new Rect(7f, 9f, 30f, 28f); break;
                default: return;
            }
            if (sprite.rect == area) return;
            var cropped = Sprite.Create(sprite.texture, area, new Vector2(0.5f, 0.5f),
                25f, 0, SpriteMeshType.FullRect, new Vector4(6f, 6f, 6f, 6f));
            cropped.name = sprite.name;
            EditorUtility.CopySerialized(cropped, sprite);
            EditorUtility.SetDirty(sprite);
        }

        private static void EnsureSproutSprites()
        {
            foreach (var key in UiTheme.SpriteKeys)
            {
                string spritePath = SpriteFolder + "/" + key + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                if (existing != null)
                {
                    CropButtonSheet(existing, spritePath);
                    UiTheme.RegisterSprite(key, existing);
                    continue;
                }
                string sourceName = UiTheme.SourceTextureKey(key);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(
                    SproutFolder + "/" + sourceName + ".png");
                if (texture == null) continue;
                var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), 25f, 0, SpriteMeshType.FullRect,
                    new Vector4(8f, 8f, 8f, 8f));
                sprite.name = key;
                AssetDatabase.CreateAsset(sprite, spritePath);
                CropButtonSheet(sprite, spritePath);
                UiTheme.RegisterSprite(key, sprite);
            }
            AssetDatabase.SaveAssets();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
