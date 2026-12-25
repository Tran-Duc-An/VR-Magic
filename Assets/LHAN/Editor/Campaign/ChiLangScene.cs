using System.Collections.Generic;
using LHAN.Campaign;
using LHAN.Combat;
using LHAN.Core;
using UnityEditor;
using UnityEngine;
using static LHAN.EditorTools.WarKit;

namespace LHAN.EditorTools
{
    /// <summary>Hidden camp, gate of the pass, marsh with the ambush, blocked road, foot of the hill (docs/CAMPAIGN_MODE.md §6).</summary>
    internal static class ChiLangScene
    {
        [MenuItem("LHAN/Campaign/Create Scene/Chi Lang")]
        public static void Create() => Build(SceneId.War_ChiLang, 1427, new[]
        {
            Mood("#B4BDB6", 0.0095f, "#F2F0DC", 0.95f, 48f, 215f, "#98A29E", "#7C867C", "#3C4236"),
            Mood("#B4BDB6", 0.0085f, "#F2F0DC", 1.05f, 50f, 215f, "#98A29E", "#7C867C", "#3C4236"),
            Mood("#A2ACA4", 0.0105f, "#E8EAD8", 0.95f, 48f, 210f, "#8E9894", "#737D72", "#363C30"),
            Mood("#AAB4AA", 0.0085f, "#F4EFD4", 1.05f, 44f, 205f, "#949E98", "#7A8478", "#3A4034"),
            Mood("#8C9A98", 0.0090f, "#E4E6DC", 0.9f, 40f, 200f, "#808C8C", "#6A746E", "#343A32")
        }, Fill);

        private static void Fill(Transform root, WarDirector war)
        {
            var grass = Paint("ValleyGrass", "#4C6238", 0.12f);
            var road = Paint("ValleyRoad", "#8B7A5A", 0.12f);
            var mud = Paint("BlackMud", "#33281B", 0.14f);
            var cliff = Paint("Cliff", "#6C7069", 0.05f);
            var red = Paint("LamSonRed", "#C0281C");
            var cloth = Paint("LamSonCloth", "#5A3A22");
            var ming = Paint("MingCloth", "#9A2A20");
            var bank = Paint("ValleyBank", "#45582F", 0.1f);

            var land = Group(root, "Land");
            Ground(land, "Valley", -140f, 440f, -120f, 120f, grass);
            Ground(land, "Road", -12f, 300f, -3.9f, 3.9f, road, 0.03f, false, 0.04f);

            Wall(root, "Start", new Vector3(-10.5f, 0f, 0f), new Vector3(1f, 0f, 10f));
            Path(root, -10f, 50f);
            var one = Area(root, "Area1_GateOfThePass", 64f, 28f, 24f);
            Path(root, 78f, 118f);
            // Enemies come in at the west side, behind the player, and from both edges: they are following.
            var two = Area(root, "Area2_Marsh", 136f, 36f, 32f, true, new[]
            {
                new Vector3(14f, 0f, 12f), new Vector3(14f, 0f, -12f), new Vector3(2f, 0f, 13f), new Vector3(2f, 0f, -13f), new Vector3(-11f, 0f, 13f), new Vector3(-11f, 0f, -13f)
            });
            Path(root, 154f, 194f);
            var three = Area(root, "Area3_BlockedRoad", 212f, 36f, 24f);
            Path(root, 230f, 270f);
            var last = Area(root, "Boss_FootOfTheHill", 285f, 30f, 22f, false);
            war.zones = new[] { one, two, three, last };

            // Start: men behind rocks.
            var camp = Group(root, "HiddenCamp");
            foreach (var p in new[] { new Vector3(-3f, 0f, 7.6f), new Vector3(6f, 0f, -7.8f), new Vector3(15f, 0f, 8f), new Vector3(24f, 0f, -7.6f), new Vector3(34f, 0f, 7.8f) })
            {
                Shape(camp, "Boulder", Mound(7), p, new Vector3(0f, R(0f, 360f), 0f), new Vector3(4f, 3.6f, 3.4f), cliff);
                Troop(camp, p + new Vector3(-3.2f, 0f, 0f), 90f, 1, 3, cloth, 1.1f);
            }

            // Area 1.
            one.entry = Gate(root, 49.4f, g => Fence(g, LaneWidth, Paint("Bamboo", "#8A8A48")));
            one.exit = Gate(root, 79.2f, g => Fence(g, LaneWidth, Paint("DarkWood", "#3A281B"), 2.6f));
            foreach (float s in new[] { 1f, -1f })
            {
                Box(root, "GatePost", new Vector3(80f, 3f, 4.9f * s), new Vector3(0.6f, 6f, 0.6f), Paint("DarkWood", "#3A281B"));
                Shape(root, "GateRock", Mound(7), new Vector3(81f, 0f, 10f * s), new Vector3(0f, 40f, 0f), new Vector3(8f, 9f, 9f), cliff);
            }
            Box(root, "GateBeam", new Vector3(80f, 6f, 0f), new Vector3(0.5f, 0.5f, 11.5f), Paint("DarkWood", "#3A281B"));
            Rocks(one.transform, new Vector3(-5f, 0f, 7.5f));
            Rocks(one.transform, new Vector3(5f, 0f, -7.5f), 1.1f);
            Rocks(one.transform, new Vector3(8f, 0f, 8.5f), 0.8f);
            one.banner = Banner(root, 92f, red);

            // The pretended retreat.
            var chase = Group(root, "Pursuers");
            Moves(chase);
            chase.localPosition = new Vector3(70f, 0f, 0f);
            var men = new List<Object>();
            for (int i = 0; i < 6; i++)
            {
                var man = Group(chase, "Ming");
                man.localPosition = new Vector3(-(i / 3) * 1.8f + R(-0.3f, 0.3f), 0f, (i % 3 - 1) * 2f);
                man.localRotation = Quaternion.Euler(0f, 90f, 0f);
                var fighter = man.gameObject.AddComponent<FighterAnimator>();
                var body = CharacterFactory.Create("e_bonelet", man, HumanAnimatorFactory.FighterPath);
                SceneBuilder.SetSerialized(fighter, "animator", body.GetComponent<Animator>());
                CharacterFactory.Hold(i % 2 == 0 ? "w_spear" : "w_dao", body.transform, true, man);
                men.Add(fighter);
            }
            var pursuit = chase.gameObject.AddComponent<Pursuers>();
            var data = new SerializedObject(pursuit);
            data.FindProperty("fromX").floatValue = 80f;
            data.FindProperty("toX").floatValue = 118f;
            data.ApplyModifiedPropertiesWithoutUndo();
            WarKit.Fill(pursuit, "men", men);

            // The marsh: firm lane, mud on both sides.
            Hazard(two.transform, HazardKind.Mud, new Vector2(36f, 12f), new Vector3(0f, 0f, 10f), new Vector3(0f, 0f, -10f));
            foreach (float s in new[] { 1f, -1f })
            {
                Ground(root, "Mud", 118f, 154f, Mathf.Min(4f * s, 16f * s), Mathf.Max(4f * s, 16f * s), mud, 0.02f, false, 0.03f);
                for (float x = 118.5f; x < 154f; x += 1.3f) Shape(root, "MudEdge", Mound(3), new Vector3(x, 0f, 4.2f * s + R(-0.15f, 0.15f)), new Vector3(0f, R(0f, 360f), 0f), new Vector3(1.4f, 0.2f, 0.7f), bank);
                for (int i = 0; i < 12; i++)
                    Box(root, "Puddle", new Vector3(R(120f, 152f), 0.04f, R(5.5f, 15f) * s), new Vector3(R(1f, 3.5f), 0.01f, R(0.6f, 1.6f)), Paint("Puddle", "#231D15", 0.18f)).transform.localRotation = Quaternion.Euler(0f, R(0f, 180f), 0f);
                for (int i = 0; i < 26; i++)
                    Box(root, "Reed", new Vector3(R(119f, 153f), 0.45f, R(12f, 15.8f) * s), new Vector3(0.05f, R(0.8f, 1.6f), 0.05f), Paint("Reed", "#7A7F42")).transform.localRotation = Quaternion.Euler(R(-12f, 12f), 0f, R(-12f, 12f));
            }
            two.entry = Gate(root, 117.4f, g => { for (float z = -3f; z <= 3f; z += 2f) Shape(g, "FallenRock", Mound(7), new Vector3(0f, 0f, z), new Vector3(0f, z * 50f, 0f), new Vector3(2.6f, 3.2f, 2.6f), cliff); });
            two.exit = Gate(root, 155.2f, g => Shields(g, LaneWidth, ming));
            Rocks(two.transform, new Vector3(-6f, 0f, 6.2f), 0.8f);
            Rocks(two.transform, new Vector3(6f, 0f, -6.2f), 0.8f);
            two.banner = Banner(root, 168f, red);

            // Cliffs along the whole pass.
            var walls = Group(root, "Cliffs");
            for (float x = -24f; x < 330f; x += 9f)
                foreach (float s in new[] { 1f, -1f })
                {
                    float near = x > 40f && x < 86f || x > 188f && x < 236f || x > 262f ? 23f : x > 110f && x < 162f ? 28f : 18f;
                    Hill(walls, new Vector3(x + R(-2f, 2f), -2f, (near + R(0f, 3f)) * s), R(15f, 20f), R(18f, 30f), cliff);
                    Hill(walls, new Vector3(x + R(-4f, 4f), -2f, (near + R(17f, 26f)) * s), R(26f, 36f), R(34f, 52f), cliff);
                }
            // Fighters and flags on ledges, below the edge until the signal.
            var ambush = two.gameObject.AddComponent<CliffAmbush>();
            var hidden = new List<Object>();
            foreach (float s in new[] { 1f, -1f })
                for (int i = 0; i < 9; i++)
                {
                    float x = 118f + i * 4.6f;
                    Box(root, "Ledge", new Vector3(x, 1.9f, 19.2f * s), new Vector3(5f, 4f, 4.6f), cliff).transform.localRotation = Quaternion.Euler(0f, R(-8f, 8f), 0f);
                    var group = Group(root, "Ambusher");
                    Moves(group);
                    group.localPosition = new Vector3(x, 3.9f, 18f * s);
                    Flag(group, Vector3.zero, red, 5.5f);
                    Troop(group, new Vector3(-1f, 0f, 0f), s > 0f ? 180f : 0f, 2, 1, cloth, 2.2f);
                    hidden.Add(group);
                }
            // More of them on the rocks ahead, where the player is looking anyway.
            foreach (float s in new[] { 1f, -1f })
                for (int i = 0; i < 2; i++)
                {
                    var spot = new Vector3(161f + i * 5f, 0f, (8.5f + i * 3.5f) * s);
                    Shape(root, "LookoutRock", Mound(7), spot, new Vector3(0f, 60f * i, 0f), new Vector3(6f, 3.4f, 5f), cliff);
                    var group = Group(root, "Ambusher");
                    Moves(group);
                    group.localPosition = spot + Vector3.up * 3f;
                    Flag(group, Vector3.zero, red, 5.5f);
                    Troop(group, new Vector3(-0.8f, 0f, 0f), 270f, 2, 1, cloth, 1.4f);
                    hidden.Add(group);
                }
            var cliffView = Group(two.transform, "CliffView");
            cliffView.localPosition = new Vector3(34f, 4f, 0f); // along the pass: both cliffs are in view
            ambush.lookAt = cliffView;
            ambush.glanceSeconds = 3.5f;
            WarKit.Fill(ambush, "fighters", hidden);
            SceneBuilder.SetSerialized(ambush, "rocks", Strikes(two, true));
            ambush.lateLine = "Rocks! Keep them in the mud.";
            two.moment = ambush;

            // The blocked road.
            Banks(root, 194f, 230f, 14.8f, bank, 1.5f);
            Cart(three.transform, new Vector3(-6f, 0f, 7.5f), 20f, true, true);
            Cart(three.transform, new Vector3(3f, 0f, -7.5f), 160f, true, true);
            Crates(three.transform, new Vector3(9f, 0f, 7.5f));
            foreach (var p in new[] { new Vector3(236f, 0f, 7f), new Vector3(243f, 0f, -7f), new Vector3(256f, 0f, 7.2f), new Vector3(250f, 0f, -7.4f), new Vector3(186f, 0f, -7f) }) Cart(root, p, R(0f, 360f), true, false);
            three.entry = Gate(root, 193.4f, g => Shields(g, LaneWidth, ming));
            three.exit = Gate(root, 231.2f, g => { Cart(g, new Vector3(0f, 0f, 2f), 80f, true, false); Cart(g, new Vector3(0f, 0f, -2.2f), 100f, false, false); });
            three.banner = Banner(root, 244f, red);

            // Lieu Thang: the north half is firm, the south half is mud.
            Hazard(last.transform, HazardKind.Mud, new Vector2(30f, 9f), new Vector3(0f, 0f, -6.5f));
            Ground(root, "BossMud", 270f, 300f, -11f, -2f, mud, 0.045f, false, 0.03f);
            for (float x = 270.5f; x < 300f; x += 1.3f) Shape(root, "MudEdge", Mound(3), new Vector3(x, 0f, -2f + R(-0.15f, 0.15f)), new Vector3(0f, R(0f, 360f), 0f), new Vector3(1.4f, 0.2f, 0.7f), bank);
            for (int i = 0; i < 9; i++) Box(root, "Puddle", new Vector3(R(272f, 298f), 0.07f, R(-10f, -3.5f)), new Vector3(R(1f, 3f), 0.01f, R(0.6f, 1.5f)), Paint("Puddle", "#231D15", 0.18f));
            Rocks(last.transform, new Vector3(3f, 0f, 7f));
            last.entry = Gate(root, 269.4f, g => Shields(g, LaneWidth, ming));
            Troop(root, new Vector3(284f, 0f, 13.5f), 180f, 9, 2, ming);
            for (float x = 272f; x < 300f; x += 9f) Flag(root, new Vector3(x, 0f, 12.6f), Paint("MingGold", "#C89B32"), 6f);
            Scatter(root, -8f, 48f, 4.4f, 9f, bank, cliff);
            Scatter(root, 84f, 116f, 4.4f, 9f, bank, cliff);
            Scatter(root, 157f, 192f, 4.4f, 9f, bank, cliff);
            Scatter(root, 233f, 268f, 4.4f, 9f, bank, cliff);
            Hill(root, new Vector3(350f, -4f, 0f), 95f, 62f, Paint("MaYen", "#53664A", 0.05f));
            Trees(root, -16f, 320f, 11.5f, 15.5f, 8f, false, Paint("Bark", "#4A3A2A"), Paint("ValleyLeaves", "#3F5A30"));
        }
    }
}
