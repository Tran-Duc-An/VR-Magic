using System;
using System.Collections;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class Health : MonoBehaviour, IDamageable
    {
        [SerializeField] private Team team = LHAN.Combat.Team.Enemy;
        [SerializeField, Min(1)] private int max = 6;
        [SerializeField, Min(0)] private int armor;
        [SerializeField, Min(0)] private int energy;
        [SerializeField, Min(0)] private int maxEnergy = 180;
        [SerializeField] private bool usePlayerInvulnerability;
        [SerializeField] private float invulnerabilitySeconds = 0.5f;
        private float invulnerableUntil;
        private float lastDamageAt;
        private float nextArmorRegenAt;
        private float armorRegenDelay = 2.5f;
        private float armorRegenInterval = 0.8f;
        private int maxArmor = 4;
        private bool angelAvailable;

        /// <summary>Returns true to block a hit (Iron Curtain).</summary>
        public Func<DamageInfo, bool> DamageFilter { get; set; }

        /// <summary>A dash protects against arrows and blasts only. Against a blade, only position and stance help (§2.21).</summary>
        public void GrantDashProtection(float seconds) => dashUntil = Mathf.Max(dashUntil, Time.time + seconds);
        private float dashUntil;

        public void GrantInvulnerability(float seconds)
            => invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds);

        public int Max { get => max; set { max = Mathf.Max(1, value); Current = Mathf.Min(Current, max); RaiseVitals(); } }
        public int Current { get; private set; }
        public int Armor { get => armor; private set => armor = Mathf.Max(0, value); }
        /// <summary>Current armor maximum, including boon increases.</summary>
        public int MaxArmor => maxArmor;
        public int Energy { get => energy; private set => energy = Mathf.Max(0, value); }
        public int MaxEnergy { get => maxEnergy; set { maxEnergy = Mathf.Max(0, value); Energy = Mathf.Min(Energy, maxEnergy); RaiseVitals(); } }
        public Team Team => team;
        public bool IsAlive => Current > 0;
        public event Action<DamageInfo> Damaged;
        public event Action Died;
        public event Action<int, int> HealthChanged;

        private void Awake()
        {
            Current = max;
            RaiseVitals();
        }

        private void Update()
        {
            if (team != LHAN.Combat.Team.Player || !IsAlive || Armor >= maxArmor || Time.time < nextArmorRegenAt) return;
            Armor = Mathf.Min(maxArmor, Armor + 1);
            nextArmorRegenAt = Time.time + Mathf.Max(0.05f, armorRegenInterval);
            RaiseVitals();
        }

        public void Configure(Team owner, int maxHealth, int armorPips = 0, int energyPoints = 0)
        {
            team = owner;
            max = Mathf.Max(1, maxHealth);
            Current = max;
            Armor = armorPips;
            Energy = energyPoints;
            maxEnergy = Mathf.Max(maxEnergy, energyPoints);
            usePlayerInvulnerability = owner == LHAN.Combat.Team.Player;
            RaiseVitals();
        }

        public bool SpendEnergy(int amount)
        {
            amount = Mathf.Max(0, amount);
            if (Energy < amount) return false;
            Energy -= amount;
            RaiseVitals();
            return true;
        }

        public void RestoreEnergy(int amount)
        {
            Energy = Mathf.Min(MaxEnergy, Energy + Mathf.Max(0, amount));
            RaiseVitals();
        }

        public void AddArmor(int amount, bool canExceedMax = false)
        {
            Armor = canExceedMax ? Armor + Mathf.Max(0, amount) : Mathf.Min(maxArmor, Armor + Mathf.Max(0, amount));
            RaiseVitals();
        }

        public void GrantTemporaryArmor(int amount, float duration)
        {
            AddArmor(amount, true);
            if (duration > 0f) StartCoroutine(RemoveArmorAfter(amount, duration));
        }

        private IEnumerator RemoveArmorAfter(int amount, float duration)
        {
            yield return new WaitForSeconds(duration);
            Armor = Mathf.Max(0, Armor - Mathf.Max(0, amount));
            RaiseVitals();
        }

        public void FillArmor(int maxArmor = 4)
        {
            this.maxArmor = Mathf.Max(0, maxArmor);
            Armor = this.maxArmor;
            RaiseVitals();
        }

        public void SetArmorMaximum(int value)
        {
            maxArmor = Mathf.Max(0, value);
            Armor = Mathf.Min(Armor, maxArmor);
            RaiseVitals();
        }

        public void SetArmorRegeneration(float delay, float interval)
        {
            armorRegenDelay = Mathf.Max(0f, delay);
            armorRegenInterval = Mathf.Max(0.05f, interval);
        }

        public void GrantAngel() => angelAvailable = true;

        public void Heal(int amount)
        {
            if (!IsAlive) return;
            Current = Mathf.Min(Max, Current + Mathf.Max(0, amount));
            RaiseVitals();
        }

        public bool SacrificeHealth(int amount, int minimumRemaining = 1)
        {
            amount = Mathf.Max(0, amount);
            if (!IsAlive || Current - amount < Mathf.Max(1, minimumRemaining)) return false;
            Current -= amount;
            RaiseVitals();
            return true;
        }

        public void ApplyDamage(in DamageInfo info)
        {
            if (!IsAlive || info.Amount <= 0) return;
            if (usePlayerInvulnerability && Time.time < invulnerableUntil) return;
            if (Time.time < dashUntil && info.Kind != DamageKind.Melee) return;

            if (DamageFilter != null && DamageFilter(info)) return;

            lastDamageAt = Time.time;
            nextArmorRegenAt = lastDamageAt + armorRegenDelay;
            int remaining = info.Amount;
            int absorbed = Mathf.Min(Armor, remaining);
            Armor -= absorbed;
            remaining -= absorbed;
            if (usePlayerInvulnerability && angelAvailable && remaining >= Current)
            {
                angelAvailable = false;
                Current = Mathf.Min(Max, 2);
                invulnerableUntil = Time.time + 2f;
            }
            else
            {
                Current = Mathf.Max(0, Current - remaining);
                if (usePlayerInvulnerability) invulnerableUntil = Time.time + invulnerabilitySeconds;
            }

            Damaged?.Invoke(info);
            GameEvents.RaiseDamageDealt(new DamageEvent { Target = this, Amount = info.Amount });
            RaiseVitals();
            if (Current == 0) Died?.Invoke();
        }

        private void RaiseVitals()
        {
            HealthChanged?.Invoke(Current, Max);
            if (team == LHAN.Combat.Team.Player)
                GameEvents.RaiseVitalsChanged(new VitalsSnapshot
                {
                    Hp = Current, MaxHp = Max, Armor = Armor, Energy = Energy
                });
        }
    }
}
