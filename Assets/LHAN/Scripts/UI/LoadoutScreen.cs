using System.Linq;
using LHAN.Combat;
using LHAN.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>
    /// GDD §6.6 "Get Ready": look, melee, ranged and skill on the left, the fighter live on the right. Up and down pick a row,
    /// left and right change it, Enter starts the run from any row. By hand: move to a row and pinch to step it, or pinch on Start.
    /// </summary>
    public sealed class LoadoutScreen : MenuList
    {
        private const int Skill = 3, Start_ = 4;
        private readonly TMP_Text[] values = new TMP_Text[Start_], details = new TMP_Text[Start_];
        private readonly Image[] icons = new Image[Start_];
        private TMP_Text title;

        protected override UiSelectionAxis Axis => UiSelectionAxis.StepRows;

        private void Awake()
        {
            var root = UiFactory.SidePanel(transform, 1060f, 0.9f);
            title = UiFactory.Text(root, "Title", Strings.LoadoutTitle, new Vector2(800f, 90f), new Vector2(0f, 444f), UiTheme.TitleSize,
                UiTheme.Gold, TextAlignmentOptions.Center, true);
            UiFactory.Image(root, "Divider", new Vector2(640f, 24f), new Vector2(0f, 392f), "divider_ornate_gold", null, true);
            var labels = new[] { Strings.LoadoutSkin, Strings.LoadoutMelee, Strings.LoadoutRanged, Strings.LoadoutSkill };
            var rows = new Button[Start_ + 1];
            for (int i = 0; i < Start_; i++)
            {
                int index = i;
                rows[i] = UiFactory.StepRow(root, "Row" + i, new Vector2(760f, 158f), new Vector2(0f, 292f - i * 168f), direction => { Focus(index); Step(index, direction); });
                var box = rows[i].transform;
                UiFactory.Text(box, "Kind", labels[i], new Vector2(500f, 28f), new Vector2(20f, 52f), 20, UiTheme.Muted, TextAlignmentOptions.Center, true);
                values[i] = UiFactory.Text(box, "Value", string.Empty, new Vector2(500f, 44f), new Vector2(20f, 22f), 31, UiTheme.Gold, TextAlignmentOptions.Center, true);
                values[i].font = UiTheme.TitleFont;
                details[i] = UiFactory.Wrapped(UiFactory.Text(box, "Detail", string.Empty, new Vector2(500f, 62f), new Vector2(20f, -30f), 21, UiTheme.Ink, TextAlignmentOptions.Center, true));
                icons[i] = UiFactory.Image(box, "Icon", new Vector2(80f, 80f), new Vector2(-276f, 0f), null, null, true);
            }
            rows[Start_] = UiFactory.Button(root, "Start", Strings.LoadoutStart, new Vector2(520f, 92f), new Vector2(0f, -386f), 36);
            SetRows(rows);
            UiFactory.Text(root, "Hint", Strings.LoadoutHint, new Vector2(860f, 34f), new Vector2(0f, -462f), 22, UiTheme.Muted, TextAlignmentOptions.Center, true);
        }

        private void OnEnable() { if (RunManager.Instance != null) RunManager.Instance.LoadoutChanged += Refresh; }
        private void OnDisable() { if (RunManager.Instance != null) RunManager.Instance.LoadoutChanged -= Refresh; }

        /// <summary>On the look, so left and right work at once.</summary>
        protected override int FirstRow { get { Refresh(); return 0; } }

        protected override void Paint(Button row, bool selected)
        {
            if (row.name == "Start") base.Paint(row, selected);
            else UiTheme.Highlight(row.GetComponent<Image>(), selected, true);
        }

        protected override void Activate(int row)
        {
            if (row == Start_) GoOn();
            else Step(row, 1);
        }

        protected override void Step(int row, int direction)
        {
            if (row == Start_) return;
            RunManager.Instance?.StepLoadout(row, direction);
            Refresh();
        }

        protected override void GoOn() => RunManager.Instance?.ConfirmLoadout();
        protected override void Back() => RunManager.Instance?.CancelLoadout();

        private void Refresh()
        {
            var run = RunManager.Instance;
            var loadout = run != null ? run.Loadout : null;
            if (loadout == null) return;
            title.text = run.SelectedHero != null ? run.SelectedHero.displayName : Strings.LoadoutTitle;
            if (loadout.Skin != null)
            {
                values[0].text = loadout.Skin.displayName;
                details[0].text = loadout.Skin.era + (loadout.Skin.firstPass ? "\n" + Strings.LoadoutFirstPass : string.Empty);
            }
            icons[0].sprite = UiTheme.Sprite("equip_shield");
            Show(1, loadout.Melee);
            Show(2, loadout.Ranged);
            if (run.SelectedSkill == null) return;
            values[Skill].text = run.SelectedSkill.displayName;
            details[Skill].text = $"{run.SelectedSkill.effectDescription}\nReady again after {run.SelectedSkill.cooldown:0} s";
            SetIcon(Skill, "LHAN/Icons/" + run.SelectedSkill.iconKey);
        }

        private void Show(int row, WeaponDef weapon)
        {
            if (weapon == null) return;
            values[row].text = weapon.displayName;
            details[row].text = Describe(weapon);
            SetIcon(row, "LHAN/WeaponIcons/" + weapon.id);
        }

        private void SetIcon(int row, string path)
        {
            icons[row].sprite = UiTheme.Icon(path);
            icons[row].enabled = icons[row].sprite != null;
        }

        public static string Describe(WeaponDef weapon)
        {
            if (weapon.kind == WeaponKind.Ranged)
                return $"{weapon.damage}{(weapon.projectilesPerShot > 1 ? " × " + weapon.projectilesPerShot : "")} damage · {weapon.rate:0.0}/s · {weapon.range:0} m" +
                    $" · {weapon.staminaCost:0} stamina";
            var slash = weapon.Attack(AttackType.Slash);
            return $"{(weapon.twoHanded ? "Two hands" : weapon.dualWield ? "Pair" : "One hand")} · {slash.damage} damage · {weapon.attacks.Max(a => a.reach):0.0} m\n" +
                $"One blow in {slash.Total:0.0} s";
        }
    }
}
