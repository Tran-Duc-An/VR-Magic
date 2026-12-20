using UnityEngine;

namespace LHAN.Combat
{
    [CreateAssetMenu(menuName = "LHAN/Special Event")]
    public sealed class SpecialEventDef : ScriptableObject
    {
        public string id, displayName, flavor, interaction, effectDescription, centrepieceKey;
        public int weight;
        public SpecialEventKind kind;
        public GameObject centrepiecePrefab;
    }
}
