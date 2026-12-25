using LHAN.Combat;
using LHAN.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class BoonChoiceScreen : MonoBehaviour
    {
        private readonly Button[] cards = new Button[3];
        private readonly TMP_Text[] names = new TMP_Text[3];
        private readonly TMP_Text[] rarities = new TMP_Text[3];
        private readonly TMP_Text[] effects = new TMP_Text[3];
        private readonly TMP_Text[] flavors = new TMP_Text[3];
        private readonly Image[] icons = new Image[3];
        private readonly Image[] holdRings = new Image[3];
        private int selected = 1;
        private UiPoseNavigator navigator;

        private static readonly Color CommonColor = new Color32(0xB4, 0xBA, 0xC6, 0xFF);
        private static readonly Color RareColor = new Color32(0x6F, 0xA4, 0xF0, 0xFF);
        private static readonly Color LegendaryColor = new Color32(0xF5, 0xA6, 0x23, 0xFF);

        private void Awake()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                Transform card = transform.Find("Card" + i);
                cards[i] = card != null ? card.GetComponent<Button>() : null;
                if (cards[i] != null) cards[i].onClick.AddListener(() =>
                {
                    Select(index);
                    LHAN.Audio.AudioManager.Instance?.Play(SfxId.UiConfirm);
                    Confirm();
                });
                holdRings[i] = card != null && card.Find("HoldRing") != null ? card.Find("HoldRing").GetComponent<Image>() : null;
                names[i] = FindText(card, "Name");
                rarities[i] = FindText(card, "Rarity");
                effects[i] = FindText(card, "Effect");
                flavors[i] = FindText(card, "Flavor");
                icons[i] = card != null && card.Find("BoonIcon") != null ? card.Find("BoonIcon").GetComponent<Image>() : null;
            }
            var shade = transform.Find("Shade")?.GetComponent<Image>();
            if (shade != null) shade.color = new Color(0.02f, 0.02f, 0.03f, 0.62f);
            var confirm = transform.Find("Confirm")?.GetComponent<Button>();
            if (confirm != null) confirm.onClick.AddListener(() =>
            {
                Confirm();
                LHAN.Audio.AudioManager.Instance?.Play(SfxId.UiConfirm);
            });
        }

        private void OnEnable()
        {
            RefreshCards();
            Select(selected);
        }

        private static TMP_Text FindText(Transform parent, string childName)
        {
            if (parent == null) return null;
            Transform child = parent.Find(childName);
            return child != null ? child.GetComponent<TMP_Text>() : null;
        }

        public void RefreshCards()
        {
            RunManager manager = RunManager.Instance;
            BoonDef[] choices = manager != null ? manager.BoonChoices : new BoonDef[0];
            for (int i = 0; i < cards.Length; i++)
            {
                BoonDef boon = choices != null && i < choices.Length ? choices[i] : null;
                if (cards[i] != null) cards[i].gameObject.SetActive(boon != null);
                if (boon == null) continue;
                if (names[i] != null) names[i].text = boon.displayName;
                if (rarities[i] != null)
                {
                    rarities[i].text = RarityLabel(boon.rarity);
                    rarities[i].color = RarityColor(boon.rarity);
                }
                if (effects[i] != null) effects[i].text = boon.effectDescription;
                if (flavors[i] != null) flavors[i].text = boon.flavor;
                if (icons[i] != null)
                {
                    icons[i].sprite = UiTheme.Icon("LHAN/Icons/" + boon.iconKey);
                    icons[i].enabled = icons[i].sprite != null;
                    icons[i].color = boon.iconTint;
                }
            }
        }

        private static string RarityLabel(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Common: return Strings.BoonCommon;
                case Rarity.Rare: return Strings.BoonRare;
                case Rarity.Legendary: return Strings.BoonLegendary;
                default: return rarity.ToString().ToUpperInvariant();
            }
        }

        private static Color RarityColor(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Common: return CommonColor;
                case Rarity.Rare: return RareColor;
                case Rarity.Legendary: return LegendaryColor;
                default: return CommonColor;
            }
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
            navigator.Configure(cards.Length, UiSelectionAxis.BoonYaw, 1);
            navigator.SelectionChanged += Select;
            navigator.Confirmed += Confirm;
            navigator.HoldProgressChanged += SetHoldProgress;
            RefreshCards();
            Select(1);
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
                var group = cards[i].GetComponent<CanvasGroup>();
                if (group == null) group = cards[i].gameObject.AddComponent<CanvasGroup>();
                group.alpha = 1f;
                var face = cards[i].GetComponent<Image>();
                UiTheme.Highlight(face, i == selected, true);
                face.color = new Color(face.color.r, face.color.g, face.color.b, 0.97f); // the floor behind is bright
            }
        }

        private void SetHoldProgress(float progress)
        {
            if (selected >= 0 && selected < holdRings.Length && holdRings[selected] != null)
                holdRings[selected].fillAmount = progress;
        }

        private void Confirm()
        {
            RunManager manager = RunManager.Instance;
            if (manager == null) return;
            BoonDef[] choices = manager.BoonChoices;
            if (choices == null || choices.Length == 0) return;
            BoonDef boon = choices[Mathf.Clamp(selected, 0, choices.Length - 1)];
            if (boon == null) return;
            manager.NotifyBoonPicked(boon);
        }
    }
}
