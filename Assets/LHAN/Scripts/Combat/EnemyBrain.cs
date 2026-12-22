using System.Collections;
using LHAN.Audio;
using LHAN.Core;
using LHAN.Dungeon;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class EnemyBrain : MonoBehaviour, IAimTarget, IDamageable
    {
        private enum State { Spawning, Chase, Telegraph, Attack, Recover, Hurt, Dead }
        [SerializeField] private Transform aimPoint;
        [SerializeField] private Health health;
        [SerializeField] private StatusEffects statuses;
        [SerializeField] private EnemyAttacks attacks;
        [SerializeField] private Animator animator;
        private State state;
        private RoomRuntime room;
        private RoomFlowField flowField;
        private Transform playerTransform;
        private IDamageable playerDamageable;
        private float stateUntil, attackReadyAt, hpScale = 1f;
        private float recentDamage, damageWindowEnd;
        private int championBonus;
        private bool champion, deathSent;
        private int goldReward;
        private Coroutine knockbackRoutine;

        public EnemyDef Def { get; private set; }
        public Transform AimPoint => aimPoint != null ? aimPoint : transform;
        public bool IsAlive => health != null && health.IsAlive && state != State.Dead;
        public float AimPriority => 1f;
        public Team Team => LHAN.Combat.Team.Enemy;
        public event System.Action Died;
        public bool IsChampion => champion;

        /// <summary>Smoke Break: enemies lose the player as a target. Bosses have their own brain and ignore it.</summary>
        public static bool PlayerHidden;

        public void ForceStagger()
        {
            if (!IsAlive) return;
            attacks.CancelAttack();
            ChangeState(State.Hurt);
            stateUntil = Time.time + 0.5f;
        }

        private void Awake()
        {
            if (health == null) health = GetComponent<Health>();
            if (statuses == null) statuses = GetComponent<StatusEffects>();
            if (attacks == null) attacks = GetComponent<EnemyAttacks>();
            if (aimPoint == null) aimPoint = transform;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (health == null) health = gameObject.AddComponent<Health>();
            if (statuses == null) statuses = gameObject.AddComponent<StatusEffects>();
            if (attacks == null) attacks = gameObject.AddComponent<EnemyAttacks>();
            health.Died += Die;
        }

        private void OnEnable() => AimTargets.Register(this);
        private void OnDisable() => AimTargets.Unregister(this);

        public void Init(EnemyDef def, float healthScale, bool isChampion, RoomRuntime ownerRoom)
        {
            Def = def;
            room = ownerRoom;
            hpScale = Mathf.Max(0.01f, healthScale);
            champion = isChampion;
            if (def == null) { Debug.LogError("EnemyBrain.Init requires an EnemyDef.", this); return; }
            int hp = Mathf.CeilToInt(def.hp * hpScale * (champion ? 2.5f : 1f));
            championBonus = champion ? 1 : 0;
            goldReward = champion ? 10 : 0;
            health.Configure(LHAN.Combat.Team.Enemy, hp);
            state = State.Spawning;
            stateUntil = Time.time + 1f;
            attackReadyAt = stateUntil;
            transform.localScale *= champion ? 1.15f : 1f;
            if (champion) ApplyChampionTint();
            if (room != null) flowField = room.GetComponent<RoomFlowField>();
            if (animator != null)
            {
                animator.Rebind();
                animator.SetBool("Moving", false);
                animator.SetTrigger("Spawning");
            }
            AudioManager.Instance?.Play(SfxId.EnemySpawn, transform.position);
        }

        private void Update()
        {
            if (Def == null || state == State.Dead) return;
            EnsurePlayer();
            if (state == State.Spawning)
            {
                if (Time.time >= stateUntil) ChangeState(State.Chase);
                return;
            }
            if (statuses != null && statuses.IsFrozen) return;
            if (state == State.Hurt || state == State.Recover)
            {
                if (Time.time >= stateUntil) ChangeState(State.Chase);
                return;
            }
            if (state == State.Telegraph)
            {
                if (PlayerHidden) { attacks.CancelAttack(); ChangeState(State.Chase); return; }
                if (Time.time >= stateUntil)
                {
                    ChangeState(State.Attack);
                    attacks.Execute(Def, playerDamageable, playerTransform, championBonus);
                    stateUntil = Time.time + Mathf.Max(0.1f, Def.recovery);
                }
                return;
            }
            if (state == State.Attack)
            {
                if (Time.time >= stateUntil)
                {
                    attackReadyAt = Time.time + Mathf.Max(0f, Def.recovery);
                    ChangeState(State.Recover);
                }
                return;
            }
            if (PlayerHidden)
            {
                if (state == State.Chase && animator != null) animator.SetBool("Moving", false);
                return;
            }
            if (state != State.Chase || playerTransform == null || playerDamageable == null
                || !playerDamageable.IsAlive) return;

            MoveTowardPlayer();
            float distance = Vector3.Distance(transform.position, playerTransform.position);
            bool ranged = Def.attack == EnemyAttackKind.Bolt || Def.attack == EnemyAttackKind.Spread;
            bool inRange = ranged
                ? distance >= Mathf.Max(0f, Def.preferredMin) && distance <= Mathf.Max(Def.preferredMin, Def.preferredMax)
                : distance <= Mathf.Max(Def.attackRange, Def.hitbox.z, Def.hitbox.x);
            if (inRange && Time.time >= attackReadyAt && HasLineOfSight())
            {
                FacePlayer();
                float speedMultiplier = Mathf.Max(0.1f, statuses != null ? statuses.SpeedMultiplier : 1f);
                float telegraph = Mathf.Max(0f, Def.telegraph) * (champion ? 0.85f : 1f) / speedMultiplier;
                ChangeState(State.Telegraph);
                stateUntil = Time.time + telegraph;
            }
        }

        public void ApplyDamage(in DamageInfo info)
        {
            if (!IsAlive || info.Source == LHAN.Combat.Team.Enemy) return;
            float now = Time.time;
            if (now > damageWindowEnd) recentDamage = 0f;
            recentDamage += info.Amount;
            damageWindowEnd = now + 1.5f;
            health.ApplyDamage(info);
            if (info.Knockback > 0f && info.Direction.sqrMagnitude > 0.001f)
            {
                if (knockbackRoutine != null) StopCoroutine(knockbackRoutine);
                knockbackRoutine = StartCoroutine(ApplyKnockback(info.Direction.normalized, info.Knockback));
            }
            if (!health.IsAlive) { Die(); return; }
            if (Def != null && Def.staggerThreshold > 0 && recentDamage >= Def.staggerThreshold)
            {
                recentDamage = 0f;
                attacks.CancelAttack();
                ChangeState(State.Hurt);
                stateUntil = Time.time + 0.3f;
            }
        }

        public void KillSelf()
        {
            if (health != null && health.IsAlive)
                health.ApplyDamage(new DamageInfo(health.Current + health.Armor + 1, LHAN.Combat.Team.Player,
                    DamageKind.Explosion, transform.position, Vector3.zero, 0f, null, false));
            Die();
        }

        private void MoveTowardPlayer()
        {
            Vector3 destination = playerTransform.position;
            bool ranged = Def.attack == EnemyAttackKind.Bolt || Def.attack == EnemyAttackKind.Spread;
            if (ranged)
            {
                Vector3 away = (transform.position - playerTransform.position).normalized;
                float preferred = Mathf.Clamp(Vector3.Distance(transform.position, playerTransform.position),
                    Def.preferredMin, Def.preferredMax);
                destination = playerTransform.position + away * preferred;
            }
            if (flowField != null && !ranged)
            {
                flowField.UpdateField(playerTransform.position);
                Vector3 step = flowField.NextStep(transform.position);
                if (step != Vector3.zero) destination = step;
            }
            Vector3 direction = destination - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            direction.Normalize();

            Vector3 separation = Vector3.zero;
            foreach (var other in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
            {
                if (other == this || !other.IsAlive) continue;
                Vector3 delta = transform.position - other.transform.position;
                delta.y = 0f;
                float distance = delta.magnitude;
                if (distance > 0f && distance < 1.2f) separation += delta.normalized * (1.2f - distance);
            }
            direction = (direction + separation).normalized;
            transform.position += direction * (Def.speed * (statuses != null ? statuses.SpeedMultiplier : 1f) * Time.deltaTime);
            FaceDirection(direction);
        }

        private void EnsurePlayer()
        {
            if (playerTransform != null && playerDamageable != null) return;
            foreach (var candidate in FindObjectsByType<Health>(FindObjectsSortMode.None))
            {
                if (candidate == null || candidate.Team != LHAN.Combat.Team.Player || !candidate.IsAlive) continue;
                playerTransform = candidate.transform;
                playerDamageable = candidate;
                return;
            }
        }

        private IEnumerator ApplyKnockback(Vector3 direction, float distance)
            {
                const float duration = 0.15f;
                float elapsed = 0f;
                int wallMask = LayerMask.GetMask("LHAN_Wall", "Wall");
                while (elapsed < duration && state != State.Dead)
                {
                    float step = distance * Time.deltaTime / duration;
                    if (Physics.Raycast(transform.position + Vector3.up * 0.5f, direction, out RaycastHit hit,
                            step + 0.1f, wallMask, QueryTriggerInteraction.Ignore))
                        break;
                    transform.position += direction * step;
                    elapsed += Time.deltaTime;
                    yield return null;
                }
                knockbackRoutine = null;
            }

        private bool HasLineOfSight()
        {
            if (playerTransform == null) return false;
            Vector3 start = transform.position + Vector3.up;
            Vector3 delta = playerTransform.position + Vector3.up - start;
            int mask = LayerMask.GetMask("LHAN_Wall", "LHAN_Cover", "Wall", "Cover");
            return !Physics.Raycast(start, delta.normalized, delta.magnitude, mask, QueryTriggerInteraction.Ignore);
        }

        private void FacePlayer()
        {
            if (playerTransform != null)
            {
                Vector3 direction = playerTransform.position - transform.position;
                direction.y = 0f;
                FaceDirection(direction);
            }
        }

        private void FaceDirection(Vector3 direction)
        {
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), 720f * Time.deltaTime);
        }

        private void ChangeState(State next)
        {
            state = next;
            if (animator != null)
            {
                if (next == State.Chase) animator.SetBool("Moving", true);
                else animator.SetBool("Moving", false);
                animator.SetTrigger(next.ToString());
            }
        }

        private void Die()
        {
            if (deathSent) return;
            deathSent = true;
            state = State.Dead;
            if (animator != null)
            {
                animator.SetBool("Moving", false);
                animator.SetTrigger("Dead");
            }
            attacks.CancelAttack();
            AimTargets.Unregister(this);
            AudioManager.Instance?.Play(SfxId.EnemyDie, transform.position);
            var drop = LHAN.Combat.Loot.LootResolver.RollEnemyDrop(Def,
                LHAN.Combat.Loot.LootResolver.CurrentRunLootRandom(GetInstanceID()));
            if (drop.Amount > 0) LHAN.Combat.Loot.LootPickup.Spawn(drop, transform.position + Vector3.up * 0.25f);
            // NFR-MNT-01: gameplay randomness goes through Rng, keyed by the run seed and the enemy's position.
            int runSeed = RunManager.Instance != null ? RunManager.Instance.Context.Seed : 1;
            int runFloor = RunManager.Instance != null ? RunManager.Instance.Context.FloorIndex : 0;
            int orbSalt = Mathf.RoundToInt(transform.position.x * 10f) * 31 + Mathf.RoundToInt(transform.position.z * 10f);
            if (Rng.For(runSeed, runFloor, RngStream.Loot, orbSalt).NextDouble() < 0.03)
                LHAN.Combat.Loot.LootPickup.Spawn(new LHAN.Combat.Loot.LootRoll
                {
                    Kind = LootKind.HealthOrb, Amount = 1
                }, transform.position + Vector3.up * 0.35f);
            int goldDrop = drop.Kind == LootKind.Gold ? drop.Amount * (Def != null && Def.id == "e_bone_brute" ? 3 : 1) : 0;
            if (RunManager.Instance != null) RunManager.Instance.Context.Stats.kills++;
            GameEvents.RaiseEnemyKilled(new EnemyKilledEvent { Enemy = this, Gold = goldDrop });
            Died?.Invoke();
            StartCoroutine(DespawnAfterDeath());
        }

        private IEnumerator DespawnAfterDeath()
        {
            yield return new WaitForSeconds(1.2f);
            if (this != null) Destroy(gameObject);
        }

        private void ApplyChampionTint()
        {
            foreach (var renderer in GetComponentsInChildren<Renderer>())
            {
                if (renderer == null) continue;
                var material = renderer.material;
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.Lerp(material.color, new Color(1f, 0.84f, 0.04f), 0.6f));
                else if (material.HasProperty("_Color")) material.color = Color.Lerp(material.color, new Color(1f, 0.84f, 0.04f), 0.6f);
            }
        }
    }
}
