using System;
using LHAN.Combat;
using LHAN.Dungeon;
using LHAN.Audio;
using UnityEngine;

namespace LHAN.Core
{
    public sealed class RunManager : MonoBehaviour
    {
        public static RunManager Instance { get; private set; }

        public FloorRecipe[] floorRecipes;
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private DungeonBuilder dungeonBuilder;

        public RunState State { get; private set; } = RunState.Boot;
        public RunContext Context { get; } = new RunContext();
        public FloorPlan CurrentPlan => Context.CurrentFloor as FloorPlan;
        private RoomRuntime musicOverrideRoom;

        public void ConfigureFloorRecipes(FloorRecipe[] recipes)
        {
            floorRecipes = recipes;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (audioManager == null) audioManager = FindFirstObjectByType<AudioManager>();
            if (dungeonBuilder == null) dungeonBuilder = FindFirstObjectByType<DungeonBuilder>();
            SetState(RunState.Hub);
            audioManager?.HandleMusicEvent(MusicEvent.EnterHub);
        }

        public void StartRun(int? seed = null)
        {
            int runSeed = seed ?? RandomSeed();
            Context.NewRun(runSeed);
            SetState(RunState.FloorLoading);
            BuildCurrentFloor();
        }

        public void RequestPause()
        {
            if (State == RunState.Paused) return;
            Time.timeScale = 0f;
            SetState(RunState.Paused);
            audioManager?.HandleMusicEvent(MusicEvent.Pause);
        }

        public void Resume()
        {
            if (State != RunState.Paused) return;
            Time.timeScale = 1f;
            SetState(RunState.FloorPlay);
            audioManager?.HandleMusicEvent(MusicEvent.Resume);
        }

        public void RestartRun()
        {
            dungeonBuilder?.Clear();
            Time.timeScale = 1f;
            StartRun(RandomSeed());
        }

        public void BackToHub()
        {
            dungeonBuilder?.Clear();
            Time.timeScale = 1f;
            SetState(RunState.Hub);
            audioManager?.HandleMusicEvent(MusicEvent.EnterHub);
        }

        public void NotifyRoomEntered(RoomRuntime room)
        {
            if (room == null) return;
            if (musicOverrideRoom != null && musicOverrideRoom != room)
                NotifyRoomLeft(musicOverrideRoom);
            if (room.Cleared) return;
            if (room.Node.Type == RoomType.Combat || room.Node.Type == RoomType.Champion)
            {
                SetState(RunState.RoomCombat);
                audioManager?.HandleMusicEvent(MusicEvent.CombatStarted, Context.FloorIndex);
                room.Lock();
            }
            else if (room.Node.Type == RoomType.Shop)
            {
                audioManager?.HandleMusicEvent(MusicEvent.ShopEntered, Context.FloorIndex);
                musicOverrideRoom = room;
            }
            else if (room.Node.Type == RoomType.Special)
            {
                audioManager?.HandleMusicEvent(MusicEvent.SpecialRoomEntered, Context.FloorIndex);
                musicOverrideRoom = room;
            }
            else if (room.Node.Type == RoomType.Boss)
            {
                SetState(RunState.BossIntro);
                audioManager?.HandleMusicEvent(MusicEvent.BossIntro, Context.FloorIndex);
            }
        }

        public void NotifyRoomLeft(RoomRuntime room)
        {
            if (room == null || (room.Node.Type != RoomType.Shop && room.Node.Type != RoomType.Special)) return;
            if (musicOverrideRoom == room) musicOverrideRoom = null;
            audioManager?.HandleMusicEvent(MusicEvent.RoomLeft, Context.FloorIndex);
        }

        public void NotifyRoomCleared(RoomRuntime room)
        {
            room?.Unlock();
            if (State == RunState.RoomCombat) SetState(RunState.FloorPlay);
            audioManager?.HandleMusicEvent(MusicEvent.RoomCleared, Context.FloorIndex);
        }

        public void NotifyPortalUsed()
        {
            if (Context.FloorIndex < 3)
            {
                Context.FloorIndex++;
                SetState(RunState.BoonChoice);
                audioManager?.HandleMusicEvent(MusicEvent.BoonScreen, Context.FloorIndex);
            }
        }

        public void NotifyBoonPicked(BoonDef boon)
        {
            var next = new BoonDef[Context.Boons.Length + 1];
            Context.Boons.CopyTo(next, 0);
            next[next.Length - 1] = boon;
            Context.Boons = next;
            audioManager?.HandleMusicEvent(MusicEvent.BoonClosed, Context.FloorIndex);
            SetState(RunState.FloorLoading);
            BuildCurrentFloor();
        }

        public void NotifyBossDefeated()
        {
            SetState(RunState.Victory);
            Context.Stats.victory = true;
            Context.Stats.endTime = Time.unscaledTime;
            audioManager?.HandleMusicEvent(MusicEvent.Victory, Context.FloorIndex);
        }

        public void NotifyPlayerDied()
        {
            SetState(RunState.Death);
            Context.Stats.endTime = Time.unscaledTime;
            audioManager?.HandleMusicEvent(MusicEvent.Death, Context.FloorIndex);
        }

        private void BuildCurrentFloor()
        {
            EnsureFloorRecipes();
            var recipe = floorRecipes.Length >= Context.FloorIndex
                ? floorRecipes[Context.FloorIndex - 1]
                : null;
            if (recipe == null)
            {
                Debug.LogError("[LHAN] Missing FloorRecipe for floor " + Context.FloorIndex);
                SetState(RunState.Hub);
                return;
            }

            var plan = DungeonGraphGenerator.Generate(Context.Seed, Context.FloorIndex, recipe);
            Context.CurrentFloor = plan;
            Context.Stats.floorReached = Mathf.Max(Context.Stats.floorReached, Context.FloorIndex);
            dungeonBuilder?.Build(plan, recipe);
            SetState(RunState.FloorPlay);
            audioManager?.HandleMusicEvent(MusicEvent.FloorExplore, Context.FloorIndex);
        }

        private void EnsureFloorRecipes()
        {
            bool complete = floorRecipes != null && floorRecipes.Length >= 3;
            if (complete)
            {
                for (int i = 0; i < 3; i++)
                    if (floorRecipes[i] == null) { complete = false; break; }
            }
            if (complete) return;

            floorRecipes = new FloorRecipe[3];
            floorRecipes[0] = ScriptableObject.CreateInstance<FloorRecipe>();
            floorRecipes[0].floorIndex = 1;
            floorRecipes[0].displayName = "Bone Lobby";
            floorRecipes[0].requiredCombat = 2;
            floorRecipes[0].optionalCombat = new Vector2Int(0, 2);
            floorRecipes[0].championChance = 0f;
            floorRecipes[0].lootRoom = RoomType.Chest;
            floorRecipes[0].exitRoom = RoomType.Portal;
            floorRecipes[0].waveBudgets = new[] { 6, 8 };
            floorRecipes[0].enemyHpScale = 1f;
            floorRecipes[0].fogColor = new Color(0.043f, 0.051f, 0.071f);
            floorRecipes[0].fogDensity = 0.030f;

            floorRecipes[1] = ScriptableObject.CreateInstance<FloorRecipe>();
            floorRecipes[1].floorIndex = 2;
            floorRecipes[1].displayName = "The Rattling Halls";
            floorRecipes[1].requiredCombat = 2;
            floorRecipes[1].optionalCombat = new Vector2Int(1, 2);
            floorRecipes[1].championChance = 0.35f;
            floorRecipes[1].lootRoom = RoomType.Shop;
            floorRecipes[1].exitRoom = RoomType.Portal;
            floorRecipes[1].waveBudgets = new[] { 7, 9, 10 };
            floorRecipes[1].enemyHpScale = 1.25f;
            floorRecipes[1].fogColor = new Color(0.051f, 0.043f, 0.071f);
            floorRecipes[1].fogDensity = 0.035f;

            floorRecipes[2] = ScriptableObject.CreateInstance<FloorRecipe>();
            floorRecipes[2].floorIndex = 3;
            floorRecipes[2].displayName = "Relic Penthouse";
            floorRecipes[2].requiredCombat = 3;
            floorRecipes[2].optionalCombat = new Vector2Int(0, 1);
            floorRecipes[2].championChance = 0.50f;
            floorRecipes[2].lootRoom = RoomType.Shop;
            floorRecipes[2].exitRoom = RoomType.Boss;
            floorRecipes[2].waveBudgets = new[] { 9, 11, 12 };
            floorRecipes[2].enemyHpScale = 1.5f;
            floorRecipes[2].fogColor = new Color(0.071f, 0.043f, 0.043f);
            floorRecipes[2].fogDensity = 0.040f;
        }

        private void SetState(RunState next)
        {
            var previous = State;
            if (previous == next) return;
            State = next;
            Time.fixedDeltaTime = 0.02f;
            GameEvents.RaiseRunStateChanged(previous, next);
        }

        private static int RandomSeed()
            => unchecked(Environment.TickCount ^ (int)System.DateTime.UtcNow.Ticks);
    }
}
