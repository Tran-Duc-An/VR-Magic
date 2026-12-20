using System.Linq;
using System.Text;
using NUnit.Framework;
using LHAN.Dungeon;
using UnityEngine;

namespace LHAN.Tests
{
    public sealed class DungeonGraphTests
    {
        private static FloorRecipe Recipe(int floor)
        {
            var recipe = ScriptableObject.CreateInstance<FloorRecipe>();
            recipe.floorIndex = floor;
            recipe.requiredCombat = floor == 3 ? 3 : 2;
            recipe.optionalCombat = floor == 1 ? new Vector2Int(0, 2)
                : floor == 2 ? new Vector2Int(1, 2)
                : new Vector2Int(0, 1);
            recipe.championChance = floor == 1 ? 0f : floor == 2 ? 0.35f : 0.5f;
            recipe.lootRoom = floor == 1 ? RoomType.Chest : RoomType.Shop;
            recipe.exitRoom = floor == 3 ? RoomType.Boss : RoomType.Portal;
            recipe.waveBudgets = floor == 1 ? new[] { 6, 8 }
                : floor == 2 ? new[] { 7, 9, 10 }
                : new[] { 9, 11, 12 };
            return recipe;
        }

        [Test]
        public void Seed12345FloorOneIsDeterministicAndConnected()
        {
            var recipe = Recipe(1);
            var a = DungeonGraphGenerator.Generate(12345, 1, recipe);
            var b = DungeonGraphGenerator.Generate(12345, 1, recipe);

            Assert.That(a.Rooms.Count, Is.GreaterThanOrEqualTo(5));
            Assert.That(a.Exit, Is.Not.Null);
            Assert.That(Signature(a), Is.EqualTo(Signature(b)));
        }

        [Test]
        public void SeedsOneThroughTwoHundredMeetGraphAcceptance()
        {
            int fallbackCount = 0;
            const int totalPlans = 600;
            for (int floor = 1; floor <= 3; floor++)
            {
                var recipe = Recipe(floor);
                try
                {
                    for (int seed = 1; seed <= 200; seed++)
                    {
                        var plan = DungeonGraphGenerator.Generate(seed, floor, recipe);
                        if (plan.UsedFallback) fallbackCount++;
                        AssertPlan(plan, recipe, floor);
                    }
                }
                finally
                {
                    Object.DestroyImmediate(recipe);
                }
            }

            Assert.That(fallbackCount, Is.LessThanOrEqualTo(totalPlans * 0.05f));
        }

        private static void AssertPlan(FloorPlan plan, FloorRecipe recipe, int floor)
        {
            Assert.That(plan.Exit, Is.Not.Null);
            Assert.That(plan.Exit.Type, Is.EqualTo(floor == 3 ? RoomType.Boss : RoomType.Portal));
            Assert.That(plan.Exit.OnMainPath, Is.True);
            Assert.That(plan.Rooms.Count, Is.GreaterThanOrEqualTo(5));
            Assert.That(plan.Rooms.Select(r => r.Cell).Distinct().Count(), Is.EqualTo(plan.Rooms.Count));
            Assert.That(plan.Rooms.Count(r => r.Type == RoomType.Spawn), Is.EqualTo(1));
            Assert.That(plan.Rooms.Count(r => r.Type == recipe.lootRoom), Is.EqualTo(1));
            Assert.That(plan.Rooms.Count(r => r.Type == RoomType.Special), Is.EqualTo(1));
            Assert.That(plan.Rooms.Count(r => r.Type == RoomType.Combat && r.OnMainPath),
                Is.EqualTo(recipe.requiredCombat));
            Assert.That(plan.Rooms.Count(r => r.OnMainPath), Is.EqualTo(recipe.requiredCombat + 2));
            Assert.That(plan.Rooms.Count(r => !r.OnMainPath &&
                (r.Type == RoomType.Combat || r.Type == RoomType.Champion)),
                Is.InRange(recipe.optionalCombat.x, recipe.optionalCombat.y));
            Assert.That(plan.Edges.Count, Is.EqualTo(plan.Rooms.Count - 1));
            Assert.That(plan.Edges.Count(e => e.a == plan.Exit.Id || e.b == plan.Exit.Id), Is.EqualTo(1));

            int exitGridNeighbours = plan.Rooms.Count(r => r.Id != plan.Exit.Id &&
                Mathf.Abs(r.Cell.x - plan.Exit.Cell.x) + Mathf.Abs(r.Cell.y - plan.Exit.Cell.y) == 1);
            Assert.That(exitGridNeighbours, Is.EqualTo(1));

            var loot = plan.Rooms.Single(r => r.Type == recipe.lootRoom);
            var special = plan.Rooms.Single(r => r.Type == RoomType.Special);
            Assert.That(loot.OnMainPath, Is.False);
            Assert.That(special.OnMainPath, Is.False);

            for (int i = 0; i < plan.Rooms.Count; i++)
            {
                var room = plan.Rooms[i];
                Assert.That(room.Cell.x, Is.InRange(0, 8));
                Assert.That(room.Cell.y, Is.InRange(0, 8));
                for (int j = i + 1; j < plan.Rooms.Count; j++)
                {
                    var other = plan.Rooms[j];
                    int distance = Mathf.Abs(room.Cell.x - other.Cell.x) + Mathf.Abs(room.Cell.y - other.Cell.y);
                    Assert.That(!(room.Type == RoomType.Champion && other.Type == RoomType.Champion &&
                        distance == 1), Is.True);
                }
            }
        }

        private static string Signature(FloorPlan plan)
        {
            var signature = new StringBuilder();
            foreach (var room in plan.Rooms.OrderBy(r => r.Id))
            {
                signature.Append(room.Id).Append(':').Append(room.Type).Append(':')
                    .Append(room.Cell.x).Append(',').Append(room.Cell.y).Append(':')
                    .Append(room.Depth).Append(':').Append(room.OnMainPath).Append(':')
                    .Append(room.TemplateId).Append(':').Append(room.Rotation).Append(':')
                    .Append(room.Mirror).Append(':');
                for (int i = 0; i < room.Door.Length; i++)
                    signature.Append(room.Door[i] ? '1' : '0');
                signature.Append('|');
            }
            foreach (var edge in plan.Edges.OrderBy(e => e.a).ThenBy(e => e.b))
                signature.Append(edge.a).Append('-').Append(edge.b).Append('|');
            return signature.ToString();
        }
    }
}
