using UnityEngine;

namespace LHAN.Combat
{
    [CreateAssetMenu(menuName = "LHAN/Hero Skill")]
    public sealed class HeroSkillDef : ScriptableObject
    {
        public string id, displayName, trigger, effectDescription, iconKey, vfxKey;
        public float triggerHoldSeconds, duration, weaponRateMultiplier = 1f, moveSpeedMultiplier = 1f, cooldown;
        public bool refillDodgeCharges, cooldownStartsAfterEffect;
        public SfxId sfx;
    }
}
