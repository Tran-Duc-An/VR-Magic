using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    public enum TriggerKind
    {
        [Tooltip("Swing along a direction (MotionDef).")] Stroke,
        [Tooltip("Both hands rush together and touch (MotionDef = closing stroke).")] Contact,
        [Tooltip("Change from the armed seal to another hand shape.")] Transition,
        [Tooltip("Draw a circle.")] Circle,
        [Tooltip("Hold still (one hand, other hand not armed).")] Hold
    }

    public enum AimMode
    {
        [Tooltip("Where the player looks (head forward). Best for projectiles/targets.")] Gaze,
        [Tooltip("The detected stroke direction (needed for sweeps: left vs right).")] Stroke
    }

    /// <summary>
    /// One move of a seal: armed seal(s) + trigger → technique.
    /// One-hand abilities live on their HandPoseDef (each seal owns its moveset);
    /// two-hand abilities live in the SpellBook.
    /// </summary>
    [CreateAssetMenu(menuName = "Hand Spells/Ability", fileName = "Ability")]
    public class AbilityDef : ScriptableObject
    {
        public string displayName = "Ability";
        [Tooltip("Short hint shown in the HUD, e.g. 'punch forward'.")]
        public string hint = "";

        [Header("Hands")]
        public bool twoHanded;
        [Tooltip("Seal of the acting hand. Two-handed: one of the hands. Null = any armed seal.")]
        public HandPoseDef seal;
        [Tooltip("Two-handed: seal of the other hand. Null = any armed seal.")]
        public HandPoseDef secondSeal;
        [Tooltip("Two-handed: required relation while arming (joined, apart). Null = any.")]
        public BimanualRelationDef relation;

        [Header("Trigger")]
        public TriggerKind trigger = TriggerKind.Stroke;
        [Tooltip("Stroke / Contact: the motion.")]
        public MotionDef stroke;
        [Tooltip("Two-handed stroke: one hand moves (stroke), the other must stay still (bow).")]
        public bool anchorOtherHand;
        [Tooltip("Transition: target hand shape (need not be an armable seal).")]
        public HandPoseDef transitionTo;
        [Tooltip("Circle: degrees to draw.")]
        public float circleDegrees = 300f;
        [Tooltip("Hold: seconds of stillness after arming.")]
        public float holdTime = 1.2f;

        [Header("Result")]
        public TechniqueDef technique;
        public AimMode aim = AimMode.Gaze;
        public int priority;

        /// <summary>More constrained abilities win conflicts.</summary>
        public int Specificity =>
            (twoHanded ? 10 : 0) + (seal != null ? 2 : 0) + (secondSeal != null ? 2 : 0) +
            (relation != null ? 1 : 0) + (anchorOtherHand ? 1 : 0) + priority;
    }
}
