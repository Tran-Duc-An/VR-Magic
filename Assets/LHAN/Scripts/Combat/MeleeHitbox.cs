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

        /// <summary>Lands one blow on everyone it reaches (up to 6) by the shared melee rules.</summary>
        public int Swing(WeaponDef weapon, in MeleeAttack attack, Team team, int damage, bool crit, StatusKind? statusOverride = null)
        {
            hitThisSwing.Clear();
            Vector3 position = origin != null ? origin.position : transform.position;
            Vector3 forward = origin != null ? origin.forward : transform.forward;
            bool allRound = weapon != null && weapon.shape == HitShape.Circle && attack.type == AttackType.Slash;
            int count = Physics.OverlapSphereNonAlloc(position, attack.reach + 1.5f, overlaps, targetMask, QueryTriggerInteraction.Ignore);
            int touched = 0;
            for (int i = 0; i < count && touched < 6; i++)
            {
                var col = overlaps[i];
                overlaps[i] = null;
                if (col == null) continue;
                var target = DamageUtility.Find(col);
                if (target == null || !target.IsAlive || target.Team == team || target.Team == Team.Neutral || !(target is Component body)
                    || hitThisSwing.Contains(target)) continue;
                Vector3 facing = allRound ? body.transform.position - position : forward;
                // Big bodies are hit at their edge, not their centre.
                float bulk = Mathf.Max(0f, Mathf.Min(col.bounds.extents.x, col.bounds.extents.z) - MeleeRules.BodyRadius);
                var defender = body.GetComponent<IMeleeDefender>();
                var stance = defender != null ? defender.CurrentStance
                    : new Stance { Position = body.transform.position, Forward = body.transform.forward };
                var outcome = MeleeRules.Resolve(attack.type, attack.heavy, attack.reach + bulk, position, facing, stance);
                if (outcome == HitOutcome.Miss) continue;
                hitThisSwing.Add(target);
                touched++;
                defender?.OnMeleeResolved(outcome, attack, position);
                if (outcome == HitOutcome.Blocked) continue;
                Vector3 point = col.ClosestPoint(position + Vector3.up);
                Vector3 direction = body.transform.position - position;
                direction.y = 0f;
                var info = new DamageInfo(Mathf.Max(0, damage), team, DamageKind.Melee, point,
                    direction.sqrMagnitude > 0.001f ? direction.normalized : forward, attack.knockback,
                    statusOverride ?? (weapon != null ? weapon.status : null), crit);
                var effects = body.GetComponent<StatusEffects>();
                int shock = effects != null ? effects.ConsumeShockBonus() : 0;
                if (shock > 0) info = info.WithAmount(info.Amount + shock);
                target.ApplyDamage(info);
                if (weapon != null && weapon.alwaysStagger && body.TryGetComponent(out EnemyBrain brain)) brain.ForceStagger();
                if (info.Status.HasValue) effects?.Apply(info.Status.Value, team);
                TargetHit?.Invoke(target, point);
                if (weapon != null) AudioManager.Instance?.Play(weapon.hitSfx, point);
            }
            return touched;
        }
    }
}
