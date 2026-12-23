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
        private float nextFireAt, nextLowEnergyToast;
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
                origin, direction, null, Team.Player, damage, DamageKind.Projectile,
                inventory != null && inventory.BurnOnHit ? StatusKind.Burn : null, 0f, SfxId.Swing);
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
        private AttackType nextType = AttackType.Slash;

        public enum SwingPhase { None, Windup, Strike, Recover }
        public SwingPhase Phase { get; private set; }
        /// <summary>The blow is on its way and can no longer be cancelled.</summary>
        public bool Committed => Phase == SwingPhase.Strike;
        public float MoveMultiplier => Phase == SwingPhase.Windup ? 0.75f : Phase == SwingPhase.Strike ? 0.6f
            : Phase == SwingPhase.Recover ? 0.8f : 1f;
        /// <summary>Stamina lost by a swing that touches nobody.</summary>
        public const float WhiffCost = 8f;

        /// <summary>How the player moves, supplied by the player controller so combat code stays free of input.</summary>
        public interface PlayerControllerLink
        {
            bool Walking { get; }
            bool CanAttack { get; }
            void Push(Vector3 direction, float distance);
            void SpendStamina(float amount);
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
            if (swing == null) swing = StartCoroutine(SwingRoutine(weapon, type));
        }

        /// <summary>Sets the type a held attack repeats.</summary>
        public void SetHeldType(AttackType type) => nextType = type;

        /// <summary>Block, dodge and stagger cancel a wind-up, never a strike.</summary>
        public void CancelWindup()
        {
            if (Phase == SwingPhase.Strike || swing == null) return;
            StopCoroutine(swing);
            swing = null;
            Phase = SwingPhase.None;
            fighter?.Release();
        }

        public void ResetForNewRun()
        {
            if (swing != null) StopCoroutine(swing);
            swing = null;
            Phase = SwingPhase.None;
            held = false;
        }

        private System.Collections.IEnumerator SwingRoutine(WeaponDef weapon, AttackType type)
        {
            while (true)
            {
                while (link != null && !link.CanAttack) yield return null;
                var attack = weapon.Attack(type);
                float pace = 1f / Mathf.Max(0.25f, RateMultiplier);
                Phase = SwingPhase.Windup;
                PlayerHabits.Current.NoteSwing(type);
                CombatEvents.RaisePlayerWindup(type);
                fighter?.Windup(type, attack.windup * pace, link != null && link.Walking);
                yield return new WaitForSeconds(attack.windup * pace);

                Phase = SwingPhase.Strike;
                AudioManager.Instance?.Play(weapon.fireSfx, transform.position);
                CombatEvents.RaiseNoise(transform.position, 9f);
                fighter?.Strike(type, attack.strike * pace, link != null && link.Walking);
                if (attack.lunge > 0f) link?.Push(transform.forward, attack.lunge);
                yield return new WaitForSeconds(attack.strike * pace * 0.5f);
                int hits = Land(weapon, attack);
                yield return new WaitForSeconds(attack.strike * pace * 0.5f);

                Phase = SwingPhase.Recover;
                if (hits == 0)
                {
                    link?.SpendStamina(WhiffCost);
                    CombatEvents.RaisePlayerWhiffed();
                }
                // Chaining swings is quicker than starting again; a miss always pays the full recovery.
                bool chain = held && !rangedHold && hits != 0;
                float recovery = attack.recovery * pace * (chain ? 0.7f : 1f);
                fighter?.Recover(type, recovery, link != null && link.Walking);
                yield return new WaitForSeconds(recovery);
                Phase = SwingPhase.None;
                weapon = inventory != null ? inventory.ActiveWeapon : null;
                if (!held || rangedHold || weapon == null || weapon.kind != WeaponKind.Melee) break;
                type = nextType;
            }
            swing = null;
        }

        /// <summary>Returns fighters touched: hits and blocks both count, because the blade met something.</summary>
        private int Land(WeaponDef weapon, MeleeAttack attack)
        {
            if (hitbox == null) hitbox = gameObject.AddComponent<MeleeHitbox>();
            bool crit = critRandom.NextDouble() < (inventory != null ? inventory.CritChance : 0.05f);
            int damage = attack.damage + (inventory != null ? inventory.DamageBonus(WeaponKind.Melee) : 0);
            if (crit) damage *= 2;
            damage *= ConsumeAttackMultiplier();
            int touched = hitbox.Swing(weapon, attack, Team.Player, damage, crit,
                inventory != null && inventory.BurnOnHit ? StatusKind.Burn : null);
            if (inventory != null && inventory.MeleeSpark) FireSpark();
            return touched;
        }

        public void BeginHold(bool ranged)
        {
            held = true;
            rangedHold = ranged;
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
            bool spark = rangedHold && weapon.kind == WeaponKind.Melee;
            bool shove = !rangedHold && weapon.kind == WeaponKind.Ranged;
            if (!spark && !shove && (rangedHold != (weapon.kind == WeaponKind.Ranged))) return;
            if (!spark && !shove && weapon.kind == WeaponKind.Melee)
            {
                if (swing == null) swing = StartCoroutine(SwingRoutine(weapon, nextType));
                return;
            }
            if (swing != null || (link != null && !link.CanAttack)) return;
            if (Time.time < nextFireAt) return;
            if (!spark && !shove && weapon.energyCost > 0 && (inventory == null
                || !inventory.ConsumeEnergy(inventory.EffectiveEnergyCost(weapon.energyCost))))
            {
                if (Time.time >= nextLowEnergyToast)
                {
                    nextLowEnergyToast = Time.time + 5f;
                    LHAN.UI.Toasts.Show(LHAN.UI.Strings.LowEnergy);
                }
                return;
            }
            float rate = spark ? 2f : shove ? (1f / 0.6f) : weapon.rate * RateMultiplier;
            nextFireAt = Time.time + 1f / Mathf.Max(0.01f, rate);
            if (spark) { FireSpark(); return; }
            if (shove) { fighter?.Play("Throw", 0.5f, upperOnly: true); Shove(); return; }
            AudioManager.Instance?.Play(weapon.fireSfx, transform.position);
            CombatEvents.RaiseNoise(transform.position, 7f);
            fighter?.Play(string.IsNullOrEmpty(weapon.animClip) ? "Cast" : weapon.animClip, Mathf.Min(0.6f, 1f / rate), upperOnly: true);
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
                    DamageKind.Projectile, weapon.status ?? (inventory != null && inventory.BurnOnHit
                        ? StatusKind.Burn : (StatusKind?)null), weapon.knockback, weapon.hitSfx,
                    weapon.returns, firePoint != null ? firePoint : transform);
            }
        }

        private void FireSpark()
        {
            Vector3 origin = firePoint != null ? firePoint.position : transform.position + transform.forward * 0.5f + Vector3.up;
            Vector3 direction = aimResolver != null ? aimResolver.DirectionTo(16f, out var _) : transform.forward;
            var target = aimResolver != null ? aimResolver.Resolve(16f) : null;
            var projectile = GetProjectile(null, origin, direction);
            if (projectile == null) return;
            projectile.Launch(new ProjectileSpec { speed = 26f, radius = 0.12f, lifetime = 16f / 26f },
                origin, direction, target, Team.Player, 2, DamageKind.Projectile,
                inventory != null && inventory.BurnOnHit ? StatusKind.Burn : null, 0f, SfxId.Zap,
                false, firePoint != null ? firePoint : transform);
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
                    direction, 3f, null, false));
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
