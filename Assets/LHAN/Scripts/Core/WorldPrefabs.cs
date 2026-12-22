using UnityEngine;

namespace LHAN.Core
{
    /// <summary>Prefab references loaded at runtime from Resources/LHAN/WorldPrefabs (built by PrefabFactory).</summary>
    [CreateAssetMenu(menuName = "LHAN/World Prefabs")]
    public sealed class WorldPrefabs : ScriptableObject
    {
        public const string ResourcePath = "LHAN/WorldPrefabs";

        public GameObject[] hubNpcs = new GameObject[4];
        public GameObject shopkeeper;
        public GameObject chest;
        public GameObject goldChest;
        public GameObject portal;
        public GameObject shopPedestal;
        public GameObject coin;
        public GameObject energyOrb;
        public GameObject hpOrb;

        private static WorldPrefabs cached;

        public static WorldPrefabs Load()
        {
            if (cached == null) cached = Resources.Load<WorldPrefabs>(ResourcePath);
            return cached;
        }

        public static void ResetCache() => cached = null;
    }
}
