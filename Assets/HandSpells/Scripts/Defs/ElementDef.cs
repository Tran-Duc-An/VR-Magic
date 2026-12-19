using System;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    public enum ElementSound { Crackle, Whoosh, Zap, Rumble, Splash, Chime }

    public enum StatusKind { Burn, Wet, Shock, Stun, Slow, Blind, Freeze, Root, Gust }

    [Serializable]
    public struct StatusApply
    {
        public StatusKind kind;
        [Tooltip("Seconds.")] public float duration;
        [Tooltip("Burn/Shock: damage per second. Others: unused or strength.")]
        public float magnitude;

        public StatusApply(StatusKind kind, float duration, float magnitude = 0f)
        {
            this.kind = kind;
            this.duration = duration;
            this.magnitude = magnitude;
        }
    }

    /// <summary>
    /// An element is a set of gameplay TRAITS plus a look. Techniques (bolt, pillar, wave...) never
    /// check which element they are; they read these traits. So adding an element = one asset,
    /// and it works with every technique.
    /// </summary>
    [CreateAssetMenu(menuName = "Hand Spells/Element", fileName = "Element")]
    public class ElementDef : ScriptableObject
    {
        public string displayName = "Element";

        [Header("Colors (HDR allowed for bloom)")]
        [ColorUsage(true, true)] public Color core = Color.white;
        [ColorUsage(true, true)] public Color glow = new Color(1f, 0.5f, 0.1f);
        [ColorUsage(true, true)] public Color accent = new Color(1f, 0.2f, 0.05f);
        public Color debrisColor = new Color(0.3f, 0.25f, 0.2f);

        [Header("Look")]
        [Tooltip("Particles drift upward (fire, light) or fall (water, earth). Negative = gravity.")]
        public float upwardDrift = 1f;
        [Tooltip("Noise/turbulence strength for particles (wind is high).")]
        public float turbulence = 0.5f;
        [Tooltip("Random positional jitter for cores/beams (lightning is high).")]
        public float jitter = 0f;
        [Tooltip("Debris is solid chunks (earth) instead of glowing sparks.")]
        public bool solidDebris = false;
        public ElementSound sound = ElementSound.Crackle;
        public float soundPitch = 1f;

        [Header("Gameplay traits")]
        public float damageMul = 1f;
        [Tooltip("Projectile speed multiplier.")]
        public float speedMul = 1f;
        public float radiusMul = 1f;
        [Tooltip("Negative = pulls targets in (magnetism).")]
        public float knockbackMul = 1f;
        [Tooltip("Direct hits also explode with this radius (m). 0 = no explosion.")]
        public float explodeRadius = 0f;
        [Tooltip("Hits jump to this many extra targets.")]
        public int chain = 0;
        public float chainRange = 4f;
        [Tooltip("Projectiles fly through targets.")]
        public bool pierce = false;
        [Tooltip("0..1 projectile turn rate toward the nearest target.")]
        [Range(0f, 1f)] public float homing = 0f;
        [Tooltip("Projectile drop (m/s²). Water/earth arc.")]
        public float gravity = 0f;
        [Tooltip("Structures (walls, pillars, slabs) are physical rock: opaque, keep colliders.")]
        public bool solid = false;
        [Tooltip("Impacts leave a damaging ground zone for this many seconds (lava, mud).")]
        public float linger = 0f;
        public StatusApply[] statuses = Array.Empty<StatusApply>();

        [Header("Fusion (informational)")]
        public ElementDef parentA;
        public ElementDef parentB;

        public bool IsFusion => parentA != null && parentB != null;
    }

    /// <summary>
    /// Element traits after the hand combination is applied. Tier 2 = both hands share the element.
    /// Effects only read this, never the raw asset, so amplification is applied in one place.
    /// </summary>
    public struct ElementTraits
    {
        public int Tier;
        public float DamageMul, SpeedMul, RadiusMul, KnockbackMul;
        public float ExplodeRadius;
        public int Chain;
        public float ChainRange;
        public bool Pierce;
        public float Homing;
        public float Gravity;
        public bool Solid;
        public float Linger;
        public StatusApply[] Statuses;
        public float StatusDurationMul;

        public static ElementTraits From(ElementDef e, int tier)
        {
            bool t2 = tier >= 2;
            return new ElementTraits
            {
                Tier = tier,
                DamageMul = e.damageMul,
                SpeedMul = e.speedMul,
                RadiusMul = e.radiusMul * (t2 ? 1.15f : 1f),
                KnockbackMul = e.knockbackMul,
                ExplodeRadius = e.explodeRadius * (t2 ? 1.5f : 1f),
                Chain = e.chain > 0 ? e.chain + (t2 ? 2 : 0) : 0,
                ChainRange = e.chainRange * (t2 ? 1.3f : 1f),
                Pierce = e.pierce,
                Homing = Mathf.Clamp01(e.homing * (t2 ? 1.4f : 1f)),
                Gravity = e.gravity,
                Solid = e.solid,
                Linger = e.linger * (t2 ? 1.5f : 1f),
                Statuses = e.statuses ?? Array.Empty<StatusApply>(),
                StatusDurationMul = t2 ? 1.5f : 1f,
            };
        }
    }
}
