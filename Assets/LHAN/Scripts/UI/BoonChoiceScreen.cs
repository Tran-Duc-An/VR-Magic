using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class BoonChoiceScreen : MonoBehaviour
    {
        private readonly Button[] cards = new Button[3];
        private int selected = 1;
        private UiPoseNavigator navigator;
        private readonly Image[] holdRings = new Image[3];

        private void Awake()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                cards[i] = transform.Find("Card" + i)?.GetComponent<Button>();
                if (cards[i] != null) cards[i].onClick.AddListener(() =>
                {
                    Select(index);
                    LHAN.Audio.AudioManager.Instance?.Play(LHAN.Combat.SfxId.UiTick);
                });
                holdRings[i] = transform.Find("Card" + i + "/HoldRing")?.GetComponent<Image>();
            }
            var confirm = transform.Find("Confirm")?.GetComponent<Button>();
            if (confirm != null) confirm.onClick.AddListener(() =>
            {
                Confirm();
                LHAN.Audio.AudioManager.Instance?.Play(LHAN.Combat.SfxId.UiConfirm);
            });
        }

        public void BindNavigator(UiPoseNavigator value)
        {
            if (navigator != null)
            {
                navigator.SelectionChanged -= Select;
                navigator.Confirmed -= Confirm;
                navigator.HoldProgressChanged -= SetHoldProgress;
            }
            navigator = value;
            if (navigator == null) return;
            navigator.Configure(cards.Length, UiSelectionAxis.BoonYaw);
            navigator.SelectionChanged += Select;
            navigator.Confirmed += Confirm;
            navigator.HoldProgressChanged += SetHoldProgress;
        }

        private void OnDestroy()
        {
            if (navigator != null)
            {
                navigator.SelectionChanged -= Select;
                navigator.Confirmed -= Confirm;
                navigator.HoldProgressChanged -= SetHoldProgress;
            }
        }

        public void Select(int index)
        {
            selected = Mathf.Clamp(index, 0, cards.Length - 1);
            for (int i = 0; i < cards.Length; i++)
            {
                if (holdRings[i] != null) holdRings[i].fillAmount = 0f;
                if (cards[i] == null) continue;
                cards[i].transform.localScale = Vector3.one * (i == selected ? 1.06f : 0.94f);
                var group = cards[i].GetComponent<CanvasGroup>() ?? cards[i].gameObject.AddComponent<CanvasGroup>();
                group.alpha = i == selected ? 1f : 0.7f;
            }
        }

        private void SetHoldProgress(float progress)
        {
            if (selected >= 0 && selected < holdRings.Length && holdRings[selected] != null)
                holdRings[selected].fillAmount = progress;
        }

        private void Confirm()
        {
            var boon = ScriptableObject.CreateInstance<LHAN.Combat.BoonDef>();
            boon.displayName = selected == 0 ? Strings.BoonThickBones
                : selected == 1 ? Strings.BoonSparkStep : Strings.BoonBigSword;
            boon.flavor = selected == 0 ? Strings.BoonBonesFlavor
                : selected == 1 ? Strings.BoonSparkFlavor : Strings.BoonSwordFlavor;
            boon.effect = selected == 0 ? LHAN.Combat.BoonEffect.MaxHp
                : selected == 1 ? LHAN.Combat.BoonEffect.DodgeCharges : LHAN.Combat.BoonEffect.MeleeDamage;
            boon.value = selected == 0 ? 1f : selected == 1 ? 1f : 0.2f;
            LHAN.Core.RunManager.Instance?.NotifyBoonPicked(boon);
        }
    }
}
