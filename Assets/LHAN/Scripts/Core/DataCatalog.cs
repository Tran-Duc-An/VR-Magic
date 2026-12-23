using System.Collections.Generic;
using LHAN.Combat;
using UnityEngine;

namespace LHAN.Core
{
    /// <summary>ScriptableObject defs loaded at runtime from Resources/LHAN/DataCatalog (built by PrefabFactory).</summary>
    [CreateAssetMenu(menuName = "LHAN/Data Catalog")]
    public sealed class DataCatalog : ScriptableObject
    {
        public const string ResourcePath = "LHAN/DataCatalog";

        public WeaponDef[] weapons = new WeaponDef[0];
        public SpellDef[] spells = new SpellDef[0];
        public ConsumableDef[] consumables = new ConsumableDef[0];
        public BoonDef[] boons = new BoonDef[0];
        public EnemyDef[] enemies = new EnemyDef[0];
        public BossDef[] bosses = new BossDef[0];
        public SpecialEventDef[] events = new SpecialEventDef[0];
        public HeroDef[] heroes = new HeroDef[0];
        public HeroSkillDef[] skills = new HeroSkillDef[0];

        public SkinDef[] skins = new SkinDef[0];

        private static DataCatalog cached;

        public static DataCatalog Load()
        {
            if (cached == null) cached = Resources.Load<DataCatalog>(ResourcePath);
            return cached;
        }

        public static void ResetCache() => cached = null;

        /// <summary>Returns every def of type T: the catalog entries first, then any extra loaded instances.</summary>
        public static T[] FindAll<T>() where T : Object
        {
            var list = new List<T>();
            DataCatalog catalog = Load();
            if (catalog != null)
            {
                AddDefs(list, catalog.weapons);
                AddDefs(list, catalog.spells);
                AddDefs(list, catalog.consumables);
                AddDefs(list, catalog.boons);
                AddDefs(list, catalog.enemies);
                AddDefs(list, catalog.bosses);
                AddDefs(list, catalog.events);
                AddDefs(list, catalog.heroes);
                AddDefs(list, catalog.skills);
                AddDefs(list, catalog.skins);
            }
            foreach (T item in Resources.FindObjectsOfTypeAll<T>())
                if (item != null && !list.Contains(item)) list.Add(item);
            return list.ToArray();
        }

        private static void AddDefs<T>(List<T> list, Object[] source) where T : Object
        {
            if (source == null) return;
            for (int i = 0; i < source.Length; i++)
            {
                T typed = source[i] as T;
                if (typed != null && !list.Contains(typed)) list.Add(typed);
            }
        }
    }
}
