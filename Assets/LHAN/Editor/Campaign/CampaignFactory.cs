using System.Linq;
using LHAN.Campaign;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LHAN.EditorTools
{
    /// <summary>The four battles as data: words, soldiers, waves and commanders (docs/CAMPAIGN_MODE.md §4 to §8, §10).</summary>
    public static class CampaignFactory
    {
        private const string Data = "Assets/LHAN/ScriptableObjects/Campaign", Prefabs = "Assets/LHAN/Prefabs/Campaign";
        private const string CampaignPath = "Assets/LHAN/Resources/" + CampaignDef.ResourcePath + ".asset";
        public static readonly SceneId[] Order = { SceneId.War_NhuNguyet, SceneId.War_BachDang, SceneId.War_ChiLang, SceneId.War_ThangLong };
        public static string WarPath(SceneId id) => Data + "/" + id + ".asset";

        [MenuItem("LHAN/Campaign/Play Nhu Nguyet")] private static void Play1() => Play(SceneId.War_NhuNguyet);
        [MenuItem("LHAN/Campaign/Play Bach Dang")] private static void Play2() => Play(SceneId.War_BachDang);
        [MenuItem("LHAN/Campaign/Play Chi Lang")] private static void Play3() => Play(SceneId.War_ChiLang);
        [MenuItem("LHAN/Campaign/Play Thang Long")] private static void Play4() => Play(SceneId.War_ThangLong);

        private static void Play(SceneId id)
        {
            if (Application.isPlaying) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(WarKit.ScenePath(id));
            EditorApplication.isPlaying = true;
        }

        [MenuItem("LHAN/Campaign/Create Battle Data and Missing Scenes", false, 100)]
        public static void Create()
        {
            if (!SceneBuilder.Prepare()) return;
            SceneBuilder.EnsureFolder(Data);
            SceneBuilder.EnsureFolder(Prefabs);
            SceneBuilder.EnsureFolder(WarKit.Art);
            // Data that exists may have been tuned by hand, so it is kept.
            NhuNguyet(); BachDang(); ChiLang(); ThangLong();
            if (AssetDatabase.LoadAssetAtPath<CampaignDef>(CampaignPath) == null) AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<CampaignDef>(), CampaignPath);
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignDef>(CampaignPath);
            campaign.wars = Order.Select(id => AssetDatabase.LoadAssetAtPath<WarDef>(WarPath(id))).ToArray();
            EditorUtility.SetDirty(campaign);
            AssetDatabase.SaveAssets();
            NhuNguyetScene.Create(); BachDangScene.Create(); ChiLangScene.Create(); ThangLongScene.Create();
            AssetDatabase.SaveAssets();
        }

        // F foot, S shield, R raider, A archer, P powder, H heavy (§8.1).
        private static WarWave Wave(string line, string who) => new WarWave
        {
            line = line,
            enemies = who.Select(c => WaveDirector.FindEnemyDef(c == 'F' ? "e_bonelet" : c == 'S' ? "e_rattle_guard" : c == 'R' ? "e_sneak_bones" : c == 'A' ? "e_bone_archer" : c == 'P' ? "e_barrel_mimic" : "e_bone_brute")).ToArray()
        };

        private static WarDef New(SceneId id, string army, string iron, string trim)
        {
            if (AssetDatabase.LoadAssetAtPath<WarDef>(WarPath(id)) != null) return null;
            var war = ScriptableObject.CreateInstance<WarDef>();
            war.scene = id;
            war.armyHat = Hat(army, iron, trim);
            return war;
        }

        private static GameObject Hat(string army, string iron, string trim)
        {
            var hat = WarKit.Shape(null, "Hat" + army, WarKit.Keep("Hat" + army, () => LowPoly.Hat(army)), Vector3.zero, Vector3.zero, Vector3.one,
                WarKit.Paint("Hat" + army, iron, 0.35f, army == "Mac" ? 0f : 0.25f), WarKit.Paint("Hat" + army + "Trim", trim, 0.1f));
            var prefab = PrefabUtility.SaveAsPrefabAsset(hat, Prefabs + "/Hat" + army + ".prefab");
            Object.DestroyImmediate(hat);
            return prefab;
        }

        private static BossDef Boss(string id, string name, string quip, WarBossStyle style, string model, string weapon, bool twoHanded, int hp, float speed, float scale, Color coat, GameObject helmet)
        {
            string path = Data + "/" + id + ".asset";
            var def = AssetDatabase.LoadAssetAtPath<BossDef>(path);
            if (def != null) return def;
            def = ScriptableObject.CreateInstance<BossDef>();
            def.campaignOnly = true;
            def.id = id; def.nameLine = name; def.quipLine = quip; def.modelKey = model; def.rightHandProp = weapon; def.twoHanded = twoHanded;
            def.hp = hp; def.speed = speed; def.modelScale = scale; def.musicKey = "Music_Boss_Rattlebones";
            def.immuneToKnockback = def.immuneToFreeze = true;
            def.phaseThresholds = new[] { 0.6f, 0.25f };

            var root = new GameObject(id);
            root.transform.localScale = Vector3.one * scale;
            var health = root.AddComponent<Health>();
            var statuses = root.AddComponent<StatusEffects>();
            var brain = root.AddComponent<WarBossBrain>();
            brain.style = style; brain.coat = coat; brain.helmet = helmet;
            var fighter = root.AddComponent<FighterAnimator>();
            fighter.TwoHanded = twoHanded;
            var body = CharacterFactory.Create(model, root.transform, HumanAnimatorFactory.FighterPath);
            if (body == null) Debug.LogError("[LHAN] No model " + model);
            else
            {
                SceneBuilder.SetSerialized(fighter, "animator", body.GetComponent<Animator>());
                CharacterFactory.Hold(weapon, body.transform, true, root.transform);
            }
            LhanLayers.SetRecursive(root, LhanLayers.Enemy);
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.height = 1.8f; capsule.radius = 0.4f; capsule.center = new Vector3(0f, 0.9f, 0f);
            var aim = new GameObject("AimPoint").transform;
            aim.SetParent(root.transform, false);
            aim.localPosition = new Vector3(0f, 1.2f, 0f);
            SceneBuilder.SetSerialized(brain, "aimPoint", aim);
            SceneBuilder.SetSerialized(brain, "health", health);
            SceneBuilder.SetSerialized(brain, "statuses", statuses);
            def.prefab = PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/" + id + ".prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.CreateAsset(def, path);
            return def;
        }

        private static void NhuNguyet()
        {
            var w = New(SceneId.War_NhuNguyet, "Song", "#6D6A66", "#7A1F1A");
            if (w == null) return;
            w.title = "Nhu Nguyet, 1077"; w.sides = "Ly against Song";
            w.place = new Vector2(105.98f, 21.24f);
            w.briefing = "The Song army stands north of the river. Our earth wall is the last line before the capital. Hold the gap, burn their bridge, then cross the river by night.";
            w.soldierName = "a Ly Guard"; w.skinId = "v_ly"; w.meleeId = "w_spear"; w.rangedId = "w_crossbow";
            w.armyColor = WarKit.Hex("#8E2A24");
            w.enemyHealth = 1f;
            w.startLine = "Listen. They are coming.";
            w.areas = new[]
            {
                new WarArea { name = "The rampart gap", waves = new[] { Wave("Hold the gap!", "FFFF"), Wave("Shields! Get around them.", "FFSS") }, rideLines = new[] { "They are building a bridge.", "To the river!" } },
                new WarArea { name = "The river bank", waves = new[] { Wave("Hold the bank!", "FFFFA"), Wave("They have no way back.", "SSFFAA") }, momentAfterWave = 0, momentLine = "Burn the bridge!",
                    rideLines = new[] { "Nam quoc son ha Nam de cu", "\"The southern land is ruled by the southern king.\"", "Cross the river. Quietly." } },
                new WarArea { name = "The Song camp", waves = new[] { Wave("Into their camp!", "FFSA"), Wave("Watch the circles!", "HFFAA") }, strikesFromWave = 0, rideLines = new[] { "Their commander has woken." } }
            };
            w.boss = Boss("c_song_officer", "Song Vanguard Commander", "\"You should have stayed behind your wall.\"", WarBossStyle.SongOfficer, "b_rattlebones", "w_halberd", true, 260, 2.3f, 1.12f, WarKit.Hex("#7C1D1A"), w.armyHat);
            w.victoryTitle = "The river held."; w.victoryLine = "At dawn, a messenger brings an offer of peace.";
            w.defeatTitle = "The line is broken."; w.defeatLine = "Stand up. The wall still needs you.";
            w.happened = "In early 1077 the Ly army stopped a Song army at the Nhu Nguyet river. It used earth ramparts, burned floating bridges and attacked across the river by night. The war ended with a peace agreement.";
            w.invented = "The enemy officer, the boat ride and the exact places. The poem is linked to this war by tradition; the English line is our own.";
            AssetDatabase.CreateAsset(w, WarPath(w.scene));
        }

        private static void BachDang()
        {
            var w = New(SceneId.War_BachDang, "Yuan", "#565C66", "#33425C");
            if (w == null) return;
            w.title = "Bach Dang, 1288"; w.sides = "Tran against Yuan";
            w.place = new Vector2(106.72f, 20.93f);
            w.briefing = "The Yuan fleet is sailing home. We have filled the riverbed with iron-tipped stakes. Lead them in, and hold them until the tide falls.";
            w.soldierName = "a Tran Vanguard"; w.skinId = "v_tran"; w.meleeId = "w_dao"; w.rangedId = "w_longbow";
            w.armyColor = WarKit.Hex("#5F7596");
            w.enemyHealth = 1f;
            w.startLine = "Wait for the tide.";
            w.areas = new[]
            {
                new WarArea { name = "The mangrove landing", waves = new[] { Wave("Clear the landing.", "FFFF"), Wave("", "FFFAA") }, rideLines = new[] { "There is their fleet.", "Under this water stand our stakes." } },
                new WarArea { name = "The stake field", waves = new[] { Wave("Keep them here!", "FFFFA"), Wave("Hold on. The tide is turning.", "SSAA"), Wave("", "HFFFFA") }, momentAfterWave = 1, momentLine = "The tide is going out!",
                    rideLines = new[] { "The river is empty.", "Their ships are stuck. Attack!" } },
                new WarArea { name = "The stranded fleet", waves = new[] { Wave("", "FFFRRA"), Wave("Arrows! Leave the circles.", "SSRRA") }, strikesFromWave = 1, rideLines = new[] { "The flagship. Their commander is aboard." } }
            };
            w.boss = Boss("c_omar", "Omar, Commander of the Yuan Fleet", "\"A river is only water.\"", WarBossStyle.Omar, "b_rattlebones", "w_dao", false, 280, 2.5f, 1.15f, WarKit.Hex("#40557A"), w.armyHat);
            w.victoryTitle = "The river has won."; w.victoryLine = "Omar is taken prisoner. The fleet is stuck fast.";
            w.defeatTitle = "The fleet got through."; w.defeatLine = "Hold them until the water falls.";
            w.happened = "On 9 April 1288, Tran Hung Dao's forces trapped a Yuan fleet on the Bach Dang river. Iron-tipped stakes held the ships as the tide fell. Its commander Omar was captured.";
            w.invented = "The duel on the flagship, the people you fought and the exact places.";
            AssetDatabase.CreateAsset(w, WarPath(w.scene));
        }

        private static void ChiLang()
        {
            var w = New(SceneId.War_ChiLang, "Ming", "#8A7A4A", "#B0261E");
            if (w == null) return;
            w.title = "Chi Lang, 1427"; w.sides = "Lam Son against Ming";
            w.place = new Vector2(106.56f, 21.62f);
            w.briefing = "A Ming army is marching south to save its garrisons. You are the bait. Let them see you, run into the pass, and the mountains will do the rest.";
            w.soldierName = "a Lam Son Fighter"; w.skinId = "v_nguyen"; w.meleeId = "w_truong_dao"; w.rangedId = "w_longbow";
            w.armyColor = WarKit.Hex("#A3352B");
            w.enemyHealth = 1.15f;
            w.startLine = "Let them see you. Then run.";
            w.areas = new[]
            {
                new WarArea { name = "The gate of the pass", waves = new[] { Wave("Make them angry.", "FFFF"), Wave("A little longer.", "FFSA") }, rideLines = new[] { "Fall back!", "They are following. Good." } },
                new WarArea { name = "The marsh", waves = new[] { Wave("Stay on firm ground.", "FFFFA"), Wave("Rocks! Keep them in the mud.", "HSFFA"), Wave("", "HFFPA") }, momentAfterWave = 0, momentLine = "Now! Raise the flags!", strikesFromWave = 1,
                    rideLines = new[] { "Their supply carts block the road." } },
                new WarArea { name = "The blocked road", waves = new[] { Wave("The rear guard wants out.", "FFSSA"), Wave("Powder carriers! Keep away.", "PPFFSA") }, rideLines = new[] { "Their general is ahead, below the hill." } }
            };
            w.boss = Boss("c_lieu_thang", "Lieu Thang, Ming General", "\"Peasants in the mud.\"", WarBossStyle.LieuThang, "b_rattlebones", "p_bossword", true, 300, 2.8f, 1.18f, WarKit.Hex("#9A2A20"), w.armyHat);
            w.victoryTitle = "The pass is closed."; w.victoryLine = "The valley is quiet. The road home is open.";
            w.defeatTitle = "They passed through."; w.defeatLine = "The flags are still hidden. Try again.";
            w.happened = "In 1427, Lam Son forces led a Ming relief army into Chi Lang with a pretended retreat. Its cavalry stuck in marshy ground, and its general Lieu Thang (Liu Sheng) was killed.";
            w.invented = "The falling rocks, the duel and the exact places. The Ming riders are shown already on foot.";
            AssetDatabase.CreateAsset(w, WarPath(w.scene));
        }

        private static void ThangLong()
        {
            var w = New(SceneId.War_ThangLong, "Mac", "#2F4A34", "#20352A");
            if (w == null) return;
            w.title = "Thang Long, 1592"; w.sides = "Le and Trinh against Mac";
            w.place = new Vector2(105.84f, 21.02f);
            w.briefing = "Two courts, one country. After decades of civil war, the Le and Trinh army stands before the capital. Break the wall and reach the palace gate.";
            w.soldierName = "a Le Revival Soldier"; w.skinId = "v_letrunghung"; w.meleeId = "w_dao"; w.rangedId = "w_crossbow";
            w.armyColor = WarKit.Hex("#3D6B49");
            w.enemyHealth = 1.25f;
            w.startLine = "Tonight we go in.";
            w.areas = new[]
            {
                new WarArea { name = "The outer wall", waves = new[] { Wave("Clear the barricade.", "FFFA"), Wave("", "FFSRA") }, momentAfterWave = 1, momentLine = "Cannon! Fire!", rideLines = new[] { "Through the gap!", "The street is burning." } },
                new WarArea { name = "The burning street", waves = new[] { Wave("The middle of the street is safe.", "FFRA"), Wave("Keep moving. The fire is spreading.", "SSFRA"), Wave("", "PPFFAA") }, momentAfterWave = 0, momentLine = "The roofs are catching fire!",
                    rideLines = new[] { "The market is empty. The people have fled." } },
                new WarArea { name = "The market square", waves = new[] { Wave("The palace guard!", "SSRA"), Wave("", "HSRAA") }, strikesFromWave = 1, rideLines = new[] { "One man stands at the palace gate." } }
            };
            w.boss = Boss("c_mac_commander", "Commander of the Mac Gate", "\"We were neighbours once.\"", WarBossStyle.MacCommander, "v_trinh", "w_truong_dao", true, 300, 2.6f, 1.04f, WarKit.Hex("#2E5A3C"), w.armyHat);
            w.victoryTitle = "The gate is open."; w.victoryLine = "The war between brothers is over. For now.";
            w.defeatTitle = "The gate still stands."; w.defeatLine = "The night is not over.";
            w.happened = "In 1592, Trinh Tung's army took Thang Long from the Mac in the name of the Le kings. It was a civil war: Vietnamese fought Vietnamese.";
            w.invented = "The falling wall, the burning street, the duel and the exact places.";
            AssetDatabase.CreateAsset(w, WarPath(w.scene));
        }
    }
}
