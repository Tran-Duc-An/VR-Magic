using System.Collections.Generic;
using LHAN.Audio;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class MeleeHitbox : MonoBehaviour
    {
        [SerializeField] private Transform origin;
        [SerializeField] private LayerMask targetMask = ~0;
        private readonly HashSet<IDamageable> hitThisSwing = new HashSet<IDamageable>();
        private readonly Collider[] overlaps = new Collider[64];
        public event System.Action<IDamageable, Vector3> TargetHit;

        public void Configure(Transform attackOrigin, LayerMask mask)
        {
            origin = attackOrigin;
            targetMask = mask;
        }

        public void BeginSwing() => hitThisSwing.Clear();

        public int Strike(WeaponDef weapon, Team team, int damage, bool crit, StatusKind? statusOverride = null)
        {
            if (weapon == null) return 0;
            Vector3 position = origin != null ? origin.position : transform.position;
            Vector3 forward = origin != null ? origin.forward : transform.forward;
            int hitCount = 0;
            float radius = Mathf.Max(0.1f, weapon.range);
            int count;
            switch (weapon.shape)
            {
                case HitShape.Circle:
                    count = Physics.OverlapSphereNonAlloc(position, radius, overlaps, targetMask, QueryTriggerInteraction.Ignore);
                    break;
                case HitShape.ThrustBox:
                    var boxSize = new Vector3(Mathf.Max(0.1f, weapon.thrustBox.x), 1.8f,
                        Mathf.Max(0.1f, weapon.thrustBox.y));
                    count = Physics.OverlapBoxNonAlloc(position + forward * boxSize.z * 0.5f,
                        boxSize * 0.5f, overlaps, Quaternion.LookRotation(forward, Vector3.up),
                        targetMask, QueryTriggerInteraction.Ignore);
                    break;
                default:
                    count = Physics.OverlapSphereNonAlloc(position, radius, overlaps, targetMask, QueryTriggerInteraction.Ignore);
                    break;
            }

            for (int i = 0; i < count && hitCount < 6; i++)
            {
                var col = overlaps[i];
                if (col == null) continue;
                var target = DamageUtility.Find(col);
                if (target == null || !target.IsAlive || target.Team == team || target.Team == Team.Neutral
                    || hitThisSwing.Contains(target)) continue;
                Vector3 point = col.ClosestPoint(position);
                Vector3 delta = point - position;
                float angle = Vector3.Angle(forward, Vector3.ProjectOnPlane(delta, Vector3.up));
                if (weapon.shape != HitShape.Circle && angle > weapon.arcDegrees * 0.5f) continue;
                hitThisSwing.Add(target);
                int finalDamage = Mathf.Max(0, damage);
                var info = new DamageInfo(finalDamage, team, DamageKind.Melee, point,
                    delta.sqrMagnitude > 0.001f ? delta.normalized : forward, weapon.knockback,
                    statusOverride ?? weapon.status, crit);
                if (target is Component component)
                {
                    var effects = component.GetComponent<StatusEffects>();
                    int shockBonus = effects != null ? effects.ConsumeShockBonus() : 0;
                    if (shockBonus > 0) info = info.WithAmount(info.Amount + shockBonus);
                    target.ApplyDamage(info);
                    if (info.Status.HasValue) effects?.Apply(info.Status.Value, team);
                }
                else target.ApplyDamage(info);
                    TargetHit?.Invoke(target, point);
                AudioManager.Instance?.Play(weapon.hitSfx, point);
                hitCount++;
            }

            for (int i = 0; i < count; i++) overlaps[i] = null;
            return hitCount;
        }
    }
}
