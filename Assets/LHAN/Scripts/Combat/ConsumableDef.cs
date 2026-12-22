using UnityEngine;

namespace LHAN.Combat
{
    [CreateAssetMenu(menuName = "LHAN/Consumable")]
    public sealed class ConsumableDef : ScriptableObject
    {
        public string id, displayName, flavor, iconKey;
        public int price;
        public int heal, energy, armorFill, tempArmor;
        public float tempDuration;
        public bool fillArmorToMax;
        public GameObject pickupPrefab;
    }
}
