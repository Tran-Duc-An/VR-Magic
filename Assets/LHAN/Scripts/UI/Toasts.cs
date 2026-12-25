using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class Toasts : MonoBehaviour
    {
        private sealed class Entry
        {
            public GameObject gameObject;
            public float remaining;
            public CanvasGroup group;
        }

        private const float Seconds = 2.4f;
        private static Toasts instance;
        private readonly List<Entry> active = new List<Entry>(3);

        private void Awake() => instance = this;
        private void OnDestroy() { if (instance == this) instance = null; }

        public static void Show(string message)
        {
            if (instance == null)
            {
                var existing = FindFirstObjectByType<Toasts>();
                if (existing == null) return;
                instance = existing;
            }
            instance.Add(message);
        }

        private void Add(string message)
        {
            while (active.Count >= 3)
            {
                Destroy(active[0].gameObject);
                active.RemoveAt(0);
            }
            var root = UiFactory.Image(transform, "Toast", new Vector2(620f, 64f),
                new Vector2(0f, 210f + active.Count * 72f), "panel_tooltip", UiTheme.Panel, true, true).gameObject;
            root.transform.SetAsFirstSibling();
            var label = UiFactory.Text(root.transform, "Message", message,
                new Vector2(576f, 52f), Vector2.zero, UiTheme.BodySize, UiTheme.Ink,
                TextAlignmentOptions.Center, true);
            active.Add(new Entry { gameObject = root, remaining = Seconds, group = root.AddComponent<CanvasGroup>() });
        }

        private void Update()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                active[i].remaining -= Time.unscaledDeltaTime;
                active[i].group.alpha = Mathf.Clamp01(Mathf.Min(active[i].remaining / 0.3f, (Seconds - active[i].remaining) / 0.12f));
                if (active[i].remaining > 0f) continue;
                Destroy(active[i].gameObject);
                active.RemoveAt(i);
            }
        }
    }
}
