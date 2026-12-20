using System.Collections;
using LHAN.Audio;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class EnemyAttacks : MonoBehaviour
    {
        [SerializeField] private Transform attackPoint;
        [SerializeField] private ProjectilePool projectilePool;
        private Coroutine currentAttack;

        public void CancelAttack()
        {
            if (currentAttack != null) StopCoroutine(currentAttack);
            currentAttack = null;
        }

        public void Execute(EnemyDef def, IDamageable player, Transform playerTransform, int bonusDamage = 0)
        {
            CancelAttack();
            if (def == null || player == null || !player.IsAlive) return;
            currentAttack = StartCoroutine(Perform(def, player, playerTransform, bonusDamage));
        }

        private IEnumerator Perform(EnemyDef def, IDamageable player, Transform playerTransform, int bonusDamage)
        {
            yield return null;
            if (def == null || player == null || !player.IsAlive) { currentAttack = null; yield break; }

            var kind = def.attack;
            if (kind == EnemyAttackKind.Bolt || kind == EnemyAttackKind.Spread)
                FireProjectiles(def, playerTransform, bonusDamage);
            else if (kind == EnemyAttackKind.Dash)
                DashAndStrike(def, player, playerTransform, bonusDamage);
            else if (kind == EnemyAttackKind.Explode)
                Explode(def, player, bonusDamage);
            else
                MeleeStrike(def, player, playerTransform, bonusDamage);

            currentAttack = null;
        }

        private void MeleeStrike(EnemyDef def, IDamageable player, Transform playerTransform, int bonusDamage)
        {
            if (playerTransform == null) return;
            Vector3 point = playerTransform.position;
            float distance = Vector3.Distance(transform.position, point);
            float reach = Mathf.Max(def.attackRange, def.hitbox.z, def.hitbox.x);
            if (distance > reach + 0.75f) return;
            if (def.attack == EnemyAttackKind.Slam)
            {
                if (distance > Mathf.Max(1f, def.hitbox.x)) return;
            }
            else if (Vector3.Angle(transform.forward, point - transform.position) > 65f) return;
            ApplyToTarget(player, playerTransform, def.damage + bonusDamage, DamageKind.Melee,
                Mathf.Max(0f, def.hitbox.x * 0.15f));
        }

        private void DashAndStrike(EnemyDef def, IDamageable player, Transform playerTransform, int bonusDamage)
        {
            if (playerTransform == null) return;
            Vector3 direction = (playerTransform.position - transform.position).normalized;
            transform.position += direction * 5f;
            if (Vector3.Distance(transform.position, playerTransform.position) <= 1.2f)
                ApplyToTarget(player, playerTransform, def.damage + bonusDamage, DamageKind.Melee, 0.6f);
        }

        private void Explode(EnemyDef def, IDamageable player, int bonusDamage)
        {
            float radius = Mathf.Max(0.1f, def.hitbox.x);
            foreach (var collider in Physics.OverlapSphere(transform.position, radius, ~0,
                         QueryTriggerInteraction.Ignore))
            {
                var target = DamageUtility.Find(collider);
                if (target == null || !target.IsAlive) continue;
                var info = new DamageInfo(def.damage + bonusDamage, Team.Enemy, DamageKind.Explosion,
                    collider.ClosestPoint(transform.position), (collider.bounds.center - transform.position).normalized,
                    0f, null, false);
                target.ApplyDamage(info);
            }
            AudioManager.Instance?.Play(SfxId.Explosion, transform.position);
            GetComponent<EnemyBrain>()?.KillSelf();
        }

        private void FireProjectiles(EnemyDef def, Transform player, int bonusDamage)
        {
            if (player == null) return;
            Vector3 origin = attackPoint != null ? attackPoint.position : transform.position + Vector3.up;
            Vector3 baseDirection = (player.position + Vector3.up - origin).normalized;
            int count = Mathf.Max(1, def.projectileCount);
            float spread = def.spreadDegrees;
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : i / (float)(count - 1) - 0.5f;
                Vector3 direction = Quaternion.AngleAxis(t * spread, Vector3.up) * baseDirection;
                Projectile projectile = CreateProjectile(origin);
                float speed = Mathf.Max(1f, def.projectileSpeed);
                projectile.Launch(new ProjectileSpec
                {
                    speed = speed, radius = Mathf.Max(0.12f, def.hitbox.x),
                    lifetime = Mathf.Max(2f, def.attackRange / speed + 1f)
                }, origin, direction, null, Team.Enemy, def.damage + bonusDamage,
                    DamageKind.Projectile, null, 0f, SfxId.ShotBow, false, transform);
            }
        }

        private Projectile CreateProjectile(Vector3 origin)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "EnemyProjectile";
            go.transform.position = origin;
            var collider = go.GetComponent<Collider>();
            if (collider != null) collider.isTrigger = true;
            if (projectilePool == null) projectilePool = ProjectilePool.FindOrCreate();
            return go.AddComponent<Projectile>();
        }

        private static void ApplyToTarget(IDamageable target, Transform targetTransform,
            int damage, DamageKind kind, float knockback)
        {
            Vector3 point = targetTransform.position + Vector3.up;
            var info = new DamageInfo(damage, Team.Enemy, kind, point,
                (point - targetTransform.position).normalized, knockback, null, false);
            target.ApplyDamage(info);
        }
    }
}
