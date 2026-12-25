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
        private TMP_Text weaponName, skillCaption, potionCount;
        private Image skillCooldown, active, secondary, skill, potion;

        private void Awake()
        {
            weaponName = Text("WeaponName");
            skillCaption = Text("SkillCaption");
            potionCount = Text("PotionCount");
            skillCooldown = Picture("SkillCooldown");
            active = Picture("ActiveSlot/Icon");
            secondary = Picture("SecondarySlot/Icon");
            skill = Picture("SkillSlot/Icon");
            potion = Picture("PotionSlot/Icon");
        }

        public void SetLoadout(WeaponDef activeWeapon, WeaponDef secondaryWeapon, HeroSkillDef skillDef,
            ConsumableDef potionDef, int potions, float skillReady)
        {
            SetIcon(active, activeWeapon != null ? WeaponRoot + activeWeapon.id : null);
            SetIcon(secondary, secondaryWeapon != null ? WeaponRoot + secondaryWeapon.id : null);
            SetIcon(skill, skillDef != null ? IconRoot + skillDef.iconKey : null);
            SetIcon(potion, potionDef != null && potions > 0 ? IconRoot + potionDef.iconKey : null);
            if (weaponName != null) weaponName.text = activeWeapon != null ? activeWeapon.displayName : string.Empty;
            if (skillCaption != null) skillCaption.text = string.Empty; // the name is on the Get Ready screen; here it ran into the potion
            if (potionCount != null) potionCount.text = potions > 0 ? "×" + potions : string.Empty;
            // The dark wedge shrinks as the ability comes back.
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
