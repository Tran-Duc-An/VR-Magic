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
            else if (kind == EnemyAttackKind.Explode)
                Explode(def, player, bonusDamage);
            // Melee blows are run by EnemyBrain, phase by phase.

            currentAttack = null;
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
            Vector3 origin = attackPoint != null ? attackPoint.position : transform.position + Vector3.up * 1.35f + transform.forward * 0.4f;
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
    }
}
