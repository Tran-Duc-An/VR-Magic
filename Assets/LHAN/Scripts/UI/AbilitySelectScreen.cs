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
                var size = back ? new Vector2(360f, 96f) : new Vector2(440f, 420f);
                var position = back ? new Vector2(0f, -330f) : new Vector2(i == 0 ? -250f : 250f, 40f);
                buttons[i] = UiFactory.Button(transform, "Option" + i, back ? Strings.AbilityBack : string.Empty,
                    size, position);
                buttons[i].onClick.AddListener(() => { selected = index; Confirm(); });
                rings[i] = UiFactory.Image(buttons[i].transform, "HoldRing", new Vector2(size.x - 60f, 12f),
                    new Vector2(0f, -size.y * 0.5f + 24f), null, UiTheme.Ember, true);
                UiFactory.SetFill(rings[i], 0f);
                if (back) continue;
                names[i] = UiFactory.Text(buttons[i].transform, "Name", string.Empty, new Vector2(400f, 60f),
                    new Vector2(0f, 120f), 38, UiTheme.Ink, TextAlignmentOptions.Center, true);
                details[i] = UiFactory.Text(buttons[i].transform, "Detail", string.Empty, new Vector2(370f, 220f),
                    new Vector2(0f, -40f), 24, UiTheme.Ink, TextAlignmentOptions.Center, true);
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
            var keyboard = Keyboard.current;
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
