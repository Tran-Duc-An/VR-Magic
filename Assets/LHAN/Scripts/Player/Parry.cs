using LHAN.Combat;

namespace LHAN.Player
{
    /// <summary>
    /// GDD §2.22: what attacking out of a block does. Right after a blow was stopped it is a riposte; just before a blow lands,
    /// with the same kind of attack, it is a counter. Both guard the front for a moment and cost no stamina. Plain code on a
    /// clock, so the windows can be tested.
    /// </summary>
    public sealed class Parry
    {
        /// <summary>Seconds after a stopped blow in which an attack is a riposte, and how long the front stays guarded.</summary>
        public const float RiposteWindow = 0.5f, WardSeconds = 0.5f;
        /// <summary>A counter may start this long before the blow lands. Wider than in Chivalry 2, because hands on a camera are later than keys.</summary>
        public const float CounterWindow = 0.35f;
        /// <summary>The wrong attack this close to the blow still counts as a block.</summary>
        public const float Forgiveness = 0.1f;

        private float riposteUntil = -1f, wardUntil = -1f, counterUntil = -1f, slipUntil = -1f;
        private AttackType counterType;

        public bool CanRiposte(float now) => now < riposteUntil;
        /// <summary>The front is guarded for free.</summary>
        public bool Warded(float now) => now < wardUntil;
        public bool Countering(float now) => now < counterUntil;
        public AttackType CounterType => counterType;
        /// <summary>The guard was let go so recently that it still holds.</summary>
        public bool StillUp(float now) => now < slipUntil;

        public void Clear() => riposteUntil = wardUntil = counterUntil = slipUntil = -1f;

        /// <summary>The player attacks. Returns true if it is a riposte.</summary>
        public bool Attack(AttackType type, bool blocking, float now)
        {
            if (CanRiposte(now))
            {
                riposteUntil = -1f;
                wardUntil = now + WardSeconds;
                return true;
            }
            if (!blocking) return false;
            counterType = type;
            counterUntil = now + CounterWindow;
            slipUntil = now + Forgiveness;
            return false;
        }

        /// <summary>A blow was stopped. Returns true if it cost nothing.</summary>
        public bool Stopped(HitOutcome outcome, bool blocking, float now)
        {
            bool free = outcome == HitOutcome.Countered || Warded(now);
            // The attack that stopped it is already on its way: guard it. A plain block opens the window for one.
            if (!free && blocking) riposteUntil = now + RiposteWindow;
            else if (!Warded(now)) wardUntil = now + WardSeconds;
            counterUntil = slipUntil = -1f;
            return free;
        }
    }
}
