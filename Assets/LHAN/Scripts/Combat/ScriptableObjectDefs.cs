using System;
using UnityEngine;

namespace LHAN.Combat
{
    public enum Rarity { Starter, Common, Rare, Epic, Legendary }
    public enum WeaponKind { Melee, Ranged }
    public enum HitShape { Arc, Circle, ThrustBox, Projectile, ArcThrow, Homing }
    public enum StatusKind { Burn, Chill, Freeze, Shock }
    public enum SpellEffectKind { Fireball, Nova, Chain, Meteor, Barrier, Mend }
    public enum EnemyAttackKind { Lunge, Chop, Dash, Bolt, Spread, Explode, Slam }
    public enum BoonEffect
    {
        MaxHp, MaxArmor, MaxEnergy, MoveSpeed, MeleeDamage, RangedDamage, Magnet,
        DodgeCharges, EnergyCostDown, Crit, BurnOnHit, FrostDodge, QuickCharge,
        Vampire, ArmorRegen, SkillCooldown, EchoSpell, Angel, MeleeSpark, GoldRush
    }
    public enum ConsumableKind { Heal, Energy, Armor }

    public enum SfxId
    {
        Swing, HitBone, HitPlayer, ShotWand, ShotBow, Fireball, Explosion,
        FrostCast, Zap, ChargeLoop, Coin, Orb, DoorClose, DoorOpen, ChestOpen,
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

    public enum SpecialEventKind { BloodAltar, Fountain, Dice, WeaponRack, Ambush, Lectern, Presents }
    public enum LootKind { Gold, Orb, Potion, Weapon, Boon, Chest, Spell, HealthOrb }
}
