using System;
using LHAN.Combat;
using LHAN.Core;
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
            var isMenu = state == RunState.Hub || state == RunState.BoonChoice || state == RunState.Paused ||
                         state == RunState.Victory || state == RunState.Death;

            if (isMenu) return;

            switch (action)
            {
                case GestureAction.MeleeHoldStart:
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
                    InteractNearest();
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

        private void InteractNearest()
        {
            var playerPos = transform.position;
            IInteractable nearest = null;
            var nearestDist = float.MaxValue;
            var behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            foreach (var behaviour in behaviours)
            {
                if (!(behaviour is IInteractable interactable) || !interactable.CanInteract) continue;
                var target = behaviour.transform;
                // Shop slots trigger within 2.0 m (§2.17); other interactables use 2.5 m.
                float range = behaviour is ShopPedestal ? 2f : 2.5f;
                var d = Vector3.Distance(playerPos, target.position);
                if (d < nearestDist && d <= range) { nearestDist = d; nearest = interactable; }
            }
            nearest?.Interact(inventory);
        }
    }
}
