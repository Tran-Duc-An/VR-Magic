using LHAN.Audio;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class WeaponRunner : MonoBehaviour
    {
        [SerializeField] private Inventory inventory;
        [SerializeField] private AimResolver aimResolver;
        [SerializeField] private MeleeHitbox hitbox;
        [SerializeField] private Transform firePoint;
        [SerializeField] private ProjectilePool projectilePool;
        [SerializeField] private Animator animator;
        private float nextFireAt, nextTiredToast;
        private readonly System.Random critRandom = LHAN.Core.Rng.For(System.Environment.TickCount, 0, LHAN.Core.RngStream.Ui, 71);
        private bool held, rangedHold;
        private float rallyRateMultiplier = 1f;

        public float RateMultiplier
        {
            get => rallyRateMultiplier;
            set => rallyRateMultiplier = Mathf.Max(0.01f, value);
        }

        public int NextAttackMultiplier { get; set; } = 1;
        public bool AlwaysCritRanged { get; set; }
        public int BonusPierce { get; set; }

        public void Bind(Animator value, Transform fire)
        {
            animator = value;
            firePoint = fire;
        }

        public void LaunchSkillProjectile(Vector3 direction, int damage, float speed, float range)
        {
            Vector3 origin = transform.position + Vector3.up + direction * 0.5f;
            var projectile = GetProjectile(null, origin, direction);
            if (projectile == null) return;
            projectile.Launch(new ProjectileSpec { speed = speed, radius = 0.15f, lifetime = range / speed },
                origin, direction, null, Team.Player, damage, DamageKind.Projectile, 0f, SfxId.Swing);
        }

        private int ConsumeAttackMultiplier()
        {
            int multiplier = Mathf.Max(1, NextAttackMultiplier);
            NextAttackMultiplier = 1;
            return multiplier;
        }

        private void Awake()
        {
            if (inventory == null) inventory = GetComponent<Inventory>();
            if (aimResolver == null) aimResolver = GetComponent<AimResolver>();
            if (hitbox == null) hitbox = GetComponent<MeleeHitbox>();
            if (projectilePool == null) projectilePool = ProjectilePool.FindOrCreate();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        private FighterAnimator fighter;
        private PlayerControllerLink link;
        private Coroutine swing;
        private AttackType nextType = AttackType.Slash, queuedType;
        private float queuedAt = float.NegativeInfinity, pressedAt = float.NegativeInfinity;
        /// <summary>How long a blade that is stopped stands still. Only the swing waits, not the game.</summary>
        public const float StopSeconds = 0.06f;
        /// <summary>An attack pressed this long before the next swing can start is remembered.</summary>
        public const float QueueSeconds = 0.4f;

        public enum SwingPhase { None, Windup, Strike, Recover }
        public SwingPhase Phase { get; private set; }
        /// <summary>The blow is on its way and can no longer be cancelled.</summary>
        public bool Committed => Phase == SwingPhase.Strike;
        public float MoveMultiplier => Phase == SwingPhase.Windup ? 0.75f : Phase == SwingPhase.Strike ? 0.6f
            : Phase == SwingPhase.Recover ? 0.8f : 1f;
        /// <summary>Stamina lost by a swing that touches nobody.</summary>
        public const float WhiffCost = 8f;

        /// <summary>Turning is heavier while the weapon swings: the wind-up and the strike take part of it away.</summary>
        public float LimitTurn(float degrees, float seconds)
        {
            if (Phase != SwingPhase.Windup && Phase != SwingPhase.Strike) return degrees;
            bool twoHanded = inventory != null && inventory.ActiveWeapon != null && inventory.ActiveWeapon.twoHanded;
            return MeleeRules.SwingTurn(degrees, seconds, twoHanded, Phase == SwingPhase.Strike);
        }

        /// <summary>How the player moves, supplied by the player controller so combat code stays free of input.</summary>
        public interface PlayerControllerLink
        {
            bool Walking { get; }
            bool CanAttack { get; }
            /// <summary>A fresh press may turn a held block into an attack.</summary>
            bool CanAttackFromGuard { get; }
            /// <summary>A swing starts, and any guard is let go. True if it answers a blow that was just stopped.</summary>
            bool StartSwing(AttackType type);
            /// <summary>The blade met its first body, or something that stopped it.</summary>
            void OnBladeMet(AttackType type, bool heavy, bool stopped);
            void Push(Vector3 direction, float distance);
            void SpendStamina(float amount);
            /// <summary>False, and nothing spent, when there is not enough.</summary>
            bool TrySpendStamina(float amount);
        }

        public void Link(PlayerControllerLink value, FighterAnimator animatorValue)
        {
            link = value;
            fighter = animatorValue;
        }

        /// <summary>One swing of the chosen type (mouse wheel, or the height of the fist).</summary>
        public void SwingOnce(AttackType type)
        {
            var weapon = inventory != null ? inventory.ActiveWeapon : null;
            if (weapon == null || weapon.kind != WeaponKind.Melee) return;
            pressedAt = Time.time;
            if (swing == null) swing = StartCoroutine(SwingRoutine(weapon, type));
            else Queue(type);
        }

        private void Queue(AttackType type)
        {
            queuedType = type;
            queuedAt = Time.time;
        }

        /// <summary>Does the player want another swing now: a press just before, or the attack still held?</summary>
        private bool WantsAnother(out AttackType type)
        {
            bool queued = Time.time - queuedAt <= QueueSeconds;
            type = queued ? queuedType : nextType;
            return queued || held && !rangedHold;
        }

        /// <summary>Sets the type a held attack repeats.</summary>
        public void SetHeldType(AttackType type) => nextType = type;

        /// <summary>Block, dodge and stagger cancel a wind-up, never a strike.</summary>
        public void CancelWindup()
        {
            if (Phase == SwingPhase.Strike || swing == null) return;
            StopCoroutine(swing);
            swing = null;
            queuedAt = float.NegativeInfinity;
            Phase = SwingPhase.None;
            fighter?.Release();
        }

        public void ResetForNewRun()
        {
            if (swing != null) StopCoroutine(swing);
            swing = null;
            queuedAt = float.NegativeInfinity;
            Phase = SwingPhase.None;
            held = false;
        }

        private System.Collections.IEnumerator SwingRoutine(WeaponDef weapon, AttackType type)
        {
            float combo = 0f; // seconds of wind-up when this swing follows straight on from a hit
            while (true)
            {
                while (link != null && !link.CanAttack && !(link.CanAttackFromGuard && Time.time - pressedAt <= QueueSeconds)) yield return null;
                pressedAt = float.NegativeInfinity;
                var attack = weapon.Attack(type);
                float pace = 1f / Mathf.Max(0.25f, RateMultiplier);
                bool riposte = link != null && link.StartSwing(type);
                float windup = (combo > 0f ? combo : riposte && attack.combo > 0f ? Mathf.Min(attack.combo, attack.windup) : attack.windup) * pace;
                combo = 0f;
                queuedAt = float.NegativeInfinity;
                Phase = SwingPhase.Windup;
                PlayerHabits.Current.NoteSwing(type);
                CombatEvents.RaisePlayerWindup(type);
                fighter?.Windup(type, windup, link != null && link.Walking);
                yield return new WaitForSeconds(windup);

                Phase = SwingPhase.Strike;
                AudioManager.Instance?.Play(weapon.fireSfx, transform.position);
                CombatEvents.RaiseNoise(transform.position, 9f);
                fighter?.Strike(type, attack.strike * pace, link != null && link.Walking);
                if (attack.lunge > 0f) link?.Push(transform.forward, attack.lunge);
                int damage = RollDamage(attack, out bool crit);
                int hits = 0, landed = 0, stopped = 0;
                float wait = 0f;
                hitbox.BeginSwing();
                float yaw = transform.eulerAngles.y;
                for (float done = 0f; done < 1f;)
                {
                    yield return null;
                    if (wait > 0f) { wait -= Time.deltaTime; yaw = transform.eulerAngles.y; continue; }
                    float before = done, facing = transform.eulerAngles.y;
                    done = Mathf.Min(1f, done + Time.deltaTime / Mathf.Max(0.01f, attack.strike * pace));
                    hits = hitbox.Sweep(weapon, attack, Team.Player, damage, crit, before, done, Mathf.DeltaAngle(yaw, facing));
                    yaw = facing;
                    if (hitbox.Stopped > stopped)
                    {
                        wait = StopSeconds;
                        fighter?.Hold(StopSeconds);
                        link?.OnBladeMet(type, attack.heavy, true);
                    }
                    else if (landed == 0 && hitbox.Landed > 0) link?.OnBladeMet(type, attack.heavy, false);
                    stopped = hitbox.Stopped;
                    landed = hitbox.Landed;
                }

                // A clean hit flows into the next swing, if there is breath for it.
                bool again = WantsAnother(out var next);
                var ready = inventory != null ? inventory.ActiveWeapon : null;
                if (again && attack.combo > 0f && hitbox.Landed > 0 && ready == weapon && (link == null || link.CanAttack && link.TrySpendStamina(MeleeRules.ComboStamina(attack))))
                {
                    combo = attack.combo;
                    type = next;
                    continue;
                }

                Phase = SwingPhase.Recover;
                if (hits == 0)
                {
                    if (!riposte) link?.SpendStamina(WhiffCost);
                    CombatEvents.RaisePlayerWhiffed();
                }
                // Weapons without a combo recover a little sooner when they keep swinging; a miss always pays the full recovery.
                bool chain = attack.combo <= 0f && again && hits != 0;
                float recovery = attack.recovery * pace * (chain ? 0.7f : 1f);
                fighter?.Recover(type, recovery, link != null && link.Walking);
                yield return new WaitForSeconds(recovery);
                Phase = SwingPhase.None;
                weapon = inventory != null ? inventory.ActiveWeapon : null;
                if (!WantsAnother(out type) || weapon == null || weapon.kind != WeaponKind.Melee) break;
            }
            swing = null;
        }

        /// <summary>One roll per swing, shared by everyone the blade meets.</summary>
        private int RollDamage(in MeleeAttack attack, out bool crit)
        {
            if (hitbox == null) hitbox = gameObject.AddComponent<MeleeHitbox>();
            crit = critRandom.NextDouble() < (inventory != null ? inventory.CritChance : 0.05f);
            int damage = attack.damage + (inventory != null ? inventory.DamageBonus(WeaponKind.Melee) : 0);
            if (crit) damage *= 2;
            return damage * ConsumeAttackMultiplier();
        }

        public void BeginHold(bool ranged)
        {
            held = true;
            rangedHold = ranged;
            if (!ranged) pressedAt = Time.time;
            if (swing != null && !ranged) Queue(nextType);
            if (swing == null && inventory != null) inventory.Hold(ranged ? WeaponKind.Ranged : WeaponKind.Melee); // draws the one the blow needs
            FireIfReady(true);
        }

        public void EndHold() => held = false;

        private void OnDisable() => ResetForNewRun();

        private void Update()
        {
            if (held) FireIfReady(false);
        }

        private void FireIfReady(bool first)
        {
            var weapon = inventory != null ? inventory.ActiveWeapon : null;
            if (weapon == null || weapon.rate <= 0f) return;
            bool shove = !rangedHold && weapon.kind == WeaponKind.Ranged;
            if (!shove && (rangedHold != (weapon.kind == WeaponKind.Ranged))) return;
            if (!shove && weapon.kind == WeaponKind.Melee)
            {
                if (swing == null) swing = StartCoroutine(SwingRoutine(weapon, nextType));
                return;
            }
            if (swing != null || (link != null && !link.CanAttack)) return;
            if (Time.time < nextFireAt) return;
            if (!shove && link != null && !link.TrySpendStamina(weapon.staminaCost))
            {
                if (Time.time >= nextTiredToast)
                {
                    nextTiredToast = Time.time + 5f;
                    LHAN.UI.Toasts.Show(LHAN.UI.Strings.LowStamina);
                }
                return;
            }
            float rate = shove ? (1f / 0.6f) : weapon.rate * RateMultiplier;
            nextFireAt = Time.time + 1f / Mathf.Max(0.01f, rate);
            if (shove) { fighter?.Play("Throw", 0.5f, upperOnly: true); Shove(); return; }
            AudioManager.Instance?.Play(weapon.fireSfx, transform.position);
            CombatEvents.RaiseNoise(transform.position, 7f);
            fighter?.Play(string.IsNullOrEmpty(weapon.animClip) ? "Shoot" : weapon.animClip, Mathf.Min(0.6f, 1f / rate), upperOnly: true);
            FireProjectile(weapon);
        }

        private void FireProjectile(WeaponDef weapon)
        {
            Vector3 origin = firePoint != null ? firePoint.position : transform.position + transform.forward * 0.5f + Vector3.up;
            Vector3 direction = aimResolver != null ? aimResolver.DirectionTo(weapon.range, out var _) : transform.forward;
            IAimTarget target = aimResolver != null ? aimResolver.Resolve(weapon.range) : null;
            int count = Mathf.Max(1, weapon.projectilesPerShot);
            int multiplier = ConsumeAttackMultiplier();
            for (int i = 0; i < count; i++)
            {
                Projectile projectile = GetProjectile(weapon.projectile.prefab, origin, direction);
                if (projectile == null) continue;
                bool crit = AlwaysCritRanged || critRandom.NextDouble() < (inventory != null ? inventory.CritChance : 0.05f);
                int damage = weapon.damage + (inventory != null ? inventory.DamageBonus(WeaponKind.Ranged) : 0);
                if (crit) damage *= 2;
                damage *= multiplier;
                var spec = weapon.projectile;
                spec.pierce += BonusPierce;
                if (inventory != null) spec.speed *= inventory.ProjectileSpeedMultiplier;
                if (spec.lifetime <= 0f)
                    spec.lifetime = weapon.range * (weapon.returns ? 2f : 1f) / Mathf.Max(1f, spec.speed);
                projectile.Launch(spec, origin, direction, target, Team.Player, damage,
                    DamageKind.Projectile, weapon.knockback, weapon.hitSfx,
                    weapon.returns, firePoint != null ? firePoint : transform);
            }
        }

        private void Shove()
        {
            Vector3 origin = transform.position + transform.forward * 0.7f + Vector3.up;
            foreach (var collider in Physics.OverlapSphere(origin, 1.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                var target = DamageUtility.Find(collider);
                if (target == null || !target.IsAlive || target.Team != Team.Enemy) continue;
                Vector3 direction = (target is Component component
                    ? component.transform.position - transform.position : transform.forward).normalized;
                target.ApplyDamage(new DamageInfo(1, Team.Player, DamageKind.Melee, collider.ClosestPoint(origin),
                    direction, 3f, false));
            }
            AudioManager.Instance?.Play(SfxId.Swing, transform.position);
        }

        private Projectile GetProjectile(GameObject prefab, Vector3 origin, Vector3 direction)
        {
            if (prefab != null)
            {
                if (projectilePool == null) projectilePool = ProjectilePool.FindOrCreate();
                return projectilePool.GetOrCreate(prefab, origin,
                    direction.sqrMagnitude > 0f ? Quaternion.LookRotation(direction) : transform.rotation);
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "RuntimeProjectile";
            go.transform.localScale = Vector3.one * 0.2f;
            var col = go.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
            return go.AddComponent<Projectile>();
        }
    }
}
