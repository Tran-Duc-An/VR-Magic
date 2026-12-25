using System;
using LHAN.Audio;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class Inventory : MonoBehaviour
    {
        [SerializeField] private WeaponDef activeWeapon;
        [SerializeField] private WeaponDef secondaryWeapon;
        [SerializeField] private SpellDef spell;
        [SerializeField] private ConsumableDef potion;
        [SerializeField, Range(0, 3)] private int potionCount;
        [SerializeField, Min(0)] private int gold;
        [SerializeField] private Health health;
        private int armorMax = 4;
        private int energyMax = 180;
        private float moveMultiplier = 1f;
        private float meleeDamageBonus, rangedDamageBonus;
        private float critBonus;
        private float projectileSpeedMultiplier = 1f;
        private float magnetMultiplier = 1f;
        private int dodgeChargeBonus;
        private bool burnOnHit, frostDodge, echoSpell, meleeSpark;
        private bool angelGranted;
        private int vampireKillCounter;
        private float armorRegenDelay = 2.5f, armorRegenInterval = 0.8f;
        private float skillCooldownMultiplier = 1f, quickChargeMultiplier = 1f;

        public WeaponDef ActiveWeapon => activeWeapon;
        public WeaponDef SecondaryWeapon => secondaryWeapon;
        public SpellDef Spell => spell;
        public ConsumableDef Potion => potion;
        public int PotionCount => potionCount;
        public int Gold => gold;
        public Health Vitals => health != null ? health : (health = GetComponent<Health>());
        public float MoveMultiplier => moveMultiplier;
        public float CritChance => Mathf.Clamp01(0.05f + critBonus + (activeWeapon != null ? activeWeapon.critBonus : 0f));
        public float ProjectileSpeedMultiplier => projectileSpeedMultiplier;
        public float MagnetMultiplier => magnetMultiplier;
        public int DodgeChargeBonus => dodgeChargeBonus;
        public bool BurnOnHit => burnOnHit;
        public bool FrostDodge => frostDodge;
        public bool EchoSpell => echoSpell;
        public bool MeleeSpark => meleeSpark;
        public bool AngelAvailable => angelGranted;
        public float SkillCooldownMultiplier => skillCooldownMultiplier;
        public float QuickChargeMultiplier => quickChargeMultiplier;
        public float ArmorRegenDelay => armorRegenDelay;
        public float ArmorRegenInterval => armorRegenInterval;
        public event Action<WeaponDef, WeaponDef> WeaponsChanged;
        public event Action<SpellDef> SpellChanged;
        public event Action<int> GoldChanged;
        public event Action<ConsumableDef, int> PotionChanged;
        public event Action<Vector3> FrostDodgeRequested;

        private WeaponDef startActive, startSecondary;
        private SpellDef startSpell;
        private ConsumableDef startPotion;
        private int startPotionCount, startGold;

        private int baseArmor = 4, baseEnergy = 180;
        /// <summary>Free Refill: energy costs are zero while set.</summary>
        public bool FreeEnergy { get; set; }

        /// <summary>The selected hero's start loadout (GDD §2.20); applied by ResetForNewRun.</summary>
        public void SetStartLoadout(WeaponDef active, WeaponDef secondary, SpellDef startingSpell, int armor, int energy)
        {
            startActive = active;
            startSecondary = secondary;
            startSpell = startingSpell;
            baseArmor = armor;
            baseEnergy = energy;
        }

        private void Awake()
        {
            // Inspector values are the starting loadout; remember them for ResetForNewRun.
            startActive = activeWeapon;
            startSecondary = secondaryWeapon;
            startSpell = spell;
            startPotion = potion;
            startPotionCount = potionCount;
            startGold = gold;
        }

        /// <summary>Puts the weapon of this kind in hand (loadout preview).</summary>
        public void Hold(WeaponKind kind)
        {
            if (activeWeapon != null && activeWeapon.kind != kind && secondaryWeapon != null && secondaryWeapon.kind == kind) SwapWeapons();
        }

        /// <summary>FR-RUN-06: a new run starts with the starting loadout, no gold and no boon effects.</summary>
        public void ResetForNewRun()
        {
            activeWeapon = startActive;
            secondaryWeapon = startSecondary;
            spell = startSpell;
            potion = startPotion;
            potionCount = startPotionCount;
            gold = startGold;

            armorMax = baseArmor;
            energyMax = baseEnergy;
            FreeEnergy = false;
            moveMultiplier = 1f;
            meleeDamageBonus = 0f;
            rangedDamageBonus = 0f;
            critBonus = 0f;
            projectileSpeedMultiplier = 1f;
            magnetMultiplier = 1f;
            dodgeChargeBonus = 0;
            burnOnHit = false;
            frostDodge = false;
            echoSpell = false;
            meleeSpark = false;
            angelGranted = false;
            vampireKillCounter = 0;
            vampireEveryKills = 0;
            armorRegenDelay = 2.5f;
            armorRegenInterval = 0.8f;
            skillCooldownMultiplier = 1f;
            quickChargeMultiplier = 1f;
            energyCostReduction = 0;
            roomClearGoldMultiplier = 1f;
            shopPriceMultiplier = 1f;

            WeaponsChanged?.Invoke(activeWeapon, secondaryWeapon);
            SpellChanged?.Invoke(spell);
            PotionChanged?.Invoke(potion, potionCount);
            GoldChanged?.Invoke(gold);
            GameEvents.RaiseGoldChanged(gold);
        }

        private void OnEnable() => LHAN.Core.GameEvents.EnemyKilled += OnEnemyKilled;
        private void OnDisable() => LHAN.Core.GameEvents.EnemyKilled -= OnEnemyKilled;

        private void OnEnemyKilled(EnemyKilledEvent eventData)
        {
            if (vampireEveryKills <= 0 || Vitals == null) return;
            vampireKillCounter++;
            if (vampireKillCounter >= vampireEveryKills)
            {
                vampireKillCounter = 0;
                Vitals.Heal(1);
            }
        }

        public float DamageMultiplier(WeaponKind kind) => 1f;
        public int DamageBonus(WeaponKind kind)
            => Mathf.RoundToInt(kind == WeaponKind.Melee ? meleeDamageBonus : rangedDamageBonus);

        public void SetWeapons(WeaponDef active, WeaponDef secondary)
        {
            activeWeapon = active;
            secondaryWeapon = secondary;
            WeaponsChanged?.Invoke(activeWeapon, secondaryWeapon);
        }

        public bool Equip(WeaponDef weapon, bool makeActive = true)
        {
            if (weapon == null) return false;
            if (activeWeapon == null) { activeWeapon = weapon; WeaponsChanged?.Invoke(activeWeapon, secondaryWeapon); return true; }
            if (secondaryWeapon == null) { secondaryWeapon = weapon; WeaponsChanged?.Invoke(activeWeapon, secondaryWeapon); return true; }
            if (makeActive)
            {
                secondaryWeapon = activeWeapon;
                activeWeapon = weapon;
            }
            else secondaryWeapon = weapon;
            WeaponsChanged?.Invoke(activeWeapon, secondaryWeapon);
            return true;
        }

        public void SwapWeapons()
        {
            (activeWeapon, secondaryWeapon) = (secondaryWeapon, activeWeapon);
            WeaponsChanged?.Invoke(activeWeapon, secondaryWeapon);
        }

        public void SetSpell(SpellDef value)
        {
            spell = value;
            SpellChanged?.Invoke(spell);
        }

        public int EnergyCostDown => energyCostReduction;

        public bool ConsumeEnergy(int amount)
            => FreeEnergy || (Vitals != null && Vitals.SpendEnergy(Mathf.Max(0, amount)));

        public void RestoreEnergy(int amount) => Vitals?.RestoreEnergy(Mathf.Max(0, amount));

        public bool AddGold(int amount)
        {
            if (amount > 0 && RunManager.Instance != null) RunManager.Instance.Context.Stats.goldEarned += amount;
            gold = Mathf.Max(0, gold + amount);
            GoldChanged?.Invoke(gold);
            GameEvents.RaiseGoldChanged(gold);
            return true;
        }

        public bool SpendGold(int amount)
        {
            if (amount < 0 || gold < amount) return false;
            gold -= amount;
            GoldChanged?.Invoke(gold);
            GameEvents.RaiseGoldChanged(gold);
            return true;
        }

        public bool AddPotion(ConsumableDef item, int count = 1)
        {
            if (item == null || count <= 0) return false;
            if (potion != item) { potion = item; potionCount = 0; }
            potionCount = Mathf.Min(3, potionCount + count);
            PotionChanged?.Invoke(potion, potionCount);
            return true;
        }

        public bool UsePotion()
        {
            if (potion == null || potionCount <= 0 || Vitals == null) return false;
            Vitals.Heal(potion.heal);
            Vitals.RestoreEnergy(potion.energy);
            if (potion.armorFill > 0) Vitals.FillArmor(armorMax);
            if (potion.tempArmor > 0) Vitals.GrantTemporaryArmor(potion.tempArmor, potion.tempDuration);
            potionCount--;
            PotionChanged?.Invoke(potion, potionCount);
            AudioManager.Instance?.Play(SfxId.Heal, transform.position);
            return true;
        }

        public void ApplyBoon(BoonDef boon)
        {
            if (boon == null) return;
            switch (boon.effect)
            {
                case BoonEffect.MaxHp:
                    if (Vitals != null) { Vitals.Max += Mathf.RoundToInt(boon.value); Vitals.Heal(Mathf.RoundToInt(boon.value2)); }
                    break;
                case BoonEffect.MaxArmor:
                    armorMax += Mathf.RoundToInt(boon.value);
                    Vitals?.SetArmorMaximum(armorMax);
                    Vitals?.AddArmor(Mathf.RoundToInt(boon.value));
                    break;
                case BoonEffect.MaxEnergy:
                    energyMax += Mathf.RoundToInt(boon.value);
                    if (Vitals != null) Vitals.MaxEnergy = energyMax;
                    Vitals?.RestoreEnergy(Mathf.RoundToInt(boon.value2));
                    break;
                case BoonEffect.MoveSpeed: moveMultiplier *= boon.value; break;
                case BoonEffect.MeleeDamage: meleeDamageBonus += boon.value; break;
                case BoonEffect.RangedDamage: rangedDamageBonus += boon.value; projectileSpeedMultiplier *= boon.value2; break;
                case BoonEffect.Magnet: magnetMultiplier *= boon.value; break;
                case BoonEffect.DodgeCharges: dodgeChargeBonus += Mathf.RoundToInt(boon.value); break;
                case BoonEffect.Crit: critBonus += boon.value; break;
                case BoonEffect.BurnOnHit: burnOnHit = true; break;
                case BoonEffect.FrostDodge: frostDodge = true; break;
                case BoonEffect.QuickCharge: quickChargeMultiplier = boon.value; break;
                case BoonEffect.Vampire: vampireEveryKills = Mathf.Max(1, Mathf.RoundToInt(boon.value)); break;
                case BoonEffect.ArmorRegen:
                    armorRegenDelay = boon.value;
                    armorRegenInterval = boon.value2;
                    Vitals?.SetArmorRegeneration(armorRegenDelay, armorRegenInterval);
                    break;
                case BoonEffect.EnergyCostDown: energyCostReduction += Mathf.RoundToInt(boon.value); break;
                case BoonEffect.SkillCooldown: skillCooldownMultiplier = boon.value; break;
                case BoonEffect.EchoSpell: echoSpell = true; break;
                case BoonEffect.Angel:
                    if (!angelGranted) { angelGranted = true; Vitals?.GrantAngel(); }
                    break;
                case BoonEffect.MeleeSpark: meleeSpark = true; break;
                case BoonEffect.GoldRush: roomClearGoldMultiplier *= boon.value; shopPriceMultiplier *= boon.value2; break;
            }
        }

        private int energyCostReduction;
        private float roomClearGoldMultiplier = 1f;
        private float shopPriceMultiplier = 1f;
        private int vampireEveryKills;
        public int EffectiveEnergyCost(int baseCost) => Mathf.Max(0, baseCost - energyCostReduction);
        public int ScaleRoomClearGold(int baseAmount) => Mathf.RoundToInt(baseAmount * roomClearGoldMultiplier);
        public int AdjustShopPrice(int price) => Mathf.Max(0, Mathf.CeilToInt(price * shopPriceMultiplier));
        public void NotifyDodge(Vector3 position)
        {
            if (frostDodge) FrostDodgeRequested?.Invoke(position);
        }
    }
}
