using System;
using UnityEngine;

namespace LHAN.Combat
{
    public enum Rarity { Starter, Common, Rare, Epic, Legendary }
    public enum WeaponKind { Melee, Ranged }
    // Assets store these as numbers, so a number that is not used any more stays free.
    public enum HitShape { Arc, Circle, ThrustBox, Projectile, ArcThrow }
    public enum EnemyAttackKind { Lunge, Chop, Dash, Bolt, Explode = 5, Slam = 6 }
    public enum BoonEffect
    {
        MaxHp = 0, MaxArmor = 1, MoveSpeed = 3, MeleeDamage = 4, RangedDamage = 5, Magnet = 6, DodgeCharges = 7,
        Crit = 9, Vampire = 13, ArmorRegen = 14, SkillCooldown = 15, Angel = 17, GoldRush = 19
    }

    public enum SfxId
    {
        Swing = 0, HitBone = 1, HitPlayer = 2, ShotBow = 4, Explosion = 6, Coin = 10, DoorClose = 12, DoorOpen, ChestOpen,
        Dodge, EnemySpawn, EnemyDie, BossRoar, UiTick, UiConfirm, SkillRally, Heal
    }

    [Serializable]
    public struct ProjectileSpec
    {
        public GameObject prefab;
        public float speed;
        public float radius;
        public float gravity;
        public float homingTurnRate;
        public float explodeRadius;
        public float lifetime;
        public int pierce;
    }

    public enum SpecialEventKind { BloodAltar, Fountain, Dice, WeaponRack, Ambush, Presents = 6 }
    public enum LootKind { Gold = 0, Potion = 2, Weapon = 3, Boon = 4, Chest = 5, HealthOrb = 7 }
}
