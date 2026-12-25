using UnityEngine;

namespace LHAN.Combat
{
    [CreateAssetMenu(menuName = "LHAN/Boss")]
    public sealed class BossDef : ScriptableObject
    {
        /// <summary>A campaign commander; never picked for the dungeon.</summary>
        public bool campaignOnly;
        public string id, nameLine, quipLine, modelKey, rightHandProp, leftHandProp, musicKey, movesetJson;
        public GameObject prefab;
        public int hp, contactDamage;
        public float speed, modelScale = 1f, hoverHeight, chillSlowMultiplier = 0.2f;
        public bool twoHanded;
        public bool immuneToKnockback, immuneToFreeze;
        public float[] phaseThresholds = { 0.6f, 0.25f };
    }
}
