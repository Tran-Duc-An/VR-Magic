using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon.Interactables;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>GDD §6.6, the courtyard: your record, and the card of the hero standing nearby. The objective line says what to do.</summary>
    public sealed class HubScreen : MonoBehaviour
    {
        private const float CardRange = 2.6f;
        private TMP_Text record, heroName, tagline, stats, gear, skills;
        private readonly Image[] bars = new Image[2];
        private GameObject card;
        private LHAN.Player.PlayerController player;

        private void Awake()
        {
            foreach (Transform child in transform) child.gameObject.SetActive(false); // the prefab holds an older screen
            var plate = UiFactory.Image(transform, "Record", new Vector2(330f, 96f), Vector2.zero, "panel_tooltip", UiTheme.Panel, true, true);
            var corner = plate.rectTransform;
            corner.anchorMin = corner.anchorMax = Vector2.one;
            corner.pivot = Vector2.one;
            corner.anchoredPosition = new Vector2(-24f, -44f);
            record = UiFactory.Text(plate.transform, "Text", string.Empty, new Vector2(300f, 80f), Vector2.zero, 24, UiTheme.Gold, TextAlignmentOptions.Center, true);

            var panel = UiFactory.Image(transform, "HeroCard", new Vector2(480f, 540f), Vector2.zero, "panel_stone_ornate", UiTheme.Panel, true, true);
            card = panel.gameObject;
            // Pinned to the left edge so narrow windows do not clip it.
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            panel.rectTransform.anchoredPosition = new Vector2(276f, 0f);
            var root = card.transform;
            heroName = Line(root, "Name", 194f, 36);
            tagline = UiFactory.Wrapped(Line(root, "Tagline", 146f, 22));
            stats = Line(root, "Stats", 62f, 24);
            stats.alignment = TextAlignmentOptions.Left;
            var colors = new[] { UiTheme.Health, UiTheme.Armor };
            for (int i = 0; i < bars.Length; i++)
            {
                bars[i] = UiFactory.Image(root, "Bar" + i, new Vector2(170f, 14f), new Vector2(0f, 78f - i * 32f), null, colors[i], true);
                bars[i].rectTransform.pivot = new Vector2(0f, 0.5f); // grows from its left edge
            }
            UiFactory.Text(root, "GearTitle", Strings.HubGear, new Vector2(340f, 28f), new Vector2(0f, -8f), 20, UiTheme.Muted, TextAlignmentOptions.Center, true);
            gear = Line(root, "Gear", -50f, 24);
            UiFactory.Text(root, "SkillTitle", Strings.HubSkills, new Vector2(340f, 28f), new Vector2(0f, -112f), 20, UiTheme.Muted, TextAlignmentOptions.Center, true);
            skills = Line(root, "Skills", -154f, 24);
            card.SetActive(false);
        }

        private static TMP_Text Line(Transform parent, string name, float y, int size)
            => UiFactory.Text(parent, name, string.Empty, new Vector2(360f, 70f), new Vector2(0f, y), size, UiTheme.Ink, TextAlignmentOptions.Center, true);

        private void Update()
        {
            if (player == null) player = FindFirstObjectByType<LHAN.Player.PlayerController>();
            HeroDef near = null;
            float range = CardRange;
            if (player != null)
                foreach (var npc in FindObjectsByType<Npc>(FindObjectsSortMode.None))
                {
                    if (npc.Hero == null) continue;
                    float distance = Vector3.Distance(player.transform.position, npc.transform.position);
                    if (distance <= range) { range = distance; near = npc.Hero; }
                }
            ScreenMotion.Set(card, near != null);
            if (near != null) Show(near);
        }

        private void Show(HeroDef hero)
        {
            heroName.text = hero.displayName;
            tagline.text = hero.tagline;
            stats.text = $"Health {hero.maxHp}\nArmor {hero.maxArmor}";
            SetBar(0, hero.maxHp / 8f);
            SetBar(1, hero.maxArmor / 4f);
            gear.text = $"{Name(hero.activeWeapon)}\n{Name(hero.secondaryWeapon)}";
            skills.text = hero.skills.Length > 1 ? $"{hero.skills[0].displayName}\n{hero.skills[1].displayName}" : string.Empty;
        }

        private static string Name(WeaponDef weapon) => weapon != null ? weapon.displayName : string.Empty;

        private void SetBar(int index, float fill) => bars[index].rectTransform.sizeDelta = new Vector2(170f * Mathf.Clamp01(fill), 14f);

        public void Refresh()
        {
            float best = PlayerPrefs.GetFloat(SaveData.KeyBest, 0f);
            record.text = string.Format(Strings.HubBestRun, best > 0f ? UiFactory.Clock(best) : "--:--") + "\n" + string.Format(Strings.HubWins, PlayerPrefs.GetInt(SaveData.KeyWins, 0));
        }
    }
}
