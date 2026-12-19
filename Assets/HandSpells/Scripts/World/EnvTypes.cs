using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>What an element does to the world around it. Derived, never authored per element.</summary>
    [System.Flags]
    public enum EnvFlags
    {
        None = 0,
        Heat = 1,     // scorch, ignite, evaporate, melt
        Wet = 2,      // wet ground, puddles, extinguish
        Cold = 4,     // frost, freeze puddles, extinguish
        Shock = 8,    // scorch star, electrify water, overload lamps
        Gust = 16,    // bend foliage, strip leaves, fan fires
        Solid = 32,   // cracks, rubble
        Radiant = 64, // glowing sigil, brighten lamps, heal burnt plants
    }

    /// <summary>One element touching the world.</summary>
    public struct EnvHit
    {
        public Vector3 Point;
        public float Radius;
        public EnvFlags Flags;
        public float Power;
        public ElementDef Element;
        /// <summary>Impact (true) or a light lingering touch such as a beam tick or a zone (false).</summary>
        public bool Strong;

        public bool Has(EnvFlags f) => (Flags & f) != 0;

        /// <summary>0..1 falloff of this hit at a position.</summary>
        public float Falloff(Vector3 pos, float reach = 1.6f)
        {
            float d = (pos - Point).magnitude;
            return Mathf.Clamp01(1f - d / Mathf.Max(0.5f, Radius * reach));
        }
    }

    /// <summary>Scene objects that respond to elements (plants, lamps, puddles, loose props).</summary>
    public interface IEnvReactive
    {
        void React(in EnvHit hit);
    }

    public static class ElementEnv
    {
        private static readonly Dictionary<ElementDef, EnvFlags> Cache = new Dictionary<ElementDef, EnvFlags>();

        /// <summary>
        /// Base elements map their statuses (Burn→Heat, Wet→Wet, Shock→Shock, Gust→Gust,
        /// Blind→Radiant); fusions inherit both parents. Freeze adds Cold, solid adds Solid.
        /// </summary>
        public static EnvFlags Of(ElementDef e)
        {
            if (e == null) return EnvFlags.None;
            if (Cache.TryGetValue(e, out var f)) return f;
            f = EnvFlags.None;
            if (e.IsFusion && e.parentA != e && e.parentB != e)
                f = Of(e.parentA) | Of(e.parentB);
            else if (e.statuses != null)
                foreach (var s in e.statuses)
                    switch (s.kind)
                    {
                        case StatusKind.Burn: f |= EnvFlags.Heat; break;
                        case StatusKind.Wet: f |= EnvFlags.Wet; break;
                        case StatusKind.Shock: f |= EnvFlags.Shock; break;
                        case StatusKind.Gust: f |= EnvFlags.Gust; break;
                        case StatusKind.Blind: f |= EnvFlags.Radiant; break;
                    }
            if (e.statuses != null)
                foreach (var s in e.statuses)
                    if (s.kind == StatusKind.Freeze) f |= EnvFlags.Cold;
            if (e.solid || e.solidDebris) f |= EnvFlags.Solid;
            // Ice is water that went cold: it freezes instead of soaking.
            if ((f & EnvFlags.Cold) != 0) f &= ~EnvFlags.Wet;
            Cache[e] = f;
            return f;
        }
    }
}
