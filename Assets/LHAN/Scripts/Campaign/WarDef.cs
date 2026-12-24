using System;
using LHAN.Combat;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Campaign
{
    [Serializable]
    public sealed class WarWave
    {
        public EnemyDef[] enemies = new EnemyDef[0];
        public string line;
    }

    [Serializable]
    public sealed class WarArea
    {
        public string name;
        public WarWave[] waves = new WarWave[0];
        /// <summary>The big moment starts when this wave is nearly beaten; -1 means this area has none.</summary>
        public int momentAfterWave = -1;
        public string momentLine;
        /// <summary>Missiles fall from this wave on; -1 means never.</summary>
        public int strikesFromWave = -1;
        /// <summary>Shown one after another on the ride to the next area.</summary>
        public string[] rideLines = new string[0];
    }

    /// <summary>One campaign battle (docs/CAMPAIGN_MODE.md). The place itself is a hand-editable scene.</summary>
    [CreateAssetMenu(menuName = "LHAN/Campaign/Battle")]
    public sealed class WarDef : ScriptableObject
    {
        public SceneId scene;
        public string title, sides;
        [TextArea] public string briefing;
        [Header("Player's soldier")] public string soldierName, skinId, meleeId, rangedId;
        [Header("Enemy army")] public Color armyColor = Color.white;
        public GameObject armyHat;
        public float enemyHealth = 1f;
        [Header("Fight")] public string startLine;
        public WarArea[] areas = new WarArea[0];
        public BossDef boss;
        [Header("Ending")] public string victoryTitle;
        public string victoryLine, defeatTitle, defeatLine;
        [TextArea] public string happened, invented;
        /// <summary>Longitude and latitude, for the campaign map.</summary>
        public Vector2 place;
    }
}
