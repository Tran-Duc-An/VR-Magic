using LHAN.Combat;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Dungeon.Interactables
{
    /// <summary>Hub start portal on the HUB1 `O` tile (§3.10). Pinch-hold starts a run.</summary>
    public sealed class StartPortal : MonoBehaviour, IInteractable
    {
        public string Prompt => LHAN.UI.Strings.HubPrompt;
        public bool CanInteract => RunManager.Instance != null && RunManager.Instance.State == RunState.Hub;
        public void Interact(Inventory inventory) => RunManager.Instance?.OpenAbilitySelect();
    }

    /// <summary>Floor exit portal on the PO1 `@` tile (§3.6, §1.6).</summary>
    public sealed class DungeonPortal : MonoBehaviour, IInteractable
    {
        public string Prompt => LHAN.UI.Strings.PortalPrompt;
        public bool CanInteract => RunManager.Instance != null &&
            (RunManager.Instance.State == RunState.FloorPlay || RunManager.Instance.State == RunState.RoomCombat);
        public void Interact(Inventory inventory) => RunManager.Instance?.NotifyPortalUsed();
    }
}
