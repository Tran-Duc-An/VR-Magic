using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    // Rebuild trigger: UiTheme sprite key resolution
    public static class UiTheme
    {
        public const int BodySize = 28;
        public const int NumberSize = 42;
        public const int TitleSize = 56;
        public const int HeroSize = 112;
        public static readonly Color Ink = new Color32(0x4B, 0x2E, 0x22, 0xFF);
        public static readonly Color Ember = new Color32(0xFF, 0x95, 0x00, 0xFF);
        public static readonly Color Hp = new Color32(0xFF, 0x45, 0x3A, 0xFF);
        public static readonly Color Armor = new Color32(0x98, 0x98, 0x9D, 0xFF);
        public static readonly Color Energy = new Color32(0x0A, 0x84, 0xFF, 0xFF);
        public static readonly Color Gold = new Color32(0xFF, 0xD6, 0x0A, 0xFF);
        public static readonly Color Muted = new Color32(0x6E, 0x6E, 0x73, 0xFF);
        public static readonly Color Panel = new Color32(0xF5, 0xDE, 0xA8, 0xF5);
        public static readonly Color Dark = new Color32(0x18, 0x12, 0x14, 0xE8);
        public static readonly string[] SpriteKeys =
        {
            "panel_square", "panel_wide_s", "panel_wide_m", "panel_wide_l",
            "btn_sq_up_0", "btn_sq_up_1", "btn_sq_up_2", "btn_sq_up_3",
            "btn_sq_down_0", "btn_sq_down_1", "btn_sq_down_2", "btn_sq_down_3",
            "btn_wide_up_0", "btn_wide_up_1", "btn_wide_up_2", "btn_wide_up_3",
            "btn_wide_down_0", "btn_wide_down_1", "btn_wide_down_2", "btn_wide_down_3",
            "btn_small_0", "btn_small_1", "btn_small_2", "btn_small_3",
            "play_up", "play_down", "play_alt_up", "play_alt_down",
            "slider_track", "slider_knob", "arrow_l", "arrow_r", "toggle_off", "toggle_on",
            "digit_0", "digit_1", "digit_2", "digit_3", "digit_4", "digit_5", "digit_6",
            "digit_7", "digit_8", "digit_9", "menu_panel", "menu_panel_alt",
            "glyph_0", "glyph_1", "glyph_2", "glyph_3", "glyph_4", "glyph_5", "glyph_6",
            "glyph_7", "glyph_8", "glyph_9", "glyph_10", "glyph_11", "glyph_12", "glyph_13",
            "glyph_14", "glyph_15", "glyph_16", "glyph_17", "cursor_point", "cursor_hold",
            "speech_bubble", "heart_full", "heart_half", "heart_empty", "bar_frame",
            "bar_frame_alt", "slot_0", "slot_1", "slot_2", "slot_3", "slot_4", "slot_5",
            "slot_big_0", "slot_big_1", "slot_big_2",
            "icons", "dialog_box", "dialog_big", "dialog_medium", "dialog_small",
            "button_wide", "button_square", "play_button"
        };

        private static TMP_FontAsset font;
        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        public static TMP_FontAsset Font
        {
            get
            {
                if (font == null)
                    font = Resources.Load<TMP_FontAsset>("LHAN/Fonts/LHAN_Pixel SDF")
                        ?? TMP_Settings.defaultFontAsset;
                return font;
            }
        }

        public static void SetFont(TMP_FontAsset value)
        {
            if (value != null) font = value;
        }

        public static void RegisterSprite(string key, Sprite value)
        {
            if (!string.IsNullOrEmpty(key) && value != null) sprites[key] = value;
        }

        public static Sprite Sprite(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (sprites.TryGetValue(key, out var cached)) return cached;

            var storedSprite = Resources.Load<Sprite>("LHAN/Sprites/" + key);
            if (storedSprite != null)
            {
                sprites.Add(key, storedSprite);
                return storedSprite;
            }
            var texture = Resources.Load<Texture2D>("LHAN/Sprites/" + ResolveSpriteKey(key));
            if (texture == null && key != "icons")
                texture = Resources.Load<Texture2D>("LHAN/Sprites/icons");
            if (texture == null)
                texture = Resources.Load<Texture2D>("SproutUI/" + ResolveSpriteKey(key));
            if (texture == null && key != "icons")
                texture = Resources.Load<Texture2D>("SproutUI/icons");
            if (texture == null) return null;
            // button_wide.png is a sheet of eight buttons; slice out the first one.
            var sprite = UnityEngine.Sprite.Create(texture,
                new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f),
                25f, 0, SpriteMeshType.FullRect, new Vector4(8f, 8f, 8f, 8f));
            sprite.name = "LHAN_" + key;
            sprites.Add(key, sprite);
            return sprite;
        }

        private static Sprite ring;

        /// <summary>A generated thin circle for the reticle and the crank arc.</summary>
        public static Sprite Ring()
        {
            if (ring != null) return ring;
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * size * 0.5f);
                    texture.SetPixel(x, y, d <= 31f && d >= 25f ? Color.white : Color.clear);
                }
            texture.Apply();
            ring = UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            return ring;
        }

        private static Sprite white;

        /// <summary>A Filled Image ignores fillAmount without a sprite: give bars and rings one.</summary>
        public static void FixFilledImages(Transform root)
        {
            foreach (var image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.type != Image.Type.Filled || image.sprite != null) continue;
                if (white == null)
                    white = UnityEngine.Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.one * 0.5f);
                image.sprite = image.fillMethod == Image.FillMethod.Radial360 ? Ring() : white;
            }
        }

        /// <summary>Tight sliced frame for small HUD panels (the dialog art has wide transparent padding).</summary>
        public static void PlainPanel(Image background)
        {
            if (background == null) return;
            background.sprite = Sprite("button_wide");
            background.type = Image.Type.Sliced;
            background.color = Panel;
        }

        public static void Place(RectTransform rect, Vector2 fromCentre, Vector2 size)
        {
            if (rect == null) return;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = fromCentre;
            rect.sizeDelta = size;
        }

        public static bool HasSprite(string key) => Sprite(key) != null;
        public static string SourceTextureKey(string key) => ResolveSpriteKey(key);

        private static string ResolveSpriteKey(string key)
        {
            switch (key)
            {
                case "panel_wide_l":
                case "menu_panel":
                case "menu_panel_alt":
                case "bar_frame_alt": return "dialog_big";
                case "panel_wide_m": return "dialog_medium";
                case "panel_wide_s":
                case "bar_frame": return "dialog_small";
                case "panel_square":
                case "speech_bubble": return "dialog_box";
                case "slot_0":
                case "slot_1":
                case "slot_2":
                case "slot_3":
                case "slot_4":
                case "slot_5":
                case "slot_big_0":
                case "slot_big_1":
                case "slot_big_2":
                case "btn_sq_up_0":
                case "btn_sq_up_1":
                case "btn_sq_up_2":
                case "btn_sq_up_3":
                case "btn_sq_down_0":
                case "btn_sq_down_1":
                case "btn_sq_down_2":
                case "btn_sq_down_3":
                case "btn_small_0":
                case "btn_small_1":
                case "btn_small_2":
                case "btn_small_3": return "button_square";
                case "btn_wide_up_0":
                case "btn_wide_up_1":
                case "btn_wide_up_2":
                case "btn_wide_up_3":
                case "btn_wide_down_0":
                case "btn_wide_down_1":
                case "btn_wide_down_2":
                case "btn_wide_down_3": return "button_wide";
                case "play_up":
                case "play_down":
                case "play_alt_up":
                case "play_alt_down": return "play_button";
                case "slider_track":
                case "slider_knob":
                case "arrow_l":
                case "arrow_r":
                case "toggle_off":
                case "toggle_on":
                case "digit_0":
                case "digit_1":
                case "digit_2":
                case "digit_3":
                case "digit_4":
                case "digit_5":
                case "digit_6":
                case "digit_7":
                case "digit_8":
                case "digit_9":
                case "glyph_0":
                case "glyph_1":
                case "glyph_2":
                case "glyph_3":
                case "glyph_4":
                case "glyph_5":
                case "glyph_6":
                case "glyph_7":
                case "glyph_8":
                case "glyph_9":
                case "glyph_10":
                case "glyph_11":
                case "glyph_12":
                case "glyph_13":
                case "glyph_14":
                case "glyph_15":
                case "glyph_16":
                case "glyph_17":
                case "cursor_point":
                case "cursor_hold":
                case "heart_full":
                case "heart_half":
                case "heart_empty": return "icons";
                default: return key;
            }
        }

        public static void Apply(Transform root)
        {
            if (root == null) return;
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (Font != null) text.font = Font;
                text.enableAutoSizing = false;
                text.raycastTarget = false;
            }
            foreach (var image in root.GetComponentsInChildren<Image>(true))
                if (image.GetComponent<Button>() == null) image.raycastTarget = false;
        }
    }

    public static class UiFactory
    {
        public static GameObject CanvasLayer(Transform parent, string name, int order)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            scaler.referencePixelsPerUnit = 100f;
            scaler.scaleFactor = 1f;
            canvas.pixelPerfect = true;
            return go;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 size, Vector2 anchored,
            bool centered = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.localScale = Vector3.one;
            rect.localPosition = Vector3.zero;
            rect.sizeDelta = size;
            rect.anchorMin = rect.anchorMax = centered ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 1f);
            rect.pivot = centered ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 1f);
            rect.anchoredPosition = centered ? anchored : new Vector2(anchored.x, -anchored.y);
            return rect;
        }

        public static RectTransform Rect(GameObject parent, string name, Vector2 size, Vector2 anchored,
            bool centered = false)
            => Rect(parent.transform, name, size, anchored, centered);

        public static Image Image(Transform parent, string name, Vector2 size, Vector2 anchored,
            string spriteKey = null, Color? color = null, bool centered = false, bool sliced = false)
        {
            var rect = Rect(parent, name, size, anchored, centered);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = UiTheme.Sprite(spriteKey);
            image.color = color ?? Color.white;
            image.type = sliced && image.sprite != null
                ? UnityEngine.UI.Image.Type.Sliced
                : UnityEngine.UI.Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        public static Image Image(GameObject parent, string name, Vector2 size, Vector2 anchored,
            string spriteKey = null, Color? color = null, bool centered = false, bool sliced = false)
            => Image(parent.transform, name, size, anchored, spriteKey, color, centered, sliced);

        public static TMP_Text Text(Transform parent, string name, string value, Vector2 size,
            Vector2 anchored, int fontSize = 28, Color? color = null,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left, bool centered = false)
        {
            var rect = Rect(parent, name, size, anchored, centered);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.font = UiTheme.Font;
            text.fontSize = fontSize;
            text.color = color ?? UiTheme.Ink;
            text.alignment = alignment;
            text.enableAutoSizing = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static TMP_Text Text(GameObject parent, string name, string value, Vector2 size,
            Vector2 anchored, int fontSize = 28, Color? color = null,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left, bool centered = false)
            => Text(parent.transform, name, value, size, anchored, fontSize, color, alignment, centered);

        public static Button Button(Transform parent, string name, string label, Vector2 size,
            Vector2 anchored, int fontSize = 28, bool centered = true)
        {
            var image = Image(parent, name, size, anchored, "button_wide", UiTheme.Panel, centered, true);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.94f, 0.78f, 1f);
            colors.pressedColor = new Color(1f, 0.72f, 0.36f, 1f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            Text(image.transform, "Label", label, size - new Vector2(32f, 8f), Vector2.zero,
                fontSize, UiTheme.Ink, TextAlignmentOptions.Center, true);
            return button;
        }

        public static Button Button(GameObject parent, string name, string label, Vector2 size,
            Vector2 anchored, int fontSize = 28, bool centered = true)
            => Button(parent.transform, name, label, size, anchored, fontSize, centered);

        public static void SetFill(Image image, float fill)
        {
            if (image == null) return;
            image.type = UnityEngine.UI.Image.Type.Filled;
            image.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            image.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            image.fillAmount = Mathf.Clamp01(fill);
        }
    }
}

// Recompile trigger 2 - forced

