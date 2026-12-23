using LHAN.Combat;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>Bottom-right cluster: the active weapon as the big button, the rest around it.</summary>
    public sealed class HudLoadout : MonoBehaviour
    {
        private const string IconRoot = "LHAN/Icons/", WeaponRoot = "LHAN/WeaponIcons/";
        private TMP_Text weaponName, energyCost, skillCaption, potionCount;
        private Image spellCooldown, skillCooldown, active, secondary, spell, skill, potion;

        private void Awake()
        {
            weaponName = Text("WeaponName");
            energyCost = Text("EnergyCost");
            skillCaption = Text("SkillCaption");
            potionCount = Text("PotionCount");
            spellCooldown = Picture("SpellCooldown");
            skillCooldown = Picture("SkillCooldown");
            active = Picture("ActiveSlot/Icon");
            secondary = Picture("SecondarySlot/Icon");
            spell = Picture("SpellSlot/Icon");
            skill = Picture("SkillSlot/Icon");
            potion = Picture("PotionSlot/Icon");
        }

        public void SetLoadout(WeaponDef activeWeapon, WeaponDef secondaryWeapon, SpellDef spellDef, HeroSkillDef skillDef,
            ConsumableDef potionDef, int potions, bool freeEnergy, float spellReady, float skillReady)
        {
            SetIcon(active, activeWeapon != null ? WeaponRoot + activeWeapon.id : null);
            SetIcon(secondary, secondaryWeapon != null ? WeaponRoot + secondaryWeapon.id : null);
            SetIcon(spell, spellDef != null ? IconRoot + spellDef.iconKey : null);
            SetIcon(skill, skillDef != null ? IconRoot + skillDef.iconKey : null);
            SetIcon(potion, potionDef != null && potions > 0 ? IconRoot + potionDef.iconKey : null);
            if (weaponName != null) weaponName.text = activeWeapon != null ? activeWeapon.displayName : string.Empty;
            if (energyCost != null) energyCost.text = spellDef == null || freeEnergy ? string.Empty : spellDef.energyCost.ToString();
            if (skillCaption != null) skillCaption.text = skillDef != null ? skillDef.displayName : string.Empty;
            if (potionCount != null) potionCount.text = potions > 0 ? "×" + potions : string.Empty;
            // The dark wedge shrinks as the ability comes back.
            if (spellCooldown != null) spellCooldown.fillAmount = 1f - Mathf.Clamp01(spellReady);
            if (skillCooldown != null) skillCooldown.fillAmount = 1f - Mathf.Clamp01(skillReady);
        }

        private static void SetIcon(Image image, string path)
        {
            if (image == null) return;
            var sprite = UiTheme.Icon(path);
            image.enabled = sprite != null;
            if (image.sprite != sprite) image.sprite = sprite;
        }

        private TMP_Text Text(string child) => transform.Find(child)?.GetComponent<TMP_Text>();
        private Image Picture(string child) => transform.Find(child)?.GetComponent<Image>();
    }
}
