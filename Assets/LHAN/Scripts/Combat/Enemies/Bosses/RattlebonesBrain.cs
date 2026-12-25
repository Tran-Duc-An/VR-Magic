using System.Collections;
using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>
    /// GDD §2.15 Sir Rattlebones: a duel with a greatsword. Every blow follows the melee rules, so each has a right answer,
    /// and each miss or block gives an opening worth 1.5x damage.
    /// </summary>
    public sealed class RattlebonesBrain : BossBrain
    {
        private static MeleeAttack Blow(AttackType type, bool heavy, float windup, int damage, float reach, float recovery, float lunge = 0.4f)
            => new MeleeAttack { type = type, heavy = heavy, windup = windup, strike = 0.30f, recovery = recovery, reach = reach, damage = damage, knockback = heavy ? 2f : 1f, lunge = lunge };

        private static readonly MeleeAttack Chop = Blow(AttackType.Overhead, false, 0.75f, 1, 2.7f, 0.45f);
        private static readonly MeleeAttack Cut = Blow(AttackType.Slash, false, 0.75f, 1, 2.6f, 0.45f);
        private static readonly MeleeAttack Lunge = Blow(AttackType.Thrust, false, 0.80f, 1, 3.0f, 0.70f, 1.2f);
        private static readonly MeleeAttack Reap = Blow(AttackType.Sweep, true, 1.05f, 2, 2.9f, 0.90f);
        private static readonly MeleeAttack Cleave = Blow(AttackType.Slash, true, 1.10f, 2, 3.0f, 0.90f);
        private static readonly MeleeAttack Hammer = Blow(AttackType.Overhead, true, 1.15f, 2, 3.2f, 1.00f, 0.8f);

        private float Speed => (Def != null ? Def.speed : 2.4f) * (Phase == 3 ? 1.3f : 1f);

        protected override IEnumerator PhaseLoop(int phase)
        {
            int round = 0;
            while (IsAlive && Phase == phase)
            {
                yield return Approach(2.4f, Speed);
                switch (phase)
                {
                    case 1:
                        yield return round % 2 == 0 ? Combo(Chop, Cut) : Combo(Lunge);
                        if (round % 3 == 2) yield return Charge();
                        break;
                    case 2:
                        yield return round % 3 == 0 ? Combo(Cut, Reap) : round % 3 == 1 ? Combo(Lunge, Cleave) : Combo(Hammer);
                        if (round % 4 == 3) yield return Charge();
                        break;
                    default:
                        yield return round % 3 == 0 ? Combo(Chop, Cut, Reap) : round % 3 == 1 ? Combo(Cleave, Lunge) : Combo(Cut, Hammer);
                        break;
                }
                round++;
                // Breathing space: circle room for both.
                for (float t = 0f; t < 1.1f * Tempo && IsAlive; t += Time.deltaTime) { TurnToPlayer(200f); yield return null; }
            }
        }

        private IEnumerator Combo(params MeleeAttack[] blows)
        {
            for (int i = 0; i < blows.Length && IsAlive; i++)
                yield return Swing(blows[i], i == blows.Length - 1 ? 0.7f : 0.1f);
        }

        /// <summary>Lowers the point and runs. A wall stuns him; stepping aside is enough.</summary>
        private IEnumerator Charge()
        {
            Fighter?.Windup(AttackType.Thrust, 1.0f);
            for (float t = 0f; t < 1.0f; t += Time.deltaTime) { if (t < 0.8f) TurnToPlayer(200f); yield return null; }
            Vector3 heading = transform.forward;
            Fighter?.Strike(AttackType.Thrust, 1.1f);
            bool hit = false;
            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                if (!Advance(heading * (9f * Time.deltaTime))) { yield return Stunned(1.8f); yield break; }
                if (!hit && PlayerTransform != null && Vector3.Distance(PlayerTransform.position, transform.position) < 1.3f)
                {
                    hit = true;
                    DealPlayerDamage(2, DamageKind.Melee, PlayerTransform.position + Vector3.up, heading);
                }
                yield return null;
            }
            Fighter?.Recover(AttackType.Thrust, 0.8f);
            yield return new WaitForSeconds(0.8f);
        }
    }
}
