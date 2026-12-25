using System;
using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>GDD §2.21. Each type has one clear pose and one set of right answers.</summary>
    public enum AttackType { Slash, Overhead, Thrust, Sweep }

    public enum HitOutcome { Miss, Hit, Blocked, GuardBroken, Countered }

    [Serializable]
    public struct MeleeAttack
    {
        public AttackType type;
        public bool heavy;
        /// <summary>Seconds. The blade hurts when it gets to a body during the strike, whoever swings it.</summary>
        public float windup, strike, recovery;
        /// <summary>Seconds of wind-up before the next swing after a clean hit, instead of recovery and a full wind-up. 0 = no combo.</summary>
        public float combo;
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
        /// <summary>The front is guarded for free (a riposte or a counter just now).</summary>
        public bool Warded;
        /// <summary>Attacking out of a block with this type: it stops a blow of the same type.</summary>
        public bool Countering;
        public AttackType CounterType;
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

        /// <summary>Stamina for a swing that skips the recovery.</summary>
        public const float ComboCost = 15f;
        /// <summary>Seconds of the Rusty Sword's combo. Longer ones cost more, shorter ones less.</summary>
        private const float ComboSeconds = 0.65f;
        /// <summary>Share of the strike after which a soldier's or boss's blade is down and hurts nobody any more.</summary>
        public const float BladeSpent = 0.6f;
        /// <summary>Share of the player's turning that is left while a weapon swings, and the most it can be during the strike.</summary>
        public const float OneHandedTurn = 0.6f, TwoHandedTurn = 0.525f, MostStrikeTurn = 180f;

        // Where the blade is during the strike clips (Slash, Overhead and Thrust _Strike), measured from the animation.
        // The clips are quick at first and settle, so the blade has crossed well before the strike ends.
        private static readonly float[] BladeTime = { 0f, 0.083f, 0.167f, 0.25f, 0.333f, 0.417f, 0.5f, 1f };
        private static readonly float[] SlashYaw = { 127f, 121f, 85f, 23f, -32f, -58f, -62f, -68f };
        private static readonly float[] ThrustOut = { 0f, 0.4f, 0.51f, 0.79f, 0.92f, 0.98f, 1f, 1f };
        /// <summary>Share of the strike after which an overhead blade has come down to the target.</summary>
        public const float OverheadLands = 0.3f;

        public static float ComboStamina(in MeleeAttack attack) => ComboCost * (attack.combo + attack.strike) / ComboSeconds;

        /// <summary>Which way the blade travels, for the body it meets.</summary>
        public static Vector3 SwingDirection(AttackType type, Vector3 forward)
            => type == AttackType.Overhead ? Vector3.down : type == AttackType.Thrust ? forward : Vector3.Cross(forward, Vector3.up).normalized;

        /// <summary>
        /// Does a soldier's or boss's blade get to its target between two moments of the strike (0-1)? The same path as the
        /// player's blade. Once the blade is down, walking into it does nothing.
        /// </summary>
        public static bool Meets(AttackType type, float from, float to, float reach, Vector3 attacker, Vector3 forward, Vector3 target)
            => from < BladeSpent && Reaches(type, reach, attacker, forward, target)
                && BladeTouches(type, from, Mathf.Min(to, BladeSpent), 0f, false, reach, attacker, forward, target);

        public static float BlockCost(bool heavy) => heavy ? HeavyBlockCost : LightBlockCost;

        /// <summary>Degrees of turning left over from <paramref name="degrees"/> while a weapon swings.</summary>
        public static float SwingTurn(float degrees, float seconds, bool twoHanded, bool striking)
        {
            degrees *= twoHanded ? TwoHandedTurn : OneHandedTurn;
            return striking ? Mathf.Clamp(degrees, -MostStrikeTurn * seconds, MostStrikeTurn * seconds) : degrees;
        }

        /// <summary>Degrees to the right of the attacker's front, for a slash that is <paramref name="done"/> (0-1) through its strike.</summary>
        public static float BladeYaw(float done) => Along(SlashYaw, done);

        /// <summary>
        /// Has the blade met a body in reach between two moments of the strike (0-1)? <paramref name="turned"/> is how far the
        /// attacker turned right meanwhile: turning into the swing makes it land sooner, turning away later.
        /// </summary>
        public static bool BladeTouches(AttackType type, float from, float to, float turned, bool allRound, float reach,
            Vector3 attacker, Vector3 attackForward, Vector3 target, float bodyRadius = BodyRadius)
        {
            Vector3 delta = target - attacker;
            delta.y = attackForward.y = 0f;
            float distance = delta.magnitude;
            if (type == AttackType.Overhead) return to >= OverheadLands;
            if (type == AttackType.Thrust) return Vector3.Dot(delta, attackForward.normalized) - bodyRadius <= reach * Along(ThrustOut, to);
            if (distance <= Mathf.Max(0.5f, bodyRadius)) return true;
            float width = Mathf.Asin(bodyRadius / distance) * Mathf.Rad2Deg;
            float a = Side(from, allRound) - turned, b = Side(to, allRound);
            float at = Vector3.SignedAngle(attackForward, delta, Vector3.up);
            return at >= Mathf.Min(a, b) - width && at <= Mathf.Max(a, b) + width;
        }

        /// <summary>A swing that hits all around passes every side in the time a normal one crosses the front.</summary>
        private static float Side(float done, bool allRound)
        {
            float yaw = BladeYaw(done);
            return allRound ? Mathf.Lerp(180f, -180f, Mathf.InverseLerp(SlashYaw[0], SlashYaw[SlashYaw.Length - 1], yaw)) : yaw;
        }

        private static float Along(float[] values, float done)
        {
            for (int i = 1; i < BladeTime.Length; i++)
                if (done <= BladeTime[i]) return Mathf.Lerp(values[i - 1], values[i], Mathf.InverseLerp(BladeTime[i - 1], BladeTime[i], done));
            return values[values.Length - 1];
        }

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
            bool counter = target.Countering && target.CounterType == type;
            if (!target.Blocking && !target.Warded && !counter) return HitOutcome.Hit;
            Vector3 toAttacker = attacker - target.Position;
            toAttacker.y = 0f;
            if (toAttacker.sqrMagnitude > 0.01f && Vector3.Angle(target.Forward, toAttacker) > BlockHalfAngle) return HitOutcome.Hit;
            if (counter) return HitOutcome.Countered;
            return target.Warded || target.Stamina >= BlockCost(heavy) ? HitOutcome.Blocked : HitOutcome.GuardBroken;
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

        /// <summary>The player answered a blow with an attack: true for a counter, false for a riposte. Where the player stands.</summary>
        public static event Action<bool, Vector3> PlayerParried;

        public static void RaisePlayerParried(bool counter, Vector3 at) => PlayerParried?.Invoke(counter, at);
        public static void RaisePlayerWindup(AttackType type) => PlayerWindup?.Invoke(type);
        public static void RaisePlayerWhiffed() => PlayerWhiffed?.Invoke();
        public static void RaiseNoise(Vector3 at, float radius) => Noise?.Invoke(at, radius);
        public static void RaisePlayerAnswered(AttackType type, PlayerAnswer answer) => PlayerAnswered?.Invoke(type, answer);
    }

    public enum PlayerAnswer { Hit, Duck, Jump, SideStep, StepBack, Block }
}
