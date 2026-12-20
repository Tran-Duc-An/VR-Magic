using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// A weapon or consumable item that can be found in chests/shops. Each has a one-line flavor tag.
    /// </summary>
    [CreateAssetMenu(menuName = "LHAN/Item", fileName = "Item")]
    public class ItemDef : ScriptableObject
    {
        public string displayName = "Item";
        [Tooltip("One-line flavor tag shown in the HUD / chest.")]
        public string flavor = "";
        public Sprite icon;
        public ElementDef element;
        [Tooltip("Damage multiplier applied to the right-hand spell while this is equipped.")]
        public float damageMul = 1f;
        public float speedMul = 1f;
        [Tooltip("Seconds of cooldown reduction (0..1).")]
        [Range(0f, 1f)] public float cooldownReduction;
        public bool isConsumable;
        [Tooltip("Healing amount when consumed.")]
        public float healAmount;
        public int coinPrice;
    }
}
