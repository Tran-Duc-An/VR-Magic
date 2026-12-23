using UnityEngine;

namespace LHAN.Combat
{
    [CreateAssetMenu(menuName = "LHAN/Weapon")]
    public sealed class WeaponDef : ScriptableObject
    {
        public string id, displayName, flavor;
        public WeaponKind kind;
        public Rarity rarity;
        public int price;
        public GameObject heldPrefab, pickupPrefab;
        public string iconPath, modelKey, grip;
        public bool dualWield;
        public int damage;
        public int projectilesPerShot = 1;
        public float rate;
        public int energyCost;
        public float range;
        public HitShape shape;
        public float arcDegrees;
        public Vector2 thrustBox;
        public float knockback;
        public float critBonus;
        public ProjectileSpec projectile;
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
        public bool alwaysStagger;
        public int pierce;
        public bool returns;
        /// <summary>Held with both hands (pose set and guard).</summary>
        public bool twoHanded;
        /// <summary>Melee only: the three swings the player can choose (§2.10). Empty for ranged weapons.</summary>
        public MeleeAttack[] attacks = new MeleeAttack[0];

        public MeleeAttack Attack(AttackType type)
        {
            foreach (var attack in attacks)
                if (attack.type == type) return attack;
            return attacks.Length > 0 ? attacks[0] : new MeleeAttack
            {
                type = type, windup = 0.45f, strike = 0.25f, recovery = 0.5f, reach = range, damage = damage, knockback = knockback
            };
        }

        public string animClip;
        public float hitTime = 0.4f;
        public SfxId fireSfx, hitSfx;
    }
}
