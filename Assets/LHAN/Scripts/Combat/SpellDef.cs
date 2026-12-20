using UnityEngine;

namespace LHAN.Combat
{
    [CreateAssetMenu(menuName = "LHAN/Spell")]
    public sealed class SpellDef : ScriptableObject
    {
        public string id, displayName, flavor, iconKey, effectDescription, castAnimation, chargeVfxBone;
        public Rarity rarity;
        public int price;
        public int energyCost;
        public SpellEffectKind effect;
        public int damage;
        public float radius, range;
        public int chainCount;
        public float delay, duration;
        public int amount;
        public float castAnimationSeconds = 0.45f;
        public float cooldown = 1.5f;
        public float chargeScaleMin = 0.1f, chargeScaleMax = 0.25f;
        public bool hasStatus;
        public StatusKind statusKind;
        public StatusKind? status
        {
            get => hasStatus ? statusKind : (StatusKind?)null;
            set
            {
                hasStatus = value.HasValue;
                statusKind = value.GetValueOrDefault();
            }
        }
        public int maxCastsPerFloor;
        public SfxId castSfx;
    }
}
