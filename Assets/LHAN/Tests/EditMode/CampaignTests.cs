using System.Collections.Generic;
using System.Linq;
using LHAN.Campaign;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon;
using LHAN.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LHAN.Tests
{
    public sealed class CampaignTests
    {
        private static readonly SceneId[] Order = { SceneId.War_NhuNguyet, SceneId.War_BachDang, SceneId.War_ChiLang, SceneId.War_ThangLong };
        private static string PathOf(SceneId id) => "Assets/LHAN/Scenes/Campaign/" + id + ".unity";
        private static WarDef War(SceneId id) => CampaignDef.Load().Find(id);

        // ---- Data

        [Test]
        public void CampaignHasTheFourBattlesInOrder()
            => CollectionAssert.AreEqual(Order, CampaignDef.Load().wars.Select(w => w.scene));

        [Test]
        public void BattleDataIsComplete([ValueSource(nameof(Order))] SceneId id)
        {
            var war = War(id);
            foreach (var text in new[] { war.title, war.sides, war.briefing, war.soldierName, war.startLine, war.victoryTitle, war.victoryLine, war.defeatTitle, war.defeatLine, war.happened, war.invented })
                Assert.That(text, Is.Not.Null.And.Not.Empty);
            Assert.That(war.areas.Length, Is.EqualTo(3));
            foreach (var area in war.areas)
            {
                Assert.That(area.waves.Length, Is.InRange(2, 3), area.name);
                Assert.That(area.momentAfterWave, Is.LessThan(area.waves.Length));
                foreach (var wave in area.waves)
                {
                    Assert.That(wave.enemies, Has.None.Null, area.name);
                    Assert.That(wave.enemies.Length, Is.InRange(2, 12), area.name);
                    Assert.That(wave.enemies.Any(e => e.id == "e_hex_skull"), Is.False, "no magic enemy in the campaign");
                }
            }
            var loadout = new Loadout(DataCatalog.FindAll<SkinDef>(), DataCatalog.FindAll<WeaponDef>());
            Assert.That(loadout.Equip(war.skinId, war.meleeId, war.rangedId), Is.True);
            Assert.That(loadout.Skin.modelPrefab, Is.Not.Null);
        }

        [Test]
        public void CommandersBelongToTheCampaignOnly([ValueSource(nameof(Order))] SceneId id)
        {
            var boss = War(id).boss;
            Assert.That(boss.campaignOnly, Is.True);
            Assert.That(boss.prefab.GetComponent<WarBossBrain>(), Is.Not.Null);
            Assert.That(boss.prefab.GetComponentInChildren<Animator>(), Is.Not.Null);
            Assert.That(boss.hp, Is.InRange(200, 350));
        }

        [Test]
        public void BattleTextIsPlainEnglishLetters([ValueSource(nameof(Order))] SceneId id)
        {
            var war = War(id);
            var all = new List<string> { war.title, war.sides, war.briefing, war.happened, war.invented, war.boss.nameLine };
            foreach (var area in war.areas) { all.AddRange(area.rideLines); all.Add(area.momentLine); all.AddRange(area.waves.Select(w => w.line)); }
            foreach (var text in all.Where(t => t != null)) Assert.That(text.All(c => c < 128), Is.True, text);
        }

        // ---- Scenes

        [Test]
        public void SceneHasTheWholeRoute([ValueSource(nameof(Order))] SceneId id)
        {
            Assert.That(EditorBuildSettings.scenes.Any(s => s.path == PathOf(id) && s.enabled), Is.True);
            var scene = EditorSceneManager.OpenScene(PathOf(id), OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                Assert.That(roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)), Is.Zero);
                var war = roots.SelectMany(g => g.GetComponentsInChildren<WarDirector>(true)).Single();
                Assert.That(war.def, Is.SameAs(War(id)));
                Assert.That(war.zones.Length, Is.EqualTo(4));
                Assert.That(war.moods.Length, Is.EqualTo(5));
                float x = war.playerStart.position.x;
                for (int i = 0; i < 4; i++)
                {
                    var zone = war.zones[i];
                    Assert.That(zone.transform.position.x - zone.size.x * 0.5f, Is.GreaterThan(x), "areas follow one another");
                    x = zone.transform.position.x + zone.size.x * 0.5f;
                    Assert.That(Mathf.Max(zone.size.x, zone.size.y), Is.LessThanOrEqualTo(36f));
                    Assert.That(zone.entry, Is.Not.Null, zone.name);
                    if (i < 3)
                    {
                        Assert.That(zone.exit, Is.Not.Null, zone.name);
                        Assert.That(zone.banner.transform.position.x, Is.InRange(x, war.zones[i + 1].transform.position.x));
                        Assert.That(zone.enemyEntries.Length, Is.GreaterThanOrEqualTo(4));
                        if (war.def.areas[i].momentAfterWave >= 0) Assert.That(zone.moment, Is.Not.Null, zone.name);
                        if (war.def.areas[i].strikesFromWave >= 0) Assert.That(zone.strikes, Is.Not.Null, zone.name);
                    }
                    // Enemies must not start inside a wall, a cover or a danger.
                    foreach (var entry in zone.enemyEntries)
                    {
                        Vector3 at = entry.position - zone.transform.position;
                        Assert.That(Mathf.Abs(at.x) < zone.size.x * 0.5f - 0.5f && Mathf.Abs(at.z) < zone.size.y * 0.5f - 0.5f, Is.True, zone.name + " entry " + at);
                    }
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>The camera used to be found by the mood lighting only, so in daylight every big moment stopped the battle for good.</summary>
        [Test]
        public void BigMomentsTurnTheCameraWithoutMoodLighting([ValueSource(nameof(Order))] SceneId id)
        {
            EditorSceneManager.OpenScene(PathOf(id));
            var director = Object.FindFirstObjectByType<WarDirector>(FindObjectsInactive.Include);
            director.transform.parent.gameObject.SetActive(true); // Content is saved inactive
            const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(WarDirector).GetField("waves", Hidden).SetValue(director, director.GetComponent<WaveDirector>());
            var rig = Object.FindFirstObjectByType<LHAN.Player.ThirdPersonCameraRig>();
            var glanceAt = rig.GetType().GetField("glanceAt", Hidden);
            int looked = 0;
            foreach (var zone in director.zones.Where(z => z.moment != null && z.moment.lookAt != null))
            {
                var steps = (System.Collections.IEnumerator)typeof(WarDirector).GetMethod("Moment", Hidden).Invoke(director, new object[] { zone.moment, "" });
                Assert.DoesNotThrow(() => steps.MoveNext(), zone.name);
                Assert.That((Vector3)glanceAt.GetValue(rig), Is.EqualTo(zone.moment.lookAt.position), zone.name);
                looked++;
            }
            Assert.That(looked, Is.GreaterThan(0));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); // leave no half-played battle open for the next test
        }

        [Test]
        public void TheLaneIsNeverDangerousOrBlocked([ValueSource(nameof(Order))] SceneId id)
        {
            var scene = EditorSceneManager.OpenScene(PathOf(id), OpenSceneMode.Additive);
            try
            {
                var content = scene.GetRootGameObjects().Single(g => g.TryGetComponent(out SceneContext _) == false && g.GetComponentInChildren<WarDirector>(true) != null);
                content.SetActive(true);
                Physics.SyncTransforms();
                var war = content.GetComponentInChildren<WarDirector>();
                float end = war.zones[2].transform.position.x + war.zones[2].size.x * 0.5f;
                foreach (var field in content.GetComponentsInChildren<HazardField>())
                    for (float x = 0f; x < end; x += 1f)
                        foreach (float z in new[] { -3.4f, 0f, 3.4f })
                            Assert.That(field.Touching(new Vector3(x, 0f, z)), Is.False, $"{field.kind} at {x},{z}");
                foreach (var gate in content.GetComponentsInChildren<Collider>().Where(c => c.GetComponent<WarGate>() != null)) gate.enabled = false;
                Physics.SyncTransforms();
                int mask = (1 << LhanLayers.Wall) | (1 << LhanLayers.Cover);
                for (float x = 0f; x < war.zones[3].transform.position.x - 4f; x += 0.5f)
                {
                    foreach (var hit in Physics.OverlapSphere(new Vector3(x, 1f, 0f), 0.6f, mask, QueryTriggerInteraction.Ignore))
                        Assert.That(hit.gameObject.scene, Is.Not.EqualTo(scene), "blocked at x " + x + " by " + hit.name);
                    Assert.That(Physics.Raycast(new Vector3(x, 1f, 0f), Vector3.down, 1.3f, 1 << LhanLayers.Ground), Is.True, "no floor at x " + x);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        // ---- Rules

        [Test]
        public void StakeFieldLayoutMatchesTheDesign()
        {
            Assert.That(StakeFieldLayout.Rows.All(r => r.Length == StakeFieldLayout.Columns), Is.True);
            Assert.That(StakeFieldLayout.Find('K').Count, Is.EqualTo(16));
            Assert.That(StakeFieldLayout.Find('S').Count, Is.EqualTo(8));
            foreach (int row in new[] { 3, 4 }) Assert.That(StakeFieldLayout.Rows[row].All(c => c == '.' || c == '>'), Is.True);
            foreach (var entry in StakeFieldLayout.Find('S')) Assert.That(StakeFieldLayout.OnStakes(entry), Is.False);
        }

        [Test]
        public void TideOnlyFallsAndStakesWaitForIt()
        {
            Assert.That(TideController.LevelAfter(0f), Is.EqualTo(TideController.HighLevel).Within(0.001f));
            Assert.That(TideController.LevelAfter(4f), Is.EqualTo(TideController.LowLevel).Within(0.001f));
            for (float t = 0f; t < 10f; t += 0.1f) Assert.That(TideController.LevelAfter(t + 0.1f), Is.LessThanOrEqualTo(TideController.LevelAfter(t)));
            Assert.That(TideController.StakesLiveAfter(3.99f), Is.False);
            Assert.That(TideController.StakesLiveAfter(4f), Is.True);
        }

        [Test]
        public void SteppingOutAndInDoesNotHurtFaster()
        {
            var clock = new ContactClock();
            Assert.That(clock.Due(1, 0f, 1f), Is.True);
            Assert.That(clock.Due(1, 0.5f, 1f), Is.False);
            Assert.That(clock.Due(2, 0.5f, 1f), Is.True, "Each body has its own clock.");
            Assert.That(clock.Due(1, 1f, 1f), Is.True);
        }

        [Test]
        public void WinningOpensTheNextBattleAndKeepsTheBestTime()
        {
            var campaign = CampaignDef.Load();
            var save = new CampaignSave();
            Assert.That(Enumerable.Range(0, 4).Select(i => save.Open(campaign, i)), Is.EqualTo(new[] { true, false, false, false }));
            save.AddWin(Order[0], 500f);
            save.AddWin(Order[0], 620f);
            Assert.That(Enumerable.Range(0, 4).Select(i => save.Open(campaign, i)), Is.EqualTo(new[] { true, true, false, false }));
            save = JsonUtility.FromJson<CampaignSave>(JsonUtility.ToJson(save));
            Assert.That(save.Of(Order[0]).best, Is.EqualTo(500f));
            Assert.That(save.Of(Order[0]).wins, Is.EqualTo(2));
        }

        [Test]
        public void MapOutlineIsFilledCompletely()
        {
            var shape = new[] { new Vector2(0, 0), new Vector2(4, 0), new Vector2(4, 4), new Vector2(2, 1), new Vector2(0, 4) };
            var order = MapShape.Triangles(shape);
            float area = 0f;
            for (int i = 0; i < order.Count; i += 3)
            {
                Vector2 a = shape[order[i]], b = shape[order[i + 1]], c = shape[order[i + 2]];
                area += Mathf.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) * 0.5f;
            }
            Assert.That(area, Is.EqualTo(10f).Within(0.001f));
        }
    }
}
