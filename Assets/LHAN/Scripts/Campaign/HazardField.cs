using System.Collections.Generic;
using LHAN.Combat;
using LHAN.Player;
using UnityEngine;

namespace LHAN.Campaign
{
    public enum HazardKind { Stakes, Mud, Fire }

    /// <summary>Remembers when each body may be hurt again. Stepping out and back in does not reset it.</summary>
    public sealed class ContactClock
    {
        private readonly Dictionary<int, float> next = new Dictionary<int, float>();

        public bool Due(int id, float now, float interval)
        {
            if (next.TryGetValue(id, out float at) && now < at) return false;
            next[id] = now + interval;
            return true;
        }
    }

    /// <summary>Ground that hurts or slows both sides (§3.7). Patches are flat boxes in this object's space.</summary>
    public sealed class HazardField : MonoBehaviour
    {
        public const float StakeEnemyInterval = 2.5f, FireEnemyInterval = 1f, PlayerInterval = 1f;
        public const int StakeEnemyDamage = 10, FireEnemyDamage = 4, PlayerDamage = 1;
        public const float MudPlayer = 0.75f, MudEnemy = 0.75f, MudHeavy = 0.4f;

        public HazardKind kind;
        public bool live = true;
        public Vector3[] centres = new Vector3[0];
        public Vector2 patch = new Vector2(4f, 4f);

        private static readonly List<HazardField> all = new List<HazardField>();
        public static IReadOnlyList<HazardField> All => all;
        private readonly ContactClock clock = new ContactClock();
        private PlayerController player;

        public int DamageToEnemies { get; private set; }
        public int DamageToPlayer { get; private set; }

        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        public bool Touching(Vector3 world)
        {
            Vector3 at = transform.InverseTransformPoint(world);
            foreach (var c in centres)
                if (Mathf.Abs(at.x - c.x) <= patch.x * 0.5f && Mathf.Abs(at.z - c.z) <= patch.y * 0.5f) return true;
            return false;
        }

        /// <summary>The slowest ground under this point.</summary>
        public static float SpeedAt(Vector3 world, bool isPlayer, bool heavy)
        {
            float slowest = 1f;
            foreach (var field in all)
                if (field.live && field.kind == HazardKind.Mud && field.Touching(world))
                    slowest = Mathf.Min(slowest, isPlayer ? MudPlayer : heavy ? MudHeavy : MudEnemy);
            return slowest;
        }

        private void Update()
        {
            if (!live || kind == HazardKind.Mud) return;
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            if (player != null && player.IsAlive && Touching(player.transform.position) && clock.Due(player.GetInstanceID(), Time.time, PlayerInterval))
            {
                int before = player.Hp + player.Armor;
                player.ApplyDamage(Hit(PlayerDamage, player.transform));
                DamageToPlayer += before - player.Hp - player.Armor;
            }
            bool stakes = kind == HazardKind.Stakes;
            // A dying enemy leaves the list, so walk it backwards.
            for (int i = EnemyBrain.Alive.Count - 1; i >= 0; i--)
            {
                var enemy = EnemyBrain.Alive[i];
                if (enemy == null || !enemy.IsAlive || !Touching(enemy.transform.position) ||
                    !clock.Due(enemy.GetInstanceID(), Time.time, stakes ? StakeEnemyInterval : FireEnemyInterval)) continue;
                var health = enemy.GetComponent<Health>();
                int before = health.Current;
                enemy.ApplyDamage(Hit(stakes ? StakeEnemyDamage : FireEnemyDamage, enemy.transform));
                DamageToEnemies += before - health.Current;
            }
        }

        private static DamageInfo Hit(int amount, Transform body)
            => new DamageInfo(amount, Team.Neutral, DamageKind.Trap, body.position, Vector3.zero, 0f, null, false);
    }
}
