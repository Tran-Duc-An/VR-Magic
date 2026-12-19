using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Two different hand elements → one hybrid element. Order does not matter.</summary>
    [CreateAssetMenu(menuName = "Hand Spells/Fusion Table", fileName = "FusionTable")]
    public class FusionTable : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public ElementDef a;
            public ElementDef b;
            public ElementDef result;
        }

        public List<Entry> entries = new List<Entry>();

        public ElementDef Resolve(ElementDef a, ElementDef b)
        {
            foreach (var e in entries)
                if ((e.a == a && e.b == b) || (e.a == b && e.b == a))
                    return e.result;
            return null;
        }
    }
}
