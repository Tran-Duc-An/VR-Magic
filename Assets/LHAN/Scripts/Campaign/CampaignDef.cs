using LHAN.Core;
using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>The battles in the order they are played.</summary>
    [CreateAssetMenu(menuName = "LHAN/Campaign/Campaign")]
    public sealed class CampaignDef : ScriptableObject
    {
        public const string ResourcePath = "LHAN/Campaign";
        public WarDef[] wars = new WarDef[0];

        private static CampaignDef cached;
        public static CampaignDef Load() => cached != null ? cached : cached = Resources.Load<CampaignDef>(ResourcePath);
        public WarDef Find(SceneId scene) => System.Array.Find(wars, w => w != null && w.scene == scene);
    }
}
