using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>GDD §2.20: one playable hero.</summary>
    [CreateAssetMenu(menuName = "LHAN/Hero")]
    public sealed class HeroDef : ScriptableObject
    {
        public string id, displayName, tagline;
        public int order, maxHp, maxArmor, maxEnergy;
        public WeaponDef activeWeapon, secondaryWeapon;
        public SpellDef spell;
        public HeroSkillDef[] skills = new HeroSkillDef[0];
        public string[] lines = new string[0];
        public GameObject modelPrefab;
        public RuntimeAnimatorController hubController;

        public HeroSkillDef SkillOrDefault(string skillId)
        {
            foreach (var skill in skills)
                if (skill != null && skill.id == skillId) return skill;
            return skills.Length > 0 ? skills[0] : null;
        }
    }
}
