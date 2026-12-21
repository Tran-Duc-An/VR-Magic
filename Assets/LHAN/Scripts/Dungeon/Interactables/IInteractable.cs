using LHAN.Combat;

namespace LHAN.Dungeon.Interactables
{
    public interface IInteractable
    {
        string Prompt { get; }
        bool CanInteract { get; }
        void Interact(Inventory inventory);
    }
}
