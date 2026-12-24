using System.Linq;
using LHAN.Combat;
using LHAN.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>
    /// GDD §6.6 "Arm yourself": skin, melee and ranged weapon on the left, the fighter live on the right. Up and down pick a row,
    /// left and right change it, Enter goes on from any row. By hand: raise or lower the hand to a row, pinch and hold to step it, or to go on from the last row.
    /// </summary>
    public sealed class LoadoutScreen : MonoBehaviour
    {
        private const int Rows = 3, Continue = 3;
        private readonly Button[] rows = new Button[4];
        private readonly TMP_Text[] values = new TMP_Text[Rows], details = new TMP_Text[Rows];
        private readonly Image[] icons = new Image[Rows], rings = new Image[4];
        private UiPoseNavigator navigator;
        private int selected;

        private void Awake()
        {
            var strip = UiFactory.Image(transform, "Shade", Vector2.zero, Vector2.zero, null, new Color(0.03f, 0.03f, 0.04f, 0.82f));
            strip.rectTransform.anchorMin = Vector2.zero;
            strip.rectTransform.anchorMax = new Vector2(0f, 1f);
            strip.rectTransform.pivot = new Vector2(0f, 0.5f);
            strip.rectTransform.sizeDelta = new Vector2(860f, 0f);
            var root = strip.transform;
            UiFactory.Text(root, "Title", Strings.LoadoutTitle, new Vector2(800f, 90f), new Vector2(0f, 430f), UiTheme.TitleSize,
                UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Image(root, "Divider", new Vector2(640f, 24f), new Vector2(0f, 372f), "divider_ornate_gold", null, true);
            var labels = new[] { Strings.LoadoutSkin, Strings.LoadoutMelee, Strings.LoadoutRanged };
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                bool next = i == Continue;
                var size = next ? new Vector2(400f, 88f) : new Vector2(740f, 190f);
                rows[i] = UiFactory.Button(root, "Row" + i, next ? Strings.LoadoutContinue : string.Empty, size, new Vector2(0f, next ? -370f : 240f - i * 206f), 34);
                rows[i].onClick.AddListener(() => { Click(index); Activate(); });
                rings[i] = UiFactory.Image(rows[i].transform, "HoldRing", new Vector2(size.x - 120f, 6f), new Vector2(0f, -size.y * 0.5f + 16f), null, UiTheme.Ember, true);
                UiFactory.SetFill(rings[i], 0f);
                if (next) continue;
                rows[i].transition = Selectable.Transition.None;
                rows[i].GetComponent<Image>().sprite = UiTheme.Sprite("panel_iron_dark");
                var box = rows[i].transform;
                UiFactory.Text(box, "Kind", labels[i], new Vector2(500f, 30f), new Vector2(0f, 62f), 22, UiTheme.Muted, TextAlignmentOptions.Center, true);
                values[i] = UiFactory.Text(box, "Value", string.Empty, new Vector2(480f, 48f), new Vector2(0f, 26f), 34, UiTheme.Gold, TextAlignmentOptions.Center, true);
                values[i].font = UiTheme.TitleFont;
                details[i] = UiFactory.Wrapped(UiFactory.Text(box, "Detail", string.Empty, new Vector2(500f, 66f), new Vector2(0f, -38f), 22, UiTheme.Ink, TextAlignmentOptions.Center, true));
                icons[i] = UiFactory.Image(box, "Icon", new Vector2(92f, 92f), new Vector2(-292f, 0f), null, null, true);
                foreach (int side in new[] { -1, 1 })
                {
                    int step = side;
                    var arrow = UiFactory.Image(box, side < 0 ? "Previous" : "Next", new Vector2(44f, 44f), new Vector2(side * 340f + (side < 0 ? 0f : 0f), side < 0 ? 0f : 0f),
                        side < 0 ? "glyph_arrow_left" : "glyph_arrow_right", null, true);
                    arrow.raycastTarget = true;
                    var button = arrow.gameObject.AddComponent<Button>();
                    button.navigation = new Navigation { mode = Navigation.Mode.None };
                    button.onClick.AddListener(() => { Click(index); Step(step); });
                }
            }
            UiFactory.Text(root, "Hint", Strings.LoadoutHint, new Vector2(820f, 34f), new Vector2(0f, -450f), 22, UiTheme.Muted, TextAlignmentOptions.Center, true);
            UiFactory.Text(root, "Back", Strings.LoadoutBack, new Vector2(820f, 34f), new Vector2(0f, -484f), 22, UiTheme.Muted, TextAlignmentOptions.Center, true);
        }

        public void BindNavigator(UiPoseNavigator value)
        {
            if (navigator != null)
            {
                navigator.SelectionChanged -= Select;
                navigator.Confirmed -= Activate;
                navigator.HoldProgressChanged -= SetHoldProgress;
                navigator.Stepped -= Step;
                navigator.Continued -= GoOn;
            }
            navigator = value;
            if (navigator == null) return;
            navigator.SelectionChanged += Select;
            navigator.Confirmed += Activate;
            navigator.HoldProgressChanged += SetHoldProgress;
            navigator.Stepped += Step;
            navigator.Continued += GoOn;
            navigator.Configure(4, UiSelectionAxis.StepRows, 0); // on the skin, so left and right work at once
            Refresh();
        }

        private void OnDestroy() => BindNavigator(null);

        private void OnEnable() { if (RunManager.Instance != null) RunManager.Instance.LoadoutChanged += Refresh; }
        private void OnDisable() { if (RunManager.Instance != null) RunManager.Instance.LoadoutChanged -= Refresh; }

        private void Update()
        {
            var keyboard = UiInputGate.Keyboard;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) RunManager.Instance?.CancelLoadout();
        }

        /// <summary>A clicked button keeps the focus, and Enter would then press it a second time.</summary>
        private void Click(int index)
        {
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
            navigator?.SetSelection(index);
            Select(index);
        }

        private void Select(int index)
        {
            selected = Mathf.Clamp(index, 0, Continue);
            for (int i = 0; i < rows.Length; i++)
            {
                UiFactory.SetFill(rings[i], 0f);
                rows[i].transform.localScale = Vector3.one * (i == selected ? 1.03f : 0.97f);
                UiTheme.Highlight(rows[i].GetComponent<Image>(), i == selected, i != Continue);
            }
        }

        private void SetHoldProgress(float progress) => UiFactory.SetFill(rings[selected], progress);

        private void GoOn() => RunManager.Instance?.ConfirmLoadout();

        /// <summary>A click or a pinch hold: go on from the last row, or show the next option.</summary>
        private void Activate()
        {
            if (selected == Continue) RunManager.Instance?.ConfirmLoadout();
            else Step(1);
        }

        private void Step(int direction)
        {
            if (selected == Continue) return;
            RunManager.Instance?.StepLoadout(selected, direction);
            Refresh();
        }

        private void Refresh()
        {
            var loadout = RunManager.Instance != null ? RunManager.Instance.Loadout : null;
            if (loadout == null) return;
            if (loadout.Skin != null)
            {
                values[0].text = loadout.Skin.displayName;
                details[0].text = loadout.Skin.era + (loadout.Skin.firstPass ? "\n" + Strings.LoadoutFirstPass : string.Empty);
            }
            icons[0].sprite = UiTheme.Sprite("equip_shield");
            Show(1, loadout.Melee);
            Show(2, loadout.Ranged);
        }

        private void Show(int row, WeaponDef weapon)
        {
            if (weapon == null) return;
            values[row].text = weapon.displayName;
            icons[row].sprite = UiTheme.Icon("LHAN/WeaponIcons/" + weapon.id);
            icons[row].enabled = icons[row].sprite != null;
            details[row].text = Describe(weapon);
        }

        public static string Describe(WeaponDef weapon)
        {
            if (weapon.kind == WeaponKind.Ranged)
                return $"{weapon.damage}{(weapon.projectilesPerShot > 1 ? " × " + weapon.projectilesPerShot : "")} damage · {weapon.rate:0.0}/s · {weapon.range:0} m" +
                    (weapon.energyCost > 0 ? $" · {weapon.energyCost} energy" : "");
            var slash = weapon.Attack(AttackType.Slash);
            return $"{(weapon.twoHanded ? "Two hands" : weapon.dualWield ? "Pair" : "One hand")} · {slash.damage} damage · {weapon.attacks.Max(a => a.reach):0.0} m\n" +
                $"One blow in {slash.Total:0.0} s";
        }
    }
}
