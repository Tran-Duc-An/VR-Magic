using LHAN.Combat;
using LHAN.Core;
using LHAN.Tracking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LHAN.Player
{
    /// <summary>GDD §2.22: duck, jump, block and the stamina they cost.</summary>
    public sealed class PlayerDefense : MonoBehaviour, IMeleeDefender
    {
        public const float MaxStamina = 100f;
        public const float RegenPerSecond = 20f;
        public const float RegenDelay = 0.9f;
        public const float DuckSeconds = 0.75f;
        public const float DuckCost = 8f;
        public const float JumpCost = 12f;
        public const float JumpSeconds = 0.62f;
        public const float JumpHeight = 0.75f;
        public const float GuardBreakSeconds = 0.8f;

        private FighterAnimator fighter;
        private PlayerController controller;
        private WeaponRunner weapon;
        private TrackingInputHub hub;
        private float regenAt, duckUntil, jumpStarted = -10f, staggeredUntil;
        private readonly Parry parry = new Parry();
        /// <summary>The held guard was given up for an attack and comes back after it.</summary>
        private bool guardSpent;
        private bool bodyGuard;
        private bool blockHeld, blockShown, duckShown, exhaustedLock;

#if UNITY_EDITOR
        /// <summary>Lets the playtest bot hold a block.</summary>
        public bool BotBlock { get; set; }
#endif
        public float Stamina { get; private set; } = MaxStamina;
        public bool Ducking => Time.time < duckUntil;
        public bool Airborne => Time.time < jumpStarted + JumpSeconds;
        /// <summary>The feet are high enough to clear a low sweep.</summary>
        public bool Clear => JumpOffset > 0.25f;
        public bool Blocking { get; private set; }
        public bool Staggered => Time.time < staggeredUntil;
        public float JumpOffset
        {
            get
            {
                float t = (Time.time - jumpStarted) / JumpSeconds;
                return t < 0f || t > 1f ? 0f : 4f * JumpHeight * t * (1f - t);
            }
        }

        public bool CanRiposte => parry.CanRiposte(Time.time);
        /// <summary>
        /// Keys may attack out of a block at any time. Hands held up before a camera twitch, so there only a blow that was just
        /// stopped opens the way.
        /// </summary>
        public bool CanAttackFromGuard => !Staggered && (!Blocking || !bodyGuard || CanRiposte);

        /// <summary>A swing starts. Returns true for a riposte.</summary>
        public bool StartSwing(AttackType type)
        {
            bool blocking = Blocking, riposte = parry.Attack(type, blocking, Time.time);
            if (riposte) CombatEvents.RaisePlayerParried(false, transform.position);
            if (blockHeld) guardSpent = true;
            Blocking = blockShown = false;
            return riposte;
        }

        public float MoveMultiplier => Staggered ? 0.2f : Ducking ? 0.45f : Blocking ? 0.55f : 1f;

        public Stance CurrentStance => new Stance
        {
            Position = transform.position, Forward = transform.forward, Ducking = Ducking, Airborne = Clear,
            Blocking = Blocking || parry.StillUp(Time.time), Stamina = Stamina,
            Warded = parry.Warded(Time.time), Countering = parry.Countering(Time.time), CounterType = parry.CounterType
        };

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
            weapon = GetComponent<WeaponRunner>();
            fighter = GetComponent<FighterAnimator>();
        }

        private void OnDisable() => Subscribe(null);

        private void Subscribe(TrackingInputHub next)
        {
            if (hub != null) hub.Defense.Requested -= OnBodyDefense;
            hub = next;
            if (hub != null) hub.Defense.Requested += OnBodyDefense;
        }

        private void OnBodyDefense(BodyDefense move)
        {
            if (move == BodyDefense.Duck) TryDuck();
            else TryJump();
        }

        private static bool InPlay
        {
            get
            {
                var run = RunManager.Instance;
                return run == null || run.State == RunState.FloorPlay || run.State == RunState.RoomCombat || run.State == RunState.BossFight;
            }
        }

        private void Update()
        {
            if (hub == null && TrackingInputHub.Instance != null) Subscribe(TrackingInputHub.Instance);
            if (Time.time >= regenAt && !Blocking) Stamina = Mathf.Min(MaxStamina, Stamina + RegenPerSecond * Time.deltaTime);
            if (exhaustedLock && Stamina >= MeleeRules.LightBlockCost) exhaustedLock = false;

            var keys = LHAN.Core.UiInputGate.Keyboard;
            var mouse = LHAN.Core.UiInputGate.Mouse;
            bool wantBlock = false;
            if (InPlay)
            {
                if (keys != null)
                {
                    if (keys.xKey.wasPressedThisFrame || keys.leftCtrlKey.wasPressedThisFrame) TryDuck();
                    else if (Ducking && (keys.xKey.isPressed || keys.leftCtrlKey.isPressed)) duckUntil = Mathf.Max(duckUntil, Time.time + 0.1f);
                    if (keys.spaceKey.wasPressedThisFrame) TryJump();
                    wantBlock = keys.cKey.isPressed || keys.kKey.isPressed;
                }
                wantBlock |= mouse != null && mouse.middleButton.isPressed;
                bodyGuard = !wantBlock && hub != null && hub.Defense.BlockHeld;
                wantBlock |= bodyGuard;
            }
#if UNITY_EDITOR
            wantBlock |= BotBlock;
#endif
            SetBlock(wantBlock);
            if (duckShown && !Ducking) { duckShown = false; if (!Blocking) fighter?.Release(); }
        }

        public bool SetBlock(bool wanted)
        {
            blockHeld = wanted;
            if (!wanted || weapon == null || weapon.Phase == WeaponRunner.SwingPhase.None) guardSpent = false;
            bool can = wanted && !guardSpent && !exhaustedLock && !Staggered && !Airborne && controller != null && controller.IsAlive
                && controller.State != PlayerState.Dodging && (weapon == null || !weapon.Committed);
            Blocking = can;
            if (Blocking && !blockShown)
            {
                blockShown = true;
                weapon?.CancelWindup();
                fighter?.PlayHanded("Block", 0.9f, upperOnly: true, holdLast: true);
            }
            else if (Blocking) fighter?.HoldUpper(0.2f);
            else blockShown = false;
            return Blocking;
        }

        public bool TryDuck()
        {
            if (Ducking || Airborne || Staggered || !Spend(DuckCost)) return false;
            duckUntil = Time.time + DuckSeconds;
            duckShown = true;
            fighter?.PlayHanded("Duck", 0.9f, holdLast: true);
            return true;
        }

        public bool TryJump()
        {
            if (Airborne || Staggered || controller == null || controller.State == PlayerState.Dodging || !Spend(JumpCost)) return false;
            duckUntil = 0f;
            jumpStarted = Time.time;
            fighter?.Play("Jump", JumpSeconds + 0.15f);
            return true;
        }

        public bool Spend(float cost)
        {
            if (Stamina < cost) return false;
            Stamina -= cost;
            regenAt = Time.time + RegenDelay;
            return true;
        }

        public void ResetForNewRun()
        {
            Stamina = MaxStamina;
            duckUntil = staggeredUntil = regenAt = 0f;
            jumpStarted = -10f;
            Blocking = blockShown = duckShown = exhaustedLock = guardSpent = false;
            parry.Clear();
        }

        public void OnMeleeResolved(HitOutcome outcome, in MeleeAttack attack, Vector3 attackerPosition)
        {
            if (outcome == HitOutcome.Blocked || outcome == HitOutcome.Countered)
            {
                // Stopped by the attack that is already on its way: that attack goes on.
                if (parry.Stopped(outcome, Blocking, Time.time))
                {
                    if (outcome == HitOutcome.Countered) CombatEvents.RaisePlayerParried(true, transform.position);
                    return;
                }
                Spend(attack.BlockCost);
                if (!Blocking) return;
                fighter?.PlayHanded("BlockHit", 0.35f, upperOnly: true);
                blockShown = false;
                controller?.Push(transform.position - attackerPosition, attack.heavy ? 0.9f : 0.35f);
            }
            else if (outcome == HitOutcome.GuardBroken)
            {
                Stamina = 0f;
                regenAt = Time.time + RegenDelay;
                exhaustedLock = true;
                Stagger(GuardBreakSeconds);
            }
        }

        public void Stagger(float seconds)
        {
            staggeredUntil = Time.time + seconds;
            Blocking = blockShown = false;
            parry.Clear();
            weapon?.CancelWindup();
            fighter?.Play("Stagger", seconds);
        }
    }
}
