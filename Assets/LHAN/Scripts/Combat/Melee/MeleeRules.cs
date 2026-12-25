using System;
using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>GDD §2.21. Each type has one clear pose and one set of right answers.</summary>
    public enum AttackType { Slash, Overhead, Thrust, Sweep }

    public enum HitOutcome { Miss, Hit, Blocked, GuardBroken }

    [Serializable]
    public struct MeleeAttack
    {
        public AttackType type;
        public bool heavy;
        /// <summary>Seconds. The blow lands in the middle of the strike.</summary>
        public float windup, strike, recovery;
        /// <summary>Metres from the attacker's centre.</summary>
        public float reach;
        public int damage;
        public float knockback;
        /// <summary>How often an enemy picks it, before it adapts to the player.</summary>
        public float weight;
        /// <summary>Metres the attacker steps forward during the strike.</summary>
        public float lunge;

        public float Total => windup + strike + recovery;
        public float BlockCost => MeleeRules.BlockCost(heavy);
    }

    /// <summary>What a fighter is doing at the moment a blow lands.</summary>
    public struct Stance
    {
        public Vector3 Position;
        public Vector3 Forward;
        public bool Ducking, Airborne, Blocking;
        public float Stamina;
    }

    /// <summary>The one place that decides what a melee blow does. Pure, so every answer can be tested.</summary>
    public static class MeleeRules
    {
        public const float OverheadHalfWidth = 0.55f;
        public const float ThrustHalfWidth = 0.40f;
        public const float SlashHalfAngle = 75f;
        public const float SweepHalfAngle = 80f;
        public const float BlockHalfAngle = 70f;
        public const float BodyRadius = 0.30f;
        public const float LightBlockCost = 22f;
        public const float HeavyBlockCost = 40f;

        public static float BlockCost(bool heavy) => heavy ? HeavyBlockCost : LightBlockCost;

        /// <summary>Is the target inside the space the weapon passes through?</summary>
        public static bool Reaches(AttackType type, float reach, Vector3 attacker, Vector3 attackForward, Vector3 target)
        {
            Vector3 delta = target - attacker;
            delta.y = 0f;
            attackForward.y = 0f;
            attackForward.Normalize();
            float ahead = Vector3.Dot(delta, attackForward);
            float side = Mathf.Abs(Vector3.Dot(delta, Vector3.Cross(Vector3.up, attackForward)));
            float distance = delta.magnitude;
            switch (type)
            {
                // Narrow lanes: a side step leaves them.
                case AttackType.Overhead: return ahead > -0.2f && ahead <= reach + BodyRadius && side <= OverheadHalfWidth;
                case AttackType.Thrust: return ahead > -0.2f && ahead <= reach + BodyRadius && side <= ThrustHalfWidth;
                // Wide arcs: only distance or height gets away.
                case AttackType.Slash: return InArc(delta, attackForward, distance, reach, SlashHalfAngle);
                default: return InArc(delta, attackForward, distance, reach, SweepHalfAngle);
            }
        }

        private static bool InArc(Vector3 delta, Vector3 forward, float distance, float reach, float halfAngle)
            => distance <= reach + BodyRadius && (distance < 0.5f || Vector3.Angle(forward, delta) <= halfAngle);

        public static HitOutcome Resolve(AttackType type, bool heavy, float reach, Vector3 attacker, Vector3 attackForward, in Stance target)
        {
            if (!Reaches(type, reach, attacker, attackForward, target.Position)) return HitOutcome.Miss;
            if (type == AttackType.Slash && target.Ducking) return HitOutcome.Miss;   // passes overhead
            if (type == AttackType.Sweep && target.Airborne) return HitOutcome.Miss;  // passes under the feet
            if (!target.Blocking) return HitOutcome.Hit;
            Vector3 toAttacker = attacker - target.Position;
            toAttacker.y = 0f;
            if (toAttacker.sqrMagnitude > 0.01f && Vector3.Angle(target.Forward, toAttacker) > BlockHalfAngle) return HitOutcome.Hit;
            return target.Stamina >= BlockCost(heavy) ? HitOutcome.Blocked : HitOutcome.GuardBroken;
        }
    }

    /// <summary>Anyone who can duck, jump or block.</summary>
    public interface IMeleeDefender
    {
        Stance CurrentStance { get; }
        /// <summary>Called before damage, so the defender can spend stamina and play a reaction.</summary>
        void OnMeleeResolved(HitOutcome outcome, in MeleeAttack attack, Vector3 attackerPosition);
    }

    /// <summary>Broadcasts what enemies could see or hear. Nothing here reveals input, only visible actions.</summary>
    public static class CombatEvents
    {
        /// <summary>The player started a visible wind-up.</summary>
        public static event Action<AttackType> PlayerWindup;
        /// <summary>A player swing ended without touching anyone.</summary>
        public static event Action PlayerWhiffed;
        /// <summary>Position and loudness (metres it carries).</summary>
        public static event Action<Vector3, float> Noise;
        /// <summary>How the player answered an enemy attack.</summary>
        public static event Action<AttackType, PlayerAnswer> PlayerAnswered;

        public static void RaisePlayerWindup(AttackType type) => PlayerWindup?.Invoke(type);
        public static void RaisePlayerWhiffed() => PlayerWhiffed?.Invoke();
        public static void RaiseNoise(Vector3 at, float radius) => Noise?.Invoke(at, radius);
        public static void RaisePlayerAnswered(AttackType type, PlayerAnswer answer) => PlayerAnswered?.Invoke(type, answer);
    }

    public enum PlayerAnswer { Hit, Duck, Jump, SideStep, StepBack, Block }
}
