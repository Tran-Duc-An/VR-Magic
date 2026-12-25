using System.Collections.Generic;
using LHAN.Audio;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class MeleeHitbox : MonoBehaviour
    {
        [SerializeField] private Transform origin;
        [SerializeField] private LayerMask targetMask = ~0;
        /// <summary>Everyone the blade has already met in this swing, whether it hurt them or not.</summary>
        private readonly HashSet<IDamageable> met = new HashSet<IDamageable>();
        private int touched;
        /// <summary>Fighters hurt by this swing. Blocks do not count.</summary>
        public int Landed { get; private set; }
        /// <summary>Fighters who stopped this swing with a shield or a blade.</summary>
        public int Stopped { get; private set; }
        private readonly Collider[] overlaps = new Collider[64];
        public event System.Action<IDamageable, Vector3> TargetHit;

        public void Configure(Transform attackOrigin, LayerMask mask)
        {
            origin = attackOrigin;
            targetMask = mask;
        }

        public void BeginSwing()
        {
            met.Clear();
            touched = Landed = Stopped = 0;
        }

        /// <summary>
        /// Moves the blade through one part of the strike (0-1) and lands the blow on everyone it meets, up to 6 per swing, by the
        /// shared melee rules. Each body is judged once, when the blade gets to it. Returns fighters touched so far, blocks included.
        /// </summary>
        public int Sweep(WeaponDef weapon, in MeleeAttack attack, Team team, int damage, bool crit, float from, float to, float turned)
        {
            Vector3 position = origin != null ? origin.position : transform.position;
            Vector3 forward = origin != null ? origin.forward : transform.forward;
            bool allRound = weapon != null && weapon.shape == HitShape.Circle && attack.type == AttackType.Slash;
            int count = Physics.OverlapSphereNonAlloc(position, attack.reach + 1.5f, overlaps, targetMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count && touched < 6; i++)
            {
                var col = overlaps[i];
                overlaps[i] = null;
                if (col == null) continue;
                var target = DamageUtility.Find(col);
                if (target == null || !target.IsAlive || target.Team == team || target.Team == Team.Neutral || !(target is Component body)
                    || met.Contains(target)) continue;
                Vector3 facing = allRound ? body.transform.position - position : forward;
                // Big bodies are hit at their edge, not their centre.
                float bulk = Mathf.Max(0f, Mathf.Min(col.bounds.extents.x, col.bounds.extents.z) - MeleeRules.BodyRadius);
                var defender = body.GetComponent<IMeleeDefender>();
                var stance = defender != null ? defender.CurrentStance
                    : new Stance { Position = body.transform.position, Forward = body.transform.forward };
                if (!MeleeRules.Reaches(attack.type, attack.reach + bulk, position, facing, stance.Position)
                    || !MeleeRules.BladeTouches(attack.type, from, to, turned, allRound, attack.reach, position, forward, stance.Position,
                        MeleeRules.BodyRadius + bulk)) continue;
                met.Add(target);
                var outcome = MeleeRules.Resolve(attack.type, attack.heavy, attack.reach + bulk, position, facing, stance);
                if (outcome == HitOutcome.Miss) continue;
                touched++;
                defender?.OnMeleeResolved(outcome, attack, position);
                if (outcome == HitOutcome.Blocked || outcome == HitOutcome.Countered) { Stopped++; continue; }
                Landed++;
                Vector3 point = col.ClosestPoint(position + Vector3.up);
                Vector3 direction = body.transform.position - position;
                direction.y = 0f;
                var info = new DamageInfo(Mathf.Max(0, damage), team, DamageKind.Melee, point,
                    direction.sqrMagnitude > 0.001f ? direction.normalized : forward, attack.knockback, crit,
                    MeleeRules.SwingDirection(attack.type, forward));
                target.ApplyDamage(info);
                if (weapon != null && weapon.alwaysStagger && body.TryGetComponent(out EnemyBrain brain)) brain.ForceStagger();
                TargetHit?.Invoke(target, point);
                if (weapon != null) AudioManager.Instance?.Play(weapon.hitSfx, point);
            }
            return touched;
        }
    }
}
