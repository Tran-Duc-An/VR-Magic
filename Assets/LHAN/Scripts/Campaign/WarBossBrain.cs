using System.Collections;
using LHAN.Campaign;
using UnityEngine;

namespace LHAN.Combat
{
    public enum WarBossStyle { SongOfficer, Omar, LieuThang, MacCommander }

    /// <summary>
    /// The four campaign commanders (docs/CAMPAIGN_MODE.md §8.2). Every blow follows the shared melee rules, so each has a right
    /// answer; each man has his own habits and uses his own battlefield.
    /// </summary>
    public sealed class WarBossBrain : BossBrain
    {
        public WarBossStyle style;
        public Color coat = Color.white;
        public GameObject helmet;

        protected override void Awake()
        {
            base.Awake();
            ArmyDress.Apply(gameObject, coat, helmet);
        }

        private static MeleeAttack Blow(AttackType type, bool heavy, float windup, float reach, float recovery, float lunge = 0.4f)
            => new MeleeAttack { type = type, heavy = heavy, windup = windup, strike = 0.30f, recovery = recovery, reach = reach, damage = heavy ? 2 : 1, knockback = heavy ? 2f : 1f, lunge = lunge };

        private static readonly MeleeAttack Chop = Blow(AttackType.Overhead, false, 0.75f, 2.7f, 0.45f), Cut = Blow(AttackType.Slash, false, 0.75f, 2.6f, 0.45f),
            Thrust = Blow(AttackType.Thrust, false, 0.80f, 3.0f, 0.70f, 1.2f), LongThrust = Blow(AttackType.Thrust, false, 0.85f, 3.6f, 0.80f, 1.4f),
            Sweep = Blow(AttackType.Sweep, true, 1.05f, 2.9f, 0.90f), WideCut = Blow(AttackType.Slash, true, 1.10f, 3.0f, 0.90f),
            Hammer = Blow(AttackType.Overhead, true, 1.15f, 3.2f, 1.00f, 0.8f);

        private bool calledHelp;

        private float Speed
        {
            get
            {
                float slow = HazardField.SpeedAt(transform.position, false, true);
                return (Def != null ? Def.speed : 2.4f) * (Phase == 3 ? 1.3f : 1f) * slow;
            }
        }

        private bool Stuck => HazardField.SpeedAt(transform.position, false, true) < 0.99f;

        protected override IEnumerator PhaseLoop(int phase)
        {
            for (int round = 0; IsAlive && Phase == phase; round++)
            {
                if (phase == 2 && !calledHelp && style == WarBossStyle.Omar)
                {
                    calledHelp = true;
                    WarDirector.Current?.CallHelp(2);
                }
                yield return Approach(2.4f, Speed);
                yield return Round(phase, round);
                // Breathing space. Lieu Thang needs longer to pull his boots out of the mud.
                float rest = 1.1f * Tempo;
                if (style == WarBossStyle.LieuThang && Stuck) { yield return Stunned(1.4f); rest = 0.3f; }
                for (float t = 0f; t < rest && IsAlive; t += Time.deltaTime) { TurnToPlayer(200f); yield return null; }
            }
        }

        private IEnumerator Round(int phase, int round)
        {
            switch (style)
            {
                case WarBossStyle.SongOfficer: // long reach; calls the catapults
                    if (phase > 1 && round % 4 == 1) yield return Signal(4);
                    yield return phase == 1 ? (round % 2 == 0 ? Combo(LongThrust) : Combo(Cut, Chop))
                        : round % 2 == 0 ? Combo(LongThrust, Sweep) : Combo(Cut, Hammer);
                    break;
                case WarBossStyle.Omar: // rushes across the deck; raises a flag for arrows
                    if (phase == 2 && round % 4 == 3) yield return Signal(5);
                    yield return phase == 1 ? (round % 2 == 0 ? Combo(Cut, Chop) : Combo(Thrust))
                        : phase == 2 ? (round % 2 == 0 ? Combo(Cut, Sweep) : Combo(Thrust, WideCut)) : (round % 2 == 0 ? Combo(Chop, Cut, Sweep) : Combo(WideCut, Thrust));
                    if (phase < 3 && round % 3 == 2) yield return Rush(9f);
                    break;
                case WarBossStyle.LieuThang: // proud: charges often, and the mud stops him
                    yield return phase == 1 ? Combo(Chop, Cut) : round % 2 == 0 ? Combo(Cut, WideCut) : Combo(Hammer);
                    if (round % 2 == 1) yield return Rush(9.5f);
                    break;
                default: // Mac commander: feints, never calls for help
                    if (round % 2 == 1) yield return Feint();
                    yield return phase == 1 ? (round % 2 == 0 ? Combo(Cut, Thrust) : Combo(Chop))
                        : round % 3 == 0 ? Combo(Cut, Chop, Sweep) : round % 3 == 1 ? Combo(Thrust, WideCut) : Combo(Chop, Hammer);
                    break;
            }
        }

        private IEnumerator Combo(params MeleeAttack[] blows)
        {
            for (int i = 0; i < blows.Length && IsAlive; i++)
                yield return Swing(blows[i], i == blows.Length - 1 ? 0.7f : 0.1f);
        }

        /// <summary>Raises the weapon as a sign; marked circles follow.</summary>
        private IEnumerator Signal(int circles)
        {
            Fighter?.Play("Roar", 1.2f);
            WarDirector.Current?.BossStrikes?.Volley(circles);
            yield return new WaitForSeconds(1.2f);
        }

        private IEnumerator Feint()
        {
            Fighter?.Windup(AttackType.Overhead, 0.5f);
            for (float t = 0f; t < 0.38f; t += Time.deltaTime) { TurnToPlayer(200f); yield return null; }
            Fighter?.Release();
            yield return new WaitForSeconds(0.15f);
        }

        /// <summary>A straight run. A wall, a mast or deep mud stops him and leaves him open.</summary>
        private IEnumerator Rush(float speed)
        {
            Fighter?.Windup(AttackType.Thrust, 1.0f);
            for (float t = 0f; t < 1.0f; t += Time.deltaTime) { if (t < 0.8f) TurnToPlayer(200f); yield return null; }
            Vector3 heading = transform.forward;
            Fighter?.Strike(AttackType.Thrust, 1.1f);
            bool hit = false;
            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                bool mud = style == WarBossStyle.LieuThang && t > 0.25f && Stuck;
                if (mud || !Advance(heading * (speed * Time.deltaTime))) { yield return Stunned(mud ? 2.4f : 1.8f); yield break; }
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

        /// <summary>Omar was taken prisoner, so he kneels instead of dying.</summary>
        protected override void Fall()
        {
            if (style == WarBossStyle.Omar) Fighter?.PlayHanded("Duck", 1.2f, false, true);
            else base.Fall();
        }
    }
}
