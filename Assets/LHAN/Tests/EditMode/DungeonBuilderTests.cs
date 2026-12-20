using System;
using System.Diagnostics;
using LHAN.Dungeon;
using NUnit.Framework;
using UnityEngine;

namespace LHAN.Tests
{
    public sealed class DungeonBuilderTests
    {
        private GameObject builderObject;
        private DungeonBuilder builder;

        [SetUp]
        public void SetUp()
        {
            builderObject = new GameObject("DungeonBuilderTests");
            builder = builderObject.AddComponent<DungeonBuilder>();
        }

        [TearDown]
        public void TearDown()
        {
            if (builderObject != null) UnityEngine.Object.DestroyImmediate(builderObject);
        }

        [Test]
        public void ConnectedRoomsBuildMatchingDoorwaysAndTileAlignedCorridor()
        {
            FloorPlan plan = TwoRoomPlan();
            builder.Build(plan, null);

            Assert.That(builder.Rooms.Count, Is.EqualTo(2));
            Assert.That(builder.Corridors.Count, Is.EqualTo(1));
            Assert.That(builder.Rooms[0].Doors.Count, Is.EqualTo(1));
            Assert.That(builder.Rooms[1].Doors.Count, Is.EqualTo(1));
            Assert.That(builder.Rooms[0].GetComponent<BoxCollider>().size.x, Is.EqualTo(20f).Within(0.001f));
            Assert.That(builder.Rooms[1].GetComponent<BoxCollider>().size.x, Is.EqualTo(28f).Within(0.001f));

            Vector3 eastDoor = builder.Rooms[0].Doors[0].transform.position;
            Vector3 westDoor = builder.Rooms[1].Doors[0].transform.position;
            Assert.That(eastDoor.x, Is.EqualTo(10.15f).Within(0.001f));
            Assert.That(westDoor.x, Is.EqualTo(25.85f).Within(0.001f));
            Assert.That(eastDoor.z, Is.EqualTo(westDoor.z).Within(0.001f));

            CorridorRuntime corridor = builder.Corridors[0];
            Assert.That(corridor.RoomAId, Is.EqualTo(10));
            Assert.That(corridor.RoomBId, Is.EqualTo(23));
            Assert.That(corridor.FloorTileCount, Is.EqualTo(4));
            Assert.That(corridor.Bounds.center.x, Is.EqualTo(18f).Within(0.001f));
            Assert.That(corridor.Bounds.size.x, Is.EqualTo(16f).Within(0.001f));
            Assert.That(corridor.Bounds.size.z, Is.EqualTo(DungeonBuilder.TileSize).Within(0.001f));
        }

        [Test]
        public void DoorStateControlsRendererAndPassability()
        {
            builder.Build(TwoRoomPlan(), null);
            DoorController door = builder.Rooms[0].Doors[0];
            var collider = door.GetComponent<Collider>();
            var renderer = door.GetComponent<Renderer>();

            Assert.That(door.State, Is.EqualTo(DoorState.Open));
            Assert.That(door.IsPassable, Is.True);
            Assert.That(collider.enabled, Is.False);
            Assert.That(renderer.enabled, Is.False);

            door.SetState(DoorState.WaveLocked);
            Assert.That(door.IsPassable, Is.False);
            Assert.That(collider.enabled, Is.True);
            Assert.That(renderer.enabled, Is.True);

            door.SetState(DoorState.Open);
            Assert.That(door.IsPassable, Is.True);
            Assert.That(collider.enabled, Is.False);
            Assert.That(renderer.enabled, Is.False);
        }

        [Test]
        public void RoomLookupAndClearTrackBuiltFloorLifetime()
        {
            FloorPlan plan = TwoRoomPlan();
            builder.Build(plan, null);

            Assert.That(builder.RoomAt(new Vector3(0f, 0f, 0f)), Is.SameAs(builder.Rooms[0]));
            Assert.That(builder.RoomAt(new Vector3(40f, 0f, 0f)), Is.SameAs(builder.Rooms[1]));
            Assert.That(builder.RoomAt(new Vector3(18f, 0f, 0f)), Is.Null);
            Assert.That(builder.RoomAt(new Vector3(100f, 0f, 100f)), Is.Null);
            Assert.That(GameObject.Find("DungeonRoot"), Is.Not.Null);

            builder.Clear();

            Assert.That(builder.Plan, Is.Null);
            Assert.That(builder.Rooms.Count, Is.Zero);
            Assert.That(builder.Corridors.Count, Is.Zero);
            Assert.That(GameObject.Find("DungeonRoot"), Is.Null);
            Assert.That(builder.RoomAt(Vector3.zero), Is.Null);
        }

        [Test]
        public void NineRoomSynchronousBuildMeetsTarget()
        {
            FloorPlan plan = NineRoomPlan();
            builder.Build(plan, null);
            builder.Clear();

            var stopwatch = Stopwatch.StartNew();
            builder.Build(plan, null);
            stopwatch.Stop();

            Assert.That(builder.Rooms.Count, Is.EqualTo(9));
            Assert.That(builder.Corridors.Count, Is.EqualTo(8));
            Assert.That(stopwatch.Elapsed.TotalMilliseconds, Is.LessThan(150d),
                "The synchronous 9-room build exceeded the 150 ms target.");
        }

        private static FloorPlan TwoRoomPlan()
        {
            var a = new RoomNode { Id = 10, Type = RoomType.Spawn, Cell = new Vector2Int(4, 4) };
            var b = new RoomNode { Id = 23, Type = RoomType.Combat, Cell = new Vector2Int(5, 4) };
            a.Door[(int)Dir.East] = true;
            b.Door[(int)Dir.West] = true;
            return new FloorPlan
            {
                Rooms = { a, b },
                Edges = { (a.Id, b.Id) },
                Spawn = a,
                Exit = b
            };
        }

        private static FloorPlan NineRoomPlan()
        {
            var plan = new FloorPlan();
            for (int i = 0; i < 9; i++)
            {
                RoomType type = i == 0 ? RoomType.Spawn
                    : i == 8 ? RoomType.Boss
                    : RoomType.Combat;
                var room = new RoomNode { Id = i, Type = type, Cell = new Vector2Int(i, 4) };
                if (i > 0)
                {
                    room.Door[(int)Dir.West] = true;
                    plan.Rooms[i - 1].Door[(int)Dir.East] = true;
                    plan.Edges.Add((i - 1, i));
                }

                plan.Rooms.Add(room);
            }

            plan.Spawn = plan.Rooms[0];
            plan.Exit = plan.Rooms[8];
            return plan;
        }
    }
}
