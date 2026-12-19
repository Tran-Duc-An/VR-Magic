using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>How the two hands relate while charging (joined, apart, palms facing...).</summary>
    [CreateAssetMenu(menuName = "Hand Spells/Bimanual Relation", fileName = "Relation")]
    public class BimanualRelationDef : ScriptableObject
    {
        public string displayName = "Relation";

        [Tooltip("Allowed palm-to-palm distance (m).")]
        public Vector2 distanceRange = new Vector2(0f, 0.2f);

        [Tooltip("Minimum 'palms facing each other' value (-1..1). -1 disables the check.")]
        [Range(-1f, 1f)] public float minPalmsFacing = -1f;

        public float Score(in BimanualFeatures b)
        {
            if (!b.Tracked) return 0f;
            float d = b.Distance < distanceRange.x ? distanceRange.x - b.Distance
                    : b.Distance > distanceRange.y ? b.Distance - distanceRange.y : 0f;
            float s = Mathf.Exp(-(d / 0.08f) * (d / 0.08f));

            if (minPalmsFacing > -1f && b.PalmsFacing < minPalmsFacing)
            {
                float x = (minPalmsFacing - b.PalmsFacing) / 0.3f;
                s *= Mathf.Exp(-x * x);
            }
            return s;
        }
    }
}
