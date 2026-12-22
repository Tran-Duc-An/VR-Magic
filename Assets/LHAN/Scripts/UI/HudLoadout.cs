using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class HudLoadout : MonoBehaviour
    {
        private TMP_Text weaponName;
        private TMP_Text energyCost;
        private TMP_Text secondaryHint;
        private TMP_Text skillCaption;
        private Image spellCooldown;
        private Image skillCooldown;

        private void Awake()
        {
            weaponName = transform.Find("WeaponName")?.GetComponent<TMP_Text>();
            energyCost = transform.Find("EnergyCost")?.GetComponent<TMP_Text>();
            secondaryHint = transform.Find("SecondaryHint")?.GetComponent<TMP_Text>();
            skillCaption = transform.Find("SkillCaption")?.GetComponent<TMP_Text>();
            spellCooldown = transform.Find("SpellCooldown")?.GetComponent<Image>();
            skillCooldown = transform.Find("SkillCooldown")?.GetComponent<Image>();
        }

        public void SetLoadout(string weapon = null, int energy = 2, int potionCount = 1,
            float spellReady = 1f, float skillReady = 1f, string skill = null)
        {
            if (weaponName != null) weaponName.text = weapon ?? Strings.ActiveWeapon;
            if (energyCost != null) energyCost.text = Strings.EnergyCostPrefix + " " + energy;
            if (secondaryHint != null) secondaryHint.text = Strings.SwapHint;
            if (skillCaption != null) skillCaption.text = string.IsNullOrEmpty(skill) ? Strings.SkillCaption : skill.ToUpperInvariant() + " · HORNS";
            if (spellCooldown != null) spellCooldown.fillAmount = Mathf.Clamp01(spellReady);
            if (skillCooldown != null) skillCooldown.fillAmount = Mathf.Clamp01(skillReady);
            var potion = transform.Find("PotionCount")?.GetComponent<TMP_Text>();
            if (potion != null) potion.text = potionCount.ToString();
        }
    }
}
