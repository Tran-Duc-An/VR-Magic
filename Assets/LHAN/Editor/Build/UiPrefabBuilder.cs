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
        [MenuItem("LHAN/Build/Build UI Prefabs and Attach to Scene")]
        public static void BuildAndAttachToCurrentScene()
        {
            EnsureFolder(Folder);
            UiKitImporter.ImportAll();
            var prefab = BuildPrefabs();
            if (prefab == null) return;

            var scene = SceneManager.GetActiveScene();
            var previous = GameObject.Find("RelicRunUI");
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous);
            var oldUi = GameObject.Find("UI");
            if (oldUi != null) UnityEngine.Object.DestroyImmediate(oldUi);
            PrefabUtility.InstantiatePrefab(prefab, scene);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[LHAN] Built the dark-fantasy UI prefabs and attached a Canvas/HUD instance.");
        }

        /// <summary>Rebuilds the UI prefabs only; SceneBuilder places them in the scenes.</summary>
        [MenuItem("LHAN/Build/Build UI Prefabs Only")]
        public static void BuildPrefabsOnly()
        {
            EnsureFolder(Folder);
            UiKitImporter.ImportAll();
            if (BuildPrefabs() != null) AssetDatabase.SaveAssets();
        }

        private static GameObject BuildPrefabs()
        {
            var root = BuildUiRoot();
            SaveStandalonePanelPrefabs(root.transform);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, RootPath);
            UnityEngine.Object.DestroyImmediate(root);
            if (prefab == null) Debug.LogError("[LHAN] Could not save the Relic Run UI prefab.");
            return prefab;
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
                Vector2.zero, "panel_tooltip", UiTheme.Panel, true, true).gameObject;
            UiFactory.Text(toast.transform, "Message", Strings.RoomCleared,
                new Vector2(576f, 52f), Vector2.zero, UiTheme.BodySize,
                UiTheme.Ink, TextAlignmentOptions.Center, true);
            toast.SetActive(false);
            var bossCard = UiFactory.Image(toasts.transform, "BossTitleCard", new Vector2(760f, 200f),
                new Vector2(0f, 260f), "panel_stone_ornate", UiTheme.Panel, true, true).gameObject;
            UiFactory.Text(bossCard.transform, "Name", Strings.BossA_Name, new Vector2(680f, 72f),
                new Vector2(0f, 42f), 48, UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Text(bossCard.transform, "Quip", Strings.BossA_Quip, new Vector2(680f, 52f),
                new Vector2(0f, -38f), 28, Color.white, TextAlignmentOptions.Center, true);
            bossCard.SetActive(false);
            var helpOverlay = UiFactory.Image(toasts.transform, "HelpOverlay", new Vector2(1000f, 380f),
                new Vector2(0f, -160f), "panel_stone_ornate", UiTheme.Panel, true, true).gameObject;
            UiFactory.Text(helpOverlay.transform, "Title", Strings.HelpTitle, new Vector2(920f, 50f),
                new Vector2(0f, 130f), 42, UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Text(helpOverlay.transform, "Body", Strings.InputHelp, new Vector2(920f, 240f),
                Vector2.zero, 28, Color.white, TextAlignmentOptions.Center, true);
            helpOverlay.SetActive(false);
            var controller = root.GetComponent<HudController>();
            controller.BodyFont = UiTheme.Font;
            return root;
        }

        private static void BuildHud(Transform hud)
        {
            // Vitals: round crest, then stacked worn bars (green health over yellow stamina, thin blue energy).
            var vitals = Panel(hud, "HUD_Vitals", new Vector2(520f, 168f), new Vector2(24f, 24f), null, typeof(HudVitals));
            vitals.GetComponent<Image>().enabled = false;
            WornBar(vitals, "HP", "bar_worn_health", new Vector2(376f, 38f), new Vector2(128f, 38f));
            WornBar(vitals, "Stamina", "bar_worn_stamina", new Vector2(362f, 28f), new Vector2(128f, 80f));
            WornBar(vitals, "Energy", "bar_worn_energy", new Vector2(326f, 18f), new Vector2(128f, 112f));
            UiFactory.Image(vitals, "Crest", new Vector2(148f, 148f), new Vector2(0f, 10f), "crest_knight");
            var pips = UiFactory.Rect(vitals, "ArmorPips", new Vector2(260f, 28f), new Vector2(150f, 6f));
            for (int i = 0; i < 8; i++)
                UiFactory.Image(pips, "Pip" + i, new Vector2(26f, 26f), new Vector2(i * 28f, 0f), "pip_shield", UiTheme.Armor);
            UiFactory.Text(vitals, "HPText", "6 / 6", new Vector2(100f, 34f), new Vector2(156f, 39f), 26, Color.white);
            UiFactory.Text(vitals, "ArmorText", string.Empty, new Vector2(110f, 26f), new Vector2(384f, 8f), 20, UiTheme.Armor);
            UiFactory.Text(vitals, "EnergyText", "180", new Vector2(80f, 32f), new Vector2(156f, 132f), 20, UiTheme.Energy);

            var gold = Panel(hud, "HUD_Gold", new Vector2(176f, 56f), new Vector2(24f, 200f), "panel_tooltip", null);
            UiFactory.Image(gold, "Coin", new Vector2(28f, 28f), new Vector2(22f, 14f), "disc", UiTheme.Gold);
            UiFactory.Image(gold, "CoinRim", new Vector2(28f, 28f), new Vector2(22f, 14f), "ring", new Color32(0x9E, 0x7C, 0x40, 0xFF));
            UiFactory.Text(gold, "Amount", "0", new Vector2(100f, 44f), new Vector2(62f, 6f), 32, UiTheme.Gold);

            var floor = Panel(hud, "HUD_FloorLabel", new Vector2(560f, 72f), new Vector2(680f, 24f), "header_ribbon_gold", null);
            UiFactory.Text(floor, "Label", string.Format(Strings.FloorLabel, 1, 1, Strings.FloorName1),
                new Vector2(420f, 44f), new Vector2(70f, 14f), 28, UiTheme.Gold, TextAlignmentOptions.Center)
                .font = UiTheme.TitleFont;

            var minimap = Panel(hud, "HUD_Minimap", new Vector2(312f, 312f), new Vector2(1584f, 24f), null, typeof(Minimap));
            minimap.GetComponent<Image>().enabled = false;
            UiFactory.Image(minimap, "MapBack", new Vector2(284f, 284f), new Vector2(14f, 14f), null, UiTheme.Well);
            var content = UiFactory.Rect(minimap, "MapContents", new Vector2(270f, 270f), Vector2.zero, true);
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
            content.gameObject.AddComponent<RectMask2D>();
            UiFactory.Image(minimap, "MapFrame", new Vector2(312f, 312f), Vector2.zero, "minimap_square_frame");

            var crank = Panel(hud, "HUD_CrankGauge", new Vector2(312f, 184f), new Vector2(24f, 872f), "panel_tooltip", typeof(CrankGauge));
            UiFactory.Text(crank, "GaugeTitle", Strings.CrankTitle, new Vector2(260f, 30f),
                new Vector2(24f, 12f), 22, UiTheme.Gold, TextAlignmentOptions.Center);
            UiFactory.Image(crank, "SprintArc", new Vector2(168f, 168f), new Vector2(72f, 48f), "ring",
                new Color(0.38f, 0.72f, 0.43f, 0.65f), true);
            var needle = UiFactory.Image(crank, "Needle", new Vector2(5f, 74f), new Vector2(0f, -6f), color: UiTheme.Ember, centered: true);
            needle.rectTransform.pivot = new Vector2(0.5f, 0.08f);
            UiFactory.Image(crank, "NeedleHub", new Vector2(18f, 18f), new Vector2(0f, -6f), "disc", UiTheme.Gold, true);
            UiFactory.Text(crank, "Readout", "0 RPM · 0.0 m/s", new Vector2(276f, 36f),
                new Vector2(18f, 126f), 24, UiTheme.Ink, TextAlignmentOptions.Center);
            UiFactory.Text(crank, "Dodge", "DODGE  ● ●", new Vector2(276f, 28f),
                new Vector2(18f, 154f), 20, UiTheme.Ink, TextAlignmentOptions.Center);

            var hand = Panel(hud, "HUD_HandChip", new Vector2(360f, 96f), new Vector2(780f, 960f), "panel_tooltip", typeof(HandPoseChip));
            UiFactory.Text(hand, "Pose", Strings.HandFist, new Vector2(132f, 40f),
                new Vector2(18f, 26f), UiTheme.BodySize, UiTheme.Ink, TextAlignmentOptions.Center);
            UiFactory.Text(hand, "Hand", Strings.HandRight, new Vector2(28f, 36f),
                new Vector2(322f, 24f), 24, UiTheme.Ink, TextAlignmentOptions.Center);
            UiFactory.Image(hand, "TrackingDot", new Vector2(14f, 14f), new Vector2(300f, 36f), "disc",
                new Color32(0x34, 0xC7, 0x59, 0xFF));
            var skeleton = UiFactory.Rect(hand, "Skeleton", new Vector2(72f, 72f), new Vector2(176f, 12f));
            for (int i = 0; i < 21; i++)
                UiFactory.Image(skeleton, "Joint" + i, new Vector2(6f, 6f), HandPoint(i), color: UiTheme.Ember, centered: true);
            HoldRing(hand, new Vector2(248f, 22f), 52f).gameObject.SetActive(false);

            // Soul Knight cluster: one big weapon button in the corner with the smaller ones around it.
            var loadout = Panel(hud, "HUD_Loadout", new Vector2(392f, 248f), new Vector2(1504f, 808f), null, typeof(HudLoadout));
            loadout.GetComponent<Image>().enabled = false;
            RoundSlot(loadout, "ActiveSlot", 156f, new Vector2(236f, 56f), 104f);
            RoundSlot(loadout, "SecondarySlot", 92f, new Vector2(272f, -40f), 58f);
            RoundSlot(loadout, "SpellSlot", 92f, new Vector2(132f, 6f), 54f);
            RoundSlot(loadout, "SkillSlot", 92f, new Vector2(128f, 108f), 54f);
            RoundSlot(loadout, "PotionSlot", 76f, new Vector2(44f, 146f), 46f);
            Cooldown(loadout, "SpellCooldown", 76f, new Vector2(140f, 14f));
            Cooldown(loadout, "SkillCooldown", 76f, new Vector2(136f, 116f));
            UiFactory.Text(loadout, "PotionCount", "1", new Vector2(36f, 28f), new Vector2(92f, 194f), 24, UiTheme.Ink, TextAlignmentOptions.Center);
            UiFactory.Text(loadout, "WeaponName", Strings.ActiveWeapon, new Vector2(240f, 26f), new Vector2(150f, 216f), 20, UiTheme.Gold, TextAlignmentOptions.Right);
            UiFactory.Text(loadout, "EnergyCost", string.Empty, new Vector2(60f, 24f), new Vector2(148f, 74f), 20, UiTheme.Energy, TextAlignmentOptions.Center);
            UiFactory.Text(loadout, "SecondaryHint", Strings.SwapKey, new Vector2(30f, 24f), new Vector2(262f, 30f), 20, UiTheme.Muted, TextAlignmentOptions.Center);
            UiFactory.Text(loadout, "SkillCaption", string.Empty, new Vector2(150f, 24f), new Vector2(0f, 222f), 18, UiTheme.Muted, TextAlignmentOptions.Left);

            var boss = Panel(hud, "HUD_BossBar", new Vector2(800f, 48f), new Vector2(560f, 108f), null, typeof(BossBar));
            boss.GetComponent<Image>().enabled = false;
            UiFactory.Text(boss, "BossName", Strings.BossSirRattlebones, new Vector2(700f, 44f),
                new Vector2(50f, -52f), 34, UiTheme.Gold, TextAlignmentOptions.Center).font = UiTheme.TitleFont;
            UiFactory.Image(boss, "Back", new Vector2(640f, 26f), new Vector2(80f, 11f), "bar_worn_back");
            var bar = UiFactory.Rect(boss, "Bar", new Vector2(640f, 26f), new Vector2(80f, 11f));
            Fill(UiFactory.Image(bar, "Fill", new Vector2(640f, 26f), Vector2.zero, "bar_worn_boss"));
            UiFactory.Image(boss, "Frame", new Vector2(800f, 72f), new Vector2(0f, -12f), "boss_bar_frame", sliced: true);
            UiFactory.Image(boss, "PhaseOne", new Vector2(5f, 26f), new Vector2(80f + 640f * 0.6f, 11f), color: Color.white);
            UiFactory.Image(boss, "PhaseTwo", new Vector2(5f, 26f), new Vector2(80f + 640f * 0.25f, 11f), color: Color.white);
            UiFactory.Text(boss, "PhaseLabel", "PHASE 1", new Vector2(160f, 26f),
                new Vector2(320f, 50f), 20, UiTheme.Muted, TextAlignmentOptions.Center);
        }

        private static void WornBar(Transform parent, string name, string sprite, Vector2 size, Vector2 position)
        {
            UiFactory.Image(parent, name + "Back", size + new Vector2(6f, 6f), position - new Vector2(3f, 3f), "bar_worn_back");
            // Trails behind the fill after a hit, so the size of the loss can be read.
            Fill(UiFactory.Image(parent, name + "Lag", size, position, sprite, new Color(1f, 0.45f, 0.35f, 0.75f)));
            Fill(UiFactory.Image(parent, name + "Fill", size, position, sprite));
        }

        private static void Fill(Image image)
        {
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillAmount = 1f;
        }

        private static void RoundSlot(Transform parent, string name, float size, Vector2 position, float iconSize)
        {
            var slot = UiFactory.Image(parent, name, Vector2.one * size, position, "disc", UiTheme.Well);
            UiFactory.Image(slot.transform, "Icon", Vector2.one * iconSize, Vector2.zero, "equip_weapon", centered: true).preserveAspect = true;
            UiFactory.Image(slot.transform, "Rim", Vector2.one * (size + 12f), Vector2.zero, "minimap_circle_frame", centered: true);
        }

        private static void Cooldown(Transform parent, string name, float size, Vector2 position)
        {
            var image = UiFactory.Image(parent, name, Vector2.one * size, position, "disc", new Color(0f, 0f, 0f, 0.72f));
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.fillClockwise = false;
            image.fillAmount = 0f;
        }

        private static Image HoldRing(Transform parent, Vector2 position, float size = 48f)
        {
            var ring = UiFactory.Image(parent, "HoldRing", Vector2.one * size, position, "ring", UiTheme.Ember, true);
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillAmount = 0f;
            return ring;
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

        private static void BuildWorldOverlay(Transform world)
        {
            var reticle = new GameObject("WorldReticle", typeof(RectTransform), typeof(WorldReticle));
            reticle.transform.SetParent(world, false);
            var reticleRect = reticle.GetComponent<RectTransform>();
            reticleRect.anchorMin = reticleRect.anchorMax = new Vector2(0.5f, 0.5f);
            reticleRect.pivot = new Vector2(0.5f, 0.5f);
            reticleRect.sizeDelta = new Vector2(64f, 64f);
            UiFactory.Image(reticle.transform, "Ring", new Vector2(48f, 48f), Vector2.zero, "ring",
                color: new Color(1f, 1f, 1f, 0.8f), centered: true);

            var prompt = Panel(world, "WorldPrompt", new Vector2(420f, 80f),
                Vector2.zero, "panel_tooltip", typeof(Prompt));
            var promptRect = prompt.GetComponent<RectTransform>();
            promptRect.anchorMin = promptRect.anchorMax = new Vector2(0.5f, 0.5f);
            promptRect.pivot = new Vector2(0.5f, 0.5f);
            UiFactory.Text(prompt, "Label", Strings.PortalPrompt, new Vector2(360f, 60f),
                Vector2.zero, UiTheme.BodySize, UiTheme.Ink, TextAlignmentOptions.Center, true);
            HoldRing(prompt, new Vector2(180f, 0f), 44f);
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
                new Vector2(0f, 90f), UiTheme.HeroSize, UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Text(hub, "Subtitle", Strings.HubSubtitle, new Vector2(760f, 64f),
                new Vector2(0f, 205f), UiTheme.NumberSize, UiTheme.Ink, TextAlignmentOptions.Center, true);
            var status = UiFactory.Image(hub, "StatusCard", new Vector2(720f, 200f),
                new Vector2(0f, -84f), "panel_stone_ornate", UiTheme.Panel, true, true);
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
            HoldRing(startButton.transform, new Vector2(-186f, 0f), 48f);

            var boon = ScreenPanel(screens, "BoonChoiceScreen", typeof(BoonChoiceScreen));
            UnityEngine.Object.DestroyImmediate(boon.Find("Panel").gameObject);
            UiFactory.Text(boon, "Title", Strings.BuffTitle, new Vector2(760f, 72f),
                new Vector2(0f, 420f), UiTheme.TitleSize, UiTheme.Gold, TextAlignmentOptions.Center, true);
            var labels = new[] { Strings.BoonThickBones, Strings.BoonSparkStep, Strings.BoonBigSword };
            var details = new[] { Strings.BoonHpEffect, Strings.BoonDodgeEffect, Strings.BoonDamageEffect };
            var flavor = new[] { Strings.BoonBonesFlavor, Strings.BoonSparkFlavor, Strings.BoonSwordFlavor };
            var x = new[] { -488f, 0f, 488f };
            for (int i = 0; i < 3; i++)
            {
                var card = UiFactory.Image(boon, "Card" + i, new Vector2(440f, 600f),
                    new Vector2(x[i], 32f), "panel_stone_ornate", UiTheme.Panel, true, true);
                card.raycastTarget = true;
                var button = card.gameObject.AddComponent<Button>();
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                UiFactory.Image(card.transform, "BoonIcon", new Vector2(128f, 128f),
                    new Vector2(0f, 178f), null, Color.white, true);
                UiFactory.Text(card.transform, "Name", labels[i], new Vector2(380f, 60f),
                    new Vector2(0f, 94f), UiTheme.NumberSize, UiTheme.Gold, TextAlignmentOptions.Center, true);
                UiFactory.Text(card.transform, "Rarity", i == 2 ? Strings.BoonRare : Strings.BoonCommon,
                    new Vector2(340f, 40f), new Vector2(0f, 42f), UiTheme.BodySize,
                    UiTheme.Muted, TextAlignmentOptions.Center, true);
                UiFactory.Wrapped(UiFactory.Text(card.transform, "Effect", details[i], new Vector2(330f, 150f),
                    new Vector2(0f, -48f), 26, UiTheme.Ink, TextAlignmentOptions.Center, true));
                UiFactory.Wrapped(UiFactory.Text(card.transform, "Flavor", flavor[i], new Vector2(330f, 72f),
                    new Vector2(0f, -176f), 24, UiTheme.Muted, TextAlignmentOptions.Center, true));
                HoldRing(card.transform, new Vector2(0f, -254f), 52f);
                button.targetGraphic = card;
            }
            UiFactory.Text(boon, "Hint", Strings.BuffHint, new Vector2(1000f, 44f),
                new Vector2(0f, -430f), UiTheme.BodySize, UiTheme.Ink, TextAlignmentOptions.Center, true);
            UiFactory.Button(boon, "Confirm", Strings.Confirm, new Vector2(300f, 72f),
                new Vector2(0f, -500f), UiTheme.BodySize);

            var pause = ScreenPanel(screens, "PauseMenu", typeof(PauseMenu));
            UiFactory.Text(pause, "Title", Strings.PauseTitle, new Vector2(520f, 70f),
                new Vector2(0f, 255f), UiTheme.TitleSize, UiTheme.Gold, TextAlignmentOptions.Center, true);
            var labelsPause = new[] { Strings.PauseResume, Strings.PauseRecalibrate,
                Strings.PauseRestart, Strings.PauseQuit };
            var names = new[] { "Resume", "Recalibrate", "Restart", "BackToHub" };
            for (int i = 0; i < labelsPause.Length; i++)
            {
                var button = UiFactory.Button(pause, names[i], labelsPause[i], new Vector2(480f, 72f),
                    new Vector2(0f, 160f - i * 86f), UiTheme.BodySize);
                HoldRing(button.transform, new Vector2(-190f, 0f), 44f);
            }
            UiFactory.Text(pause, "Help", string.Format(Strings.PauseHelp, 0),
                new Vector2(520f, 40f), new Vector2(0f, -258f), 18, UiTheme.Muted,
                TextAlignmentOptions.Center, true);
            var confirm = UiFactory.Image(pause, "RestartConfirm", new Vector2(520f, 220f),
                Vector2.zero, "panel_stone_ornate", UiTheme.Panel, true, true);
            UiFactory.Text(confirm.transform, "Question", Strings.RestartConfirmTitle,
                new Vector2(460f, 70f), new Vector2(0f, 42f), UiTheme.BodySize,
                UiTheme.Ink, TextAlignmentOptions.Center, true);
            UiFactory.Button(confirm.transform, "Confirm", Strings.Confirm, new Vector2(200f, 64f),
                new Vector2(-120f, -55f), UiTheme.BodySize);
            UiFactory.Button(confirm.transform, "Cancel", Strings.Cancel, new Vector2(200f, 64f),
                new Vector2(120f, -55f), UiTheme.BodySize);

            var end = ScreenPanel(screens, "RunEndScreen", typeof(RunEndScreen));
            ((RectTransform)end.Find("Panel")).sizeDelta = new Vector2(1160f, 900f);
            UiFactory.Text(end, "Title", Strings.VictoryTitle, new Vector2(1000f, 112f),
                new Vector2(0f, 330f), 84, UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Text(end, "Quip", Strings.VictoryQuips[0], new Vector2(880f, 56f),
                new Vector2(0f, 240f), 30, UiTheme.Ink, TextAlignmentOptions.Center, true);
            var statsPanel = UiFactory.Image(end, "StatsPanel", new Vector2(720f, 380f),
                new Vector2(0f, 14f), "panel_parchment_framed", UiTheme.Panel, true, true);
            UiFactory.Text(statsPanel.transform, "Stats",
                $"{Strings.TimeLabel}  0:00\n{Strings.FloorStatLabel}  1\n{Strings.RoomsLabel}  0\n{Strings.KillsLabel}  0\n{Strings.GoldLabel}  0\n{Strings.SeedLabel}  0",
                new Vector2(560f, 310f), Vector2.zero, UiTheme.BodySize, UiTheme.InkDark,
                TextAlignmentOptions.Left, true);
            var boonRow = UiFactory.Rect(end, "Boons", new Vector2(320f, 64f),
                new Vector2(0f, -232f), true);
            for (int i = 0; i < 3; i++)
                UiFactory.Image(boonRow, "Boon" + i, new Vector2(60f, 60f), new Vector2((i - 1) * 80f, 0f), null, null, true);
            var restart = UiFactory.Button(end, "Restart", Strings.RunItBack, new Vector2(340f, 84f),
                new Vector2(-200f, -340f), UiTheme.BodySize);
            HoldRing(restart.transform, new Vector2(-130f, 0f), 48f);
            UiFactory.Button(end, "Hub", Strings.BackToHub, new Vector2(340f, 84f),
                new Vector2(200f, -340f), UiTheme.BodySize);
            UiFactory.Text(end, "Credit", Strings.VictoryCredit, new Vector2(800f, 40f),
                new Vector2(0f, -480f), 24, UiTheme.Muted,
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
                Vector2.zero, "panel_stone_ornate", UiTheme.Panel, true, true);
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
