using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Which effect template plays the technique.</summary>
    public enum TechniqueKind { Projectile, Area, Sweep, Cone, Wall, Vortex, Shield, Beam, Crush }

    /// <summary>Where an area technique lands.</summary>
    public enum TargetMode
    {
        [Tooltip("Ground under the gaze/aim point (clamped to range).")] AimGround,
        [Tooltip("Ground a few meters ahead of the body.")] AheadGround,
        [Tooltip("Around the player.")] Self,
        [Tooltip("At the casting hand.")] Hand
    }

    public enum AreaStyle
    {
        [Tooltip("Single blast.")] Burst,
        [Tooltip("Column erupting from the ground (launches up).")] Pillar,
        [Tooltip("Ring expanding from the player.")] Nova,
        [Tooltip("Falls from the sky onto the point.")] SkyStrike,
        [Tooltip("Bursts placed on a circle, then the center.")] Ring,
        [Tooltip("Lasting ground area that ticks.")] Zone,
        [Tooltip("Line of eruptions rolling forward.")] Quake
    }

    /// <summary>
    /// A technique (chiêu): what the seal DOES, element-agnostic. The element only modulates it
    /// through traits (explode, chain, gravity, solid, status...).
    /// </summary>
    [CreateAssetMenu(menuName = "Hand Spells/Technique", fileName = "Technique")]
    public class TechniqueDef : ScriptableObject
    {
        public string displayName = "Technique";
        public TechniqueKind kind = TechniqueKind.Projectile;

        [Header("Common")]
        public float damage = 15f;
        public float knockback = 4f;
        [Tooltip("Hit/area radius (m) at power 1.")]
        public float radius = 1.2f;
        [Tooltip("Max reach (m).")]
        public float range = 30f;
        [Tooltip("Size multiplier of visuals.")]
        public float size = 1f;
        [Tooltip("Seconds the technique stays active (beam, zone, wall, shield...). 0 = default.")]
        public float duration = 0f;
        [Tooltip("Delay before it lands (telegraph).")]
        public float delay = 0f;

        [Header("Projectile")]
        public float speed = 16f;
        public int count = 1;
        public float spreadDeg = 0f;
        [Tooltip("Seconds between shots when count > 1.")]
        public float interval = 0f;
        [Range(0f, 1f)] public float homing = 0f;
        public bool pierce = false;
        public float gravity = 0f;
        [Tooltip("Hook: pulls the first target back to the player.")]
        public bool pull = false;

        [Header("Area")]
        public TargetMode target = TargetMode.AimGround;
        public AreaStyle areaStyle = AreaStyle.Burst;

        [Header("Cone / Sweep")]
        [Tooltip("Cone half-angle, or sweep arc half-angle (deg).")]
        public float angle = 35f;
    }
}
