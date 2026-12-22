using System;

namespace LHAN.Core
{
    [Serializable]
    public sealed class RunStats
    {
        public float startTime;
        public float endTime;
        public int kills;
        public int roomsCleared;
        public int goldEarned;
        public int damageTaken;
        public int floorReached;
        public bool victory;

        public float Duration => endTime - startTime;
    }
}
