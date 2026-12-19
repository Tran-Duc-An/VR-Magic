using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Cross-spell combo: a target already carrying <see cref="present"/> receives
    /// <see cref="incoming"/> → bonus damage / area / new status. Independent of seals and techniques.
    /// </summary>
    [CreateAssetMenu(menuName = "Hand Spells/Reaction", fileName = "Reaction")]
    public class ReactionDef : ScriptableObject
    {
        public string displayName = "REACTION";
        public StatusKind present;
        public StatusKind incoming;

        [Header("Result")]
        public float bonusDamage = 15f;
        [Tooltip("0 = only the target. >0 = also hits targets around it.")]
        public float areaRadius = 0f;
        [Tooltip("Status spread to everything the reaction hits.")]
        public bool applyStatus;
        public StatusApply status;
        [Tooltip("Remove the present status (steam puts out the fire).")]
        public bool consumePresent = true;
        [Tooltip("Seconds before this reaction can fire again on the same target " +
                 "(stops beams / multi-hit spells from re-triggering it every tick).")]
        public float cooldown = 1.5f;
        [ColorUsage(true, true)] public Color color = Color.white;
    }
}
