using UnityEngine;

namespace LHAN.Combat
{
    [CreateAssetMenu(menuName = "LHAN/Enemy")]
    public sealed class EnemyDef : ScriptableObject
    {
        public string id, displayName, modelKey, rightHandProp, leftHandProp, attackDescription;
        public GameObject prefab;
        public int hp;
        public float speed, aggroRange;
        public float scale = 1f, championHpMultiplier = 2.5f, championDamageBonus = 1f, championTelegraphMultiplier = 0.85f;
        public float championScale = 1.15f;
        public Color championTint = new Color(1f, 0.84f, 0.04f, 0.6f);
        public int budget;
        public EnemyAttackKind attack;
        public int damage;
        public float telegraph, recovery;
        public int staggerThreshold;
        public float attackRange, preferredMin, preferredMax, projectileSpeed;
        public int projectileCount;
        public float spreadDegrees;
        public Vector3 hitbox;
        /// <summary>Melee swings with their own timing (§2.14). Ranged and exploding enemies leave this empty.</summary>
        public MeleeAttack[] melee = new MeleeAttack[0];
        public bool twoHanded, canBlock, elite;
        public float walkSpeed = 1.5f, sight = 16f, hearing = 1f, feintChance = 0.12f;
        /// <summary>Animator states for ranged or special attacks.</summary>
        public string windupState = "Cast_Hold", strikeState = "Cast";

        public EnemyTraits Traits(bool champion) => new EnemyTraits
        {
            sight = sight, hearing = hearing, walkSpeed = walkSpeed, runSpeed = speed, canBlock = canBlock,
            elite = elite || champion, ranged = attack == EnemyAttackKind.Bolt || attack == EnemyAttackKind.Spread,
            preferredMin = preferredMin, preferredMax = preferredMax, feintChance = champion ? feintChance * 2f : feintChance,
            attacks = melee
        };
        public int dropGold, dropOrb, dropNone, maxPerWave;
        public float dropGoldMultiplier = 1f;
    }
}
