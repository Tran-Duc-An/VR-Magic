using System.Collections;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    public struct SpellHit
    {
        public float Amount;
        public Vector3 Point;
        public Vector3 Push;      // impulse (m/s)
        public ElementDef Element;
    }

    /// <summary>Anything spells can aim at or home on (dummies, enemies).</summary>
    public interface IAimTarget
    {
        Vector3 Center { get; }
        bool Alive { get; }
    }

    /// <summary>Live aim targets, for aim assist and homing.</summary>
    public static class AimTargets
    {
        public static readonly System.Collections.Generic.List<IAimTarget> All = new System.Collections.Generic.List<IAimTarget>();
    }

    public interface IDamageable
    {
        void TakeHit(in SpellHit hit);
        /// <summary>Continuous force (vortex pull, shield push) without damage.</summary>
        void Push(Vector3 velocity);
        Vector3 Center { get; }
        /// <summary>Burn, Wet, Shock... Null if the target takes no statuses.</summary>
        StatusSet Statuses { get; }
    }
}
