using TMPro;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Player;
using LHAN.Tracking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LHAN.UI
{
    public sealed class HudController : MonoBehaviour
    {
        public static int SessionRunCount { get; private set; }
        /// <summary>View ▸ Hide HUD and Help ▸ Show Controls; both start fresh every launch.</summary>
        public static bool HudHidden, HelpPinned;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetView() => HudHidden = HelpPinned = false;
        private Canvas hudCanvas;
        private Transform hud;
        private Transform screens;
        private HudVitals vitals;
        private CrankGauge crank;
        private HandPoseChip hand;
        private HudLoadout loadout;
        private Minimap minimap;
        private BossBar bossBar;
        private UiPoseNavigator navigator;
        private HubScreen hub;
        private BoonChoiceScreen boon;
        private PauseMenu pause;
        private RunEndScreen runEnd;
        private TitleScreen title;
        private CampaignMapScreen campaign;
        private WarBriefingScreen briefing;
        private AbilitySelectScreen ability;
        private LoadoutScreen loadoutScreen;
        private HeroSkill heroSkill;
        private SpellCaster spellCaster;
        private Inventory inventory;
        private bool skillSubscribed;
        private bool lostToastArmed;
        private TMP_Text floorLabel;
        private TMP_Text goldLabel;
        private PlayerController player;
        private TrackingInputHub tracking;
        private string currentHandPose = Strings.HandLost;
        private float handConfidence;
        private float handLostAt = -2f;
        private Vector2[] handPoints;
        private int lastFloorLabelFloor = -1;
        private int lastFloorLabelRoomCount = -1;
        private int lastGold = int.MinValue;
        private bool runEnded;
        private GameObject bossTitleCard;
        private TMP_Text bossTitleName;
        private TMP_Text bossTitleQuip;
        private GameObject helpOverlay;
        private LHAN.Dungeon.DungeonBuilder dungeon;
        private int lastRoomTagId = -1;
        private float roomTagUntil;
        private bool roomTagActive;
        public TMP_FontAsset BodyFont;

        private void Awake()
        {
            UiTheme.SetFont(BodyFont);
            hud = transform.Find("HUD");
            screens = transform.Find("Screens");
            vitals = hud != null ? hud.Find("HUD_Vitals")?.GetComponent<HudVitals>() : null;
            crank = hud != null ? hud.Find("HUD_CrankGauge")?.GetComponent<CrankGauge>() : null;
            hand = hud != null ? hud.Find("HUD_HandChip")?.GetComponent<HandPoseChip>() : null;
            loadout = hud != null ? hud.Find("HUD_Loadout")?.GetComponent<HudLoadout>() : null;
            minimap = hud != null ? hud.Find("HUD_Minimap")?.GetComponent<Minimap>() : null;
            bossBar = hud != null ? hud.Find("HUD_BossBar")?.GetComponent<BossBar>() : null;
            floorLabel = hud != null ? hud.Find("HUD_FloorLabel/Label")?.GetComponent<TMP_Text>() : null;
            goldLabel = hud != null ? hud.Find("HUD_Gold/Amount")?.GetComponent<TMP_Text>() : null;
            navigator = screens != null ? screens.Find("UiPoseNavigator")?.GetComponent<UiPoseNavigator>() : null;
            // In the four-scene build the navigator is a Boot service.
            if (navigator == null) navigator = FindFirstObjectByType<UiPoseNavigator>();
            hub = screens != null ? screens.Find("HubScreen")?.GetComponent<HubScreen>() : null;
            boon = screens != null ? screens.Find("BoonChoiceScreen")?.GetComponent<BoonChoiceScreen>() : null;
            pause = screens != null ? screens.Find("PauseMenu")?.GetComponent<PauseMenu>() : null;
            runEnd = screens != null ? screens.Find("RunEndScreen")?.GetComponent<RunEndScreen>() : null;
            var toasts = transform.Find("Toasts");
            bossTitleCard = toasts != null ? toasts.Find("BossTitleCard")?.gameObject : null;
            bossTitleName = bossTitleCard != null ? bossTitleCard.transform.Find("Name")?.GetComponent<TMP_Text>() : null;
            bossTitleQuip = bossTitleCard != null ? bossTitleCard.transform.Find("Quip")?.GetComponent<TMP_Text>() : null;
            helpOverlay = toasts != null ? toasts.Find("HelpOverlay")?.gameObject : null;
            var helpBody = helpOverlay != null ? helpOverlay.transform.Find("Body")?.GetComponent<TMP_Text>() : null;
            if (helpBody != null) helpBody.text = Strings.InputHelp; // the prefab may hold an older list
            if (screens != null)
            {
                title = BuildScreen<TitleScreen>("TitleScreen");
                campaign = BuildScreen<CampaignMapScreen>("CampaignMapScreen");
                briefing = BuildScreen<WarBriefingScreen>("WarBriefingScreen");
                ability = BuildScreen<AbilitySelectScreen>("AbilitySelectScreen");
                loadoutScreen = BuildScreen<LoadoutScreen>("LoadoutScreen");
            }
            UiTheme.FixFilledImages(transform);
            player = FindFirstObjectByType<PlayerController>();
            tracking = TrackingInputHub.Instance;
        }

        private T BuildScreen<T>(string name) where T : Component
        {
            var rect = UiFactory.Rect(screens, name, Vector2.zero, Vector2.zero, true);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.gameObject.SetActive(false);
            return rect.gameObject.AddComponent<T>();
        }

        private void RefreshLoadout()
        {
            if (inventory == null) inventory = player.GetComponent<Inventory>();
            if (spellCaster == null) spellCaster = player.GetComponent<SpellCaster>();
            if (heroSkill == null) heroSkill = player.GetComponent<HeroSkill>();
            if (heroSkill != null && !skillSubscribed)
            {
                skillSubscribed = true;
                heroSkill.Ready += () => Toasts.Show(Strings.SkillReady);
            }
            if (inventory == null) return;
            vitals?.SetCrest(player.Hero != null ? player.Hero.id : null);
            loadout?.SetLoadout(inventory.ActiveWeapon, inventory.SecondaryWeapon, inventory.Spell,
                heroSkill != null ? heroSkill.Def : null, inventory.Potion, inventory.PotionCount, inventory.FreeEnergy,
                spellCaster != null ? spellCaster.CooldownReady : 1f, heroSkill != null ? heroSkill.ReadyFraction : 1f);
        }

        private void OnEnable()
        {
            GameEvents.RunStateChanged += OnRunStateChanged;
            GameEvents.VitalsChanged += OnVitalsChanged;
            GameEvents.GoldChanged += OnGoldChanged;
            GameEvents.DamageDealt += OnDamage;
        }

        private void OnDisable()
        {
            GameEvents.RunStateChanged -= OnRunStateChanged;
            GameEvents.VitalsChanged -= OnVitalsChanged;
            GameEvents.GoldChanged -= OnGoldChanged;
            GameEvents.DamageDealt -= OnDamage;
            if (navigator != null)
            {
                navigator.HoldProgressChanged -= OnHoldProgress;
                navigator.Configure(0, UiSelectionAxis.Horizontal);
            }
        }

        private void Start()
        {
            player ??= FindFirstObjectByType<PlayerController>();
            ApplyState(RunManager.Instance != null ? RunManager.Instance.State : RunState.Hub);
            RefreshPlayer();
        }

        private void Update()
        {
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            if (tracking == null) tracking = TrackingInputHub.Instance;
            RefreshPlayer();
            var keyboard = UiInputGate.Keyboard;
            if (hudCanvas == null && hud != null) hudCanvas = hud.GetComponent<Canvas>();
            if (hudCanvas != null && hudCanvas.enabled == HudHidden) hudCanvas.enabled = !HudHidden;
            if (helpOverlay != null)
            {
                bool showHelp = HelpPinned || keyboard != null && keyboard.f1Key.isPressed;
                if (helpOverlay.activeSelf != showHelp) helpOverlay.SetActive(showHelp);
            }
            UpdateRoomTag();
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !SceneFlow.Busy &&
                RunManager.Instance != null && RunManager.Instance.State != RunState.Paused &&
                RunManager.Instance.State != RunState.Hub && RunManager.Instance.State != RunState.BoonChoice &&
                RunManager.Instance.State != RunState.Victory && RunManager.Instance.State != RunState.Death &&
                RunManager.Instance.State != RunState.Title && RunManager.Instance.State != RunState.AbilitySelect &&
                RunManager.Instance.State != RunState.Loadout)
                RunManager.Instance.RequestPause();
        }

        private void RefreshPlayer()
        {
            if (player == null) return;
            vitals?.SetValues(player.Hp, player.MaxHp, player.Armor, player.MaxArmor, player.Energy, player.MaxEnergy,
                player.Defense != null ? player.Defense.Stamina / LHAN.Player.PlayerDefense.MaxStamina : 1f);
            crank?.SetReadings(player.Rpm, player.Speed, player.Rpm > 0.1f, player.DodgeCharges);
            RefreshLoadout();
            if (goldLabel != null && lastGold != player.Gold)
            {
                goldLabel.SetText("{0:0}", player.Gold);
                lastGold = player.Gold;
            }
            UpdateFloorLabel();
            RefreshHandTracking();
            RefreshBossBar();
        }

        private void RefreshBossBar()
        {
            if (bossBar == null || !bossBar.gameObject.activeInHierarchy) return;
            var boss = FindFirstObjectByType<LHAN.Combat.BossBrain>();
            if (boss == null || boss.Vitals == null) return;
            bossBar.SetBossHealth(boss.DisplayName, boss.Vitals.Current, boss.Vitals.Max, boss.Phase);
        }

        private void RefreshHandTracking()
        {
            if (tracking == null)
            {
                hand?.SetPose(currentHandPose, false, 0f, 0f, false,
                    handPoints, Time.unscaledTime - handLostAt);
                return;
            }
            var frame = tracking.Current.Right;
            // Camera tracking only: the keyboard hand expires by design after 2 s without a pose key.
            if (frame.Valid) lostToastArmed = !(tracking.OwnerOf(TrackingChannels.Hands) is KeyboardMouseSource);
            else if (lostToastArmed && Time.unscaledTime - handLostAt > 1.5f)
            {
                lostToastArmed = false;
                Toasts.Show(Strings.TrackingLostHand);
            }
            if (frame.Valid)
            {
                currentHandPose = HandPoseChip.GuessPose(frame.Points);
                handConfidence = frame.Confidence;
                handLostAt = Time.unscaledTime;
                handPoints = frame.Points;
                hand?.SetPose(currentHandPose, true, handConfidence, 0f, false, handPoints);
                var head = tracking.Current.Head;
                // The keyboard simulator moves head and hand on its own; let only the keys select.
                bool simulated = tracking.OwnerOf(TrackingChannels.Hands) is KeyboardMouseSource;
                bool realHead = head.Valid && !simulated && !(tracking.OwnerOf(TrackingChannels.Head) is KeyboardMouseSource);
                navigator?.FeedPose(realHead ? head.YawDeg : 0f,
                    realHead ? head.PitchDeg : 0f,
                    simulated ? new Vector2(0.5f, 0.35f) : frame.Points[0],
                    currentHandPose == Strings.HandPinch, false);
            }
            else
            {
                hand?.SetPose(currentHandPose, false, 0f, 0f, false,
                    handPoints, Time.unscaledTime - handLostAt);
            }
        }

        private void UpdateFloorLabel()
        {
            var manager = RunManager.Instance;
            if (manager == null || floorLabel == null) return;
            if (roomTagActive) return;
            if (manager.Context.War != null)
            {
                var war = LHAN.Campaign.WarDirector.Current;
                if (war != null && war.def != null && floorLabel.text != war.ProgressText) floorLabel.text = war.ProgressText;
                lastFloorLabelFloor = -1;
                return;
            }
            int floor = manager.Context.FloorIndex;
            int roomCount = manager.CurrentPlan != null ? manager.CurrentPlan.Rooms.Count : 0;
            if (floor == lastFloorLabelFloor && roomCount == lastFloorLabelRoomCount) return;
            string name = floor == 1 ? Strings.FloorName1 : floor == 2 ? Strings.FloorName2 : Strings.FloorName3;
            floorLabel.text = string.Format(Strings.FloorLabel, floor, Mathf.Max(1, roomCount), name);
            lastFloorLabelFloor = floor;
            lastFloorLabelRoomCount = roomCount;
        }

        private void UpdateRoomTag()
        {
            if (floorLabel == null) return;
            if (roomTagActive && Time.unscaledTime >= roomTagUntil)
            {
                roomTagActive = false;
                lastFloorLabelFloor = -1;
                lastFloorLabelRoomCount = -1;
                UpdateFloorLabel();
            }
            var manager = RunManager.Instance;
            if (manager == null) return;
            var state = manager.State;
            if (state != RunState.FloorPlay && state != RunState.RoomCombat &&
                state != RunState.BossIntro && state != RunState.BossFight) return;
            if (player == null) return;
            if (dungeon == null) dungeon = FindFirstObjectByType<LHAN.Dungeon.DungeonBuilder>();
            if (dungeon == null) return;
            var room = dungeon.RoomAt(player.transform.position);
            if (room == null || room.Node == null) return;
            if (room.Node.Id == lastRoomTagId) return;
            lastRoomTagId = room.Node.Id;
            string[] names = RoomNamesFor(room.Node.Type);
            if (names == null || names.Length == 0) return;
            // §1.2: room name tag shows for 1.5 s, picked per room with Rng.Stream.Ui.
            var random = Rng.For(manager.Context.Seed, manager.Context.FloorIndex, RngStream.Ui, 300 + room.Node.Id);
            floorLabel.text = names[random.Next(names.Length)];
            roomTagActive = true;
            roomTagUntil = Time.unscaledTime + 1.5f;
        }

        private static string[] RoomNamesFor(LHAN.Dungeon.RoomType type)
        {
            switch (type)
            {
                case LHAN.Dungeon.RoomType.Combat: return Strings.RoomNamesCombat;
                case LHAN.Dungeon.RoomType.Champion: return Strings.RoomNamesChampion;
                case LHAN.Dungeon.RoomType.Chest: return Strings.RoomNamesChest;
                case LHAN.Dungeon.RoomType.Shop: return Strings.RoomNamesShop;
                case LHAN.Dungeon.RoomType.Special: return Strings.RoomNamesSpecial;
                case LHAN.Dungeon.RoomType.Portal: return Strings.RoomNamesPortal;
                case LHAN.Dungeon.RoomType.Boss: return Strings.RoomNamesBoss;
                default: return null;
            }
        }

        private void OnRunStateChanged(RunState from, RunState to) => ApplyState(to);

        private void ApplyState(RunState state)
        {
            if (state == RunState.FloorLoading || state == RunState.Hub)
            {
                lastRoomTagId = -1;
                roomTagActive = false;
                lastFloorLabelFloor = -1;
                lastFloorLabelRoomCount = -1;
            }
            if (bossTitleCard != null)
            {
                bool showCard = state == RunState.BossIntro;
                if (bossTitleCard.activeSelf != showCard) bossTitleCard.SetActive(showCard);
                if (showCard)
                {
                    // §1.2: boss intro title card (name 48 px, quip 28 px) for 2.5 s.
                    var def = RunManager.Instance != null ? RunManager.Instance.PendingBoss : null;
                    if (bossTitleName != null) { bossTitleName.enableAutoSizing = true; bossTitleName.fontSizeMin = 28f; bossTitleName.fontSizeMax = 48f; }
                    if (bossTitleName != null)
                        bossTitleName.text = def != null && !string.IsNullOrEmpty(def.nameLine)
                            ? def.nameLine : Strings.BossA_Name;
                    if (bossTitleQuip != null)
                        bossTitleQuip.text = def != null && !string.IsNullOrEmpty(def.quipLine)
                            ? def.quipLine : Strings.BossA_Quip;
                }
            }
            if (state == RunState.FloorLoading) runEnded = false;
            if ((state == RunState.Victory || state == RunState.Death) && !runEnded)
            {
                runEnded = true;
                SessionRunCount++;
                SaveRunResult(state == RunState.Victory);
            }
            bool hubState = state == RunState.Hub || state == RunState.Calibrating;
            bool boonState = state == RunState.BoonChoice;
            bool pauseState = state == RunState.Paused;
            bool endState = state == RunState.Victory || state == RunState.Death;
            bool playState = state == RunState.FloorPlay || state == RunState.RoomCombat ||
                state == RunState.BossIntro || state == RunState.BossFight;

            SetHudVisible("HUD_Vitals", playState);
            bool war = RunManager.Instance != null && RunManager.Instance.Context.War != null;
            SetHudVisible("HUD_Gold", playState && !war);
            SetHudVisible("HUD_FloorLabel", playState);
            SetHudVisible("HUD_Minimap", playState && !war);
            SetHudVisible("HUD_Loadout", playState);
            SetHudVisible("HUD_CrankGauge", playState || hubState);
            SetHudVisible("HUD_HandChip", playState || hubState);
            if (bossBar != null && state != RunState.BossFight) bossBar.gameObject.SetActive(false);
            // The boss name sits where the floor banner is, so the banner steps aside during the fight.
            if (floorLabel != null) floorLabel.transform.parent.gameObject.SetActive(playState && state != RunState.BossFight);
            if (bossBar != null && state == RunState.BossFight)
            {
                var boss = FindFirstObjectByType<LHAN.Combat.BossBrain>();
                if (boss != null && boss.Vitals != null)
                    bossBar.SetBossHealth(boss.DisplayName, boss.Vitals.Current, boss.Vitals.Max, boss.Phase);
                else
                    bossBar.SetBossHealth(Strings.BossChancellorHexley, 1, 1);
            }
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            SetScreen("TitleScreen", state == RunState.Title);
            SetScreen("CampaignMapScreen", state == RunState.CampaignMap);
            SetScreen("WarBriefingScreen", state == RunState.WarBriefing);
            SetScreen("AbilitySelectScreen", state == RunState.AbilitySelect);
            SetScreen("LoadoutScreen", state == RunState.Loadout);
            SetScreen("HubScreen", hubState);
            SetScreen("BoonChoiceScreen", boonState);
            SetScreen("PauseMenu", pauseState);
            SetScreen("RunEndScreen", endState);
            // Unbind first, then bind the visible screen, so only it configures the navigator.
            title?.BindNavigator(null);
            campaign?.BindNavigator(null);
            briefing?.BindNavigator(null);
            ability?.BindNavigator(null);
            loadoutScreen?.BindNavigator(null);
            boon?.BindNavigator(null);
            pause?.BindNavigator(null);
            runEnd?.BindNavigator(null);
            navigator?.Configure(0, UiSelectionAxis.Horizontal);
            if (state == RunState.Title) title?.BindNavigator(navigator);
            if (state == RunState.CampaignMap) campaign?.BindNavigator(navigator);
            if (state == RunState.WarBriefing) briefing?.BindNavigator(navigator);
            if (state == RunState.AbilitySelect) ability?.BindNavigator(navigator);
            if (state == RunState.Loadout) loadoutScreen?.BindNavigator(navigator);
            if (boonState) boon?.BindNavigator(navigator);
            if (pauseState) pause?.BindNavigator(navigator);
            if (endState) runEnd?.BindNavigator(navigator);
            var worldOverlay = transform.Find("WorldOverlay");
            if (worldOverlay != null) worldOverlay.gameObject.SetActive(playState);
            if (hubState) hub?.Refresh();
            if (endState) runEnd?.Refresh(state == RunState.Victory);
            if (hand != null && navigator != null)
            {
                navigator.HoldProgressChanged -= OnHoldProgress;
                navigator.HoldProgressChanged += OnHoldProgress;
            }
        }

        private void OnHoldProgress(float progress)
            => hand?.SetPose(currentHandPose, tracking != null && tracking.Current.Right.Valid,
                handConfidence, progress, false, handPoints,
                Time.unscaledTime - handLostAt);

        private void SetHudVisible(string name, bool visible)
        {
            var item = hud != null ? hud.Find(name) : null;
            if (item != null && item.gameObject.activeSelf != visible) item.gameObject.SetActive(visible);
        }

        private void SetScreen(string name, bool visible)
        {
            var item = screens != null ? screens.Find(name) : null;
            if (item != null && item.gameObject.activeSelf != visible) item.gameObject.SetActive(visible);
        }

        private void OnVitalsChanged(VitalsSnapshot value)
            => vitals?.SetValues(value.Hp, value.MaxHp, value.Armor,
                player != null ? player.MaxArmor : 4, value.Energy,
                player != null ? player.MaxEnergy : 180,
                player != null && player.Defense != null ? player.Defense.Stamina / LHAN.Player.PlayerDefense.MaxStamina : 1f);

        private void OnGoldChanged(int value)
        {
            if (goldLabel != null) goldLabel.SetText("{0:0}", value);
            lastGold = value;
        }

        private void OnDamage(DamageEvent value)
        {
            if (value.Target is PlayerController) vitals?.FlashDamage();
        }

        private static void SaveRunResult(bool victory)
        {
            var manager = RunManager.Instance;
            // Campaign battles must not count as dungeon runs or best times.
            if (manager == null || manager.Practice || manager.Context.War != null) return;
            PlayerPrefs.SetInt(SaveData.KeyRuns, PlayerPrefs.GetInt(SaveData.KeyRuns, 0) + 1);
            PlayerPrefs.Save();
            if (!victory) return;
            float duration = manager.Context.Stats.Duration;
            float best = PlayerPrefs.GetFloat("LHAN.Best.v1", 0f);
            if (best <= 0f || duration < best) PlayerPrefs.SetFloat("LHAN.Best.v1", duration);
            PlayerPrefs.SetInt("LHAN.Wins.v1", PlayerPrefs.GetInt("LHAN.Wins.v1", 0) + 1);
            PlayerPrefs.Save();
        }
    }
}
