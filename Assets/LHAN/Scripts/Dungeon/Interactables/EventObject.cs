using System;
using System.Linq;
using LHAN.Audio;
using LHAN.Combat;
using LHAN.Combat.Loot;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Dungeon.Interactables
{
    public sealed class EventObject : MonoBehaviour, IInteractable
    {
        [SerializeField] private SpecialEventDef eventDef;
        [SerializeField] private Inventory inventory;
        [SerializeField] private bool used;
        private int selectedPresent = -1;
        private WeaponDef[] rackChoices;
        private int[] presentRewards;

        public bool Used => used;
        public SpecialEventDef Definition => eventDef;
        public string Prompt => eventDef != null ? eventDef.displayName : string.Empty;
        public bool CanInteract => !used && eventDef != null;
        void IInteractable.Interact(Inventory owner)
        {
            if (owner != null) inventory = owner;
            Interact();
        }
        public event Action<SpecialEventKind> EventTriggered;
        public event Action<LootRoll> RewardGranted;

        public void Configure(SpecialEventDef definition, Inventory owner)
        {
            eventDef = definition;
            inventory = owner;
        }

        public bool Interact(int choice)
        {
            selectedPresent = Mathf.Clamp(choice, 0, 2);
            return Interact();
        }

        public bool Interact()
        {
            if (eventDef == null || used) return false;
            if (inventory == null) inventory = FindFirstObjectByType<Inventory>();
            if (inventory == null) return false;
            var random = LootResolver.CurrentRunLootRandom(GetInstanceID());
            switch (eventDef.kind)
            {
                case SpecialEventKind.BloodAltar:
                    var health = inventory.Vitals;
                    if (health == null || !health.SacrificeHealth(2, 1)) return false;
                    Rarity altarRarity = random.Next(100) < 70 ? Rarity.Rare : Rarity.Legendary;
                    var altarBoons = Resources.FindObjectsOfTypeAll<BoonDef>()
                        .Where(item => item != null && item.rarity == altarRarity).ToArray();
                    var altarBoon = LootResolver.Choose(altarBoons, random);
                    if (altarBoon != null) inventory.ApplyBoon(altarBoon);
                    RewardGranted?.Invoke(new LootRoll { Kind = LootKind.Boon, Amount = 1, Boon = altarBoon });
                    EventTriggered?.Invoke(eventDef.kind);
                    used = true;
                    return true;
                case SpecialEventKind.Fountain:
                    inventory.Vitals?.Heal(3);
                    inventory.Vitals?.FillArmor();
                    inventory.Vitals?.RestoreEnergy(180);
                    used = true;
                    break;
                case SpecialEventKind.Dice:
                    int roll = random.Next(1, 21);
                    if (roll <= 5) inventory.SpendGold(15);
                    else if (roll <= 14) inventory.AddGold(20);
                    else if (roll <= 19) RewardWeapon(Rarity.Rare, random);
                    else RewardBoon(Rarity.Legendary, random);
                    used = true;
                    break;
                case SpecialEventKind.WeaponRack:
                    if (rackChoices == null)
                    {
                        Rarity rarity = random.Next(100) < 60 ? Rarity.Rare : Rarity.Epic;
                        var choices = Resources.FindObjectsOfTypeAll<WeaponDef>()
                            .Where(item => item != null && item.rarity == rarity
                                && item != inventory.ActiveWeapon && item != inventory.SecondaryWeapon).ToArray();
                        rackChoices = choices.OrderBy(_ => random.Next()).Take(2).ToArray();
                    }
                    if (rackChoices.Length > 1 && selectedPresent < 0) selectedPresent = random.Next(rackChoices.Length);
                    var rackChoice = rackChoices.Length > 0
                        ? rackChoices[Mathf.Clamp(selectedPresent, 0, rackChoices.Length - 1)] : null;
                    if (rackChoice == null) return false;
                    inventory.Equip(rackChoice);
                    RewardGranted?.Invoke(new LootRoll { Kind = LootKind.Weapon, Amount = 1,
                        Rarity = rackChoice.rarity, Weapon = rackChoice });
                    used = true;
                    break;
                case SpecialEventKind.Ambush:
                    GetComponentInParent<RoomRuntime>()?.Lock();
                    EventTriggered?.Invoke(eventDef.kind);
                    used = true;
                    return true;
                case SpecialEventKind.Lectern:
                    var spells = Resources.FindObjectsOfTypeAll<SpellDef>()
                        .Where(item => item != null && item != inventory.Spell).ToArray();
                    var chosen = LootResolver.Choose(spells, random);
                    if (chosen == null) return false;
                    inventory.SetSpell(chosen);
                    used = true;
                    break;
                case SpecialEventKind.Presents:
                    if (presentRewards == null)
                    {
                        presentRewards = new[] { 0, 1, 2 };
                        for (int i = presentRewards.Length - 1; i > 0; i--)
                        {
                            int swap = random.Next(i + 1);
                            (presentRewards[i], presentRewards[swap]) = (presentRewards[swap], presentRewards[i]);
                        }
                    }
                    if (selectedPresent < 0) selectedPresent = random.Next(3);
                    int prize = presentRewards[Mathf.Clamp(selectedPresent, 0, 2)];
                    if (prize == 0) inventory.AddGold(25);
                    else if (prize == 1)
                    {
                        var potion = LootResolver.Choose(Resources.FindObjectsOfTypeAll<ConsumableDef>(), random);
                        if (potion != null) inventory.AddPotion(potion, 2);
                    }
                    else EventTriggered?.Invoke(eventDef.kind);
                    used = true;
                    break;
            }
            AudioManager.Instance?.Play(SfxId.ChestOpen, transform.position);
            EventTriggered?.Invoke(eventDef.kind);
            return true;
        }

        private void RewardWeapon(Rarity rarity, System.Random random)
        {
            var candidates = Resources.FindObjectsOfTypeAll<WeaponDef>()
                .Where(item => item != null && item.rarity == rarity
                    && item != inventory.ActiveWeapon && item != inventory.SecondaryWeapon).ToArray();
            var weapon = LootResolver.Choose(candidates, random);
            if (weapon != null)
            {
                inventory.Equip(weapon);
                RewardGranted?.Invoke(new LootRoll { Kind = LootKind.Weapon, Amount = 1, Rarity = rarity, Weapon = weapon });
            }
        }

        private void RewardBoon(Rarity rarity, System.Random random)
        {
            var boons = Resources.FindObjectsOfTypeAll<BoonDef>()
                .Where(item => item != null && item.rarity == rarity).ToArray();
            var boon = LootResolver.Choose(boons, random);
            if (boon != null)
            {
                inventory.ApplyBoon(boon);
                RewardGranted?.Invoke(new LootRoll { Kind = LootKind.Boon, Amount = 1, Rarity = rarity, Boon = boon });
            }
        }
    }
}
