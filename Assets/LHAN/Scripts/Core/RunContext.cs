using UnityEngine;
using LHAN.Combat;

namespace LHAN.Core
{
    public sealed class RunContext
    {
        public int Seed { get; private set; }
        public int FloorIndex;
        public RunStats Stats = new RunStats();
        public BoonDef[] Boons = new BoonDef[0];
        public object CurrentFloor;
        public object ChosenBoss;
        /// <summary>The campaign battle being played, or null in the dungeon (docs/CAMPAIGN_MODE.md).</summary>
        public SceneId? War;

        public void NewRun(int seed)
        {
            Seed = seed;
            FloorIndex = 1;
            Stats = new RunStats
            {
                startTime = Time.unscaledTime
            };
            Boons = new BoonDef[0];
            CurrentFloor = null;
            ChosenBoss = null;
            War = null;
        }
    }
}
