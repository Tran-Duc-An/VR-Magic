using System;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Tracking;
using UnityEngine;

namespace LHAN.Player
{
    public enum DodgeDirection { Left = -1, Right = 1, Back = -2, Forward = 2 }

    public sealed class PlayerStateMachine : MonoBehaviour
    {
        [SerializeField] private PlayerController controller;
        [SerializeField] private PlayerVitals vitals;
        [SerializeField] private HeroSkill heroSkill;
        [SerializeField] private WeaponRunner weaponRunner;
        [SerializeField] private SpellCaster spellCaster;

        public PlayerState State { get; private set; } = PlayerState.Idle;
        public bool IsDead => State == PlayerState.Dead;
        public float DodgeChargeTimeLeft { get; private set; }

        public event Action<PlayerState, PlayerState> StateChanged;

        private float stateSince;
        private float hurtUntil;
        private bool dodgeLocked;
        private int pendingDodgeDir;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            if (vitals == null) vitals = GetComponent<PlayerVitals>();
            if (heroSkill == null) heroSkill = GetComponent<HeroSkill>();
            if (weaponRunner == null) weaponRunner = GetComponent<WeaponRunner>();
            if (spellCaster == null) spellCaster = GetComponent<SpellCaster>();
        }

        private void OnEnable()
        {
            GameEvents.RunStateChanged += OnRunStateChanged;
            GameEvents.DamageDealt += OnDamageDealt;
        }

        private void OnDisable()
        {
            GameEvents.RunStateChanged -= OnRunStateChanged;
            GameEvents.DamageDealt -= OnDamageDealt;
        }

        private void OnRunStateChanged(RunState from, RunState to)
        {
            if (to == RunState.Paused || to == RunState.BoonChoice || to == RunState.Hub ||
                to == RunState.Victory || to == RunState.Death)
                EndCharge();
        }

        private void OnDamageDealt(DamageEvent e)
        {
            if (e.Target is Health h && h.Team == Team.Player && h == vitals?.HealthComponent)
            {
                State = PlayerState.Hurt;
                hurtUntil = Time.time + 0.25f;
                stateSince = Time.time;
                StateChanged?.Invoke(State, State);
            }
        }

        private void Update()
        {
            if (State == PlayerState.Dead) return;

            if (vitals != null && vitals.HealthComponent != null && !vitals.HealthComponent.IsAlive)
            {
                SetState(PlayerState.Dead);
                return;
            }

            if (State == PlayerState.Hurt && Time.time >= hurtUntil)
                SetState(PlayerState.Idle);

            if (dodgeLocked && Time.time >= stateSince + 0.25f)
            {
                dodgeLocked = false;
                if (pendingDodgeDir != 0) TryDodgeInternal(pendingDodgeDir);
                pendingDodgeDir = 0;
            }
        }

        public void SetState(PlayerState next)
        {
            if (State == next) return;
            var previous = State;
            State = next;
            stateSince = Time.time;
            StateChanged?.Invoke(previous, next);
        }

        public bool TrySetDodge(int dir)
        {
            if (State == PlayerState.Dead || State == PlayerState.Interacting ||
                State == PlayerState.Casting || dodgeLocked) return false;
            pendingDodgeDir = dir;
            if (State == PlayerState.Dodging || State == PlayerState.Charging)
            {
                dodgeLocked = true;
                stateSince = Time.time;
                return true;
            }
            return TryDodgeInternal(dir);
        }

        private bool TryDodgeInternal(int dir)
        {
            if (dodgeLocked || State == PlayerState.Dead) return false;
            SetState(PlayerState.Dodging);
            dodgeLocked = true;
            stateSince = Time.time;
            return true;
        }

        public void BeginAttack()
        {
            if (State == PlayerState.Dead || State == PlayerState.Interacting ||
                State == PlayerState.Dodging || State == PlayerState.Casting) return;
            SetState(PlayerState.Attacking);
        }

        public void EndAttack()
        {
            if (State == PlayerState.Attacking) SetState(PlayerState.Idle);
        }

        public void BeginCharge()
        {
            if (State == PlayerState.Dead || State == PlayerState.Interacting ||
                State == PlayerState.Dodging) return;
            SetState(PlayerState.Charging);
        }

        public void EndCharge()
        {
            if (State == PlayerState.Charging) SetState(PlayerState.Idle);
        }

        public void BeginCast()
        {
            if (State == PlayerState.Dead || State == PlayerState.Interacting) return;
            SetState(PlayerState.Casting);
        }

        public void EndCast()
        {
            if (State == PlayerState.Casting) SetState(PlayerState.Idle);
        }

        public void BeginInteract()
        {
            if (State == PlayerState.Dead) return;
            SetState(PlayerState.Interacting);
        }

        public void EndInteract()
        {
            if (State == PlayerState.Interacting) SetState(PlayerState.Idle);
        }

        public float GetSpeedMultiplier()
        {
            return State switch
            {
                PlayerState.Dead => 0f,
                PlayerState.Interacting => 0.3f,
                PlayerState.Casting => 0.5f,
                PlayerState.Charging => 0.8f,
                _ => 1f
            };
        }
    }
}
