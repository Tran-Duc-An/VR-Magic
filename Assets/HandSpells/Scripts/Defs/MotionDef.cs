using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    public enum MotionSubject
    {
        [Tooltip("One hand's palm; for two-hand abilities the midpoint of both palms.")]
        Hand,
        [Tooltip("Distance between the two palms (two hands only). direction.x: +1 apart, -1 together.")]
        Separation
    }

    /// <summary>
    /// A stroke, body-frame: +X right, +Y up, +Z forward. Pure kinematics; what it does is decided
    /// by the AbilityDef that uses it, so one stroke serves every seal.
    /// </summary>
    [CreateAssetMenu(menuName = "Hand Spells/Motion", fileName = "Motion")]
    public class MotionDef : ScriptableObject
    {
        public string displayName = "Motion";
        public MotionSubject subject = MotionSubject.Hand;

        [Tooltip("Body-frame direction. For Separation use (+1,0,0) apart or (-1,0,0) together.")]
        public Vector3 direction = Vector3.forward;
        [Tooltip("Accept the exact opposite direction too (e.g. sweep left OR right).")]
        public bool bidirectional;

        [Tooltip("Minimum travel along direction (m) inside the window.")]
        public float minDistance = 0.25f;
        [Tooltip("Minimum peak speed along direction (m/s).")]
        public float minSpeed = 1.4f;
        [Tooltip("Time window the stroke must fit in (s).")]
        public float window = 0.35f;
        public float angleTolerance = 35f;
    }
}
