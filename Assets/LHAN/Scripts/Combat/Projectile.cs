using System.Collections.Generic;
using LHAN.Audio;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class Projectile : MonoBehaviour
    {
        private ProjectileSpec spec;
        private Team team;
        private IAimTarget homingTarget;
        private float age, homingRemaining;
        private float homingTurnRate;
        private Vector3 velocity;
        private bool launched, returning;
        private bool returnToSender;
        private Transform returnTarget;
        private int damage = 1;
        private float knockback;
        private DamageKind damageKind = DamageKind.Projectile;
        private StatusKind? status;
        private SfxId? impactSfx;
        private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
        private ProjectilePool pool;

        public Team Team => team;

        public void Launch(ProjectileSpec projectileSpec, Vector3 origin, Vector3 dir,
            IAimTarget target, Team owner)
            => Launch(projectileSpec, origin, dir, target, owner, 1, DamageKind.Projectile, null, 0f, null);

        public void Launch(ProjectileSpec projectileSpec, Vector3 origin, Vector3 dir,
            IAimTarget target, Team owner, int damageAmount, DamageKind kind, StatusKind? appliedStatus,
            float appliedKnockback, SfxId? sfx, bool returnsToSender = false, Transform sender = null)
        {
            spec = projectileSpec;
            team = owner;
            homingTarget = target;
            damage = Mathf.Max(0, damageAmount);
            damageKind = kind;
            status = appliedStatus;
            knockback = Mathf.Max(0f, appliedKnockback);
            impactSfx = sfx;
            returnToSender = returnsToSender;
            returnTarget = sender != null ? sender : transform;
            age = 0f;
            homingTurnRate = spec.homingTurnRate > 0f ? spec.homingTurnRate : (target != null ? 90f : 0f);
            homingRemaining = spec.homingTurnRate > 90f && spec.lifetime > 0f
                ? spec.lifetime : target != null ? 0.5f : 0f;
            returning = false;
            launched = true;
            hitTargets.Clear();
            velocity = dir.sqrMagnitude > 0.001f ? dir.normalized * Mathf.Max(0.01f, spec.speed) : transform.forward * Mathf.Max(0.01f, spec.speed);
            transform.position = origin;
            if (velocity.sqrMagnitude > 0f) transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);

            var sphere = GetComponent<SphereCollider>();
            if (sphere == null) sphere = gameObject.AddComponent<SphereCollider>();
            sphere.radius = Mathf.Max(0.01f, spec.radius);
            sphere.isTrigger = true;
            var body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.isKinematic = true;
            pool = ProjectilePool.FindOrCreate();
        }

        private void Update()
        {
            if (!launched) return;
            float dt = Time.deltaTime;
            age += dt;
            if (spec.lifetime > 0f && age >= spec.lifetime) { Despawn(); return; }
            if (homingRemaining > 0f && homingTarget != null && homingTarget.IsAlive && homingTarget.AimPoint != null)
            {
                Vector3 desired = homingTarget.AimPoint.position - transform.position;
                float maxTurn = Mathf.Max(0f, homingTurnRate) * dt;
                velocity = Vector3.RotateTowards(velocity, desired.normalized * velocity.magnitude, maxTurn * Mathf.Deg2Rad, 0f);
                homingRemaining -= dt;
            }
            if (returning && returnTarget != null)
            {
                Vector3 toOwner = returnTarget.position - transform.position;
                if (toOwner.magnitude <= 0.5f) { Despawn(); return; }
                velocity = Vector3.RotateTowards(velocity, toOwner.normalized * velocity.magnitude,
                    360f * Mathf.Deg2Rad * dt, 0f);
            }
            velocity += Vector3.down * spec.gravity * dt;
            transform.position += velocity * dt;
            if (velocity.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!launched || other == null) return;
            if (other.gameObject.layer == LayerMask.NameToLayer("LHAN_Wall")
                || other.gameObject.layer == LayerMask.NameToLayer("LHAN_Cover"))
            {
                Impact(null, other.ClosestPoint(transform.position));
                Despawn();
                return;
            }

            var damageable = DamageUtility.Find(other);
            if (damageable == null || !damageable.IsAlive || hitTargets.Contains(damageable)) return;
            if (!CanHit(damageable.Team)) return;
            hitTargets.Add(damageable);
            Impact(damageable, other.ClosestPoint(transform.position));
            if (spec.explodeRadius > 0f) { Despawn(); return; }
            if (spec.pierce > 0)
            {
                spec.pierce--;
                return;
            }
            if (returning) { Despawn(); return; }
            if (returnToSender && returnTarget != null)
            {
                returning = true;
                homingTarget = null;
                homingRemaining = 0f;
                hitTargets.Clear();
                return;
            }
            Despawn();
        }

        private void Impact(IDamageable target, Vector3 point)
        {
            if (target != null)
            {
                    var info = new DamageInfo(damage, team, damageKind, point,
                        velocity.normalized, knockback, status, false);
                if (target is MonoBehaviour behaviour)
                {
                    var statuses = behaviour.GetComponent<StatusEffects>();
                    int bonus = statuses != null ? statuses.ConsumeShockBonus() : 0;
                    info = info.WithAmount(info.Amount + bonus);
                    target.ApplyDamage(info);
                    if (info.Status.HasValue) statuses?.Apply(info.Status.Value, team);
                }
            }
            if (spec.explodeRadius > 0f) Explode(point);
            AudioManager.Instance?.Play(impactSfx ?? SfxId.Explosion, point);
        }

        private void Explode(Vector3 point)
        {
            foreach (var collider in Physics.OverlapSphere(point, spec.explodeRadius, ~0, QueryTriggerInteraction.Ignore))
            {
                var target = DamageUtility.Find(collider);
                if (target == null || !target.IsAlive || !CanHit(target.Team) || hitTargets.Contains(target)) continue;
                hitTargets.Add(target);
                Vector3 direction = (collider.bounds.center - point).normalized;
                var hit = new DamageInfo(damage, team, DamageKind.Explosion, point, direction,
                    knockback, status, false);
                target.ApplyDamage(hit);
                if (hit.Status.HasValue && target is Component component)
                    component.GetComponent<StatusEffects>()?.Apply(hit.Status.Value, team);
            }
        }

        private bool CanHit(Team target)
            => team == Team.Neutral || target == Team.Neutral || target != team;

        private void Despawn()
        {
            launched = false;
            if (pool != null) pool.Release(this);
            else gameObject.SetActive(false);
        }

        internal void ResetForPool()
        {
            launched = false;
            homingTarget = null;
            returnTarget = null;
            hitTargets.Clear();
            returning = false;
            returnToSender = false;
            homingTurnRate = 0f;
            damage = 1;
            knockback = 0f;
            status = null;
            impactSfx = null;
            damageKind = DamageKind.Projectile;
            var body = GetComponent<Rigidbody>();
            if (body != null && !body.isKinematic) body.linearVelocity = Vector3.zero;
        }

        private void OnDisable() => launched = false;
    }

}
