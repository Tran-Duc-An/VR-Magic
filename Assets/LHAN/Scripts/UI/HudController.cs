using TMPro;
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
        public TMP_FontAsset PixelFont;

        private void Awake()
        {
            UiTheme.SetFont(PixelFont);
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
            hub = screens != null ? screens.Find("HubScreen")?.GetComponent<HubScreen>() : null;
            boon = screens != null ? screens.Find("BoonChoiceScreen")?.GetComponent<BoonChoiceScreen>() : null;
            pause = screens != null ? screens.Find("PauseMenu")?.GetComponent<PauseMenu>() : null;
            runEnd = screens != null ? screens.Find("RunEndScreen")?.GetComponent<RunEndScreen>() : null;
            player = FindFirstObjectByType<PlayerController>();
            tracking = TrackingInputHub.Instance;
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
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame &&
                RunManager.Instance != null && RunManager.Instance.State != RunState.Paused &&
                RunManager.Instance.State != RunState.Hub && RunManager.Instance.State != RunState.BoonChoice &&
                RunManager.Instance.State != RunState.Victory && RunManager.Instance.State != RunState.Death)
                RunManager.Instance.RequestPause();
        }

        private void RefreshPlayer()
        {
            if (player == null) return;
            vitals?.SetValues(player.Hp, 6, player.Armor, 4, player.Energy, 180);
            crank?.SetReadings(player.Rpm, player.Speed, player.Rpm > 0.1f);
            loadout?.SetLoadout();
            if (goldLabel != null && lastGold != player.Gold)
            {
                goldLabel.SetText("{0:0}", player.Gold);
                lastGold = player.Gold;
            }
            UpdateFloorLabel();
            RefreshHandTracking();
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
            if (frame.Valid)
            {
                currentHandPose = HandPoseChip.GuessPose(frame.Points);
                handConfidence = frame.Confidence;
                handLostAt = Time.unscaledTime;
                handPoints = frame.Points;
                hand?.SetPose(currentHandPose, true, handConfidence, 0f, false, handPoints);
                var head = tracking.Current.Head;
                navigator?.FeedPose(head.Valid ? head.YawDeg : 0f, head.Valid ? head.PitchDeg : 0f,
                    frame.Points[0], currentHandPose == Strings.HandPinch, false);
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
            int floor = manager.Context.FloorIndex;
            int roomCount = manager.CurrentPlan != null ? manager.CurrentPlan.Rooms.Count : 0;
            if (floor == lastFloorLabelFloor && roomCount == lastFloorLabelRoomCount) return;
            string name = floor == 1 ? Strings.FloorName1 : floor == 2 ? Strings.FloorName2 : Strings.FloorName3;
            floorLabel.text = string.Format(Strings.FloorLabel, floor, Mathf.Max(1, roomCount), name);
            lastFloorLabelFloor = floor;
            lastFloorLabelRoomCount = roomCount;
        }

        private void OnRunStateChanged(RunState from, RunState to) => ApplyState(to);

        private void ApplyState(RunState state)
        {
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
            SetHudVisible("HUD_Gold", playState);
            SetHudVisible("HUD_FloorLabel", playState);
            SetHudVisible("HUD_Minimap", playState);
            SetHudVisible("HUD_Loadout", playState);
            SetHudVisible("HUD_CrankGauge", playState || hubState);
            SetHudVisible("HUD_HandChip", playState || hubState);
            if (bossBar != null && state != RunState.BossFight) bossBar.gameObject.SetActive(false);
            if (bossBar != null && state == RunState.BossFight)
                bossBar.SetBossHealth(Strings.BossChancellorHexley, 1, 1);
            SetScreen("HubScreen", hubState);
            SetScreen("BoonChoiceScreen", boonState);
            SetScreen("PauseMenu", pauseState);
            SetScreen("RunEndScreen", endState);
            hub?.BindNavigator(hubState ? navigator : null);
            boon?.BindNavigator(boonState ? navigator : null);
            pause?.BindNavigator(pauseState ? navigator : null);
            runEnd?.BindNavigator(endState ? navigator : null);
            var worldOverlay = transform.Find("WorldOverlay");
            if (worldOverlay != null) worldOverlay.gameObject.SetActive(playState);
            if (hubState) hub?.Refresh();
            if (endState) runEnd?.Refresh(state == RunState.Victory);
            if (hubState) navigator?.Configure(1, UiSelectionAxis.Horizontal);
            else if (state == RunState.BoonChoice) navigator?.Configure(3, UiSelectionAxis.BoonYaw);
            else if (pauseState) navigator?.Configure(4, UiSelectionAxis.PauseRows);
            else if (endState) navigator?.Configure(2, UiSelectionAxis.RunEndYaw);
            else navigator?.Configure(0, UiSelectionAxis.Horizontal);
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
            => vitals?.SetValues(value.Hp, value.MaxHp, value.Armor, 4, value.Energy, 180);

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
            if (manager == null || !victory) return;
            float duration = manager.Context.Stats.Duration;
            float best = PlayerPrefs.GetFloat("LHAN.Best.v1", 0f);
            if (best <= 0f || duration < best) PlayerPrefs.SetFloat("LHAN.Best.v1", duration);
            PlayerPrefs.SetInt("LHAN.Wins.v1", PlayerPrefs.GetInt("LHAN.Wins.v1", 0) + 1);
            PlayerPrefs.Save();
        }
    }
}
