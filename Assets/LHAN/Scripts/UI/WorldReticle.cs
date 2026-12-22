using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class WorldReticle : MonoBehaviour
    {
        private RectTransform rect;
        private Image image;
        private Camera viewCamera;
        private Transform target;
        private bool locked;

        private void Awake()
        {
            rect = transform.Find("Ring") as RectTransform;
            image = rect != null ? rect.GetComponent<Image>() : null;
            viewCamera = Camera.main;
            if (image != null && image.sprite == null) image.sprite = UiTheme.Ring();
        }

        private void Update()
        {
            if (target != null && viewCamera != null && rect != null)
            {
                Vector3 screen = viewCamera.WorldToScreenPoint(target.position);
                rect.position = screen;
            }
            if (rect != null && locked) rect.Rotate(0f, 0f, 90f * Time.unscaledDeltaTime);
            if (image != null) image.color = locked ? UiTheme.Hp : new Color(1f, 1f, 1f, 0.8f);
        }

        public void SetAimTarget(Transform aimTarget, bool isLocked)
        {
            target = aimTarget;
            locked = isLocked;
            if (rect != null) rect.sizeDelta = isLocked ? new Vector2(56f, 56f) : new Vector2(48f, 48f);
        }
    }
}
