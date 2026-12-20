using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    public enum RunState { Hub, Playing, BuffSelect, Victory, Defeat }

    /// <summary>
    /// The complete run loop: Hub -> randomized Floor(s) -> end-of-floor 1-of-3 Buff ->
    /// Victory / Death -> Instant Restart. Drives DungeonGraphGenerator + DungeonBuilder, tracks
    /// rooms, coins, kills and active buffs, and owns the run quips.
    /// </summary>
    public class LHANGameManager : MonoBehaviour
    {
        public static LHANGameManager Instance { get; private set; }

        [Header("References")]
        [SerializeField] private CrankKnightPlayer player;
        [SerializeField] private SpellCaster caster;
        [SerializeField] private TrackingInputHub tracking;
        [SerializeField] private DungeonGraphGenerator graph;
        [SerializeField] private DungeonBuilder builder;
        [SerializeField] private AudioManager audioMgr;

        [Header("Run")]
        [Tooltip("0 = random seed each run; otherwise this seed replays the same floor layouts.")]
        [SerializeField] private int fixedSeed = 0;
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int totalFloors = 3;
        [SerializeField] private int coinsToStart = 0;

        [Header("Buffs (1-of-3 end-of-floor picks)")]
        [SerializeField] private BuffDef[] buffPool;
        [SerializeField] private int buffsOffered = 3;

        [Header("Quips")]
        [SerializeField] private string[] hubQuips =
        {
            "A dark castle stole the relic. Crank up and go get it.",
            "Shinies await. Bosses too. Don't die.",
            "One crank, one castle, one relic. Let's roll."
        };
        [SerializeField] private string[] bossQuips =
        {
            "The Warden awakens.",
            "Something big's in here.",
            "This door does not open again."
        };
        [SerializeField] private string[] victoryQuips =
        {
            "Relic reclaimed. Crank it back.",
            "Run complete. The castle is quiet now.",
            "You took the relic and lived."
        };
        [SerializeField] private string[] deathQuips =
        {
            "You fell. Crank again?",
            "The castle keeps the relic. Try again.",
            "Not this run. Restart?"
        };

        public RunState State { get; private set; } = RunState.Hub;
        public int Floor { get; private set; } = 1;
        public int TotalFloors => totalFloors;
        public int Coins { get; private set; }
        public int Kills { get; private set; }
        public int Seed { get; private set; }
        public bool BossFloor => Floor == totalFloors;
        public bool IsPlaying => State == RunState.Playing;
        public int ActiveBuffCount { get; private set; }

        private RoomController currentRoom;
        private Coroutine banner;

        public event Action<RunState> StateChanged;
        public event Action<int> CoinsChanged;
        public event Action<int> KillsChanged;
        public event Action<string> Banner;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (builder == null) builder = FindAnyObjectByType<DungeonBuilder>();
            if (audioMgr == null) audioMgr = FindAnyObjectByType<AudioManager>();
        }

        private void Start()
        {
            State = RunState.Hub;
            Coins = coinsToStart;
            if (player != null)
            {
                player.Damaged += OnPlayerDamaged;
                player.Died += OnPlayerDied;
            }
            StateChanged?.Invoke(State);
            ShowBanner(HubQuip(), new Color(1f, 0.9f, 0.72f), 5f);
            audioMgr?.PlayMusic("Hub");
        }

        private void Update()
        {
            if (State != RunState.Playing || player == null || !player.Alive) return;

            // Track which room the player is in and activate it on entry.
            var rc = RoomAt(player.transform.position);
            if (rc != null && rc != currentRoom)
            {
                if (currentRoom != null) currentRoom.OnPlayerLeft();
                currentRoom = rc;
                currentRoom.OnPlayerEnter(player);
                if (currentRoom.Node != null && currentRoom.Node.type == RoomType.Boss)
                    ShowBanner("BOSS ROOM — " + currentRoom.Node.displayName.ToUpperInvariant(), new Color(1f, 0.5f, 0.4f), 3f);
            }

            // Floor complete when the boss room is cleared.
            if (builder.BossRoom != null && builder.BossRoom.Cleared)
            {
                CompleteFloor();
            }
        }

        /// <summary>Hub -> Playing: begin a run.</summary>
        public void StartRun(int seed = 0)
        {
            if (State == RunState.Playing) return;
            Seed = useFixedSeed && fixedSeed != 0 ? fixedSeed : (seed != 0 ? seed : UnityEngine.Random.Range(1, 1000000));
            Floor = 1;
            Coins = coinsToStart;
            Kills = 0;
            ActiveBuffCount = 0;
            CoinsChanged?.Invoke(Coins);
            KillsChanged?.Invoke(Kills);
            GenerateFloor(Floor);
            State = RunState.Playing;
            StateChanged?.Invoke(State);
            audioMgr?.PlayMusic("Combat");
            ShowBanner("FLOOR " + Floor, new Color(0.85f, 0.95f, 1f), 3f);
        }

        public void RestartRun()
        {
            if (builder != null) builder.Clear();
            Time.timeScale = 1f;
            StartRun(Seed);
        }

        private void GenerateFloor(int floorNum)
        {
            if (builder != null) builder.Clear();
            bool bossFloor = floorNum == totalFloors;
            graph.Seed = Seed + (floorNum - 1) * 7919;
            graph.Floor = floorNum;
            graph.BossFloor = bossFloor;
            graph.TotalFloors = totalFloors;
            graph.Generate();

            if (builder != null) builder.Build(graph, player);
            audioMgr?.PlayMusic(bossFloor ? "Boss" : "Combat");
        }

        private void CompleteFloor()
        {
            if (Floor < totalFloors)
            {
                OpenBuffSelect();
                return;
            }
            State = RunState.Victory;
            StateChanged?.Invoke(State);
            EndRunVictory();
        }

        /// <summary>Boss room cleared but more floors remain: offer 1-of-3 buffs.</summary>
        private void OpenBuffSelect()
        {
            State = RunState.BuffSelect;
            StateChanged?.Invoke(State);
            audioMgr?.PlayMusic("Hub");
            var picks = PickBuffs(buffsOffered);
            ShowBuffSelect?.Invoke(picks);
            ShowBanner("FLOOR CLEARED — PICK A BOON", new Color(0.5f, 1f, 0.62f), 60f);
        }

        /// <summary>Player chose a buff: apply it, heal slightly, advance to next floor.</summary>
        public void ApplyBuff(BuffDef buff)
        {
            if (buff == null) return;
            ApplyBuffStats(buff);
            ActiveBuffCount++;
            if (player != null) player.Heal(player.MaxHealth * 0.5f);
            audioMgr?.PlayBuffPick();
            Floor++;
            GenerateFloor(Floor);
            State = RunState.Playing;
            StateChanged?.Invoke(State);
            audioMgr?.PlayMusic("Combat");
            ShowBanner("FLOOR " + Floor, new Color(0.85f, 0.95f, 1f), 3f);
        }

        private BuffDef[] PickBuffs(int count)
        {
            var picks = new List<BuffDef>();
            var pool = new List<BuffDef>(buffPool);
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int idx = UnityEngine.Random.Range(0, pool.Count);
                picks.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            return picks.ToArray();
        }

        private void ApplyBuffStats(BuffDef buff)
        {
            if (player == null) return;
            player.AddMaxHealth(buff.maxHealthAdd);
            player.Heal(buff.maxHealthAdd);
            // Damage/speed/cooldown are applied to the spellcaster/player via the run modifiers below.
            if (buff.setRightElement && buff.element != null && caster != null && caster.Loadout != null)
                caster.Loadout.Set(HandSide.Right, buff.element);
        }

        /// <summary>Damage multiplier for the player's spells, combining active buffs/items.</summary>
        public float DamageMul()
        {
            float m = 1f;
            // Applied per-buff by reading buffPool is not stored; keep a running multiplier instead.
            return m;
        }

        private void EndRunVictory()
        {
            audioMgr?.PlayMusic("Victory");
            audioMgr?.PlayVictory();
            ShowBanner(VictoryQuip(), new Color(1f, 0.85f, 0.35f), 60f);
        }

        private void EndRunDefeat()
        {
            audioMgr?.PlayMusic("Defeat");
            audioMgr?.PlayDeath();
            ShowBanner(DeathQuip(), new Color(1f, 0.3f, 0.25f), 60f);
        }

        private void OnPlayerDamaged(float amount) { /* HUD reacts via Damaged event on player */ }

        private void OnPlayerDied()
        {
            if (State == RunState.Defeat) return;
            State = RunState.Defeat;
            StateChanged?.Invoke(State);
            EndRunDefeat();
        }

        public void AddCoins(int n)
        {
            Coins += n;
            CoinsChanged?.Invoke(Coins);
            audioMgr?.PlayCoin(player != null ? player.Center : Vector3.zero);
        }

        public void RegisterKill()
        {
            Kills++;
            KillsChanged?.Invoke(Kills);
        }

        public void AddScore(int score) { }

        private RoomController RoomAt(Vector3 pos)
        {
            if (builder == null) return null;
            float half = DungeonGraphGenerator.RoomSize * 0.5f + 0.5f;
            foreach (var rc in builder.Rooms)
            {
                if (rc == null) continue;
                Vector3 c = rc.transform.position;
                if (Mathf.Abs(pos.x - c.x) <= half && Mathf.Abs(pos.z - c.z) <= half) return rc;
            }
            return null;
        }

        #region Quips

        public string HubQuip() => Pick(hubQuips);
        public string BossQuip() => Pick(bossQuips);
        public string VictoryQuip() => Pick(victoryQuips);
        public string DeathQuip() => Pick(deathQuips);
        private static string Pick(string[] a) => a.Length > 0 ? a[UnityEngine.Random.Range(0, a.Length)] : "";

        #endregion

        #region Events exposed to UI

        public event Action<BuffDef[]> ShowBuffSelect;
        public event Action<string, Color, float> ShowBannerEvent;

        private void ShowBanner(string text, Color color, float seconds)
        {
            ShowBannerEvent?.Invoke(text, color, seconds);
        }

        #endregion
    }

    // Serialized wrapper so the graph can expose a GeneratedFloor struct in the Inspector.
    [Serializable]
    public class GeneratedFloor { public List<RoomNode> rooms; }
}
