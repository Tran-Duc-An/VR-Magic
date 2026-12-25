using System.Collections;
using System.Collections.Generic;
using LHAN.Audio;
using LHAN.Core;
using LHAN.Dungeon;
using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>
    /// The body of an enemy: it carries out what its <see cref="EnemyMind"/> decides, and runs wind-up, strike and recovery.
    /// Every blow has a visible wind-up of at least <see cref="MinWindup"/>; the aim is fixed shortly before it lands.
    /// </summary>
    public sealed class EnemyBrain : MonoBehaviour, IAimTarget, IDamageable, IMeleeDefender
    {
        public enum State { Spawning, Thinking, Windup, Strike, Recover, Block, Hurt, Dead }
        public const float MinWindup = 0.6f, MinHeavyWindup = 1.0f;
        /// <summary>The attacker stops turning this long before the strike, so a well-timed step beats it.</summary>
        public const float CommitSeconds = 0.18f;
        private const float TrackDegrees = 220f, MaxGuard = 60f;
        public static readonly List<EnemyBrain> Alive = new List<EnemyBrain>();

        [SerializeField] private Transform aimPoint;
        [SerializeField] private Health health;
        [SerializeField] private EnemyAttacks attacks;
        [SerializeField] private Animator animator;
        [SerializeField] private FighterAnimator fighter;
        private EnemyMind mind;
        private EnemyTraits traits;
        private RoomRuntime room;
        private RoomFlowField flowField;
        private Transform playerTransform;
        private IDamageable playerDamageable;
        private IMeleeDefender playerDefender;
        private float strikeDone, stateUntil, stateLength, guard = MaxGuard, nextThink, sightAt;
        private float recentDamage, damageWindowEnd;
        private int championBonus, startingAllies, attackIndex;
        private bool champion, deathSent, feinting, landed, sight;
        private Vector3 velocity, playerAtWindup;
        private MindOrder order;
        private Coroutine knockbackRoutine;
        private Renderer[] renderers;
        private MaterialPropertyBlock tint;

        public EnemyDef Def { get; private set; }
        public State Current { get; private set; }
        public EnemyMind Mind => mind;
        public Transform AimPoint => aimPoint != null ? aimPoint : transform;
        public bool IsAlive => health != null && health.IsAlive && Current != State.Dead;
        public float AimPriority => 1f;
        public Team Team => LHAN.Combat.Team.Enemy;
        public event System.Action Died;
        public bool IsChampion => champion;
        public bool Attacking => Current == State.Windup || Current == State.Strike;
        public Stance CurrentStance => new Stance
        {
            Position = transform.position, Forward = transform.forward, Blocking = Current == State.Block, Stamina = guard
        };

        /// <summary>Smoke Break: enemies lose the player as a target. Bosses have their own brain and ignore it.</summary>
        public static bool PlayerHidden;

        public void ForceStagger()
        {
            if (IsAlive) Hurt(0.8f);
        }

        private void Awake()
        {
            if (health == null) health = GetComponent<Health>();
            if (attacks == null) attacks = GetComponent<EnemyAttacks>();
            if (aimPoint == null) aimPoint = transform;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (health == null) health = gameObject.AddComponent<Health>();
            if (attacks == null) attacks = gameObject.AddComponent<EnemyAttacks>();
            if (fighter == null) fighter = GetComponent<FighterAnimator>();
            if (fighter == null && animator != null) fighter = gameObject.AddComponent<FighterAnimator>();
            health.Died += Die;
        }

        private void OnEnable()
        {
            AimTargets.Register(this);
            Alive.Add(this);
            CombatEvents.Noise += OnNoise;
            CombatEvents.PlayerWindup += OnPlayerWindup;
            CombatEvents.PlayerWhiffed += OnPlayerWhiffed;
        }

        private void OnDisable()
        {
            AimTargets.Unregister(this);
            Alive.Remove(this);
            CombatEvents.Noise -= OnNoise;
            CombatEvents.PlayerWindup -= OnPlayerWindup;
            CombatEvents.PlayerWhiffed -= OnPlayerWhiffed;
            AttackDirector.Current.Release(GetInstanceID(), Time.time);
        }

        private void OnNoise(Vector3 at, float loudness) => mind?.HearNoise(at, loudness, transform.position, Time.time);
        private void OnPlayerWindup(AttackType type) => mind?.SeePlayerWindup(Time.time);
        private void OnPlayerWhiffed() => mind?.SeePlayerMiss(Time.time);

        public void Init(EnemyDef def, float healthScale, bool isChampion, RoomRuntime ownerRoom)
        {
            Def = def;
            room = ownerRoom;
            champion = isChampion;
            TerrainMultiplier = 1f;
            if (def == null) { Debug.LogError("EnemyBrain.Init requires an EnemyDef.", this); return; }
            health.Configure(LHAN.Combat.Team.Enemy,
                Mathf.CeilToInt(def.hp * Mathf.Max(0.01f, healthScale) * (champion ? def.championHpMultiplier : 1f)));
            championBonus = champion ? 1 : 0;
            traits = def.Traits(champion);
            int seed = RunManager.Instance != null ? RunManager.Instance.Context.Seed : 1;
            mind = new EnemyMind(traits, unchecked(seed * 397 ^ Alive.Count * 7919 ^ def.id.GetHashCode()), PlayerHabits.Current);
            if (fighter != null) fighter.TwoHanded = def.twoHanded;
            transform.localScale *= champion ? def.championScale : 1f;
            if (champion) ApplyTint(new Color(1f, 0.80f, 0.35f));
            if (room != null) flowField = room.GetComponent<RoomFlowField>();
            Enter(State.Spawning, 1f);
            fighter?.Play("Spawn", 1f, false, 0f);
            AudioManager.Instance?.Play(SfxId.EnemySpawn, transform.position);
        }

        private void Enter(State next, float seconds)
        {
            Current = next;
            stateLength = Mathf.Max(0.01f, seconds);
            stateUntil = Time.time + stateLength;
        }


        private void Update()
        {
            if (Def == null || Current == State.Dead) return;
            EnsurePlayer();
            if (startingAllies < Alive.Count) startingAllies = Alive.Count;
            Vector3 before = transform.position;
            Step();
            // The legs follow what the body really did, so nobody slides or walks on the spot.
            velocity = Vector3.Lerp(velocity, (transform.position - before) / Mathf.Max(0.0001f, Time.deltaTime), 0.35f);
            fighter?.SetMove(Current == State.Thinking ? transform.InverseTransformDirection(velocity) : Vector3.zero);
        }

        private void Step()
        {
            bool over = Time.time >= stateUntil;
            switch (Current)
            {
                case State.Spawning:
                    if (over) Enter(State.Thinking, 0f);
                    return;
                case State.Hurt:
                    if (over) Enter(State.Thinking, 0f);
                    return;
                case State.Block:
                    Face(playerTransform, TrackDegrees);
                    if (over) { fighter?.Release(); Enter(State.Thinking, 0f); }
                    return;
                case State.Windup: StepWindup(over); return;
                case State.Strike: StepStrike(over); return;
                case State.Recover:
                    if (!over) return;
                    AttackDirector.Current.Release(GetInstanceID(), Time.time);
                    mind.NoteAttackFinished(Time.time);
                    Enter(State.Thinking, 0f);
                    return;
                default: StepThinking(); return;
            }
        }

        private void StepThinking()
        {
            guard = Mathf.Min(MaxGuard, guard + 12f * Time.deltaTime);
            if (playerTransform == null || playerDamageable == null || !playerDamageable.IsAlive) return;
            if (Def.attack == EnemyAttackKind.Explode) { StepSapper(); return; }
            int id = GetInstanceID();
            if (Time.time >= nextThink)
            {
                nextThink = Time.time + 0.08f;
                if (Time.time >= sightAt) { sightAt = Time.time + 0.15f; sight = HasLineOfSight(); }
                order = mind.Think(new MindSenses
                {
                    Now = Time.time, Self = transform.position, Forward = transform.forward, Player = playerTransform.position,
                    PlayerForward = playerTransform.forward, LineOfSight = sight, PlayerHidden = PlayerHidden,
                    Health = health.Current / (float)Mathf.Max(1, health.Max), Allies = Alive.Count, StartingAllies = startingAllies,
                    HasTurn = AttackDirector.Current.Holds(id), Crowd = Crowd()
                });
                if (order.WantsTurn) AttackDirector.Current.Request(id, Time.time, order.Urgent);
                else AttackDirector.Current.Release(id, Time.time);
                if (order.Act == MindAct.Attack) { BeginWindup(order.Attack, order.Feint); return; }
                if (order.Act == MindAct.Block)
                {
                    Enter(State.Block, 0.9f);
                    fighter?.PlayHanded("Block", 0.9f);
                    return;
                }
            }
            MoveTo(order.Destination, order.Act == MindAct.Stand ? 0f : order.Speed);
            if (order.FacePlayer) Face(playerTransform, 360f);
            else FaceDirection(velocity, 360f);
        }

        /// <summary>The powder carrier has one idea: get close, light the fuse.</summary>
        private void StepSapper()
        {
            if (PlayerHidden) return;
            Vector3 delta = playerTransform.position - transform.position;
            delta.y = 0f;
            // Lighting the fuse is an attack like any other: it needs a turn, and waits at a distance without one.
            bool turn = delta.magnitude > 7f || AttackDirector.Current.Request(GetInstanceID(), Time.time);
            if (turn && delta.magnitude <= 2f) { BeginWindup(-1, false); return; }
            if (!turn && delta.magnitude < 4.5f) { MoveTo(transform.position - delta.normalized * 2f, traits.walkSpeed); FaceDirection(delta, 360f); return; }
            MoveTo(playerTransform.position, turn ? traits.runSpeed : traits.walkSpeed);
            FaceDirection(delta, 360f);
        }

        public float TimeLeft => Mathf.Max(0f, stateUntil - Time.time);
        public MeleeAttack CurrentAttack => Swing;
        private MeleeAttack Swing => attackIndex >= 0 && attackIndex < traits.attacks.Length ? traits.attacks[attackIndex] : default;

        private void BeginWindup(int index, bool feint)
        {
            attackIndex = index;
            feinting = feint;
            landed = false;
            playerAtWindup = transform.InverseTransformPoint(playerTransform.position);
            bool melee = !traits.ranged && Def.attack != EnemyAttackKind.Explode;
            float seconds = (melee ? WindupSeconds(Swing, champion) : Mathf.Max(MinWindup, Def.telegraph));
            Enter(State.Windup, seconds);
            if (melee) fighter?.Windup(Swing.type, seconds);
            else fighter?.Play(Def.windupState, seconds);
        }

        /// <summary>Champions are quicker, but nothing ever beats the floor a human can read.</summary>
        public static float WindupSeconds(in MeleeAttack attack, bool isChampion)
            => Mathf.Max(attack.heavy ? MinHeavyWindup : MinWindup, attack.windup * (isChampion ? 0.9f : 1f));

        private void StepWindup(bool over)
        {
            float left = stateUntil - Time.time;
            if (left > CommitSeconds) Face(playerTransform, TrackDegrees);
            if (PlayerHidden) { StopAttack(); return; }
            if (Def.attack == EnemyAttackKind.Explode) ApplyTint(Mathf.Repeat(Time.time * (left < 0.5f ? 10f : 5f), 1f) > 0.5f ? new Color(1f, 0.25f, 0.15f) : Color.white);
            if (feinting && left < stateLength * 0.4f)
            {
                fighter?.Release();
                mind.NoteFeintFinished(attackIndex, Time.time);
                Enter(State.Thinking, 0f);
                return;
            }
            if (!over) return;
            if (traits.ranged || Def.attack == EnemyAttackKind.Explode)
            {
                fighter?.Play(Def.strikeState, 0.45f);
                attacks.Execute(Def, playerDamageable, playerTransform, championBonus);
                Enter(State.Recover, Mathf.Max(0.1f, Def.recovery));
                return;
            }
            strikeDone = 0f;
            Enter(State.Strike, Swing.strike);
            fighter?.Strike(Swing.type, Swing.strike);
        }

        private void StepStrike(bool over)
        {
            var swing = Swing;
            float done = 1f - (stateUntil - Time.time) / stateLength;
            if (done < 0.6f && swing.lunge > 0f) Slide(transform.forward * (swing.lunge * Time.deltaTime / (stateLength * 0.6f)));
            if (!landed && playerTransform != null)
            {
                // The blow counts when the blade gets there, as for the player.
                bool met = MeleeRules.Meets(swing.type, strikeDone, done, swing.reach, transform.position, transform.forward, playerTransform.position);
                if (met || done >= MeleeRules.BladeSpent || over) { landed = true; Land(swing, met); }
                if (Current != State.Strike) return; // stopped
            }
            strikeDone = done;
            if (!over) return;
            Enter(State.Recover, swing.recovery);
            fighter?.Recover(swing.type, swing.recovery);
        }

        private void Land(in MeleeAttack swing, bool met)
        {
            if (playerTransform == null || playerDamageable == null || !playerDamageable.IsAlive) return;
            var stance = playerDefender != null ? playerDefender.CurrentStance
                : new Stance { Position = playerTransform.position, Forward = playerTransform.forward };
            var outcome = met ? MeleeRules.Resolve(swing.type, swing.heavy, swing.reach, transform.position, transform.forward, stance) : HitOutcome.Miss;
            NoteAnswer(swing, outcome, stance);
            playerDefender?.OnMeleeResolved(outcome, swing, transform.position);
            if (outcome == HitOutcome.Blocked || outcome == HitOutcome.Countered)
            {
                // A good block opens the attacker up, a counter even more.
                float open = swing.recovery + (outcome == HitOutcome.Countered ? 0.7f : 0.4f);
                Enter(State.Recover, open);
                fighter?.Play("Stagger", open);
                return;
            }
            if (outcome == HitOutcome.Miss) return;
            Vector3 push = playerTransform.position - transform.position;
            push.y = 0f;
            playerDamageable.ApplyDamage(new DamageInfo(swing.damage + championBonus, LHAN.Combat.Team.Enemy, DamageKind.Melee,
                playerTransform.position + Vector3.up, push.normalized, swing.knockback, false,
                MeleeRules.SwingDirection(swing.type, transform.forward)));
        }

        /// <summary>What the group remembers: only the visible result, never a key press.</summary>
        private void NoteAnswer(in MeleeAttack swing, HitOutcome outcome, in Stance stance)
        {
            PlayerAnswer answer;
            if (outcome == HitOutcome.Blocked || outcome == HitOutcome.Countered) answer = PlayerAnswer.Block;
            else if (outcome != HitOutcome.Miss) answer = PlayerAnswer.Hit;
            else if (stance.Ducking && swing.type == AttackType.Slash) answer = PlayerAnswer.Duck;
            else if (stance.Airborne && swing.type == AttackType.Sweep) answer = PlayerAnswer.Jump;
            else
            {
                Vector3 now = transform.InverseTransformPoint(stance.Position);
                answer = Mathf.Abs(now.x) > Mathf.Max(0f, now.z - playerAtWindup.z) + 0.1f ? PlayerAnswer.SideStep : PlayerAnswer.StepBack;
            }
            PlayerHabits.Current.NoteAnswer(answer);
            CombatEvents.RaisePlayerAnswered(swing.type, answer);
        }

        private void StopAttack()
        {
            attacks.CancelAttack();
            fighter?.Release();
            AttackDirector.Current.Release(GetInstanceID(), Time.time);
            mind?.NoteAttackFinished(Time.time);
            Enter(State.Thinking, 0f);
        }

        private void Hurt(float seconds)
        {
            StopAttack();
            Enter(State.Hurt, seconds);
            fighter?.Play("Stagger", seconds);
        }

        public void OnMeleeResolved(HitOutcome outcome, in MeleeAttack attack, Vector3 attackerPosition)
        {
            if (outcome == HitOutcome.Blocked)
            {
                guard -= attack.BlockCost;
                fighter?.PlayHanded("BlockHit", 0.35f);
                Enter(State.Block, 0.4f);
            }
            else if (outcome == HitOutcome.GuardBroken)
            {
                guard = MaxGuard * 0.5f;
                Hurt(1.1f);
            }
        }

        public void ApplyDamage(in DamageInfo info)
        {
            if (!IsAlive || info.Source == LHAN.Combat.Team.Enemy) return;
            float now = Time.time;
            if (now > damageWindowEnd) recentDamage = 0f;
            recentDamage += info.Amount;
            damageWindowEnd = now + 1.5f;
            // Being hit tells you where the attacker is.
            if (playerTransform != null) mind?.HearNoise(playerTransform.position, 100f, transform.position, now);
            health.ApplyDamage(info);
            fighter?.Flinch(info);
            if (info.Knockback > 0f && info.Direction.sqrMagnitude > 0.001f && isActiveAndEnabled)
            {
                if (knockbackRoutine != null) StopCoroutine(knockbackRoutine);
                knockbackRoutine = StartCoroutine(ApplyKnockback(info.Direction.normalized, info.Knockback));
            }
            if (!health.IsAlive) { Die(); return; }
            if (Def != null && Def.staggerThreshold > 0 && recentDamage >= Def.staggerThreshold && Current != State.Hurt)
            {
                recentDamage = 0f;
                Hurt(0.55f);
            }
            else if (Current == State.Thinking) fighter?.Play("Hurt", 0.35f, upperOnly: true);
        }

        public void KillSelf()
        {
            if (health != null && health.IsAlive)
                health.ApplyDamage(new DamageInfo(health.Current + health.Armor + 1, LHAN.Combat.Team.Player,
                    DamageKind.Explosion, transform.position, Vector3.zero, 0f, false));
            Die();
        }

        /// <summary>Ground under the feet: 1 = firm, lower in mud and water. Set by the campaign each frame.</summary>
        public float TerrainMultiplier { get; set; } = 1f;

        private void MoveTo(Vector3 destination, float speed)
        {
            speed *= TerrainMultiplier;
            if (speed <= 0f) return;
            // Around cover the flow field leads; in the open, walk straight to the spot the mind picked.
            if (flowField != null && !sight && playerTransform != null)
            {
                flowField.UpdateField(playerTransform.position);
                Vector3 step = flowField.NextStep(transform.position);
                if (step != Vector3.zero) destination = step;
            }
            Vector3 delta = destination - transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance < 0.12f) return;
            // Ease in on the spot instead of jittering around it.
            Slide(delta / distance * Mathf.Min(distance, speed * Mathf.Clamp01(distance / 0.5f + 0.25f) * Time.deltaTime));
        }

        /// <summary>Moves, but slides along walls and cover instead of passing through.</summary>
        private void Slide(Vector3 step)
        {
            int mask = LayerMask.GetMask("LHAN_Wall", "LHAN_Cover", "Wall", "Cover");
            Vector3 from = transform.position + Vector3.up * 0.6f;
            for (int i = 0; i < 2 && step.sqrMagnitude > 1e-8f; i++)
            {
                if (!Physics.SphereCast(from, 0.3f, step.normalized, out RaycastHit hit, step.magnitude + 0.05f, mask, QueryTriggerInteraction.Ignore))
                {
                    transform.position += step;
                    return;
                }
                step = Vector3.ProjectOnPlane(step, new Vector3(hit.normal.x, 0f, hit.normal.z).normalized);
                step.y = 0f;
            }
        }

        private Vector3 Crowd()
        {
            Vector3 push = Vector3.zero;
            foreach (var other in Alive)
            {
                if (other == null || other == this || !other.IsAlive) continue;
                Vector3 delta = transform.position - other.transform.position;
                delta.y = 0f;
                float distance = delta.magnitude;
                if (distance > 0.01f && distance < 2f) push += delta / distance * (2f - distance);
            }
            return push;
        }

        private void EnsurePlayer()
        {
            if (playerTransform != null && playerDamageable != null) return;
            foreach (var candidate in FindObjectsByType<Health>(FindObjectsSortMode.None))
            {
                if (candidate == null || candidate.Team != LHAN.Combat.Team.Player || !candidate.IsAlive) continue;
                playerTransform = candidate.transform;
                playerDamageable = candidate;
                playerDefender = candidate.GetComponent<IMeleeDefender>();
                return;
            }
        }

        private IEnumerator ApplyKnockback(Vector3 direction, float distance)
        {
            const float duration = 0.15f;
            direction.y = 0f;
            for (float elapsed = 0f; elapsed < duration && Current != State.Dead; elapsed += Time.deltaTime)
            {
                Slide(direction * (distance * Time.deltaTime / duration));
                yield return null;
            }
            knockbackRoutine = null;
        }

        private bool HasLineOfSight()
        {
            if (playerTransform == null) return false;
            Vector3 start = transform.position + Vector3.up * 1.5f;
            Vector3 delta = playerTransform.position + Vector3.up * 1.4f - start;
            int mask = LayerMask.GetMask("LHAN_Wall", "LHAN_Cover", "Wall", "Cover");
            return !Physics.Raycast(start, delta.normalized, delta.magnitude, mask, QueryTriggerInteraction.Ignore);
        }

        private void Face(Transform target, float degreesPerSecond)
        {
            if (target != null) FaceDirection(target.position - transform.position, degreesPerSecond);
        }

        private void FaceDirection(Vector3 direction, float degreesPerSecond)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                    degreesPerSecond * Time.deltaTime);
        }

        private void Die()
        {
            if (deathSent) return;
            deathSent = true;
            Current = State.Dead;
            fighter?.SetMove(Vector3.zero);
            fighter?.Die();
            attacks.CancelAttack();
            AttackDirector.Current.Release(GetInstanceID(), Time.time);
            Alive.Remove(this);
            // The fallen do not block the living.
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;
            AimTargets.Unregister(this);
            AudioManager.Instance?.Play(SfxId.EnemyDie, transform.position);
            var drop = LHAN.Combat.Loot.LootResolver.RollEnemyDrop(Def,
                LHAN.Combat.Loot.LootResolver.CurrentRunLootRandom(GetInstanceID()));
            // The campaign has no gold.
            if (drop.Kind == LootKind.Gold && RunManager.Instance != null && RunManager.Instance.Context.War != null) drop.Amount = 0;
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
            yield return new WaitForSeconds(3.5f);
            if (this != null) Destroy(gameObject);
        }

        private void ApplyTint(Color color)
        {
            renderers ??= GetComponentsInChildren<Renderer>();
            tint ??= new MaterialPropertyBlock();
            foreach (var item in renderers)
            {
                if (item == null) continue;
                for (int i = 0; i < item.sharedMaterials.Length; i++)
                {
                    var material = item.sharedMaterials[i];
                    if (material == null || !material.HasProperty("_BaseColor")) continue;
                    tint.SetColor("_BaseColor", material.GetColor("_BaseColor") * color);
                    item.SetPropertyBlock(tint, i);
                }
            }
        }
    }
}
