using System.Collections;
using LHAN.Audio;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Combat
{
    public abstract class BossBrain : MonoBehaviour, IAimTarget, IDamageable
    {
        [SerializeField] private Transform aimPoint;
        [SerializeField] private Health health;
        private Coroutine phaseRoutine;
        private float invulnerableUntil;
        private Transform playerTransform;
        private IDamageable player;
        private bool defeated;
        private FighterAnimator fighter;
        private float vulnerableUntil;
        private Vector3 lastPosition;

        public BossDef Def;
        public int Phase { get; private set; }
        public Transform AimPoint => aimPoint != null ? aimPoint : transform;
        public Health Vitals => health;
        public string DisplayName => Def != null ? Def.nameLine : name;
        public bool IsAlive => !defeated && health != null && health.IsAlive;
        public float AimPriority => 2f;
        public Team Team => LHAN.Combat.Team.Enemy;
        protected Health BossHealth => health;
        protected Transform PlayerTransform => playerTransform;
        protected IDamageable Player => player;
        protected abstract IEnumerator PhaseLoop(int phase);
        protected FighterAnimator Fighter => fighter;
        /// <summary>Phase 3 is faster, but never faster than a player can read.</summary>
        protected float Tempo => Phase == 3 ? 0.85f : 1f;
        /// <summary>The blow being wound up, and when it lands; for tests and tools.</summary>
        public MeleeAttack CurrentAttack { get; private set; }
        public float LandsAt { get; private set; } = -1f;
        public bool Vulnerable => Time.time < vulnerableUntil;

        /// <summary>Walks up to the player, turning all the time, until close enough or out of patience.</summary>
        protected IEnumerator Approach(float distance, float speed, float patience = 3f)
        {
            for (float t = 0f; t < patience && IsAlive; t += Time.deltaTime)
            {
                if (playerTransform == null) { yield return null; continue; }
                Vector3 delta = playerTransform.position - transform.position;
                delta.y = 0f;
                if (delta.magnitude <= distance) yield break;
                MoveTowardPlayer(speed);
                yield return null;
            }
        }

        /// <summary>One readable blow by the shared melee rules. A block or a clean miss leaves the boss open.</summary>
        protected IEnumerator Swing(MeleeAttack attack, float openAfterMiss = 0.4f)
        {
            float windup = Mathf.Max(attack.heavy ? EnemyBrain.MinHeavyWindup : EnemyBrain.MinWindup, attack.windup * Tempo);
            CurrentAttack = attack;
            LandsAt = Time.time + windup + attack.strike * MeleeRules.OverheadLands;
            fighter?.Windup(attack.type, windup);
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                if (windup - t > EnemyBrain.CommitSeconds) TurnToPlayer(170f);
                yield return null;
            }
            fighter?.Strike(attack.type, attack.strike);
            var outcome = HitOutcome.Miss;
            bool landed = false;
            for (float t = 0f; t < attack.strike; t += Time.deltaTime)
            {
                if (attack.lunge > 0f && t < attack.strike * 0.6f) Advance(transform.forward * (attack.lunge * Time.deltaTime / (attack.strike * 0.6f)));
                float next = (t + Time.deltaTime) / attack.strike;
                if (!landed && playerTransform != null && MeleeRules.Meets(attack.type, t / attack.strike, next, attack.reach,
                        transform.position, transform.forward, playerTransform.position)) { landed = true; outcome = Land(attack); }
                yield return null;
            }
            float recovery = attack.recovery;
            if (outcome == HitOutcome.Miss || outcome == HitOutcome.Blocked || outcome == HitOutcome.Countered)
            {
                recovery += openAfterMiss + (outcome == HitOutcome.Countered ? 0.3f : 0f);
                vulnerableUntil = Time.time + recovery;
            }
            fighter?.Recover(attack.type, recovery);
            yield return new WaitForSeconds(recovery);
        }

        private HitOutcome Land(in MeleeAttack attack)
        {
            FindPlayer();
            if (playerTransform == null || player == null || !player.IsAlive) return HitOutcome.Miss;
            var defender = playerTransform.GetComponent<IMeleeDefender>();
            var stance = defender != null ? defender.CurrentStance
                : new Stance { Position = playerTransform.position, Forward = playerTransform.forward };
            var outcome = MeleeRules.Resolve(attack.type, attack.heavy, attack.reach, transform.position, transform.forward, stance);
            defender?.OnMeleeResolved(outcome, attack, transform.position);
            if (outcome == HitOutcome.Hit || outcome == HitOutcome.GuardBroken)
                player.ApplyDamage(new DamageInfo(attack.damage, LHAN.Combat.Team.Enemy, DamageKind.Melee, playerTransform.position + Vector3.up,
                    (playerTransform.position - transform.position).normalized, attack.knockback, false,
                    MeleeRules.SwingDirection(attack.type, transform.forward)));
            return outcome;
        }

        protected void TurnToPlayer(float degreesPerSecond)
        {
            FindPlayer();
            if (playerTransform == null) return;
            Vector3 direction = playerTransform.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), degreesPerSecond * Time.deltaTime);
        }

        /// <summary>Moves unless a wall is in the way; returns false when blocked.</summary>
        protected bool Advance(Vector3 step)
        {
            int mask = LayerMask.GetMask("LHAN_Wall", "LHAN_Cover", "Wall", "Cover");
            if (step.sqrMagnitude > 1e-8f && Physics.SphereCast(transform.position + Vector3.up * 0.8f, 0.45f, step.normalized, out _,
                    step.magnitude + 0.1f, mask, QueryTriggerInteraction.Ignore)) return false;
            transform.position += step;
            return true;
        }

        /// <summary>Leaves the boss open for a while (a charge that met a wall).</summary>
        protected IEnumerator Stunned(float seconds)
        {
            vulnerableUntil = Time.time + seconds;
            fighter?.Play("Stagger", seconds);
            yield return new WaitForSeconds(seconds);
        }

        protected virtual void Awake()
        {
            if (health == null) health = GetComponent<Health>();
            if (health == null) health = gameObject.AddComponent<Health>();
            if (aimPoint == null) aimPoint = transform;
            health.Died += OnDeath;
            fighter = GetComponent<FighterAnimator>();
            if (fighter == null && GetComponentInChildren<Animator>() != null) fighter = gameObject.AddComponent<FighterAnimator>();
            lastPosition = transform.position;
        }

        protected virtual void OnEnable() => AimTargets.Register(this);
        protected virtual void OnDisable() => AimTargets.Unregister(this);

        protected virtual void Start()
        {
            if (Def != null)
            {
                health.Configure(LHAN.Combat.Team.Enemy, Mathf.Max(1, Def.hp));
                SetPhase(1);
            }
        }

        protected virtual void Update()
        {
            if (defeated) return;
            if (Time.deltaTime > 0f)
                fighter?.SetMove(Vector3.ClampMagnitude(transform.InverseTransformVector((transform.position - lastPosition) / Time.deltaTime), 6f));
            lastPosition = transform.position;
            FindPlayer();
            if (!health.IsAlive) { OnDeath(); return; }
            float fraction = health.Current / (float)Mathf.Max(1, health.Max);
            float[] thresholds = Def != null && Def.phaseThresholds != null && Def.phaseThresholds.Length >= 2
                ? Def.phaseThresholds : new[] { 0.6f, 0.25f };
            if (Phase == 1 && fraction <= thresholds[0]) SetPhase(2);
            else if (Phase == 2 && fraction <= thresholds[1]) SetPhase(3);
        }

        public virtual void ApplyDamage(in DamageInfo info)
        {
            if (!IsAlive || info.Source == LHAN.Combat.Team.Enemy || Time.time < invulnerableUntil) return;
            // §2.15: hurt more while open after a miss, a block or a wall.
            fighter?.Flinch(info, 0.5f); // a big man barely moves
            health.ApplyDamage(Vulnerable ? info.WithAmount(Mathf.CeilToInt(info.Amount * 1.5f)) : info);
        }

        protected void SetPhase(int phase)
        {
            if (defeated || phase == Phase) return;
            Phase = Mathf.Clamp(phase, 1, 3);
            if (phaseRoutine != null) StopCoroutine(phaseRoutine);
            phaseRoutine = StartCoroutine(BeginPhaseAfterRoar(Phase));
        }

        private IEnumerator BeginPhaseAfterRoar(int phase)
        {
            if (phase > 1)
            {
                invulnerableUntil = Time.time + 1.5f;
                AudioManager.Instance?.Play(SfxId.BossRoar, transform.position);
                fighter?.Play("Roar", 1.5f);
                // A shove that respects walls; writing the position could put the player inside one.
                if (playerTransform != null && playerTransform.TryGetComponent(out WeaponRunner.PlayerControllerLink link))
                    link.Push(playerTransform.position - transform.position, 4f);
                yield return new WaitForSeconds(1.5f);
            }
            if (IsAlive) yield return PhaseLoop(phase);
        }

        protected void DealPlayerDamage(int amount, DamageKind kind, Vector3 point, Vector3 direction)
        {
            FindPlayer();
            if (player == null || !player.IsAlive) return;
            player.ApplyDamage(new DamageInfo(amount, LHAN.Combat.Team.Enemy, kind, point, direction, 0f, false));
        }

        protected void DamagePlayerArea(Vector3 centre, float radius, int amount)
        {
            FindPlayer();
            if (playerTransform != null && Vector3.Distance(playerTransform.position, centre) <= radius)
                DealPlayerDamage(amount, DamageKind.Melee, playerTransform.position + Vector3.up,
                    (playerTransform.position - centre).normalized);
        }

        protected void FacePlayer()
        {
            FindPlayer();
            if (playerTransform == null) return;
            Vector3 direction = playerTransform.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(direction);
        }

        protected void MoveTowardPlayer(float speed)
        {
            FindPlayer();
            if (playerTransform == null) return;
            Vector3 delta = playerTransform.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.001f) return;
            Advance(delta.normalized * speed * Time.deltaTime);
            TurnToPlayer(260f);
        }

        private void FindPlayer()
        {
            if (playerTransform != null && player != null && player.IsAlive) return;
            var all = FindObjectsByType<Health>(FindObjectsSortMode.None);
            foreach (var target in all)
            {
                if (target == null || target.Team != LHAN.Combat.Team.Player || !target.IsAlive) continue;
                playerTransform = target.transform;
                player = target;
                break;
            }
        }

        private void OnDeath()
        {
            if (defeated) return;
            defeated = true;
            if (phaseRoutine != null) StopCoroutine(phaseRoutine);
            Fall();
            AimTargets.Unregister(this);
            AudioManager.Instance?.Play(SfxId.EnemyDie, transform.position);
            // A campaign battle has its own ending.
            if (LHAN.Campaign.WarDirector.Current != null) LHAN.Campaign.WarDirector.Current.BossBeaten();
            else RunManager.Instance?.NotifyBossDefeated();
            Died?.Invoke();
        }

        /// <summary>How the boss goes down.</summary>
        protected virtual void Fall() => fighter?.Die();

        public event System.Action Died;
    }
}
