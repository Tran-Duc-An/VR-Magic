using UnityEngine;

namespace LHAN.Combat
{
    [CreateAssetMenu(menuName = "LHAN/Boss")]
    public sealed class BossDef : ScriptableObject
    {
        public string id, nameLine, quipLine, modelKey, rightHandProp, leftHandProp, musicKey, movesetJson;
        public GameObject prefab;
        public int hp, contactDamage;
        public float speed, modelScale = 1f;
        public bool twoHanded;
        public bool immuneToKnockback;
        public float[] phaseThresholds = { 0.6f, 0.25f };
    }
}
