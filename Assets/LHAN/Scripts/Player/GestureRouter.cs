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
            Chest nearest = null;
            var nearestDist = float.MaxValue;
            foreach (var chest in UnityEngine.Object.FindObjectsByType<Chest>(FindObjectsSortMode.None))
            {
                if (chest.IsOpen) continue;
                var d = Vector3.Distance(playerPos, chest.transform.position);
                if (d < nearestDist && d <= 2f) { nearestDist = d; nearest = chest; }
            }
            nearest?.Interact(inventory);
        }
    }
}
