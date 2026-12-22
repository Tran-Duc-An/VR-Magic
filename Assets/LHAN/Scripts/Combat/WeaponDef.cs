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
        public string animClip;
        public float hitTime = 0.4f;
        public SfxId fireSfx, hitSfx;
    }
}
