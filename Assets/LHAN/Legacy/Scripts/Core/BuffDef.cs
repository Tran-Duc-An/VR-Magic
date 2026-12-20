using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// One boon offered at end-of-floor (1-of-3) and in Special rooms. Buffs stack and persist for
    /// the rest of the run. Each buff has a casual one-line flavor tag.
    /// </summary>
    [CreateAssetMenu(menuName = "LHAN/Buff", fileName = "Buff")]
    public class BuffDef : ScriptableObject
    {
        public string displayName = "Buff";
        [Tooltip("One-line flavor tag shown on the pick card (Soul Knight style).")]
        public string flavor = "";
        public Sprite icon;
        [Header("Stats")]
        public float maxHealthAdd;
        [Tooltip("Multiply incoming healing (1 = normal).")]
        public float healMult = 1f;
        public float damageMul = 1f;
        public float speedMul = 1f;
        public float cooldownReduction = 0f; // 0..1
        public float manaRegen = 0f;
        [Header("Element")]
        public ElementDef element;
        [Tooltip("When set, this buff replaces the right-hand element with this one.")]
        public bool setRightElement;
    }
}
