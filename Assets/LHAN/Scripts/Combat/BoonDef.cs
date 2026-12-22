using UnityEngine;

namespace LHAN.Combat
{
    [CreateAssetMenu(menuName = "LHAN/Boon")]
    public sealed class BoonDef : ScriptableObject
    {
        public string id, displayName, flavor, iconKey, effectDescription;
        public Rarity rarity;
        public int weight;
        public int maxStacks;
        public BoonEffect effect;
        public float value, value2;
        public Color iconTint = Color.white;
    }
}
