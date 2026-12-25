using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>
    /// Plays the shared human controller. Attacks come as wind-up, strike and recovery, each stretched to the time the
    /// design gives it, so what the player sees is exactly what the rules use.
    /// </summary>
    public sealed class FighterAnimator : MonoBehaviour
    {
        private static readonly int MoveX = Animator.StringToHash("MoveX"), MoveZ = Animator.StringToHash("MoveZ"),
            ActionSpeed = Animator.StringToHash("ActionSpeed"), UpperSpeed = Animator.StringToHash("UpperSpeed"),
            MoveRate = Animator.StringToHash("MoveRate");
        private const int Base = 0, Upper = 1;

        [SerializeField] private Animator animator;
        public bool TwoHanded;
        /// <summary>Hands low, no guard: the Hub, the title and idle guards.</summary>
        public bool Relaxed;
        /// <summary>Degrees the hips are turned against the body, set by whoever moves the legs (Footwork). The clips then walk that way.</summary>
        public float HipTurn;
        /// <summary>True when the legs can lengthen a step (Footwork). Everyone else only steps quicker.</summary>
        public bool LongSteps;
        private string baseState = string.Empty;
        private float baseUntil, upperUntil, upperWeight;
        private bool dead, upperWanted;
        private Vector2 move;
        private float actionSpeed = 1f, upperSpeed = 1f, heldUntil;
        private Flinch flinch;

        public Animator Animator => animator;
        public bool Busy => Time.time < baseUntil;
        public bool Dead => dead;
        private string Suffix => TwoHanded ? "_2H" : "_1H";

        public void Bind(Animator value)
        {
            animator = value;
            baseState = string.Empty;
            baseUntil = upperUntil = 0f;
            dead = false;
        }

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        /// <summary>Velocity in the fighter's own space, metres per second.</summary>
        public void SetMove(Vector3 localVelocity, float quickness = 14f)
            => move = Vector2.MoveTowards(move, new Vector2(localVelocity.x, localVelocity.z), Time.deltaTime * quickness);

        private void Update()
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            Vector3 legs = Quaternion.AngleAxis(-HipTurn, Vector3.up) * new Vector3(move.x, 0f, move.y);
            var pace = Stride.For(new Vector2(legs.x, legs.z), LongSteps);
            animator.SetFloat(MoveX, pace.Blend.x);
            animator.SetFloat(MoveZ, pace.Blend.y);
            animator.SetFloat(MoveRate, pace.Rate);
            bool held = Time.time < heldUntil;
            animator.SetFloat(ActionSpeed, held ? 0f : actionSpeed);
            animator.SetFloat(UpperSpeed, held ? 0f : upperSpeed);
            // The relaxed clips only go forward.
            bool calm = Relaxed && (move.sqrMagnitude < 0.04f || legs.z > Mathf.Abs(legs.x));
            if (!dead && Time.time >= baseUntil)
            {
                string wanted = calm ? "Relaxed" : "Guard" + Suffix;
                if (baseState != wanted) Fade(wanted, 0.15f, Base);
                baseState = wanted;
            }
            upperWanted = !dead && Time.time < upperUntil;
            upperWeight = Mathf.MoveTowards(upperWeight, upperWanted ? 1f : 0f, Time.deltaTime * (upperWanted ? 14f : 7f));
            if (animator.layerCount > Upper) animator.SetLayerWeight(Upper, upperWeight);
        }

        public void Windup(AttackType type, float seconds, bool upperOnly = false) => Part(type, "Windup", seconds, upperOnly, 0.08f);
        public void Strike(AttackType type, float seconds, bool upperOnly = false) => Part(type, "Strike", seconds, upperOnly, 0.02f);
        public void Recover(AttackType type, float seconds, bool upperOnly = false) => Part(type, "Recover", seconds, upperOnly, 0.05f);

        private void Part(AttackType type, string part, float seconds, bool upperOnly, float fade)
            => Play(type + Suffix + "_" + part, seconds, upperOnly, fade);

        /// <summary>Plays a state fitted to the duration. Upper-body plays leave the legs walking.</summary>
        public void Play(string state, float seconds, bool upperOnly = false, float fade = 0.08f, bool holdLast = false)
        {
            if (animator == null || dead) return;
            float length = FighterClips.Instance != null ? FighterClips.Instance.Length(state) : 0f;
            float speed = length > 0f && seconds > 0f ? length / seconds : 1f;
            if (upperOnly)
            {
                animator.SetFloat(UpperSpeed, upperSpeed = speed);
                Fade(state, fade, Upper);
                upperUntil = Time.time + seconds;
                return;
            }
            animator.SetFloat(ActionSpeed, actionSpeed = speed);
            Fade(state, fade, Base);
            baseState = state;
            baseUntil = Time.time + (holdLast ? 3600f : seconds);
            upperUntil = 0f;
        }

        /// <summary>Freezes the action for a moment, as when a blade is stopped.</summary>
        public void Hold(float seconds)
        {
            heldUntil = Time.time + seconds;
            baseUntil += Time.time < baseUntil ? seconds : 0f;
            upperUntil += Time.time < upperUntil ? seconds : 0f;
        }

        /// <summary>Bends the body the way it was struck, on top of what it plays.</summary>
        public void Flinch(in DamageInfo info, float strength = 1f)
        {
            if (flinch == null && !TryGetComponent(out flinch)) flinch = gameObject.AddComponent<Flinch>();
            flinch.Hit(animator, info.Direction, info.Swing, strength * (info.Source == Team.Player ? Mathf.Clamp(info.Amount / 12f, 0.7f, 1.5f) : 1f));
        }

        /// <summary>Handed variants: Block, BlockHit, Duck.</summary>
        public void PlayHanded(string state, float seconds, bool upperOnly = false, bool holdLast = false)
            => Play(state + Suffix, seconds, upperOnly, 0.08f, holdLast);

        /// <summary>Keeps the current upper-body pose for a little longer (a held block).</summary>
        public void HoldUpper(float seconds) => upperUntil = Mathf.Max(upperUntil, Time.time + seconds);

        /// <summary>Ends a held pose (block, duck) or any full-body action.</summary>
        public void Release()
        {
            baseUntil = 0f;
            upperUntil = 0f;
        }

        public void Die()
        {
            Play("Death", 1.6f, false, 0.1f);
            dead = true;
        }

        public void Revive()
        {
            dead = false;
            baseState = string.Empty;
            baseUntil = upperUntil = 0f;
        }

        private void Fade(string state, float fade, int layer)
        {
            if (animator.isActiveAndEnabled && layer < animator.layerCount && animator.HasState(layer, Animator.StringToHash(state)))
                animator.CrossFadeInFixedTime(state, fade, layer, 0f);
        }
    }
}
