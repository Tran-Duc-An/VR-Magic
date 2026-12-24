using System;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon;
using LHAN.Dungeon.Interactables;
using LHAN.Tracking;
using UnityEngine;

namespace LHAN.Player
{
    public sealed class GestureRouter : MonoBehaviour
    {
        [SerializeField] private PlayerStateMachine stateMachine;
        [SerializeField] private WeaponRunner weaponRunner;
        [SerializeField] private SpellCaster spellCaster;
        [SerializeField] private Inventory inventory;
        [SerializeField] private HeroSkill heroSkill;
        [SerializeField] private PlayerVitals vitals;

        private void Awake()
        {
            if (stateMachine == null) stateMachine = GetComponent<PlayerStateMachine>();
            if (weaponRunner == null) weaponRunner = GetComponent<WeaponRunner>();
            if (spellCaster == null) spellCaster = GetComponent<SpellCaster>();
            if (inventory == null) inventory = GetComponent<Inventory>();
            if (heroSkill == null) heroSkill = GetComponent<HeroSkill>();
            if (vitals == null) vitals = GetComponent<PlayerVitals>();
        }

        private void OnEnable()
        {
            var hub = TrackingInputHub.Instance;
            if (hub != null) hub.Gestures.ActionFired += OnActionFired;
        }

        private void OnDisable()
        {
            var hub = TrackingInputHub.Instance;
            if (hub != null) hub.Gestures.ActionFired -= OnActionFired;
        }

        private void OnActionFired(GestureAction action)
        {
            var state = RunManager.Instance != null ? RunManager.Instance.State : RunState.FloorPlay;
            if (SceneFlow.Busy) return;
            if (state == RunState.Hub)
            {
                // §3.10: tap to chat, pinch-hold to swap hero or use the start portal.
                if (action == GestureAction.InteractTap) Nearest<Npc>(2.5f)?.Talk();
                else if (action == GestureAction.ConfirmHold) ConfirmInHub();
                return;
            }
            var isMenu = state == RunState.BoonChoice || state == RunState.Paused || state == RunState.Title ||
                         state == RunState.AbilitySelect || state == RunState.Loadout || state == RunState.Victory || state == RunState.Death;

            if (isMenu) return;
            if (heroSkill != null && heroSkill.BlocksActions && action != GestureAction.Pause) return;

            switch (action)
            {
                case GestureAction.MeleeHoldStart:
                    weaponRunner?.SetHeldType(FistType());
                    stateMachine?.BeginAttack();
                    weaponRunner?.BeginHold(false);
                    break;
                case GestureAction.MeleeHoldEnd:
                    weaponRunner?.EndHold();
                    break;
                case GestureAction.RangedHoldStart:
                    stateMachine?.BeginAttack();
                    weaponRunner?.BeginHold(true);
                    break;
                case GestureAction.RangedHoldEnd:
                    weaponRunner?.EndHold();
                    break;
                case GestureAction.ChargeStart:
                    stateMachine?.BeginCharge();
                    spellCaster?.BeginCharge();
                    break;
                case GestureAction.ChargeRelease:
                    stateMachine?.EndCharge();
                    spellCaster?.ReleaseCharge();
                    break;
                case GestureAction.ChargeCancel:
                    stateMachine?.EndCharge();
                    spellCaster?.CancelCharge();
                    break;
                case GestureAction.InteractTap:
                    InteractNearest(false);
                    break;
                case GestureAction.ConfirmHold:
                    InteractNearest(true);
                    break;
                case GestureAction.SwapWeapon:
                    inventory?.SwapWeapons();
                    break;
                case GestureAction.UsePotion:
                    inventory?.UsePotion();
                    break;
                case GestureAction.UseSkill:
                    heroSkill?.Activate();
                    break;
                case GestureAction.Pause:
                    RunManager.Instance?.RequestPause();
                    break;
            }
        }

        /// <summary>
        /// §2.3: where the fist is raised picks the swing. Above the eyes = overhead, below the chin line = thrust, between = slash.
        /// J and the mouse button are always a slash; U, I and the wheel give the other two.
        /// </summary>
        private static AttackType FistType()
        {
            var hub = TrackingInputHub.Instance;
            if (hub == null || hub.OwnerOf(TrackingChannels.Hands) is KeyboardMouseSource || !hub.Current.Head.Valid) return AttackType.Slash;
            var hand = hub.Gestures.ActiveHand == Handedness.Right ? hub.Current.Right : hub.Current.Left;
            return FistType(hand.Points[0].y, hub.Current.Head.FaceCenter.y, hub.Current.Head.FaceSize.y);
        }

        public static AttackType FistType(float wristY, float faceY, float faceHeight)
        {
            if (faceHeight <= 0.01f) return AttackType.Slash;
            float faces = (wristY - faceY) / faceHeight;
            return faces > 0.1f ? AttackType.Overhead : faces < -1.6f ? AttackType.Thrust : AttackType.Slash;
        }

        private void Update()
        {
            var mouse = UiInputGate.Mouse;
            var keys = UiInputGate.Keyboard;
            if (weaponRunner == null || SceneFlow.Busy) return;
            var run = RunManager.Instance;
            if (run != null && run.State != RunState.FloorPlay && run.State != RunState.RoomCombat && run.State != RunState.BossFight) return;
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if (wheel > 0.1f || keys != null && keys.uKey.wasPressedThisFrame) weaponRunner.SwingOnce(AttackType.Thrust);
            else if (wheel < -0.1f || keys != null && keys.iKey.wasPressedThisFrame) weaponRunner.SwingOnce(AttackType.Overhead);
        }

        private void ConfirmInHub()
        {
            var hero = Nearest<Npc>(2.0f);
            var portal = Nearest<StartPortal>(2.5f);
            if (hero != null && hero.Hero != null) DungeonPopulator.SwapHubHero(hero);
            else if (portal != null) portal.Interact(inventory);
        }

        private T Nearest<T>(float range) where T : MonoBehaviour
        {
            T nearest = null;
            foreach (var candidate in UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None))
            {
                float distance = Vector3.Distance(transform.position, candidate.transform.position);
                if (distance <= range) { range = distance; nearest = candidate; }
            }
            return nearest;
        }

        /// <summary>Shop slots buy on a pinch-hold (§2.17, within 2.0 m); everything else on a tap (2.5 m).</summary>
        private void InteractNearest(bool hold)
        {
            var playerPos = transform.position;
            IInteractable nearest = null;
            var nearestDist = float.MaxValue;
            var behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            foreach (var behaviour in behaviours)
            {
                if (!(behaviour is IInteractable interactable) || !interactable.CanInteract) continue;
                bool isShop = behaviour is ShopPedestal;
                if (isShop != hold) continue;
                float range = isShop ? 2f : 2.5f;
                var d = Vector3.Distance(playerPos, behaviour.transform.position);
                if (d < nearestDist && d <= range) { nearestDist = d; nearest = interactable; }
            }
            nearest?.Interact(inventory);
        }
    }
}
