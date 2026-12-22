using System.Collections.Generic;
using System.Linq;
using LHAN.Combat;
using LHAN.Dungeon;
using LHAN.Dungeon.Interactables;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LHAN.Tests
{
    public sealed class RunFlowTests
    {
        private const string Root = "Assets/LHAN/ScriptableObjects";

        private static BoonDef[] AllBoons()
        {
            var guids = AssetDatabase.FindAssets("t:BoonDef", new[] { Root + "/Boons" });
            return guids.Select(guid => AssetDatabase.LoadAssetAtPath<BoonDef>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(boon => boon != null).OrderBy(boon => boon.id).ToArray();
        }

        private static FloorRecipe Recipe(int floor)
            => AssetDatabase.LoadAssetAtPath<FloorRecipe>(Root + "/Floors/floor_" + floor + ".asset");

        [Test]
        public void StarterBoonDrawHasThreeDistinctBoonsNoLegendaryAndAtLeastOneCommon()
        {
            Assert.That(EditorApplication.ExecuteMenuItem("LHAN/Build/Rebuild Data Assets"), Is.True);
            BoonDef[] all = AllBoons();
            Assert.That(all.Length, Is.EqualTo(20));
            Assert.That(all.Any(boon => boon.rarity == Rarity.Legendary), Is.True);
            Assert.That(all.Any(boon => boon.rarity == Rarity.Common), Is.True);

            for (int attempt = 0; attempt < 100; attempt++)
            {
                var random = new System.Random(attempt);
                BoonDef[] picks = BoonPool.DrawChoices(all, new BoonDef[0], BoonPool.ChoiceCount, random, excludeLegendary: true);
                Assert.That(picks.Length, Is.EqualTo(3));
                Assert.That(picks.Select(boon => boon.id).Distinct().Count(), Is.EqualTo(3));
                Assert.That(picks.Any(boon => boon.rarity == Rarity.Legendary), Is.False, "Starter draw must exclude Legendary.");
                Assert.That(picks.Any(boon => boon.rarity == Rarity.Common), Is.True, "Draw must contain at least one Common.");
            }
        }

        [Test]
        public void BoonDrawRespectsOwnedAndStackLimits()
        {
            Assert.That(EditorApplication.ExecuteMenuItem("LHAN/Build/Rebuild Data Assets"), Is.True);
            BoonDef[] all = AllBoons();
            var owned = new List<BoonDef>();
            foreach (var boon in all)
                for (int i = 0; i < Mathf.Max(1, boon.maxStacks); i++) owned.Add(boon);

            BoonDef[] picks = BoonPool.DrawChoices(all, owned.ToArray(), BoonPool.ChoiceCount, new System.Random(7), excludeLegendary: false);
            Assert.That(picks, Is.Empty, "Every boon is owned at max stacks.");

            BoonDef target = all.Where(boon => boon.rarity == Rarity.Common).OrderBy(boon => boon.maxStacks).First();
            var capped = new List<BoonDef>();
            for (int i = 0; i < Mathf.Max(1, target.maxStacks); i++) capped.Add(target);
            for (int attempt = 0; attempt < 50; attempt++)
            {
                BoonDef[] draw = BoonPool.DrawChoices(all, capped.ToArray(), BoonPool.ChoiceCount, new System.Random(attempt), excludeLegendary: false);
                Assert.That(draw.Length, Is.EqualTo(3));
                Assert.That(draw.Any(boon => boon.id == target.id), Is.False, "A boon at max stacks must not be offered again.");
            }
            if (target.maxStacks > 1)
            {
                BoonDef[] partial = BoonPool.DrawChoices(all, new[] { target }, all.Length - 1, new System.Random(3), excludeLegendary: false);
                Assert.That(partial.Any(boon => boon.id == target.id), Is.True, "A stackable boon below max stacks stays in the pool.");
            }
        }

        [Test]
        public void HubTemplateBuildsNpcsStartPortalAndSpawn()
        {
            var host = new GameObject("HubBuildTest");
            try
            {
                var builder = host.AddComponent<DungeonBuilder>();
                var node = new RoomNode
                {
                    Id = 0, Type = RoomType.Spawn, Cell = new Vector2Int(2, 4),
                    TemplateId = "HUB1", OnMainPath = true
                };
                var plan = new FloorPlan { Seed = 0, FloorIndex = 0, Spawn = node, Exit = node };
                plan.Rooms.Add(node);
                builder.Build(plan, Recipe(1));
                DungeonPopulator.Populate(builder.Rooms, Recipe(1), 0, 0, new HashSet<string>());

                RoomRuntime hub = builder.Rooms[0];
                Vector3 size = hub.Interior.size;
                Assert.That(size.x, Is.EqualTo(28f).Within(0.01f), "HUB1 is a 7x7 tile room.");
                Assert.That(hub.PlayerSpawn, Is.Not.EqualTo(Vector3.zero));
                Assert.That(hub.transform.GetComponentsInChildren<StartPortal>().Length, Is.EqualTo(1));
                Assert.That(hub.transform.GetComponentsInChildren<Npc>().Length, Is.EqualTo(4));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void GeneratedFloorIsPopulatedWithInteractablesForEveryRoomType(int floor)
        {
            var host = new GameObject("FloorPopulateTest");
            try
            {
                var builder = host.AddComponent<DungeonBuilder>();
                FloorRecipe recipe = Recipe(floor);
                var plan = DungeonGraphGenerator.Generate(12345, floor, recipe);
                builder.Build(plan, recipe);
                var usedEvents = new HashSet<string>();
                DungeonPopulator.Populate(builder.Rooms, recipe, 12345, floor, usedEvents);

                RoomRuntime chestRoom = builder.Rooms.FirstOrDefault(r => r.Node.Type == RoomType.Chest);
                if (chestRoom != null)
                {
                    var chests = chestRoom.transform.GetComponentsInChildren<Chest>();
                    Assert.That(chests.Length, Is.EqualTo(1));
                    Assert.That(chests[0].Interact(null), Is.False, "No inventory means no loot.");
                }

                RoomRuntime shopRoom = builder.Rooms.FirstOrDefault(r => r.Node.Type == RoomType.Shop);
                if (shopRoom != null)
                {
                    var pedestals = shopRoom.transform.GetComponentsInChildren<ShopPedestal>();
                    Assert.That(pedestals.Length, Is.EqualTo(4), "Shop has 4 pedestals (§2.17).");
                    Assert.That(pedestals.Any(p => p.Price == 15), Is.True, "Potion slots cost 15.");
                    Assert.That(pedestals.Any(p => p.Price == 25 || p.Price == 45 || p.Price == 70), Is.True, "Weapon slot price by rarity.");
                    Assert.That(pedestals.Any(p => p.Price == 40 || p.Price == 55 || p.Price == 60), Is.True, "Slot 4 is a spell or boon.");
                    Assert.That(shopRoom.transform.GetComponentsInChildren<Npc>().Any(n => n.Quip == DungeonPopulator.ShopkeeperQuip), Is.True);
                }

                RoomRuntime special = builder.Rooms.FirstOrDefault(r => r.Node.Type == RoomType.Special);
                Assert.That(special, Is.Not.Null);
                var eventObject = special.transform.GetComponentInChildren<EventObject>();
                Assert.That(eventObject, Is.Not.Null);
                Assert.That(eventObject.Definition, Is.Not.Null);
                Assert.That(string.IsNullOrEmpty(special.Node.EventId), Is.False);
                Assert.That(usedEvents.Contains(special.Node.EventId), Is.True);

                RoomRuntime exit = builder.Rooms.FirstOrDefault(r => r.Node == plan.Exit);
                Assert.That(exit, Is.Not.Null);
                if (exit.Node.Type == RoomType.Portal)
                    Assert.That(exit.transform.GetComponentsInChildren<DungeonPortal>().Length, Is.EqualTo(1));
                if (exit.Node.Type == RoomType.Boss)
                    Assert.That(host.GetComponentsInChildren<BossBrain>(true).Length, Is.EqualTo(0), "Boss spawns only when the fight starts.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpecialEventsDoNotRepeatWithinARun()
        {
            Assert.That(EditorApplication.ExecuteMenuItem("LHAN/Build/Rebuild Data Assets"), Is.True);
            var host = new GameObject("SpecialRepeatTest");
            try
            {
                var builder = host.AddComponent<DungeonBuilder>();
                FloorRecipe recipe = Recipe(1);
                var usedEvents = new HashSet<string>();
                string first = null;
                for (int i = 0; i < 2; i++)
                {
                    var node = new RoomNode { Id = i, Type = RoomType.Special, Cell = new Vector2Int(4, 4), TemplateId = "SP7" };
                    var plan = new FloorPlan { Seed = 1 + i, FloorIndex = 1, Spawn = node, Exit = node };
                    plan.Rooms.Add(node);
                    builder.Build(plan, recipe);
                    var room = builder.Rooms[0];
                    DungeonPopulator.Populate(new[] { room }, recipe, 12345 + i, 1, usedEvents);
                    if (i == 0) first = room.Node.EventId;
                    else Assert.That(room.Node.EventId, Is.Not.EqualTo(first), "No event repeats within a run (§2.18).");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
