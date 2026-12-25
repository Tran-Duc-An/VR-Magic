using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>
    /// Dark-fantasy look (GDD §6): iron and brass panels from the CC0 "Classic Dark Fantasy RPG UI Kit", plus the crest and
    /// worn bars drawn by ArtSource/UI/make_hud_art.py. Every sprite lives in Resources/LHAN/UI and is loaded by file name;
    /// UiKitImporter sets the nine-slice borders from the kit's own metadata.
    /// </summary>
    public static class UiTheme
    {
        public const int BodySize = 28;
        public const int NumberSize = 42;
        public const int TitleSize = 60;
        public const int HeroSize = 112;
        public static readonly Color Ink = new Color32(0xEC, 0xE4, 0xD4, 0xFF);        // ivory text on dark panels
        public static readonly Color InkDark = new Color32(0x12, 0x0B, 0x06, 0xFF);    // text on parchment
        public static readonly Color Ember = new Color32(0xF5, 0xA6, 0x23, 0xFF);
        public static readonly Color Hp = new Color32(0xDA, 0x2C, 0x34, 0xFF);
        public static readonly Color Health = new Color32(0x7C, 0xB8, 0x4A, 0xFF);     // the player's green bar
        public static readonly Color Stamina = new Color32(0xCD, 0xB0, 0x4A, 0xFF);
        public static readonly Color Armor = new Color32(0xB4, 0xBA, 0xC6, 0xFF);
        public static readonly Color Blue = new Color32(0x6F, 0xA4, 0xF0, 0xFF);
        public static readonly Color Gold = new Color32(0xF0, 0xCE, 0x82, 0xFF);
        public static readonly Color Muted = new Color32(0xA8, 0x9E, 0x90, 0xFF);
        /// <summary>Tint for kit art: the sprites already carry their own colours.</summary>
        public static readonly Color Panel = Color.white;
        public static readonly Color Well = new Color32(0x14, 0x13, 0x13, 0xEA);
        public static readonly string[] SpriteKeys =
        {
            "panel_stone_ornate", "panel_iron_dark", "panel_parchment_framed", "panel_parchment_clean", "panel_recessed_well",
            "panel_tooltip", "title_screen_frame", "header_ribbon_gold", "divider_ornate_gold", "dialog_frame",
            "btn_primary_normal", "btn_primary_hover", "btn_primary_pressed", "btn_primary_disabled",
            "btn_crimson_normal", "btn_crimson_hover", "btn_crimson_pressed",
            "slot_normal", "slot_hover", "slot_selected", "slot_locked", "skill_node_normal", "skill_node_active",
            "rarity_common", "rarity_uncommon", "rarity_rare", "rarity_epic", "rarity_legendary",
            "bar_frame", "bar_track", "boss_bar_frame", "minimap_square_frame", "minimap_circle_frame", "minimap_player_arrow",
            "minimap_marker_boss", "minimap_marker_chest", "minimap_marker_portal", "minimap_marker_quest",
            "cooldown_overlay_radial", "globe_bezel_ornate", "equip_weapon", "equip_shield", "glyph_arrow_left", "glyph_arrow_right",
            "bar_worn_health", "bar_worn_stamina", "bar_worn_boss", "bar_worn_back",
            "crest_knight", "crest_barbarian", "crest_ranger", "crest_rogue", "disc", "ring", "pip_shield",
            "loading_bar_track", "loading_bar_fill"
        };

        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        private static TMP_FontAsset font, titleFont;

        /// <summary>Crimson Text: body copy and numbers.</summary>
        public static TMP_FontAsset Font
        {
            get
            {
                if (font == null)
                    font = Resources.Load<TMP_FontAsset>("LHAN/UIFonts/LHAN_Body SDF") ?? TMP_Settings.defaultFontAsset;
                return font;
            }
        }

        /// <summary>Cinzel: titles, names and buttons.</summary>
        public static TMP_FontAsset TitleFont
        {
            get
            {
                if (titleFont == null)
                    titleFont = Resources.Load<TMP_FontAsset>("LHAN/UIFonts/LHAN_Title SDF") ?? Font;
                return titleFont;
            }
        }

        public static void SetFont(TMP_FontAsset value)
        {
            if (value != null) font = value;
        }

        public static Sprite Sprite(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (sprites.TryGetValue(key, out var cached) && cached != null) return cached;
            var sprite = Resources.Load<Sprite>("LHAN/UI/" + key);
            if (sprite != null) sprites[key] = sprite;
            return sprite;
        }

        /// <summary>Icons baked or imported elsewhere; null when missing so callers can hide the image.</summary>
        public static Sprite Icon(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            string key = "icon:" + resourcePath;
            if (sprites.TryGetValue(key, out var cached) && cached != null) return cached;
            var sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite == null)
            {
                var texture = Resources.Load<Texture2D>(resourcePath);
                if (texture != null)
                    sprite = UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), Vector2.one * 0.5f);
            }
            if (sprite != null) sprites[key] = sprite;
            return sprite;
        }

        public static string CrestFor(string heroId)
        {
            string key = string.IsNullOrEmpty(heroId) ? "crest_knight" : "crest_" + heroId.Replace("h_", string.Empty);
            return System.Array.IndexOf(SpriteKeys, key) >= 0 ? key : "crest_knight";
        }

        public static string RarityFrame(LHAN.Combat.Rarity rarity)
        {
            switch (rarity)
            {
                case LHAN.Combat.Rarity.Rare: return "rarity_rare";
                case LHAN.Combat.Rarity.Epic: return "rarity_epic";
                case LHAN.Combat.Rarity.Legendary: return "rarity_legendary";
                default: return "rarity_common";
            }
        }

        /// <summary>Selected cards and buttons glow brass; colour is backed up by the scale change (NFR-USA-08).</summary>
        public static void Highlight(Image image, bool selected, bool card = false)
        {
            if (image == null) return;
            if (card) image.color = selected ? Color.white : new Color(0.85f, 0.85f, 0.88f, 1f);
            else image.sprite = Sprite(selected ? "btn_primary_hover" : "btn_primary_normal");
        }

        /// <summary>A thin circle for the reticle and the crank arc.</summary>
        public static Sprite Ring() => Sprite("ring");

        private static Sprite white, sideFade;

        /// <summary>Solid at the left, clear at the right.</summary>
        public static Sprite SideFade()
        {
            if (sideFade != null) return sideFade;
            var texture = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SideFade" };
            for (int x = 0; x < 128; x++) texture.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.55f, 1f, x / 127f))));
            texture.Apply();
            return sideFade = UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, 128f, 1f), Vector2.one * 0.5f);
        }

        public static Sprite Solid()
        {
            if (white == null)
                white = UnityEngine.Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.one * 0.5f);
            return white;
        }

        /// <summary>A Filled Image ignores fillAmount without a sprite: give bars and rings one.</summary>
        public static void FixFilledImages(Transform root)
        {
            foreach (var image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.type != Image.Type.Filled || image.sprite != null) continue;
                image.sprite = image.fillMethod == Image.FillMethod.Radial360 ? Ring() : Solid();
            }
        }

        /// <summary>Tight sliced frame for small HUD panels.</summary>
        public static void PlainPanel(Image background)
        {
            if (background == null) return;
            background.sprite = Sprite("panel_tooltip");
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
        public static void Apply(Transform root)
        {
            if (root == null) return;
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (Font != null && text.font != TitleFont) text.font = Font;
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
            size.y = Mathf.Max(size.y, fontSize * 1.45f); // always room for one full line
            var rect = Rect(parent, name, size, anchored, centered);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.font = fontSize >= 36 ? UiTheme.TitleFont : UiTheme.Font;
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

        /// <summary>Text that wraps inside its box, for descriptions of unknown length.</summary>
        public static TMP_Text Wrapped(TMP_Text text)
        {
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }

        public static Button Button(Transform parent, string name, string label, Vector2 size,
            Vector2 anchored, int fontSize = 28, bool centered = true)
        {
            var image = Image(parent, name, size, anchored, "btn_primary_normal", UiTheme.Panel, centered, true);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState
            {
                highlightedSprite = UiTheme.Sprite("btn_primary_hover"),
                selectedSprite = UiTheme.Sprite("btn_primary_hover"),
                pressedSprite = UiTheme.Sprite("btn_primary_pressed"),
                disabledSprite = UiTheme.Sprite("btn_primary_disabled")
            };
            Text(image.transform, "Label", label, size - new Vector2(32f, 8f), Vector2.zero,
                fontSize, UiTheme.Gold, TextAlignmentOptions.Center, true).font = UiTheme.TitleFont;
            return button;
        }

        public static Button Button(GameObject parent, string name, string label, Vector2 size,
            Vector2 anchored, int fontSize = 28, bool centered = true)
            => Button(parent.transform, name, label, size, anchored, fontSize, centered);

        /// <summary>Covers the whole screen behind a menu, and catches clicks meant for the game.</summary>
        public static Image Shade(Transform screen, Color color)
        {
            var shade = Image(screen, "Shade", Vector2.zero, Vector2.zero, null, color);
            shade.rectTransform.anchorMin = new Vector2(-0.1f, -0.1f); // the screen moves in from slightly too large
            shade.rectTransform.anchorMax = new Vector2(1.1f, 1.1f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            shade.raycastTarget = true;
            return shade;
        }

        /// <summary>A dark side at the left that fades into the picture. The returned 860 wide column holds the menu.</summary>
        public static Transform SidePanel(Transform screen, float width, float strength)
        {
            var shade = Image(screen, "Shade", new Vector2(width, 0f), Vector2.zero, null, new Color(0.03f, 0.03f, 0.045f, strength));
            shade.sprite = UiTheme.SideFade();
            shade.raycastTarget = true;
            var rect = shade.rectTransform;
            rect.anchorMin = new Vector2(0f, -0.1f);
            rect.anchorMax = new Vector2(0f, 1.1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width + 60f, 0f);
            rect.anchoredPosition = new Vector2(-60f, 0f);
            var column = Rect(screen, "Column", new Vector2(860f, 1080f), Vector2.zero, true);
            column.anchorMin = column.anchorMax = new Vector2(0f, 0.5f);
            column.anchoredPosition = new Vector2(450f, 0f);
            return column;
        }

        /// <summary>A row with an arrow at both ends that shows one of several options.</summary>
        public static Button StepRow(Transform parent, string name, Vector2 size, Vector2 anchored, System.Action<int> step)
        {
            var row = Button(parent, name, string.Empty, size, anchored);
            row.transition = Selectable.Transition.None;
            row.GetComponent<Image>().sprite = UiTheme.Sprite("panel_iron_dark");
            foreach (int side in new[] { -1, 1 })
            {
                int direction = side;
                bool wide = size.y > 100f;
                var arrow = Image(row.transform, side < 0 ? "Previous" : "Next", Vector2.one * 40f,
                    new Vector2(side < 0 && !wide ? 40f : side * (size.x * 0.5f - 40f), 0f), side < 0 ? "glyph_arrow_left" : "glyph_arrow_right", null, true);
                arrow.raycastTarget = true;
                var button = arrow.gameObject.AddComponent<Button>();
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => step(direction));
            }
            return row;
        }

        public static string Clock(float seconds)
        {
            int safe = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{safe / 60}:{safe % 60:00}";
        }

        public static void SetFill(Image image, float fill)
        {
            if (image == null) return;
            if (image.sprite == null) image.sprite = UiTheme.Solid(); // a Filled image without a sprite always draws full
            image.type = UnityEngine.UI.Image.Type.Filled;
            image.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            image.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            image.fillAmount = Mathf.Clamp01(fill);
        }
    }
}

