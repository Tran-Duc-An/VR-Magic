using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>GDD §2.24: a look. Any hero can wear any skin; it changes nothing but the model.</summary>
    [CreateAssetMenu(menuName = "LHAN/Skin")]
    public sealed class SkinDef : ScriptableObject
    {
        public string id, displayName, era;
        /// <summary>Built by script and not yet hand-finished; shown to the player as such.</summary>
        public bool firstPass;
        public int order;
        public GameObject modelPrefab;
        /// <summary>The Vietnamese soldiers, listed in Window ▸ Domestic Skins.</summary>
        public bool IsDomestic => id != null && id.StartsWith("v_", System.StringComparison.Ordinal);
    }
}
