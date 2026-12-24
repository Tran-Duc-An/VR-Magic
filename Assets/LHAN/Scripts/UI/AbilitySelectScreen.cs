using LHAN.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>§6.6 Ability select: two skill cards and "Change Hero".</summary>
    public sealed class AbilitySelectScreen : MonoBehaviour
    {
        private readonly Button[] buttons = new Button[3];
        private readonly TMP_Text[] names = new TMP_Text[2];
        private readonly TMP_Text[] details = new TMP_Text[2];
        private readonly Image[] rings = new Image[3];
        private readonly Image[] icons = new Image[2];
        private UiPoseNavigator navigator;
        private int selected;

        private void Awake()
        {
            UiFactory.Image(transform, "Shade", new Vector2(4000f, 2400f), Vector2.zero, null,
                new Color(0.05f, 0.03f, 0.05f, 0.75f), true);
            UiFactory.Text(transform, "Title", Strings.AbilityTitle, new Vector2(1200f, 90f), new Vector2(0f, 420f),
                UiTheme.TitleSize, UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Text(transform, "Hint", Strings.AbilityHint, new Vector2(1200f, 50f), new Vector2(0f, 350f),
                UiTheme.BodySize, Color.white, TextAlignmentOptions.Center, true);
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                bool back = i == 2;
                var size = back ? new Vector2(320f, 80f) : new Vector2(460f, 460f);
                var position = back ? new Vector2(0f, -310f) : new Vector2(i == 0 ? -250f : 250f, 40f);
                buttons[i] = UiFactory.Button(transform, "Option" + i, back ? Strings.AbilityBack : string.Empty,
                    size, position);
                buttons[i].onClick.AddListener(() => { selected = index; Confirm(); });
                if (!back)
                {
                    buttons[i].transition = Selectable.Transition.None;
                    var card = buttons[i].GetComponent<Image>();
                    card.sprite = UiTheme.Sprite("panel_stone_ornate");
                    icons[i] = UiFactory.Image(buttons[i].transform, "Icon", new Vector2(84f, 84f), new Vector2(0f, 128f), null, null, true);
                }
                rings[i] = UiFactory.Image(buttons[i].transform, "HoldRing", new Vector2(size.x - 110f, 6f),
                    new Vector2(0f, -size.y * 0.5f + (back ? 18f : 52f)), null, UiTheme.Ember, true);
                UiFactory.SetFill(rings[i], 0f);
                if (back) continue;
                names[i] = UiFactory.Text(buttons[i].transform, "Name", string.Empty, new Vector2(400f, 60f),
                    new Vector2(0f, 54f), 36, UiTheme.Gold, TextAlignmentOptions.Center, true);
                details[i] = UiFactory.Text(buttons[i].transform, "Detail", string.Empty, new Vector2(330f, 180f),
                    new Vector2(0f, -66f), 24, UiTheme.Ink, TextAlignmentOptions.Center, true);
                details[i].textWrappingMode = TextWrappingModes.Normal;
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
            int last = 0;
            var manager = RunManager.Instance;
            var hero = manager != null ? manager.SelectedHero : null;
            for (int i = 0; i < 2 && hero != null && i < hero.skills.Length; i++)
            {
                var skill = hero.skills[i];
                names[i].text = skill.displayName;
                icons[i].sprite = UiTheme.Icon("LHAN/Icons/" + skill.iconKey);
                icons[i].enabled = icons[i].sprite != null;
                details[i].text = $"{skill.effectDescription}\n\nCooldown {skill.cooldown:0}s\n{skill.flavor}";
                if (skill == manager.SelectedSkill) last = i;
            }
            navigator.SelectionChanged += Select;
            navigator.Confirmed += Confirm;
            navigator.HoldProgressChanged += SetHoldProgress;
            navigator.Configure(3, UiSelectionAxis.BoonYaw, last);
        }

        private void OnDestroy() => BindNavigator(null);

        private void Update()
        {
            var keyboard = UiInputGate.Keyboard;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                RunManager.Instance?.CancelAbilitySelect();
        }

        private void Select(int index)
        {
            selected = Mathf.Clamp(index, 0, 2);
            for (int i = 0; i < 3; i++)
            {
                buttons[i].transform.localScale = Vector3.one * (i == selected ? 1.06f : 0.94f);
                UiFactory.SetFill(rings[i], 0f);
                UiTheme.Highlight(buttons[i].GetComponent<Image>(), i == selected, i < 2);
            }
        }

        private void SetHoldProgress(float progress) => UiFactory.SetFill(rings[selected], progress);

        private void Confirm()
        {
            LHAN.Audio.AudioManager.Instance?.Play(LHAN.Combat.SfxId.UiConfirm);
            if (selected == 2) RunManager.Instance?.CancelAbilitySelect();
            else RunManager.Instance?.ConfirmAbility(selected);
        }
    }
}
