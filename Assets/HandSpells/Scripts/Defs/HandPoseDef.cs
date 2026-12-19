using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    public enum PalmFacing { Any, Forward, Backward, Up, Down, Inward, Outward }

    /// <summary>
    /// A seal (static hand shape) and its moveset. Element-free: the element comes from the hand's
    /// loadout. Add a new seal = new asset + its abilities; it works with every element.
    /// </summary>
    [CreateAssetMenu(menuName = "Hand Spells/Hand Pose (Seal)", fileName = "Pose")]
    public class HandPoseDef : ScriptableObject
    {
        public string displayName = "Seal";

        [Tooltip("False = only a shape to detect (e.g. transition target), never armed.")]
        public bool armable = true;

        [Tooltip("One-hand moves of this seal.")]
        public List<AbilityDef> abilities = new List<AbilityDef>();

        [Tooltip("Allowed curl range per finger (Thumb, Index, Middle, Ring, Pinky). 0 = straight, 1 = curled.")]
        public Vector2[] curlRanges =
        {
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f)
        };

        [Tooltip("Score falloff width outside a curl range.")]
        public float curlFalloff = 0.12f;

        public PalmFacing palmFacing = PalmFacing.Any;
        public float palmToleranceDeg = 50f;

        [Tooltip("How long the seal must be held before it is charged.")]
        public float holdTime = 0.25f;

        /// <summary>Soft match score 0..1.</summary>
        public float Score(in HandFeatures f)
        {
            if (!f.Tracked) return 0f;

            // Geometric mean of finger scores: one badly wrong finger hurts, but not to zero instantly.
            float logSum = 0f;
            for (int i = 0; i < 5; i++)
            {
                Vector2 r = i < curlRanges.Length ? curlRanges[i] : new Vector2(0f, 1f);
                float c = f.Sample.GetCurl(i);
                float d = c < r.x ? r.x - c : (c > r.y ? c - r.y : 0f);
                float s = Mathf.Exp(-(d / curlFalloff) * (d / curlFalloff));
                logSum += Mathf.Log(Mathf.Max(s, 1e-6f));
            }
            float fingers = Mathf.Exp(logSum / 5f);

            return fingers * PalmScore(f);
        }

        private float PalmScore(in HandFeatures f)
        {
            if (palmFacing == PalmFacing.Any) return 1f;
            Vector3 target = TargetNormal(palmFacing, f.Side);
            float angle = Vector3.Angle(f.PalmNormalBody, target);
            if (angle <= palmToleranceDeg) return 1f;
            float x = (angle - palmToleranceDeg) / 20f;
            return Mathf.Exp(-x * x);
        }

        public static Vector3 TargetNormal(PalmFacing facing, HandSide side)
        {
            float inward = side == HandSide.Left ? 1f : -1f;
            switch (facing)
            {
                case PalmFacing.Forward: return Vector3.forward;
                case PalmFacing.Backward: return Vector3.back;
                case PalmFacing.Up: return Vector3.up;
                case PalmFacing.Down: return Vector3.down;
                case PalmFacing.Inward: return new Vector3(inward, 0f, 0f);
                case PalmFacing.Outward: return new Vector3(-inward, 0f, 0f);
                default: return Vector3.forward;
            }
        }
    }
}
