using System.Collections.Generic;
using System.Linq;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon;
using LHAN.Player;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools
{
    /// <summary>
    /// Fights real rooms in play mode and writes down what happened. "still" never defends, "block" only blocks,
    /// "riposte" blocks and hits back at once, "counter" meets each blow with the same kind of attack out of a block,
    /// "skilled" gives the right answer 0.3 s after a wind-up starts, "melee" attacks and never defends.
    /// </summary>
    public static class FightBot
    {
        private const float HumanDelay = 0.30f;
        private static string mode = "";
        private static PlayerController player;
        private static float started, turnHold, lastTime;
        private static int maxAttackers, startHp, blows;
        private static double roomEnds;
        private static readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        private static readonly Dictionary<EnemyBrain, float> seen = new Dictionary<EnemyBrain, float>();
        private static readonly HashSet<EnemyBrain> answered = new HashSet<EnemyBrain>();
        private static RoomRuntime room;
        public static bool Running => mode.Length > 0;
        public static string Report { get; private set; } = "";

        public static string Begin(string how, int roomIndex = 0, float maxSeconds = 90f, float timeScale = 2f)
        {
            player = Object.FindFirstObjectByType<PlayerController>();
            var builder = Object.FindFirstObjectByType<DungeonBuilder>();
            room = builder.Rooms.Where(r => r.Node.Type == RoomType.Combat && !r.Cleared).Skip(roomIndex).FirstOrDefault();
            if (room == null) return "no room";
            war = null;
            Start(how, maxSeconds, timeScale);
            player.Teleport(new Vector3(room.Interior.center.x, 0f, room.Interior.min.z + 5f), 0f);
            return "room " + room.Node.Id;
        }

        /// <summary>A campaign battle: rides the route, fights every area, takes the middle boon and beats the commander.</summary>
        public static string BeginWar(string how, float maxSeconds = 900f, float timeScale = 3f)
        {
            player = Object.FindFirstObjectByType<PlayerController>();
            war = LHAN.Campaign.WarDirector.Current;
            if (war == null) return "no battle";
            room = null;
            answeredAt = -1f;
            Start(how, maxSeconds, timeScale);
            return "war";
        }

        private static LHAN.Campaign.WarDirector war;

        /// <summary>True when the war run needs no fight logic this frame.</summary>
        private static bool Ride(List<EnemyBrain> enemies)
        {
            var state = RunManager.Instance.State;
            if (state == RunState.Victory) { End("WON"); return true; }
            if (state == RunState.BoonChoice)
            {
                RunManager.Instance.NotifyBoonPicked(RunManager.Instance.BoonChoices[1]);
                Time.timeScale = speed;
                return true;
            }
            var bag = player.GetComponent<Inventory>();
            if (player.Hp <= 2 && bag.PotionCount > 0 && bag.UsePotion()) Count("potion");
            var boss = Object.FindFirstObjectByType<BossBrain>();
            if (boss != null && boss.IsAlive && state == RunState.BossFight) { Duel(boss); return true; }
            if (war.Fighting || enemies.Count > 0) return false;
            player.Defense.BotBlock = false;
            Vector3 to = war.Goal;
            to.z *= 0.5f;
            Turn(to);
            Walk(to, 3.95f);
            return true;
        }

        private static float speed = 1f;

        private static void Start(string how, float maxSeconds, float timeScale)
        {
            counts.Clear();
            seen.Clear();
            answered.Clear();
            maxAttackers = blows = 0;
            PlayerHabits.Current.Reset();
            startHp = player.Hp + player.Armor;
            started = Time.time;
            roomEnds = maxSeconds;
            mode = how;
            Report = "";
            CombatEvents.PlayerAnswered += OnAnswer;
            EditorApplication.update += Tick;
            Time.timeScale = speed = timeScale;
        }

        private static void Count(string key) => counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
        private static void OnAnswer(AttackType type, PlayerAnswer answer)
        {
            Count(type + ">" + answer);
            if (mode != "block" || answer != PlayerAnswer.Hit) return;
            Count(player.Defense.Staggered ? "hit while staggered" : !player.Defense.Blocking ? "hit without guard, stamina " + (player.Defense.Stamina < 22f ? "empty" : "ok")
                : player.Defense.Stamina < 22f ? "guard broken" : "hit from the side");
        }

        private static void Tick()
        {
            if (!Application.isPlaying || player == null) { End("stopped"); return; }
            if (Time.time == lastTime) return;
            lastTime = Time.time;
            var enemies = EnemyBrain.Alive.Where(e => e != null && e.IsAlive).ToList();
            int attacking = enemies.Count(e => e.Attacking);
            maxAttackers = Mathf.Max(maxAttackers, attacking);
            foreach (var e in enemies)
            {
                if (e.Current == EnemyBrain.State.Block && !answered.Contains(e)) Count("enemy block frames");
                if (e.Mind != null && e.Mind.Mode == MindMode.BackOff) Count("backing off frames");
            }
            if (!player.IsAlive) { End("DIED"); return; }
            if (war != null) { if (Ride(enemies)) return; }
            else if (room.Cleared) { End("CLEARED"); return; }
            if (Time.time - started > roomEnds) { End("time up"); return; }

            var threat = enemies.Where(e => e.Current == EnemyBrain.State.Windup && Vector3.Distance(e.transform.position, player.transform.position) < 4.5f)
                .OrderBy(e => e.TimeLeft).FirstOrDefault();
            foreach (var e in enemies)
            {
                if (e.Current == EnemyBrain.State.Windup) { if (!seen.ContainsKey(e)) seen[e] = Time.time; }
                else { seen.Remove(e); answered.Remove(e); }
            }
            var target = enemies.OrderBy(e => Vector3.Distance(e.transform.position, player.transform.position)).FirstOrDefault();
            if (target == null || mode == "still") { player.Defense.BotBlock = false; return; }
            Turn((threat != null ? threat.transform : target.transform).position);

            if (mode == "block") { player.Defense.BotBlock = enemies.Any(e => e.Attacking); return; }
            var weapon = player.GetComponent<WeaponRunner>();
            if (mode == "riposte" || mode == "counter")
            {
                var blade = enemies.Where(e => e.Attacking && e.Def.melee.Length > 0 && Vector3.Distance(e.transform.position, player.transform.position) < 4.5f)
                    .OrderBy(e => e.Current == EnemyBrain.State.Strike ? 0f : e.TimeLeft).FirstOrDefault();
                if (blade != null) Turn(blade.transform.position);
                player.Defense.BotBlock = blade != null;
                if (player.Defense.CanRiposte && weapon.Phase == WeaponRunner.SwingPhase.None) { weapon.SwingOnce(AttackType.Slash); Count("ripostes"); return; }
                if (mode == "counter" && blade != null && blade.Current == EnemyBrain.State.Windup && blade.TimeLeft < 0.12f && !answered.Contains(blade)
                    && player.Defense.Blocking && blade.CurrentAttack.type != AttackType.Sweep)
                {
                    answered.Add(blade);
                    weapon.SwingOnce(blade.CurrentAttack.type);
                    Count("counters tried");
                }
                if (blade != null) return;
            }
            if (mode == "skilled" && threat != null && Time.time - seen[threat] >= HumanDelay)
            {
                if (!answered.Contains(threat) && threat.TimeLeft < 0.16f && Answer(threat)) answered.Add(threat);
                return; // watch the blade, do not trade blows
            }
            float distance = Vector3.Distance(target.transform.position, player.transform.position);
            if (distance > 1.9f) Walk(target.transform.position, distance > 5f ? 4.6f : 2.6f);
            else if (weapon.Phase == WeaponRunner.SwingPhase.None && (mode != "skilled" || threat == null))
            {
                weapon.SwingOnce((AttackType)(blows++ % 3));
                Count("swings");
            }
        }

        /// <summary>The same idea against a boss: answer each blow by its type, hit back when he is open.</summary>
        public static string BeginBoss(string how, float maxSeconds = 180f, float timeScale = 3f)
        {
            player = Object.FindFirstObjectByType<PlayerController>();
            counts.Clear();
            startHp = player.Hp + player.Armor;
            started = Time.time;
            roomEnds = maxSeconds;
            mode = how;
            Report = "";
            blows = 0;
            answeredAt = -1f;
            EditorApplication.update += TickBoss;
            Time.timeScale = timeScale;
            return "boss";
        }

        private static float answeredAt;

        private static void TickBoss()
        {
            if (!Application.isPlaying || player == null) { EditorApplication.update -= TickBoss; mode = ""; return; }
            if (Time.time == lastTime) return;
            lastTime = Time.time;
            var boss = Object.FindFirstObjectByType<BossBrain>();
            string over = !player.IsAlive ? "DIED" : RunManager.Instance.State == RunState.Victory ? "BEATEN" : Time.time - started > roomEnds ? "time up" : null;
            if (over != null)
            {
                EditorApplication.update -= TickBoss;
                End(over + (boss != null ? $" ({boss.DisplayName} {boss.Vitals.Current}/{boss.Vitals.Max}, phase {boss.Phase})" : ""));
                return;
            }
            if (boss == null || !boss.IsAlive) return;
            Duel(boss);
        }

        private static void Duel(BossBrain boss)
        {
            Turn(boss.transform.position);
            float left = boss.LandsAt - Time.time, distance = Vector3.Distance(boss.transform.position, player.transform.position);
            if (mode == "skilled" && left > -0.02f && distance < 5f)
            {
                if (left < 0.30f && answeredAt != boss.LandsAt)
                {
                    bool done = boss.CurrentAttack.type == AttackType.Slash ? player.Defense.TryDuck()
                        : boss.CurrentAttack.type == AttackType.Sweep ? player.Defense.TryJump() : player.TryDodge(DodgeDirection.Right);
                    if (done) { answeredAt = boss.LandsAt; Count(boss.CurrentAttack.type + " answered"); }
                }
                return;
            }
            var weapon = player.GetComponent<WeaponRunner>();
            if (distance > 2f) Walk(boss.transform.position, distance > 5f ? 4.6f : 2.6f);
            else if (weapon.Phase == WeaponRunner.SwingPhase.None) { weapon.SwingOnce((AttackType)(blows++ % 3)); Count("swings"); }
        }

        private static bool Answer(EnemyBrain enemy)
        {
            if (enemy.Def.melee.Length == 0) return player.TryDodge(enemy.Def.attack == EnemyAttackKind.Explode ? DodgeDirection.Back : DodgeDirection.Right);
            switch (enemy.CurrentAttack.type)
            {
                case AttackType.Slash: return player.Defense.TryDuck();
                case AttackType.Sweep: return player.Defense.TryJump();
                default: return player.TryDodge(DodgeDirection.Right);
            }
        }

        private static void Turn(Vector3 target)
        {
            Vector3 to = target - player.transform.position;
            float want = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z)).eulerAngles.y;
            player.BotYaw(Mathf.MoveTowardsAngle(player.Yaw, want, 240f * Time.deltaTime));
        }

        private static void Walk(Vector3 to, float speed)
        {
            Vector3 step = to - player.transform.position;
            step.y = 0f;
            player.GetComponent<CharacterController>().Move(step.normalized * (speed * player.TerrainMultiplier * player.Defense.MoveMultiplier * Time.deltaTime));
        }

        private static void End(string why)
        {
            CombatEvents.PlayerAnswered -= OnAnswer;
            EditorApplication.update -= Tick;
            if (player != null) player.Defense.BotBlock = false;
            Time.timeScale = Time.timeScale > 0f ? 1f : 0f;
            Report = $"{mode}: {why} in {Time.time - started:0}s, lost {startHp - (player != null ? player.Hp + player.Armor : 0)} of {startHp}, max attackers {maxAttackers}, " +
                string.Join(", ", counts.OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value)) +
                (war != null ? $" | area {war.Next + 1}, wave {war.Wave}, " + string.Join(", ", LHAN.Campaign.HazardField.All.Where(h => h.kind != LHAN.Campaign.HazardKind.Mud).Select(h => $"{h.kind} {h.DamageToEnemies} to enemies, {h.DamageToPlayer} to player")) : "");
            PlaytestScript.Log(Report);
            mode = "";
        }
    }
}
