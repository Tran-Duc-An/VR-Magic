using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>GDD §2.12. Effects are selected by id in HeroSkill; the numbers live here.</summary>
    [CreateAssetMenu(menuName = "LHAN/Hero Skill")]
    public sealed class HeroSkillDef : ScriptableObject
    {
        public string id, displayName, trigger, effectDescription, iconKey, vfxKey, flavor;
        public float triggerHoldSeconds, duration, weaponRateMultiplier = 1f, moveSpeedMultiplier = 1f, cooldown;
        public bool refillDodgeCharges, cooldownStartsAfterEffect;
        public int damage, count;
        public float radius, range, knockback, interval;
        public SfxId sfx;
    }
}
