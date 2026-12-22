using System.Collections.Generic;
using TMPro;
using LHAN.Core;
using UnityEngine;

namespace LHAN.UI
{
    public sealed class DamageNumbers : MonoBehaviour
    {
        private sealed class Number
        {
            public TMP_Text text;
            public float age;
            public float amount;
        }

        private readonly List<Number> active = new List<Number>(48);
        private Camera viewCamera;

        private void Awake()
        {
            viewCamera = Camera.main;
            for (int i = 0; i < 48; i++)
            {
                var text = UiFactory.Text(transform, "DamageNumber_" + i, string.Empty,
                    new Vector2(120f, 56f), Vector2.zero, UiTheme.NumberSize, UiTheme.Hp,
                    TextAlignmentOptions.Center, true);
                text.gameObject.SetActive(false);
                active.Add(new Number { text = text, age = -1f });
            }
        }

        private void OnEnable() => GameEvents.DamageDealt += OnDamage;
        private void OnDisable() => GameEvents.DamageDealt -= OnDamage;

        private void OnDamage(DamageEvent damage)
        {
            if (damage.Target is not Component target || target == null) return;
            Number item = null;
            foreach (var candidate in active)
                if (candidate.age < 0f) { item = candidate; break; }
            if (item == null)
            {
                item = active[0];
                for (int i = 1; i < active.Count; i++)
                    if (active[i].age > item.age) item = active[i];
            }
            item.age = 0f;
            item.amount = damage.Amount;
            item.text.text = string.Format(Strings.ToastDamage, damage.Amount);
            item.text.gameObject.SetActive(true);
            item.text.color = UiTheme.Hp;
            item.text.rectTransform.position = viewCamera != null
                ? viewCamera.WorldToScreenPoint(target.transform.position + Vector3.up * 1.6f)
                : new Vector3(Screen.width * 0.5f, Screen.height * 0.6f, 0f);
        }

        private void Update()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var item = active[i];
                if (item.age < 0f) continue;
                item.age += Time.unscaledDeltaTime;
                if (item.age >= 0.6f || item.text == null)
                {
                    if (item.text != null) item.text.gameObject.SetActive(false);
                    item.age = -1f;
                    continue;
                }
                var rect = item.text.rectTransform;
                rect.position += Vector3.up * (60f * Time.unscaledDeltaTime / 0.6f);
                var color = item.text.color;
                color.a = item.age > 0.4f ? 1f - (item.age - 0.4f) / 0.2f : 1f;
                item.text.color = color;
            }
        }
    }
}
