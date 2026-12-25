using System;
using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Combat
{
    public enum Team { Player, Enemy, Neutral }
    public enum DamageKind { Melee, Projectile, Skill, Explosion, Trap, Contact }

    public readonly struct DamageInfo
    {
        public readonly int Amount;
        public readonly Team Source;
        public readonly DamageKind Kind;
        public readonly Vector3 Point;
        public readonly Vector3 Direction;
        public readonly float Knockback;
        public readonly bool Crit;
        /// <summary>Which way the blade was going; zero if there was none.</summary>
        public readonly Vector3 Swing;

        public DamageInfo(int amount, Team source, DamageKind kind, Vector3 point, Vector3 direction,
            float knockback, bool crit, Vector3 swing = default)
        {
            Amount = Mathf.Max(0, amount);
            Source = source;
            Kind = kind;
            Point = point;
            Direction = direction;
            Knockback = Mathf.Max(0f, knockback);
            Crit = crit;
            Swing = swing;
        }

        public DamageInfo WithAmount(int amount)
            => new DamageInfo(amount, Source, Kind, Point, Direction, Knockback, Crit, Swing);
    }

    public interface IDamageable
    {
        Team Team { get; }
        bool IsAlive { get; }
        void ApplyDamage(in DamageInfo info);
    }

    public interface IAimTarget
    {
        Transform AimPoint { get; }
        bool IsAlive { get; }
        float AimPriority { get; }
    }

    public static class DamageUtility
    {
        public static IDamageable Find(Component source)
        {
            if (source == null) return null;
            var enemy = source.GetComponentInParent<EnemyBrain>();
            if (enemy != null) return enemy;
            var boss = source.GetComponentInParent<BossBrain>();
            if (boss != null) return boss;
            var health = source.GetComponentInParent<Health>();
            if (health != null) return health;
            foreach (var behaviour in source.GetComponentsInParent<MonoBehaviour>())
                if (behaviour is IDamageable damageable) return damageable;
            return null;
        }
    }

    public static class AimTargets
    {
        private static readonly List<IAimTarget> targets = new List<IAimTarget>();
        private static readonly List<IAimTarget> snapshot = new List<IAimTarget>();

        public static IReadOnlyList<IAimTarget> All
        {
            get
            {
                targets.RemoveAll(target => target == null || !TargetAlive(target));
                return targets;
            }
        }

        public static void Register(IAimTarget target)
        {
            if (target != null && !targets.Contains(target))
                targets.Add(target);
        }

        public static void Unregister(IAimTarget target)
        {
            if (target != null) targets.Remove(target);
        }

        public static void Clear()
        {
            targets.Clear();
            snapshot.Clear();
        }

        public static List<IAimTarget> CopyTargets()
        {
            snapshot.Clear();
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                var target = targets[i];
                if (!TargetAlive(target)) targets.RemoveAt(i);
                else snapshot.Add(target);
            }
            return snapshot;
        }

        private static bool TargetAlive(IAimTarget target)
        {
            if (target == null || !target.IsAlive) return false;
            if (target is UnityEngine.Object unityObject && unityObject == null) return false;
            return target.AimPoint != null;
        }
    }
}
