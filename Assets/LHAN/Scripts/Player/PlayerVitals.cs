using System;
using LHAN.Combat;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Player
{
    public sealed class PlayerVitals : MonoBehaviour
    {
        [SerializeField] private Health health;
        [SerializeField, Min(1)] private int maxHp = 6;
        [SerializeField, Min(0)] private int maxArmor = 4;
        [SerializeField, Min(0)] private int maxEnergy = 180;
        [SerializeField, Min(0)] private int dodgeCharges = 2;
        [SerializeField, Min(0f)] private float dodgeRechargeSeconds = 2f;
        [SerializeField, Min(0f)] private float energyRegenOutOfCombat = 3f;
        [SerializeField, Min(0f)] private float hitInvulnerabilitySeconds = 0.8f;

        public Health HealthComponent => health != null ? health : (health = GetComponent<Health>());
        public int MaxHp => maxHp;
        public int Hp => health != null ? health.Current : 0;
        public int Armor => health != null ? health.Armor : 0;
        public int MaxArmor => maxArmor;
        public int Energy => health != null ? health.Energy : 0;
        public int MaxEnergy => maxEnergy;
        public int DodgeChargesAvailable
        {
            get
            {
                int ready = 0;
                for (int i = 0; i < ChargeCount; i++)
                    if (chargeTimes[i] <= Time.time) ready++;
                return ready;
            }
        }
        public bool IsInCombat { get; private set; }
        public float EnergyRegenPerSecond => IsInCombat ? 0f : energyRegenOutOfCombat;

        private readonly float[] chargeTimes = new float[4];
        private Inventory inventory;
        /// <summary>Base charges plus Second Wind.</summary>
        public int ChargeCount
        {
            get
            {
                if (inventory == null) inventory = GetComponent<Inventory>();
                return Mathf.Clamp(dodgeCharges + (inventory != null ? inventory.DodgeChargeBonus : 0), 0, chargeTimes.Length);
            }
        }

        public void SetBaseStats(int hp, int armor, int energy)
        {
            maxHp = Mathf.Max(1, hp);
            maxArmor = Mathf.Max(0, armor);
            maxEnergy = Mathf.Max(0, energy);
        }

        public void RefillDodgeCharges()
        {
            Array.Fill(chargeTimes, 0f);
            DodgeChargesChanged?.Invoke(DodgeChargesAvailable, ChargeCount);
        }
        private float lastDamageTime;
        private bool invulnerable;
        private float energyRegenAccumulator;

        public event Action<int, int> DodgeChargesChanged;
        public event Action<int, int> EnergyChanged;
        public event Action InvulnerabilityStarted;
        public event Action InvulnerabilityEnded;

        private void Awake()
        {
            if (health == null) health = GetComponent<Health>();
            if (health != null)
            {
                health.Damaged += OnHealthDamaged;
                health.Died += OnHealthDied;
            }
            Array.Fill(chargeTimes, 0f);
            lastDamageTime = float.NegativeInfinity;
            invulnerable = false;
        }

        private void OnEnable()
        {
            GameEvents.RunStateChanged += OnRunStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.RunStateChanged -= OnRunStateChanged;
        }

        private void OnRunStateChanged(RunState from, RunState to)
        {
            IsInCombat = to == RunState.RoomCombat || to == RunState.BossFight || to == RunState.BossIntro;
        }

        private void Update()
        {
            if (health == null) return;

            if (invulnerable && Time.time >= lastDamageTime + hitInvulnerabilitySeconds)
            {
                invulnerable = false;
                InvulnerabilityEnded?.Invoke();
            }

            if (!IsInCombat && Time.time >= lastDamageTime + 0.5f)
            {
                // FR-CMB-02: accumulate the fraction so regen is exactly the configured rate per second.
                // (Ceiling each frame gave 1 energy per frame, about 60/s.)
                energyRegenAccumulator += EnergyRegenPerSecond * Time.deltaTime;
                int whole = Mathf.FloorToInt(energyRegenAccumulator);
                if (whole > 0)
                {
                    energyRegenAccumulator -= whole;
                    health.RestoreEnergy(whole);
                }
            }
            else
            {
                energyRegenAccumulator = 0f;
            }

            for (int i = 0; i < chargeTimes.Length; i++)
            {
                if (chargeTimes[i] > Time.time) continue;
                if (chargeTimes[i] != 0f)
                {
                    chargeTimes[i] = 0f;
                    DodgeChargesChanged?.Invoke(DodgeChargesAvailable, ChargeCount);
                }
            }
        }

        public bool TrySpendDodgeCharge()
        {
            // Charges recharge one at a time (GDD §2.7): a new one starts after the latest pending one.
            float latest = Time.time;
            for (int i = 0; i < ChargeCount; i++) latest = Mathf.Max(latest, chargeTimes[i]);
            for (int i = 0; i < ChargeCount; i++)
            {
                if (chargeTimes[i] > Time.time) continue;
                chargeTimes[i] = latest + dodgeRechargeSeconds;
                DodgeChargesChanged?.Invoke(DodgeChargesAvailable, ChargeCount);
                return true;
            }
            return false;
        }

        public float DodgeChargeTimeRemaining(int index)
        {
            if (index < 0 || index >= chargeTimes.Length) return 0f;
            return Mathf.Max(0f, chargeTimes[index] - Time.time);
        }

        public bool TryHeal(int amount)
        {
            if (health == null || !health.IsAlive || amount <= 0) return false;
            health.Heal(amount);
            return true;
        }

        public void GrantTemporaryArmor(int amount, float duration)
        {
            health?.GrantTemporaryArmor(amount, duration);
        }

        public void GrantAngel()
        {
            health?.GrantAngel();
        }

        private void OnHealthDamaged(DamageInfo info)
        {
            lastDamageTime = Time.time;
            invulnerable = true;
            InvulnerabilityStarted?.Invoke();
        }

        /// <summary>Clears per-life state. The PlayerController resets Health to full.</summary>
        public void ResetForNewRun()
        {
            invulnerable = false;
            IsInCombat = false;
            energyRegenAccumulator = 0f;
            lastDamageTime = float.NegativeInfinity;
            Array.Fill(chargeTimes, 0f);
        }

        private void OnHealthDied()
        {
            invulnerable = false;
            IsInCombat = false;
        }
    }
}
