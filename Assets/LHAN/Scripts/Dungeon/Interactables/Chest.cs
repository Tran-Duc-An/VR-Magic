using System;
using System.Linq;
using LHAN.Audio;
using LHAN.Combat;
using LHAN.Combat.Loot;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Dungeon.Interactables
{
    public enum ChestType { Small, Weapon, Gold }

    public sealed class Chest : MonoBehaviour, IInteractable
    {
        [SerializeField] private ChestType chestType;
        [SerializeField] private bool opensOnProximity;
        [SerializeField] private LootTable lootTable;
        private bool opened;
        public bool IsOpen => opened;
        public string Prompt => LHAN.UI.Strings.ChestPrompt;
        public bool CanInteract => !opened;
        void IInteractable.Interact(Inventory inventory) => Interact(inventory);
        public event Action<LootRoll> Opened;

        public void Configure(ChestType type, LootTable table = null)
        {
            chestType = type;
            lootTable = table;
        }

        public bool Interact(Inventory inventory)
        {
            if (opened || inventory == null) return false;
            opened = true;
            AudioManager.Instance?.Play(SfxId.ChestOpen, transform.position);
            var random = LootResolver.CurrentRunLootRandom(GetInstanceID());
            LootRoll result;
            switch (chestType)
            {
                case ChestType.Small:
                    result = lootTable != null
                        ? RollFromTable(lootTable, random)
                        : LootResolver.RollSmallChest(random, FindAssets<ConsumableDef>());
                    ResolveReward(result, inventory, random);
                    break;
                case ChestType.Weapon:
                    result = LootResolver.RollWeaponChest(random);
                    ResolveWeaponChest(result, inventory, random);
                    break;
                default:
                    inventory.AddGold(15);
                    result = LootResolver.RollGoldChest(random);
                    ResolveWeaponChest(result, inventory, random);
                    break;
            }
            Opened?.Invoke(result);
            return true;
        }

        private void ResolveWeaponChest(LootRoll result, Inventory inventory, System.Random random)
        {
            if (result.Kind == LootKind.Weapon)
            {
                var candidates = FindAssets<WeaponDef>().Where(item => item != inventory.ActiveWeapon
                    && item != inventory.SecondaryWeapon).ToArray();
                int floor = RunManager.Instance != null ? RunManager.Instance.Context.FloorIndex : 1;
                result.Rarity = result.Rarity == Rarity.Starter ? LootResolver.RollWeaponRarity(floor, random) : result.Rarity;
                result.Weapon = candidates.Where(item => item.rarity == result.Rarity)
                    .OrderBy(_ => random.Next()).FirstOrDefault();
                if (result.Weapon != null) inventory.Equip(result.Weapon);
            }
            else if (result.Kind == LootKind.Spell)
            {
                var candidates = FindAssets<SpellDef>().Where(item => item != inventory.Spell).ToArray();
                result.Spell = LootResolver.Choose(candidates, random);
                if (result.Spell != null) inventory.SetSpell(result.Spell);
            }
            else if (result.Kind == LootKind.Potion)
            {
                var potions = FindAssets<ConsumableDef>();
                var potion = LootResolver.Choose(potions, random);
                if (potion != null) inventory.AddPotion(potion, result.Amount);
            }
        }

        private static void ResolveReward(LootRoll result, Inventory inventory, System.Random random)
        {
            switch (result.Kind)
            {
                case LootKind.Gold: inventory.AddGold(result.Amount); break;
                case LootKind.Orb: inventory.RestoreEnergy(result.Amount * 8); break;
                case LootKind.Potion:
                    if (result.Consumable == null) result.Consumable = LootResolver.Choose(FindAssets<ConsumableDef>(), random);
                    if (result.Consumable != null) inventory.AddPotion(result.Consumable, result.Amount);
                    break;
            }
        }

        private static LootRoll RollFromTable(LootTable table, System.Random random)
        {
            int total = table.entries.Sum(entry => Mathf.Max(0, entry.weight));
            if (total <= 0) return new LootRoll { Kind = LootKind.Gold };
            int pick = random.Next(total);
            var entry = table.entries[table.entries.Length - 1];
            foreach (var candidate in table.entries)
            {
                pick -= Mathf.Max(0, candidate.weight);
                if (pick < 0) { entry = candidate; break; }
            }
            int amount = random.Next(Mathf.Min(entry.min, entry.max), Mathf.Max(entry.min, entry.max) + 1);
            return new LootRoll { Kind = entry.kind, Amount = amount };
        }

        private static T[] FindAssets<T>() where T : UnityEngine.Object
            => Resources.FindObjectsOfTypeAll<T>().Where(item => item != null).ToArray();
    }
}
