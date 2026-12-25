using LHAN.Tracking;
using System;
using System.Collections.Generic;
using LHAN.Combat;
using LHAN.Dungeon;
using LHAN.Dungeon.Interactables;
using LHAN.Audio;
using LHAN.UI;
using UnityEngine;

namespace LHAN.Core
{
    public sealed class RunManager : MonoBehaviour
    {
        public static RunManager Instance { get; private set; }

        public FloorRecipe[] floorRecipes;
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private DungeonBuilder dungeonBuilder;
        [SerializeField] private WaveDirector waveDirector;

        public RunState State { get; private set; } = RunState.Boot;
        public RunContext Context { get; } = new RunContext();
        public FloorPlan CurrentPlan => Context.CurrentFloor as FloorPlan;
        public BoonDef[] BoonChoices { get; private set; } = new BoonDef[0];
        public bool BoonIsStarter { get; private set; }
        public HashSet<string> UsedEventIds { get; } = new HashSet<string>();
        public FloorRecipe CurrentRecipe => currentRecipe != null && floorRecipes != null && Context.FloorIndex >= 1 && Context.FloorIndex <= floorRecipes.Length
            ? floorRecipes[Context.FloorIndex - 1]
            : currentRecipe;
        public BossDef PendingBoss { get; private set; }

        private RoomRuntime currentRoom;
        private RoomRuntime musicOverrideRoom;
        private FloorRecipe currentRecipe;
        private float bossIntroUntil;
        private RoomRuntime pendingBossRoom;
        private GameObject activeBoss;
        private RunState stateBeforePause = RunState.FloorPlay;

        public HeroDef SelectedHero { get; private set; }
        public HeroSkillDef SelectedSkill { get; private set; }
        private HeroDef[] heroes;
        private Loadout loadout;

        /// <summary>Skin, melee and ranged weapon for the next run (GDD §2.24).</summary>
        public Loadout Loadout => loadout ??= new Loadout(DataCatalog.FindAll<SkinDef>(), DataCatalog.FindAll<WeaponDef>());
        private int resumedFrame = -1, pausedFrame = -1;

        /// <summary>All heroes in §2.20 order.</summary>
        public HeroDef[] Heroes
        {
            get
            {
                if (heroes == null || heroes.Length == 0)
                {
                    var list = new List<HeroDef>();
                    foreach (var hero in DataCatalog.FindAll<HeroDef>())
                        if (hero != null) list.Add(hero);
                    list.Sort((a, b) => a.order.CompareTo(b.order));
                    heroes = list.ToArray();
                }
                return heroes;
            }
        }

        private void LoadSelection()
        {
            var all = Heroes;
            if (all.Length == 0) return;
            string id = PlayerPrefs.GetString(SaveData.KeyHero, all[0].id);
            SelectedHero = Array.Find(all, hero => hero.id == id) ?? all[0];
            SelectedSkill = SelectedHero.SkillOrDefault(PlayerPrefs.GetString(SaveData.KeySkill, string.Empty));
            Loadout.Load(SelectedHero);
        }

        /// <summary>True while Help ▸ How to Play is on: nothing it chooses, wins or loses is saved.</summary>
        public bool Practice { get; private set; }

        /// <summary>Leaving practice brings back the player's own hero, look and weapons.</summary>
        public void SetPractice(bool on)
        {
            Practice = on;
            if (on) return;
            LoadSelection();
            ApplyHeroToPlayer();
        }

        private void SaveSelection()
        {
            if (SelectedHero == null || Practice) return;
            PlayerPrefs.SetString(SaveData.KeyHero, SelectedHero.id);
            PlayerPrefs.SetString(SaveData.KeySkill, SelectedSkill != null ? SelectedSkill.id : string.Empty);
            Loadout.Save();
        }

        private void ApplyHeroToPlayer()
            => FindFirstObjectByType<LHAN.Player.PlayerController>()?.ApplyHero(SelectedHero, SelectedSkill, Loadout);

        /// <summary>Hub swap: the chosen hero becomes the player, ability resets to its first.</summary>
        public void SelectHero(HeroDef hero)
        {
            if (hero == null) return;
            SelectedHero = hero;
            SelectedSkill = hero.SkillOrDefault(null);
            Loadout.UseDefaults(hero);
            SaveSelection();
            ApplyHeroToPlayer();
        }

        /// <summary>True when the run has to move to another scene first (GDD §1.6 "Load" rows).</summary>
        private static bool NeedsScene(SceneId id)
            => SceneFlow.Instance != null && (SceneFlow.Instance.Context == null || SceneFlow.Instance.Context.id != id);

        public void ShowTitle()
        {
            Context.War = null;
            Time.timeScale = 1f;
            SetState(RunState.Title);
        }

        /// <summary>Back to the title screen from anywhere; a run or battle in progress ends.</summary>
        public void ReturnToTitle()
        {
            StopEnding();
            DestroyBoss();
            if (NeedsScene(SceneId.Title)) SceneFlow.Instance.Load(SceneId.Title, ShowTitle);
            else ShowTitle();
        }

        /// <summary>Play was pressed directly in a content scene.</summary>
        public void AdoptScene(SceneId id)
        {
            if (id == SceneId.Title) ShowTitle();
            else if (id == SceneId.Hub) EnterHub();
            else if (id.IsWar()) StartWar(id);
            else
            {
                ApplyHeroToPlayer();
                StartRun(SceneFlow.EditorSeed);
            }
        }

        public void ConfirmTitle()
        {
            if (State != RunState.Title) return;
            RememberMode(0);
            if (NeedsScene(SceneId.Hub)) SceneFlow.Instance.Load(SceneId.Hub, EnterHub);
            else EnterHub();
        }

        /// <summary>Hub gate: choose skin and weapons first. Time keeps running, so the fighter on show breathes.</summary>
        public void OpenLoadout()
        {
            if (State != RunState.Hub) return;
            if (SelectedHero == null) { StartRun(); return; }
            var player = FindFirstObjectByType<LHAN.Player.PlayerController>();
            // Stand clear of the portal and face the camera (ThirdPersonCameraRig looks from the front in this state).
            PlacePlayerAtSpawn();
            player?.GetComponent<WeaponRunner>()?.ResetForNewRun();
            SetState(RunState.Loadout);
        }

        private void StepSkill(int direction)
        {
            var skills = SelectedHero != null ? SelectedHero.skills : null;
            if (skills == null || skills.Length == 0) return;
            SelectedSkill = skills[(Array.IndexOf(skills, SelectedSkill) + direction + skills.Length) % skills.Length];
        }

        /// <summary>Row 0 skin, 1 melee, 2 ranged, 3 hero skill. The player model changes at once.</summary>
        public void StepLoadout(int row, int direction)
        {
            if (State != RunState.Loadout) return;
            if (row == 0) Loadout.StepSkin(direction);
            else if (row == 1) Loadout.StepMelee(direction);
            else if (row == 2) Loadout.StepRanged(direction);
            else if (row == 3) StepSkill(direction);
            else return;
            SaveSelection();
            ApplyHeroToPlayer();
            if (row == 1 || row == 2) FindFirstObjectByType<Inventory>()?.Hold(row == 1 ? WeaponKind.Melee : WeaponKind.Ranged);
        }

        /// <summary>Raised when the skin changes outside the loadout screen.</summary>
        public event System.Action LoadoutChanged;
        public bool CanChangeSkin => State == RunState.Hub || State == RunState.Loadout;

        public void WearSkin(SkinDef skin)
        {
            if (!CanChangeSkin || skin == null) return;
            Loadout.Wear(skin);
            SaveSelection();
            ApplyHeroToPlayer();
            LoadoutChanged?.Invoke();
        }

        public void ConfirmLoadout()
        {
            if (State != RunState.Loadout) return;
            SaveSelection();
            ApplyHeroToPlayer();
            StartRun();
        }

        public void CancelLoadout()
        {
            if (State != RunState.Loadout) return;
            ApplyHeroToPlayer();
            PlacePlayerAtSpawn();
            SetState(RunState.Hub);
        }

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
            LHAN.UI.GameMenuBar.Create(transform);
            if (audioManager == null) audioManager = FindFirstObjectByType<AudioManager>();
            if (dungeonBuilder == null) dungeonBuilder = FindFirstObjectByType<DungeonBuilder>();
            LoadSelection();
            // With the four-scene build, SceneFlow drives the first state.
            if (SceneFlow.Instance != null) return;
            ApplyHeroToPlayer();
            EnterHub();
            // §1.6: the title screen shows once per app launch, over the Hub.
            SetState(RunState.Title);
        }

        private TrackingInputHub trackingHub;

        private void SubscribeTracking()
        {
            trackingHub = TrackingInputHub.Instance;
            if (trackingHub == null) return;
            trackingHub.HeadGestures.AutoPauseNoFace += OnNoFace;
            trackingHub.SourceFailed += OnSourceFailed;
        }

        private void OnDisable()
        {
            if (trackingHub == null) return;
            trackingHub.HeadGestures.AutoPauseNoFace -= OnNoFace;
            trackingHub.SourceFailed -= OnSourceFailed;
            trackingHub = null;
        }

        // NFR-REL-04
        private void OnNoFace()
        {
            var before = State;
            RequestPause();
            if (before != State) Toasts.Show(Strings.AutoPauseNoFace);
        }

        // NFR-REL-05
        private void OnSourceFailed(ITrackingSource source) => Toasts.Show(Strings.TrackingSourceLost);

        private void Update()
        {
            if (trackingHub == null) SubscribeTracking();
            if (State == RunState.BossIntro)
            {
                if (Time.time >= bossIntroUntil) BeginBossFight();
                return;
            }
            if (State != RunState.FloorPlay && State != RunState.RoomCombat && State != RunState.BossFight) return;
            if (dungeonBuilder == null) dungeonBuilder = FindFirstObjectByType<DungeonBuilder>();
            if (dungeonBuilder == null) return;
            var player = FindFirstObjectByType<LHAN.Player.PlayerController>();
            if (player == null) return;

            Vector3 position = player.transform.position;
            RoomRuntime room = dungeonBuilder.RoomAt(position);
            if (musicOverrideRoom != null && room != musicOverrideRoom) NotifyRoomLeft(musicOverrideRoom);
            if (room == null || room.Node == null) { currentRoom = null; return; }
            if (room != currentRoom)
            {
                currentRoom = room;
                NotifyRoomEntered(room);
            }

            if (room.Node.Type == RoomType.Combat || room.Node.Type == RoomType.Champion)
            {
                // NotifyRoomEntered already moved the state to RoomCombat, so accept both states here.
                // Waves start once, when the player is inside the margin and no wave routine is running.
                bool canStartWaves = State == RunState.FloorPlay || State == RunState.RoomCombat;
                if (!room.Cleared && canStartWaves && (waveDirector == null || !waveDirector.Running) && InsideMargin(room, position, 2.5f))
                    EnterCombat(room);
            }
            else if (room.Node.Type == RoomType.Boss)
            {
                if (!room.Cleared && State == RunState.FloorPlay && InsideMargin(room, position, 3f))
                    EnterBossIntro(room);
            }
            else if (room.Node.Type == RoomType.Special && !room.Cleared && State == RunState.FloorPlay)
            {
                // §2.18: the Crypt Ambush triggers on entering the room, not on a pinch.
                if (room.Node.EventId == "ev_ambush") NotifyAmbush(room);
            }
        }

        private static bool InsideMargin(RoomRuntime room, Vector3 position, float margin)
        {
            Vector3 min = room.Interior.min + new Vector3(margin, 0f, margin);
            Vector3 max = room.Interior.max - new Vector3(margin, 0f, margin);
            return position.x >= min.x && position.x <= max.x && position.z >= min.z && position.z <= max.z;
        }

        public void StartRun(int? seed = null)
        {
            if (NeedsScene(SceneId.Dungeon))
            {
                SceneFlow.Instance.Load(SceneId.Dungeon, () =>
                {
                    dungeonBuilder = FindFirstObjectByType<DungeonBuilder>();
                    ApplyHeroToPlayer();
                    StartRun(seed);
                });
                return;
            }
            StopEnding();
            int runSeed = seed ?? RandomSeed();
            // The garrison forgets the player between runs.
            PlayerHabits.Current.Reset();
            AttackDirector.Current.Clear();
            Context.NewRun(runSeed);
            Context.Stats.startTime = Time.unscaledTime;
            UsedEventIds.Clear();
            currentRoom = null;
            DestroyBoss();
            // FR-RUN-06: a restart after death must bring the knight back to life.
            FindFirstObjectByType<LHAN.Player.PlayerController>()?.ResetForNewRun();
            // §1.3: every run opens with the Starter Boon, chosen with floor 1 already in view.
            OpenFloor(starter: true);
        }

        /// <summary>Builds the current floor and offers a boon in front of it. Time starts when the boon is taken.</summary>
        private void OpenFloor(bool starter)
        {
            Time.timeScale = 1f;
            SetState(RunState.FloorLoading);
            if (!BuildCurrentFloor()) return;
            GenerateBoonChoices(starter);
            Time.timeScale = 0f;
            SetState(RunState.BoonChoice);
            audioManager?.HandleMusicEvent(MusicEvent.BoonScreen, Context.FloorIndex);
        }

        /// <summary>The pause menu is open in the courtyard, where there is no run to lose.</summary>
        public bool PausedInHub => State == RunState.Paused && stateBeforePause == RunState.Hub;

        public void RequestPause()
        {
            if (SceneFlow.Busy || ending != null) return;
            if (State != RunState.Hub && State != RunState.FloorPlay && State != RunState.RoomCombat && State != RunState.BossIntro && State != RunState.BossFight) return;
            // One Esc press is seen by two listeners; do not undo the resume it just caused.
            if (Application.isPlaying && resumedFrame == Time.frameCount) return;
            pausedFrame = Time.frameCount;
            stateBeforePause = State;
            Time.timeScale = 0f;
            SetState(RunState.Paused);
            audioManager?.HandleMusicEvent(MusicEvent.Pause);
        }

        public void Resume()
        {
            if (State != RunState.Paused) return;
            if (Application.isPlaying && pausedFrame == Time.frameCount) return;
            resumedFrame = Time.frameCount;
            Time.timeScale = 1f;
            // FR-RUN-07: return to exactly the state that was paused (combat, boss intro or boss fight included).
            SetState(stateBeforePause != RunState.Paused ? stateBeforePause : RunState.FloorPlay);
            audioManager?.HandleMusicEvent(MusicEvent.Resume);
        }

        // Campaign battles (docs/CAMPAIGN_MODE.md §11). WarDirector runs the fight; this keeps the run state and the checkpoint.
        private LHAN.Campaign.WarProgress warProgress = new LHAN.Campaign.WarProgress();
        public LHAN.Campaign.WarProgress WarProgress => warProgress;
        /// <summary>The battle chosen on the campaign map.</summary>
        public LHAN.Campaign.WarDef SelectedWar { get; private set; }

        private void RememberMode(int mode)
        {
            if (Practice) return;
            PlayerPrefs.SetInt(LHAN.Campaign.CampaignSave.KeyLastMode, mode);
            PlayerPrefs.Save();
        }

        public void OpenCampaign()
        {
            DestroyBoss();
            RememberMode(1);
            StopEnding();
            if (NeedsScene(SceneId.Title)) { SceneFlow.Instance.Load(SceneId.Title, OpenCampaign); return; }
            Context.War = null;
            Time.timeScale = 1f;
            SetState(RunState.CampaignMap);
        }

        public void OpenBriefing(LHAN.Campaign.WarDef war)
        {
            if (State != RunState.CampaignMap || war == null) return;
            SelectedWar = war;
            SetState(RunState.WarBriefing);
        }

        /// <summary>A battle from its beginning.</summary>
        public void StartWar(SceneId war)
        {
            warProgress = new LHAN.Campaign.WarProgress();
            EnterWar(war);
        }

        private void EnterWar(SceneId war)
        {
            if (NeedsScene(war))
            {
                SceneFlow.Instance.Load(war, () => EnterWar(war));
                return;
            }
            StopEnding();
            Time.timeScale = 1f;
            PlayerHabits.Current.Reset();
            AttackDirector.Current.Clear();
            currentRoom = null;
            Context.NewRun(RandomSeed());
            Context.War = war;
            Context.Boons = warProgress.Boons;
            Context.Stats.startTime = Time.unscaledTime - warProgress.Seconds;
            Context.Stats.kills = warProgress.Kills;
            SetState(RunState.FloorPlay);
            audioManager?.HandleMusicEvent(MusicEvent.FloorExplore, 1);
            var director = FindFirstObjectByType<LHAN.Campaign.WarDirector>();
            if (director != null) director.Begin(warProgress);
            else Debug.LogError("[LHAN] " + war + " has no WarDirector.");
        }

        /// <summary>Time and defeated enemies count across retries.</summary>
        private void KeepWarStats()
        {
            warProgress.Seconds = Time.unscaledTime - Context.Stats.startTime;
            warProgress.Kills = Context.Stats.kills;
        }

        public void NotifyWarFight(bool fighting)
        {
            SetState(fighting ? RunState.RoomCombat : RunState.FloorPlay);
            audioManager?.HandleMusicEvent(fighting ? MusicEvent.CombatStarted : MusicEvent.RoomCleared, 1);
        }

        /// <summary>A checkpoint: pick one of three boons, without the ones that only help with gold.</summary>
        public void OfferWarBoon(int checkpoint)
        {
            var pool = new List<BoonDef>();
            foreach (var boon in DataCatalog.FindAll<BoonDef>())
                if (boon != null && boon.id != "b_gold_rush" && boon.id != "b_magnet") pool.Add(boon);
            pool.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            BoonChoices = BoonPool.DrawChoices(pool.ToArray(), Context.Boons, BoonPool.ChoiceCount,
                Rng.For(Context.Seed, 1, RngStream.Ui, 300 + checkpoint), false);
            BoonIsStarter = false;
            Time.timeScale = 0f;
            SetState(RunState.BoonChoice);
            audioManager?.HandleMusicEvent(MusicEvent.BoonScreen, 1);
        }

        public void EnterWarBoss(RoomRuntime room, BossDef boss)
        {
            DestroyBoss();
            pendingBossRoom = room;
            PendingBoss = boss;
            bossIntroUntil = Time.time + 2.5f;
            SetState(RunState.BossIntro);
            audioManager?.HandleMusicEvent(MusicEvent.BossIntro, 1);
        }

        public void NotifyWarWon()
        {
            if (!(Context.War is SceneId war)) return;
            KeepWarStats();
            var save = LHAN.Campaign.CampaignSave.Load();
            save.AddWin(war, warProgress.Seconds);
            save.Store();
            NotifyBossDefeated();
        }

        public void RestartRun()
        {
            DestroyBoss();
            if (Context.War is SceneId war)
            {
                // After a win it starts again from the beginning; otherwise from the last checkpoint. A fresh scene puts everything back.
                if (State == RunState.Victory) warProgress = new LHAN.Campaign.WarProgress();
                else if (State != RunState.Death) KeepWarStats();
                SceneFlow.Instance.Load(war, () => EnterWar(war));
                return;
            }
            SceneFlow.Curtain(() =>
            {
                if (dungeonBuilder != null) dungeonBuilder.Clear();
                Time.timeScale = 1f;
                StartRun(RandomSeed());
            }, Strings.LoadDungeon, Strings.LoadDungeonLine);
        }

        public void BackToHub()
        {
            // "Back" means the map in a battle and the hub in the dungeon.
            if (Context.War != null) { OpenCampaign(); return; }
            DestroyBoss();
            EnterHub();
        }

        public void EnterHub()
        {
            StopEnding();
            Context.War = null;
            if (NeedsScene(SceneId.Hub))
            {
                SceneFlow.Instance.Load(SceneId.Hub, EnterHub);
                return;
            }
            if (dungeonBuilder == null) dungeonBuilder = FindFirstObjectByType<DungeonBuilder>();
            if (dungeonBuilder != null) dungeonBuilder.Clear();
            DestroyBoss();
            UsedEventIds.Clear();
            currentRoom = null;
            BoonChoices = new BoonDef[0];
            EnsureFloorRecipes();
            currentRecipe = floorRecipes[0];
            var plan = HubPlan();
            Context.CurrentFloor = plan;
            Context.FloorIndex = 0;
            if (dungeonBuilder != null)
            {
                dungeonBuilder.Build(plan, currentRecipe);
                DungeonPopulator.Populate(dungeonBuilder.Rooms, currentRecipe, Context.Seed, 0, UsedEventIds);
            }
            // A dead or wounded hero is restored on the way back; a freshly loaded one gets its model here.
            var hubPlayer = FindFirstObjectByType<LHAN.Player.PlayerController>();
            if (hubPlayer != null)
            {
                if (SelectedHero != null) hubPlayer.ApplyHero(SelectedHero, SelectedSkill, Loadout);
                else hubPlayer.ResetForNewRun();
            }
            PlacePlayerAtSpawn();
            Time.timeScale = 1f;
            SetState(RunState.Hub);
            audioManager?.HandleMusicEvent(MusicEvent.EnterHub);
        }

        public static FloorPlan HubPlan()
        {
            var node = new RoomNode
            {
                Id = 0, Type = RoomType.Spawn, Cell = new Vector2Int(4, 4),
                TemplateId = "HUB1", Depth = 0, OnMainPath = true
            };
            var plan = new FloorPlan { Seed = 0, FloorIndex = 0, Spawn = node, Exit = node };
            plan.Rooms.Add(node);
            return plan;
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
                Toasts.Show(Strings.DoorsLocked);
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
                ShowEventFlavor(room);
            }
        }

        private static void ShowEventFlavor(RoomRuntime room)
        {
            if (room == null || room.Node == null || string.IsNullOrEmpty(room.Node.EventId)) return;
            var all = DataCatalog.FindAll<SpecialEventDef>();
            foreach (var def in all)
                if (def != null && def.id == room.Node.EventId && !string.IsNullOrEmpty(def.flavor))
                {
                    // §2.18: the event flavour line is shown on enter.
                    Toasts.Show(def.flavor);
                    return;
                }
        }

        private void EnterCombat(RoomRuntime room)
        {
            EnsureWaveDirector();
            if (waveDirector != null && currentRecipe != null)
                waveDirector.Begin(room, currentRecipe, room.Node.Type == RoomType.Champion);
        }

        public void NotifyAmbush(RoomRuntime room)
        {
            if (room == null || room.Cleared) return;
            EnsureWaveDirector();
            SetState(RunState.RoomCombat);
            audioManager?.HandleMusicEvent(MusicEvent.CombatStarted, Context.FloorIndex);
            room.Lock();
            Toasts.Show(Strings.DoorsLocked);
            if (waveDirector != null && currentRecipe != null)
                waveDirector.BeginAmbush(room, currentRecipe);
        }

        private void EnterBossIntro(RoomRuntime room)
        {
            room.Lock();
            pendingBossRoom = room;
            PendingBoss = PickBoss();
            bossIntroUntil = Time.time + 2.5f;
            SetState(RunState.BossIntro);
            audioManager?.HandleMusicEvent(MusicEvent.BossIntro, Context.FloorIndex);
        }

        private BossDef PickBoss()
        {
            var all = DataCatalog.FindAll<BossDef>();
            var bosses = new List<BossDef>();
            foreach (var def in all)
                if (def != null && !def.campaignOnly) bosses.Add(def);
            if (bosses.Count == 0) return null;
            bosses.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            // §2.15: one boss per run. There is one now; more would be chosen by the run's seed.
            var random = Rng.For(Context.Seed, 3, RngStream.Layout, 55);
            return bosses[random.Next(bosses.Count)];
        }

        private void BeginBossFight()
        {
            SetState(RunState.BossFight);
            SpawnBoss();
        }

        private void SpawnBoss()
        {
            if (pendingBossRoom == null || activeBoss != null) return;
            var chosen = PendingBoss ?? PickBoss();
            if (chosen == null) return;
            Context.ChosenBoss = chosen;

            Vector3 position = pendingBossRoom.CentreAnchor != Vector3.zero
                ? pendingBossRoom.CentreAnchor
                : new Vector3(pendingBossRoom.Interior.center.x, 0f, pendingBossRoom.Interior.center.z);
            position.y = 0f;
            bool fallback = chosen.prefab == null;
            activeBoss = fallback
                ? GameObject.CreatePrimitive(PrimitiveType.Capsule)
                : Instantiate(chosen.prefab, position, Quaternion.identity);
            activeBoss.name = "Boss_" + chosen.id;
            activeBoss.transform.position = position;
            if (fallback) activeBoss.transform.localScale = Vector3.one * Mathf.Max(1f, chosen.modelScale);

            BossBrain brain = activeBoss.GetComponent<BossBrain>();
            if (brain == null)
                brain = activeBoss.AddComponent<RattlebonesBrain>();
            brain.Def = chosen;
            audioManager?.HandleMusicEvent(MusicEvent.BossIntro, Context.FloorIndex, chosen.musicKey);
        }

        private void DestroyBoss()
        {
            if (activeBoss != null)
            {
                if (Application.isPlaying) Destroy(activeBoss);
                else DestroyImmediate(activeBoss);
            }
            activeBoss = null;
            pendingBossRoom = null;
            PendingBoss = null;
        }

        private void EnsureWaveDirector()
        {
            if (waveDirector != null) return;
            waveDirector = FindFirstObjectByType<WaveDirector>();
            if (waveDirector == null) waveDirector = gameObject.AddComponent<WaveDirector>();
        }

        public void NotifyRoomLeft(RoomRuntime room)
        {
            if (room == null || (room.Node.Type != RoomType.Shop && room.Node.Type != RoomType.Special)) return;
            if (musicOverrideRoom == room) musicOverrideRoom = null;
            audioManager?.HandleMusicEvent(MusicEvent.RoomLeft, Context.FloorIndex);
        }

        public void NotifyRoomCleared(RoomRuntime room)
        {
            // Callers unlock the room first, so do not test room.Cleared here.
            if (room != null) Context.Stats.roomsCleared++;
            room?.Unlock();
            Toasts.Show(Strings.RoomCleared);
            if (State == RunState.RoomCombat) SetState(RunState.FloorPlay);
            audioManager?.HandleMusicEvent(MusicEvent.RoomCleared, Context.FloorIndex);
        }

        public void NotifyPortalUsed()
        {
            if (Context.FloorIndex < 1 || Context.FloorIndex >= 3) return;
            int next = Context.FloorIndex + 1;
            SceneFlow.Curtain(() =>
            {
                Context.FloorIndex = next;
                OpenFloor(starter: false);
            }, string.Format(Strings.FloorIntro, next, Strings.FloorName(next)));
        }

        public void NotifyBoonPicked(BoonDef boon)
        {
            if (boon != null)
            {
                var next = new BoonDef[Context.Boons.Length + 1];
                Context.Boons.CopyTo(next, 0);
                next[next.Length - 1] = boon;
                Context.Boons = next;
                var inventory = FindFirstObjectByType<Inventory>();
                inventory?.ApplyBoon(boon);
            }
            Time.timeScale = 1f;
            audioManager?.HandleMusicEvent(MusicEvent.BoonClosed, Context.FloorIndex);
            if (Context.War != null)
            {
                SetState(RunState.FloorPlay);
                LHAN.Campaign.WarDirector.Current?.BoonTaken(Context.Boons);
                return;
            }
            if (Context.FloorIndex == 1) Context.Stats.startTime = Time.unscaledTime; // choosing is not running
            SetState(RunState.FloorPlay);
            audioManager?.HandleMusicEvent(MusicEvent.FloorExplore, Context.FloorIndex);
        }

        private void GenerateBoonChoices(bool starter)
        {
            var all = DataCatalog.FindAll<BoonDef>();
            var pool = new List<BoonDef>();
            foreach (var boon in all)
                if (boon != null) pool.Add(boon);
            pool.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            int salt = starter ? 101 : 200 + Context.FloorIndex * 13;
            var random = Rng.For(Context.Seed, Context.FloorIndex, RngStream.Ui, salt);
            BoonChoices = BoonPool.DrawChoices(pool.ToArray(), Context.Boons, BoonPool.ChoiceCount, random, starter);
            BoonIsStarter = starter;
        }

        public void NotifyBossDefeated()
        {
            // Set the stats before the state change: RunState listeners read them (best time, end screen).
            if (ending != null) return;
            Context.Stats.victory = true;
            Context.Stats.endTime = Time.unscaledTime;
            // A battle has already shown its own ending.
            End(RunState.Victory, MusicEvent.Victory, Context.War != null ? 0f : 1.8f);
        }

        public void NotifyPlayerDied()
        {
            if (ending != null) return;
            Context.Stats.endTime = Time.unscaledTime;
            if (Context.War != null)
            {
                KeepWarStats();
                warProgress.DefeatsHere++;
                warProgress.Defeats++;
            }
            End(RunState.Death, MusicEvent.Death, 1.5f);
        }

        private Coroutine ending;

        /// <summary>The last blow plays out in slow motion before the end screen comes up.</summary>
        private void End(RunState state, MusicEvent music, float seconds)
        {
            if (Application.isPlaying && seconds > 0f) { ending = StartCoroutine(EndAfter(state, music, seconds)); return; }
            SetState(state);
            audioManager?.HandleMusicEvent(music, Context.FloorIndex);
        }

        private System.Collections.IEnumerator EndAfter(RunState state, MusicEvent music, float seconds)
        {
            Time.timeScale = 0.4f;
            yield return new WaitForSecondsRealtime(seconds);
            Time.timeScale = 1f;
            ending = null;
            SetState(state);
            audioManager?.HandleMusicEvent(music, Context.FloorIndex);
        }

        private void StopEnding()
        {
            if (ending == null) return;
            StopCoroutine(ending);
            ending = null;
            Time.timeScale = 1f;
        }

        private bool BuildCurrentFloor()
        {
            EnsureFloorRecipes();
            var recipe = floorRecipes.Length >= Context.FloorIndex
                ? floorRecipes[Context.FloorIndex - 1]
                : null;
            if (recipe == null)
            {
                Debug.LogError("[LHAN] Missing FloorRecipe for floor " + Context.FloorIndex);
                SetState(RunState.Hub);
                return false;
            }

            currentRecipe = recipe;
            currentRoom = null;
            DestroyBoss();
            musicOverrideRoom = null;
            ApplyAtmosphere(recipe);
            var plan = DungeonGraphGenerator.Generate(Context.Seed, Context.FloorIndex, recipe);
            Context.CurrentFloor = plan;
            Context.Stats.floorReached = Mathf.Max(Context.Stats.floorReached, Context.FloorIndex);
            if (dungeonBuilder != null) dungeonBuilder.Build(plan, recipe);
            if (dungeonBuilder != null)
            {
                DungeonPopulator.Populate(dungeonBuilder.Rooms, recipe, Context.Seed, Context.FloorIndex, UsedEventIds);
                EnsureWaveDirector();
                foreach (var room in dungeonBuilder.Rooms)
                {
                    if (room == null || room.Node == null) continue;
                    if (room.Node.Type == RoomType.Combat || room.Node.Type == RoomType.Champion)
                    {
                        if (waveDirector != null && waveDirector.transform.parent == null) waveDirector.transform.SetParent(transform, false);
                    }
                }
            }
            PlacePlayerAtSpawn();
            return true;
        }

        private static void ApplyAtmosphere(FloorRecipe recipe)
        {
            if (Daylight.Show(Daylight.Floor(recipe.floorIndex))) return;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = recipe.fogColor;
            RenderSettings.fogDensity = recipe.fogDensity;
        }

        private void PlacePlayerAtSpawn()
        {
            if (dungeonBuilder == null) dungeonBuilder = FindFirstObjectByType<DungeonBuilder>();
            var player = FindFirstObjectByType<LHAN.Player.PlayerController>();
            if (dungeonBuilder == null || player == null) return;
            RoomRuntime spawn = null;
            foreach (var room in dungeonBuilder.Rooms)
                if (room != null && room.Node != null && room.Node.Type == RoomType.Spawn) { spawn = room; break; }
            if (spawn == null) return;
            Vector3 position = spawn.PlayerSpawn != Vector3.zero ? spawn.PlayerSpawn : new Vector3(spawn.Interior.center.x, 0f, spawn.Interior.center.z);
            float yaw = 0f;
            if (spawn.Node.Door[(int)Dir.North]) yaw = 0f;
            else if (spawn.Node.Door[(int)Dir.East]) yaw = 90f;
            else if (spawn.Node.Door[(int)Dir.South]) yaw = 180f;
            else if (spawn.Node.Door[(int)Dir.West]) yaw = 270f;
            player.Teleport(position, yaw);
        }

        public FloorRecipe FirstRecipe { get { EnsureFloorRecipes(); return floorRecipes[0]; } }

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
