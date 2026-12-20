using System;
using UnityEngine;

namespace LHAN.Combat
{
    [CreateAssetMenu(menuName = "LHAN/Loot Table")]
    public sealed class LootTable : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public LootKind kind;
            public string itemId;
            public int weight;
            public int min, max;
            public bool hasRarity;
            public Rarity rarity;
            public bool guaranteed;
            public int rollGroup;
        }

        public string displayName, description;
        public Entry[] entries;
    }
}
