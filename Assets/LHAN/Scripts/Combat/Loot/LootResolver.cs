using System;
using LHAN.Core;

namespace LHAN.Combat.Loot
{
    public struct LootRoll
    {
        public LootKind Kind;
        public int Amount;
        public Rarity Rarity;
        public ConsumableDef Consumable;
        public WeaponDef Weapon;
        public SpellDef Spell;
        public BoonDef Boon;
    }

    public static class LootResolver
    {
        public static LootKind Roll(LootTable table, System.Random random)
        {
            if (table == null || table.entries == null || table.entries.Length == 0) return LootKind.Gold;
            int total = 0;
            foreach (var entry in table.entries) total += Math.Max(0, entry.weight);
            if (total <= 0) return table.entries[0].kind;
            int pick = random.Next(total);
            foreach (var entry in table.entries)
            {
                pick -= Math.Max(0, entry.weight);
                if (pick < 0) return entry.kind;
            }
            return table.entries[table.entries.Length - 1].kind;
        }

        public static LootRoll RollEnemyDrop(EnemyDef enemy, System.Random random)
        {
            if (enemy == null || random == null) return new LootRoll { Kind = LootKind.Gold };
            int goldWeight = Math.Max(0, enemy.dropGold);
            int orbWeight = Math.Max(0, enemy.dropOrb);
            int noneWeight = Math.Max(0, enemy.dropNone);
            int total = goldWeight + orbWeight + noneWeight;
            if (total <= 0) return new LootRoll { Kind = LootKind.Gold, Amount = 1 };
            int value = random.Next(total);
            if (value < goldWeight)
                return new LootRoll { Kind = LootKind.Gold, Amount = random.Next(100) < 70 ? 1 : 2 };
            value -= goldWeight;
            if (value < orbWeight) return new LootRoll { Kind = LootKind.Orb, Amount = 1 };
            return new LootRoll { Kind = LootKind.Chest, Amount = 0 };
        }

        public static LootRoll RollSmallChest(System.Random random, ConsumableDef[] potions = null)
        {
            int roll = random.Next(100);
            if (roll < 45) return new LootRoll { Kind = LootKind.Gold, Amount = random.Next(10, 16) };
            if (roll < 75) return new LootRoll { Kind = LootKind.Orb, Amount = 2 };
            var potion = Choose(potions, random);
            return new LootRoll { Kind = LootKind.Potion, Amount = 1, Consumable = potion };
        }

        public static LootRoll RollWeaponChest(System.Random random)
        {
            int roll = random.Next(100);
            if (roll < 65) return new LootRoll { Kind = LootKind.Weapon, Amount = 1 };
            if (roll < 85) return new LootRoll { Kind = LootKind.Spell, Amount = 1 };
            return new LootRoll { Kind = LootKind.Potion, Amount = 2 };
        }

        public static LootRoll RollGoldChest(System.Random random)
            => new LootRoll { Kind = LootKind.Weapon, Amount = 15,
                Rarity = random.Next(100) < 60 ? Rarity.Rare : Rarity.Epic };

        public static Rarity RollWeaponRarity(int floor, System.Random random)
        {
            int roll = random.Next(100);
            if (floor <= 1) return roll < 70 ? Rarity.Common : roll < 97 ? Rarity.Rare : Rarity.Epic;
            if (floor == 2) return roll < 45 ? Rarity.Common : roll < 90 ? Rarity.Rare : Rarity.Epic;
            return roll < 30 ? Rarity.Common : roll < 80 ? Rarity.Rare : Rarity.Epic;
        }

        public static BoonDef RollBoon(BoonDef[] boons, System.Random random, bool excludeLegendary = false)
        {
            if (boons == null || boons.Length == 0) return null;
            int total = 0;
            foreach (var boon in boons)
                if (boon != null && (!excludeLegendary || boon.rarity != Rarity.Legendary))
                    total += Math.Max(0, boon.weight);
            if (total == 0) return null;
            int pick = random.Next(total);
            foreach (var boon in boons)
            {
                if (boon == null || (excludeLegendary && boon.rarity == Rarity.Legendary)) continue;
                pick -= Math.Max(0, boon.weight);
                if (pick < 0) return boon;
            }
            return null;
        }

        public static T Choose<T>(T[] values, System.Random random) where T : UnityEngine.Object
            => values == null || values.Length == 0 ? null : values[random.Next(values.Length)];

        public static System.Random CurrentRunLootRandom(int salt = 0)
        {
            int seed = RunManager.Instance != null ? RunManager.Instance.Context.Seed : Environment.TickCount;
            int floor = RunManager.Instance != null ? RunManager.Instance.Context.FloorIndex : 1;
            return Rng.For(seed, floor, RngStream.Loot, salt);
        }
    }
}
