using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>World-space labels (TMP on a small world canvas) for shop prices, event names, hub plaque and speech bubbles (§2.17, §2.18, §3.10).</summary>
    public static class WorldLabel
    {
        public const float CanvasScale = 0.01f;

        public static TextMeshProUGUI Create(Transform parent, string name, Vector3 localPosition, string text,
            float fontSize = 30, Color? color = null, Vector2? canvasSize = null, bool billboard = true)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 5;
            var rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = canvasSize ?? new Vector2(360f, 96f);
            rect.localScale = Vector3.one * CanvasScale;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(root.transform, false);
            var labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(12f, 8f);
            labelRect.offsetMax = new Vector2(-12f, -8f);
            var label = labelGo.AddComponent<TextMeshProUGUI>();
            label.font = UiTheme.Font;
            label.fontSize = fontSize;
            label.color = color ?? Color.white;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            label.text = text ?? string.Empty;
            if (billboard) root.AddComponent<WorldBillboard>();
            return label;
        }
    }

    /// <summary>Faces a world-space canvas or text at the main camera so it stays readable in VR and on screen.</summary>
    public sealed class WorldBillboard : MonoBehaviour
    {
        private Camera viewCamera;

        private void LateUpdate()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - viewCamera.transform.position,
                Vector3.up);
        }
    }

    /// <summary>World-space NPC speech bubble using the Sprout speech_bubble sprite (§3.10).</summary>
    public sealed class SpeechBubble : MonoBehaviour
    {
        private static SpeechBubble instance;
        private TMP_Text label;
        private RectTransform rect;
        private Transform anchor;
        private float hideAt;
        private Camera viewCamera;

        public static void Show(Transform anchor, string message, float seconds = 2.5f)
        {
            if (anchor == null) return;
            var bubble = Ensure();
            bubble.anchor = anchor;
            bubble.hideAt = Time.unscaledTime + Mathf.Max(0.5f, seconds);
            if (bubble.label != null) bubble.label.text = message ?? string.Empty;
            bubble.gameObject.SetActive(true);
            bubble.Place();
        }

        public static void Hide()
        {
            if (instance != null) instance.gameObject.SetActive(false);
        }

        private static SpeechBubble Ensure()
        {
            if (instance != null) return instance;
            var root = new GameObject("SpeechBubble", typeof(RectTransform), typeof(Canvas));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 6;
            var rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(440f, 200f);
            rect.localScale = Vector3.one * WorldLabel.CanvasScale;

            var backgroundGo = new GameObject("Bubble", typeof(RectTransform), typeof(Image));
            backgroundGo.transform.SetParent(root.transform, false);
            var backgroundRect = backgroundGo.GetComponent<RectTransform>();
            backgroundRect.anchorMin = Vector2.zero;
            backgroundRect.anchorMax = Vector2.one;
            backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
            var background = backgroundGo.GetComponent<Image>();
            background.sprite = UiTheme.Sprite("speech_bubble");
            background.type = background.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            background.color = Color.white;
            background.raycastTarget = false;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(root.transform, false);
            var labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(28f, 30f);
            labelRect.offsetMax = new Vector2(-28f, -22f);
            var text = labelGo.AddComponent<TextMeshProUGUI>();
            text.font = UiTheme.Font;
            text.fontSize = 28;
            text.color = UiTheme.Ink;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;

            var bubbleComponent = root.AddComponent<SpeechBubble>();
            bubbleComponent.label = text;
            bubbleComponent.rect = rect;
            bubbleComponent.gameObject.SetActive(false);
            instance = bubbleComponent;
            return bubbleComponent;
        }

        private void LateUpdate()
        {
            if (anchor == null) { gameObject.SetActive(false); return; }
            if (Time.unscaledTime >= hideAt) { Hide(); return; }
            Place();
        }

        private void Place()
        {
            if (anchor == null) return;
            transform.position = anchor.position + Vector3.up * 2.3f;
            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera != null)
                transform.rotation = Quaternion.LookRotation(transform.position - viewCamera.transform.position,
                    Vector3.up);
        }
    }
}
