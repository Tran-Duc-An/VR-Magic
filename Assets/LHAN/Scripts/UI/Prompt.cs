using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class Prompt : MonoBehaviour
    {
        private TMP_Text label;
        private Image holdRing;
        private RectTransform rect;
        private Camera viewCamera;
        private Transform target;

        private void Awake()
        {
            rect = transform as RectTransform;
            label = transform.Find("Label")?.GetComponent<TMP_Text>();
            holdRing = transform.Find("HoldRing")?.GetComponent<Image>();
            viewCamera = Camera.main;
            gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (target == null || viewCamera == null || rect == null) return;
            rect.position = viewCamera.WorldToScreenPoint(target.position + Vector3.up * 0.5f);
        }

        public void Show(string text, Transform targetTransform, float holdProgress = 0f)
        {
            target = targetTransform;
            if (label != null) label.text = text;
            if (holdRing != null) holdRing.fillAmount = Mathf.Clamp01(holdProgress);
            gameObject.SetActive(targetTransform != null);
        }

        public void Hide()
        {
            target = null;
            gameObject.SetActive(false);
        }
    }
}
