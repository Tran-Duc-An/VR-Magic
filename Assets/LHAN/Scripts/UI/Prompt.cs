using LHAN.Core;
using LHAN.Dungeon.Interactables;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>World-space interact prompt above the nearest interactable (§2.3, §6.3).</summary>
    public sealed class Prompt : MonoBehaviour
    {
        private static Prompt instance;
        private TMP_Text label;
        private Image holdRing;
        private RectTransform rect;
        private CanvasGroup group;
        private Camera viewCamera;
        private Transform target;
        private float nextScan;

        private void Awake()
        {
            instance = this;
            rect = transform as RectTransform;
            label = transform.Find("Label")?.GetComponent<TMP_Text>();
            holdRing = transform.Find("HoldRing")?.GetComponent<Image>();
            group = gameObject.GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            viewCamera = Camera.main;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.1f;
                Scan();
            }
            if (target == null || viewCamera == null || rect == null) return;
            rect.position = viewCamera.WorldToScreenPoint(target.position + Vector3.up * 0.5f);
        }

        private void Scan()
        {
            var manager = RunManager.Instance;
            var state = manager != null ? manager.State : RunState.FloorPlay;
            if (state != RunState.FloorPlay && state != RunState.RoomCombat && state != RunState.BossFight &&
                state != RunState.Hub)
            {
                Hide();
                return;
            }
            var player = FindFirstObjectByType<LHAN.Player.PlayerController>();
            if (player == null) { Hide(); return; }
            var playerPos = player.transform.position;
            IInteractable nearest = null;
            Transform nearestTransform = null;
            float nearestDist = float.MaxValue;
            var behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            foreach (var behaviour in behaviours)
            {
                if (!(behaviour is IInteractable interactable) || !interactable.CanInteract) continue;
                float range = behaviour is ShopPedestal ? 2f : 2.5f;
                float distance = Vector3.Distance(playerPos, behaviour.transform.position);
                if (distance <= range && distance < nearestDist)
                {
                    nearestDist = distance;
                    nearest = interactable;
                    nearestTransform = behaviour.transform;
                }
            }
            if (nearest == null) { Hide(); return; }
            string text = nearest.Prompt;
            if (string.IsNullOrEmpty(text)) { Hide(); return; }
            Show(text, nearestTransform, 0f);
        }

        public void Show(string text, Transform targetTransform, float holdProgress = 0f)
        {
            target = targetTransform;
            if (label != null) label.text = text;
            if (holdRing != null) holdRing.fillAmount = Mathf.Clamp01(holdProgress);
            if (group != null) group.alpha = targetTransform != null ? 1f : 0f;
        }

        public void Hide()
        {
            target = null;
            if (group != null) group.alpha = 0f;
        }
    }
}
