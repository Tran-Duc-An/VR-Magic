using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using LHAN.UI;

namespace LHAN.Tests
{
    public sealed class UiLayoutTests
    {
        private const string PrefabPath = "Assets/LHAN/Prefabs/UI/RelicRun_UI.prefab";
        private readonly (string name, float x, float y, float width, float height)[] hudRects =
        {
            ("Vitals", 24f, 24f, 520f, 168f),
            ("Gold", 24f, 200f, 176f, 56f),
            ("FloorLabel", 680f, 24f, 560f, 72f),
            ("Minimap", 1584f, 24f, 312f, 312f),
            ("BossBar", 560f, 108f, 800f, 48f),
            ("CrankGauge", 24f, 872f, 312f, 184f),
            ("HandChip", 780f, 960f, 360f, 96f),
            ("Loadout", 1504f, 808f, 392f, 248f)
        };

        [TestCase(1280, 720)]
        [TestCase(1920, 1080)]
        [TestCase(2560, 1440)]
        [TestCase(3840, 2160)]
        public void HudRectsDoNotOverlapAtSupportedResolutions(int width, int height)
        {
            float scale = height / 1080f;
            var rects = hudRects.Select(item => new
            {
                item.name,
                rect = new Rect(item.x * scale, item.y * scale,
                    item.width * scale, item.height * scale)
            }).ToArray();

            for (int i = 0; i < rects.Length; i++)
            for (int j = i + 1; j < rects.Length; j++)
                Assert.That(rects[i].rect.Overlaps(rects[j].rect), Is.False,
                    $"{rects[i].name} overlaps {rects[j].name} at {width}x{height}.");
        }

        [Test]
        public void PrefabHasScaleWithHeightCanvasAndNoOverflowingText()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, "Build UI Prefabs and Attach to Scene first.");
            var instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            Assert.That(instance, Is.Not.Null);
            try
            {
                var scalers = instance.GetComponentsInChildren<CanvasScaler>(true);
                Assert.That(scalers.Length, Is.GreaterThanOrEqualTo(5));
                foreach (var scaler in scalers)
                {
                    Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                    Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));
                    Assert.That(scaler.matchWidthOrHeight, Is.EqualTo(1f).Within(0.001f));
                }

                var texts = instance.GetComponentsInChildren<TMP_Text>(true);
                Assert.That(texts.Length, Is.GreaterThan(20));
                foreach (var text in texts)
                {
                    Assert.That(text.enableAutoSizing, Is.False, text.name);
                    text.ForceMeshUpdate(true, true);
                    Assert.That(text.isTextOverflowing, Is.False,
                        $"TMP text '{text.name}' overflows: {text.text}");
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        /// <summary>These screens are built in code when a scene starts, so the prefab test does not see them.</summary>
        [TestCase(typeof(TitleScreen))]
        [TestCase(typeof(LoadoutScreen))]
        [TestCase(typeof(PauseMenu))]
        [TestCase(typeof(SettingsScreen))]
        [TestCase(typeof(ConfirmDialog))]
        [TestCase(typeof(RunEndScreen))]
        [TestCase(typeof(HubScreen))]
        public void ScreensBuiltInCodeFitTheirWords(System.Type screen)
        {
            var canvas = new GameObject("Canvas", typeof(Canvas));
            try
            {
                var go = new GameObject(screen.Name, typeof(RectTransform));
                go.transform.SetParent(canvas.transform, false);
                ((RectTransform)go.transform).sizeDelta = new Vector2(1920f, 1080f);
                var built = go.AddComponent(screen);
                screen.GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(built, null);
                var texts = go.GetComponentsInChildren<TMP_Text>(true);
                Assert.That(texts, Is.Not.Empty);
                foreach (var text in texts)
                {
                    text.ForceMeshUpdate(true, true);
                    Assert.That(text.isTextOverflowing, Is.False, $"'{text.name}' overflows: {text.text}");
                }
                foreach (var button in go.GetComponentsInChildren<Button>(true))
                    Assert.That(button.navigation.mode, Is.EqualTo(Navigation.Mode.None), button.name);
            }
            finally { Object.DestroyImmediate(canvas); }
        }

        [Test]
        public void EveryThemeSpriteExists()
        {
            foreach (var key in UiTheme.SpriteKeys)
                Assert.That(UiTheme.HasSprite(key), Is.True, $"Missing UI sprite '{key}'.");
        }

        [Test]
        public void NineSliceBordersComeFromTheKitMetadata()
        {
            var margins = LHAN.EditorTools.UiKitImporter.ReadMargins(
                System.IO.File.ReadAllText("Assets/LHAN/Art/UI/nine_slice_margins.json"));
            Assert.That(margins["tab_active.png"], Is.EqualTo(new Vector4(18f, 8f, 18f, 16f)), "left, bottom, right, top");
            foreach (var key in new[] { "panel_stone_ornate", "btn_primary_normal", "boss_bar_frame", "header_ribbon_gold" })
                Assert.That(UiTheme.Sprite(key).border, Is.EqualTo(margins[key + ".png"]), key);
        }

        [Test]
        public void HudPrefabUsesTheMeasuredCanvasUnitLayout()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null, "Build UI Prefabs and Attach to Scene first.");
            foreach (var item in hudRects)
            {
                var rect = prefab.transform.Find("HUD/HUD_" + item.name)?.GetComponent<RectTransform>();
                Assert.That(rect, Is.Not.Null, $"Missing HUD rect {item.name}.");
                Assert.That(rect.anchorMin, Is.EqualTo(new Vector2(0f, 1f)), item.name);
                Assert.That(rect.anchorMax, Is.EqualTo(new Vector2(0f, 1f)), item.name);
                Assert.That(rect.sizeDelta.x, Is.EqualTo(item.width).Within(0.01f), item.name);
                Assert.That(rect.sizeDelta.y, Is.EqualTo(item.height).Within(0.01f), item.name);
                Assert.That(rect.anchoredPosition.x, Is.EqualTo(item.x).Within(0.01f), item.name);
                Assert.That(-rect.anchoredPosition.y, Is.EqualTo(item.y).Within(0.01f), item.name);
            }

            var buttons = prefab.GetComponentsInChildren<Button>(true);
            Assert.That(buttons.Length, Is.GreaterThanOrEqualTo(4));
            foreach (var button in buttons)
                Assert.That(button.navigation.mode, Is.EqualTo(Navigation.Mode.None), button.name);
        }
    }
}
