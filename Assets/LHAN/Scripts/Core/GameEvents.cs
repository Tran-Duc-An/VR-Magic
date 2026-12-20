using System;

namespace LHAN.Core
{
    public struct DamageEvent
    {
        public UnityEngine.Object Target;
        public int Amount;
    }

    public struct EnemyKilledEvent
    {
        public UnityEngine.Object Enemy;
        public int Gold;
    }

    public struct VitalsSnapshot
    {
        public int Hp;
        public int MaxHp;
        public int Armor;
        public int Energy;
    }

    public static class GameEvents
    {
        public static event Action<RunState, RunState> RunStateChanged;
        public static event Action<DamageEvent> DamageDealt;
        public static event Action<EnemyKilledEvent> EnemyKilled;
        public static event Action<int> GoldChanged;
        public static event Action<VitalsSnapshot> VitalsChanged;

        public static void RaiseRunStateChanged(RunState from, RunState to)
            => RunStateChanged?.Invoke(from, to);
        public static void RaiseDamageDealt(DamageEvent eventData)
            => DamageDealt?.Invoke(eventData);
        public static void RaiseEnemyKilled(EnemyKilledEvent eventData)
            => EnemyKilled?.Invoke(eventData);
        public static void RaiseGoldChanged(int gold)
            => GoldChanged?.Invoke(gold);
        public static void RaiseVitalsChanged(VitalsSnapshot snapshot)
            => VitalsChanged?.Invoke(snapshot);
    }
}
