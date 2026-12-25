using System.Collections.Generic;
using System.IO;
using LHAN.Dungeon;
using LHAN.Tracking;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LHAN.Tests
{
    public sealed class RoomTemplateTests
    {
        private const string Root = "Assets/LHAN/ScriptableObjects";
        private const string RoomsRoot = Root + "/Rooms";
        private const string TrackingRoot = Root + "/Tracking";
        private const string VolumePath = "Assets/LHAN/Settings/LHAN_Volume.asset";

        [Test]
        public void RebuildCreatesEveryDocumentedRoomTemplateThatValidates()
        {
            Assert.That(EditorApplication.ExecuteMenuItem("LHAN/Build/Rebuild Data Assets"), Is.True);

            foreach (RoomTemplates.Definition definition in RoomTemplates.All)
            {
                string path = RoomsRoot + "/" + definition.Id + ".asset";
                RoomTemplate template = AssetDatabase.LoadAssetAtPath<RoomTemplate>(path);
                Assert.That(template, Is.Not.Null, "Missing room template " + definition.Id);
                Assert.That(template.id, Is.EqualTo(definition.Id));
                Assert.That(template.size, Is.EqualTo(definition.Size));
                Assert.That(template.rows.Length, Is.EqualTo(definition.Rows.Length), definition.Id);
                List<string> errors = RoomTemplateRules.Validate(template);
                Assert.That(errors, Is.Empty, definition.Id + ": " + string.Join("; ", errors));
            }

            Assert.That(Directory.GetFiles(RoomsRoot, "*.asset").Length, Is.EqualTo(RoomTemplates.All.Length));
        }

        [Test]
        public void FloorRecipesReferenceTheRoomTemplates()
        {
            Assert.That(EditorApplication.ExecuteMenuItem("LHAN/Build/Rebuild Data Assets"), Is.True);

            for (int floor = 1; floor <= 3; floor++)
            {
                FloorRecipe recipe = AssetDatabase.LoadAssetAtPath<FloorRecipe>(Root + "/Floors/floor_" + floor + ".asset");
                Assert.That(recipe, Is.Not.Null);
                Assert.That(recipe.combatTemplates, Is.Not.Null);
                Assert.That(recipe.combatTemplates.Length, Is.EqualTo(8), "floor " + floor + " combat templates");
                Assert.That(recipe.smallTemplates, Is.Not.Null);
                var smallIds = new HashSet<string>();
                foreach (RoomTemplate template in recipe.smallTemplates)
                    if (template != null) smallIds.Add(template.id);
                foreach (string id in RoomTemplates.SmallIds)
                    Assert.That(smallIds.Contains(id), Is.True, "floor " + floor + " missing " + id);
                Assert.That(recipe.specialTemplate, Is.Not.Null);
                Assert.That(recipe.specialTemplate.id, Is.EqualTo("SP7"));
                Assert.That(recipe.bossTemplate, Is.Not.Null);
                Assert.That(recipe.bossTemplate.id, Is.EqualTo("BOSS1"));
            }
        }

        [TestCase(1, "SP1", "CH1", "PO1")]
        [TestCase(2, "SP1", "SH1", "PO1")]
        [TestCase(3, "SP1", "SH1", "BOSS1")]
        public void GeneratedPlansPickTemplatesByRoomType(int floor, string spawnId, string lootId, string exitId)
        {
            Assert.That(EditorApplication.ExecuteMenuItem("LHAN/Build/Rebuild Data Assets"), Is.True);
            FloorRecipe recipe = AssetDatabase.LoadAssetAtPath<FloorRecipe>(Root + "/Floors/floor_" + floor + ".asset");
            Assert.That(recipe, Is.Not.Null);
            var plan = DungeonGraphGenerator.Generate(12345, floor, recipe);

            RoomNode spawn = plan.Rooms.Find(r => r.Type == RoomType.Spawn);
            RoomNode loot = plan.Rooms.Find(r => r.Type == recipe.lootRoom);
            RoomNode special = plan.Rooms.Find(r => r.Type == RoomType.Special);
            Assert.That(spawn.TemplateId, Is.EqualTo(spawnId));
            Assert.That(loot.TemplateId, Is.EqualTo(lootId));
            Assert.That(plan.Exit.TemplateId, Is.EqualTo(exitId));
            Assert.That(special.TemplateId, Is.EqualTo("SP7"));
            foreach (RoomNode room in plan.Rooms)
                if (room.Type == RoomType.Combat || room.Type == RoomType.Champion)
                    Assert.That(room.TemplateId, Does.StartWith("C0"));
        }

        [Test]
        public void BuiltRoomsUseTemplateSpawnPointsAndAnchors()
        {
            Assert.That(EditorApplication.ExecuteMenuItem("LHAN/Build/Rebuild Data Assets"), Is.True);
            FloorRecipe recipe = AssetDatabase.LoadAssetAtPath<FloorRecipe>(Root + "/Floors/floor_1.asset");
            var combatTemplate = AssetDatabase.LoadAssetAtPath<RoomTemplate>(RoomsRoot + "/C01.asset");
            var spawnTemplate = AssetDatabase.LoadAssetAtPath<RoomTemplate>(RoomsRoot + "/SP1.asset");
            Assert.That(combatTemplate, Is.Not.Null);
            Assert.That(spawnTemplate, Is.Not.Null);

            var combat = new RoomNode
            {
                Id = 1, Type = RoomType.Combat, Cell = new Vector2Int(3, 4),
                TemplateId = "C01", Rotation = 90, Mirror = true, Depth = 1, OnMainPath = true
            };
            var spawn = new RoomNode
            {
                Id = 0, Type = RoomType.Spawn, Cell = new Vector2Int(2, 4),
                TemplateId = "SP1", Rotation = 0, Mirror = false, Depth = 0, OnMainPath = true
            };
            combat.Door[(int)Dir.West] = true;
            spawn.Door[(int)Dir.East] = true;
            var plan = new FloorPlan
            {
                Rooms = { spawn, combat },
                Edges = { (spawn.Id, combat.Id) },
                Spawn = spawn,
                Exit = combat
            };

            var host = new GameObject("RoomTemplateBuildTest");
            try
            {
                var builder = host.AddComponent<DungeonBuilder>();
                builder.Build(plan, recipe);

                RoomRuntime spawnRuntime = builder.Rooms[0];
                RoomRuntime combatRuntime = builder.Rooms[1];
                Assert.That(spawnRuntime.PlayerSpawn, Is.Not.EqualTo(Vector3.zero));
                Assert.That(combatRuntime.SpawnPoints.Count, Is.EqualTo(8), "C01 has 8 S tiles.");
                Assert.That(combatRuntime.transform.Find("Pillar"), Is.Not.Null, "C01 props were not placed.");
                Assert.That(combatRuntime.transform.Find("Stone")?.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(0), "floor and walls are one mesh");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void TrackingProfilesExistWithDocumentedSources()
        {
            Assert.That(EditorApplication.ExecuteMenuItem("LHAN/Build/Rebuild Data Assets"), Is.True);
            var expected = new Dictionary<string, (int count, TrackingSourceKind first, TrackingChannels channels, int priority)>
            {
                ["Profile_LiveRig"] = (3, TrackingSourceKind.VisionCamera, TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands, 20),
                ["Profile_VideoSim"] = (2, TrackingSourceKind.VisionVideo, TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands, 20),
                ["Profile_Recording"] = (2, TrackingSourceKind.Recording, TrackingChannels.Crank | TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands, 20),
                ["Profile_KeyboardOnly"] = (1, TrackingSourceKind.KeyboardMouse, TrackingChannels.Crank | TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands, 0)
            };

            foreach (var pair in expected)
            {
                TrackingProfile profile = AssetDatabase.LoadAssetAtPath<TrackingProfile>(TrackingRoot + "/" + pair.Key + ".asset");
                Assert.That(profile, Is.Not.Null, pair.Key);
                Assert.That(profile.ProfileName, Is.EqualTo(pair.Key));
                Assert.That(profile.sources.Length, Is.EqualTo(pair.Value.count), pair.Key);
                Assert.That(profile.sources[0].kind, Is.EqualTo(pair.Value.first), pair.Key);
                Assert.That(profile.sources[0].channels, Is.EqualTo(pair.Value.channels), pair.Key);
                Assert.That(profile.sources[0].priority, Is.EqualTo(pair.Value.priority), pair.Key);
                Assert.That(profile.sources[profile.sources.Length - 1].kind, Is.EqualTo(TrackingSourceKind.KeyboardMouse), pair.Key);
                Assert.That(profile.sources[profile.sources.Length - 1].priority, Is.EqualTo(0), pair.Key);
            }
            TrackingProfile live = AssetDatabase.LoadAssetAtPath<TrackingProfile>(TrackingRoot + "/Profile_LiveRig.asset");
            Assert.That(live.sources[1].kind, Is.EqualTo(TrackingSourceKind.CrankHttp));
            Assert.That(live.sources[1].channels, Is.EqualTo(TrackingChannels.Crank));
        }

        [Test]
        public void VolumeProfileHasDocumentedPostProcessingOverrides()
        {
            Assert.That(EditorApplication.ExecuteMenuItem("LHAN/Build/Rebuild Data Assets"), Is.True);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            Assert.That(profile, Is.Not.Null, "Missing LHAN_Volume profile at " + VolumePath);

            Tonemapping tonemapping = Find<Tonemapping>(profile);
            Assert.That(tonemapping, Is.Not.Null);
            Assert.That(tonemapping.mode.value, Is.EqualTo(TonemappingMode.ACES));

            Bloom bloom = Find<Bloom>(profile);
            Assert.That(bloom, Is.Not.Null);
            Assert.That(bloom.threshold.value, Is.EqualTo(1.0f).Within(0.001f));
            Assert.That(bloom.intensity.value, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(bloom.scatter.value, Is.EqualTo(0.65f).Within(0.001f));

            Vignette vignette = Find<Vignette>(profile);
            Assert.That(vignette, Is.Not.Null);
            Assert.That(vignette.intensity.value, Is.EqualTo(0.32f).Within(0.001f));
            Assert.That(vignette.smoothness.value, Is.EqualTo(0.4f).Within(0.001f));

            ColorAdjustments color = Find<ColorAdjustments>(profile);
            Assert.That(color, Is.Not.Null);
            Assert.That(color.postExposure.value, Is.EqualTo(-0.2f).Within(0.001f));
            Assert.That(color.contrast.value, Is.EqualTo(15f).Within(0.001f));
            Assert.That(color.saturation.value, Is.EqualTo(-15f).Within(0.001f));

            FilmGrain grain = Find<FilmGrain>(profile);
            Assert.That(grain, Is.Not.Null);
            Assert.That(grain.type.value, Is.EqualTo(FilmGrainLookup.Thin1));
            Assert.That(grain.intensity.value, Is.EqualTo(0.15f).Within(0.001f));
        }

        private static T Find<T>(VolumeProfile profile) where T : VolumeComponent
        {
            foreach (VolumeComponent component in profile.components)
                if (component is T match) return match;
            return null;
        }
    }
}
