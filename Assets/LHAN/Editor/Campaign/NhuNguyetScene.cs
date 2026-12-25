using System.Collections.Generic;
using LHAN.Campaign;
using LHAN.Core;
using UnityEditor;
using UnityEngine;
using static LHAN.EditorTools.WarKit;

namespace LHAN.EditorTools
{
    /// <summary>Camp, rampart gap, river bank with a burning bridge, night crossing, Song camp (docs/CAMPAIGN_MODE.md §4).</summary>
    internal static class NhuNguyetScene
    {
        private const float Bank = 163f, FarBank = 187f, Water = -0.4f;

        [MenuItem("LHAN/Campaign/Create Scene/Nhu Nguyet")]
        public static void Create() => Build(SceneId.War_NhuNguyet, 1077, new[]
        {
            Mood("#93A297", 0.0100f, "#FFE2BE", 0.9f, 24f, 220f, "#7F8C88", "#66706A", "#3C4038"),
            Mood("#A3AFA2", 0.0085f, "#FFE6C4", 1.1f, 30f, 220f, "#8A9690", "#6E776F", "#40443A"),
            Mood("#8C7C74", 0.0080f, "#FFB074", 1.1f, 12f, 215f, "#737480", "#6E6058", "#3A3430"),
            Mood("#1A2638", 0.0085f, "#9AB4E8", 0.95f, 42f, 200f, "#54668A", "#465670", "#2C323C"),
            Mood("#262840", 0.0075f, "#A8B8E8", 1.0f, 40f, 200f, "#5C6888", "#5A5460", "#363236")
        }, Fill);

        private static void Fill(Transform root, WarDirector war)
        {
            var grass = Paint("Grass", "#5A6440", 0.05f);
            var earth = Paint("Earth", "#6E5439", 0.08f);
            var path = Paint("PathEarth", "#8A6F4E", 0.08f);
            var bank = Paint("GrassBank", "#4B5636", 0.05f);
            var lyRed = Paint("LyRed", "#A8281C");
            var lyCloth = Paint("LyCloth", "#6E3A22");
            var songCloth = Paint("SongCloth", "#7A2A24");
            var songTent = Paint("SongTent", "#8C7A66");
            var bamboo = Paint("Bamboo", "#8A8A48");

            // Two banks and the river between them.
            var land = Group(root, "Land");
            Ground(land, "SouthBank", -120f, Bank, -170f, 170f, grass);
            Ground(land, "NorthBank", FarBank, 440f, -170f, 170f, grass);
            Ground(land, "RiverBottom", -150f, 460f, -200f, 200f, Paint("DeepMud", "#33291C", 0.2f), -2.5f, false, 0.2f);
            Ground(land, "Lane", -12f, Bank, -3.9f, 3.9f, path, 0.03f, false, 0.04f);
            Ground(land, "LaneNorth", FarBank, 302f, -3.9f, 3.9f, path, 0.03f, false, 0.04f);
            Ground(land, "Area1Ground", 50f, 78f, -12f, 12f, earth, 0.02f, false, 0.03f);
            Ground(land, "Area2Ground", 118f, 154f, -14f, 14f, earth, 0.02f, false, 0.03f);
            Ground(land, "Area3Ground", 206f, 242f, -14f, 14f, earth, 0.02f, false, 0.03f);
            Ground(land, "BossGround", 282f, 312f, -10f, 10f, earth, 0.02f, false, 0.03f);
            var water = Box(root, "River", new Vector3((Bank + FarBank) * 0.5f, Water, 0f), new Vector3(FarBank - Bank + 2f, 0.02f, 340f), Paint("CauRiver", "#4A6466", 0.75f));
            water.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The route.
            Wall(root, "Start", new Vector3(-10.5f, 0f, 0f), new Vector3(1f, 0f, 10f));
            Path(root, -10f, 50f);
            var one = Area(root, "Area1_RampartGap", 64f, 28f, 24f);
            Path(root, 78f, 118f);
            var two = Area(root, "Area2_RiverBank", 136f, 36f, 28f, true, new[]
            {
                // They come off the bridge and along the bank.
                new Vector3(15f, 0f, 9f), new Vector3(15f, 0f, 11f), new Vector3(12.5f, 0f, 10f), new Vector3(15f, 0f, -11f), new Vector3(8f, 0f, -11.5f), new Vector3(6f, 0f, 11.5f)
            });
            Path(root, 154f, 206f);
            var three = Area(root, "Area3_SongCamp", 224f, 36f, 28f);
            Path(root, 242f, 282f);
            var last = Area(root, "Boss_CommandTent", 297f, 30f, 20f, false);
            war.zones = new[] { one, two, three, last };

            // The unseen floor over the river is as wide as the boat.
            var floor = new GameObject("CrossingFloor", typeof(BoxCollider)) { layer = LhanLayers.Ground };
            floor.transform.SetParent(root, false);
            floor.transform.localPosition = new Vector3((Bank + FarBank) * 0.5f, -0.5f, 0f);
            floor.GetComponent<BoxCollider>().size = new Vector3(FarBank - Bank + 1f, 1f, 5f);
            foreach (float s in new[] { 1f, -1f }) Wall(root, "Crossing", new Vector3((Bank + FarBank) * 0.5f, -1.3f, 1.6f * s), new Vector3(FarBank - Bank - 1f, 0f, 1f)); // low: the camera passes over it
            var ferry = SmallBoat(root, new Vector3(Bank + 4f, -0.72f, 0f), 90f, null, lyCloth, 0);
            ferry.name = "Ferry";
            Troop(ferry, new Vector3(0.35f, 0.55f, 3.6f), 0f, 1, 1, lyCloth);
            WarKit.Fire(ferry, new Vector3(0f, 1f, 4.9f), 0.35f, 3, true, 0.3f);
            var carries = ferry.gameObject.AddComponent<FerryBoat>();
            carries.fromX = Bank + 4f;
            carries.toX = FarBank - 4f;

            // Camp.
            var camp = Group(root, "Camp");
            var lyTent = Paint("LyTent", "#A2885E");
            foreach (var p in new[] { new Vector3(-4f, 0f, 11f), new Vector3(6f, 0f, 14f), new Vector3(16f, 0f, 11f), new Vector3(-2f, 0f, -12f), new Vector3(9f, 0f, -11f), new Vector3(21f, 0f, -13f), new Vector3(27f, 0f, 14f) })
                Tent(camp, p, p.z > 0f ? 180f : 0f, 1f, lyTent);
            foreach (var p in new[] { new Vector3(2f, 0f, 7f), new Vector3(15f, 0f, -7f), new Vector3(30f, 0f, 7.5f) }) Fire(camp, p, 0.7f, 4, true, 0.3f);
            Troop(camp, new Vector3(6f, 0f, 6.8f), 200f, 3, 1, lyCloth);
            Troop(camp, new Vector3(20f, 0f, -6.8f), 20f, 4, 1, lyCloth);
            Troop(camp, new Vector3(38f, 0f, 7.5f), 180f, 5, 2, lyCloth);
            foreach (float x in new[] { -8f, 12f, 34f }) { Flag(camp, new Vector3(x, 0f, 5.6f), lyRed); Flag(camp, new Vector3(x + 4f, 0f, -5.6f), lyRed); }

            // The rampart runs away on both sides of the gap.
            var wall = Group(root, "Rampart");
            foreach (float s in new[] { 1f, -1f })
                for (float z = 6.5f; z < 90f; z += 5f)
                {
                    Shape(wall, "Rampart", Mound(3), new Vector3(83f + R(-0.6f, 0.6f), -0.2f, z * s), new Vector3(0f, R(-15f, 15f), 0f), new Vector3(9f, 6.4f, 7.5f), Paint("RampartEarth", "#7B5D3E", 0.05f));
                    for (float k = -2f; k <= 2f; k += 1f)
                        Box(wall, "Stake", new Vector3(86.4f, 2.6f, z * s + k), new Vector3(0.13f, 2.6f, 0.13f), bamboo).transform.localRotation = Quaternion.Euler(0f, 0f, -38f + R(-5f, 5f));
                    if (z < 40f) Troop(wall, new Vector3(82.6f, 3.4f, z * s), 90f, 2, 1, lyCloth, 1.8f);
                }
            for (int i = 0; i < 5; i++) foreach (float s in new[] { 1f, -1f }) Flag(wall, new Vector3(82f, 3f, (9f + i * 9f) * s), lyRed, 4.5f);

            one.entry = Gate(root, 49.4f, g => Fence(g, LaneWidth, bamboo));
            one.exit = Gate(root, 79.2f, g => { Fence(g, LaneWidth, bamboo, 2.8f); Fence(g, LaneWidth, bamboo, 2.2f); });
            Banks(root, 44f, 78f, 14.6f, bank);
            Crates(one.transform, new Vector3(-6f, 0f, 7.5f));
            Cart(one.transform, new Vector3(3f, 0f, -8f), 25f, true, true);
            Rocks(one.transform, new Vector3(7f, 0f, 8f), 0.8f);
            one.banner = Banner(root, 92f, lyRed);

            // The bridge of boats that burns.
            Banks(root, 114f, 150f, 16.8f, bank);
            two.entry = Gate(root, 117.4f, g => Fence(g, LaneWidth, bamboo));
            two.exit = Gate(root, 155.2f, g => Shields(g, LaneWidth, songCloth));
            Crates(two.transform, new Vector3(-8f, 0f, 8f));
            Rocks(two.transform, new Vector3(1f, 0f, -8.5f));
            Cart(two.transform, new Vector3(-9f, 0f, -9f), 100f, true, true);
            two.banner = Banner(root, 159f, lyRed);
            var bridge = Group(root, "FloatingBridge");
            Moves(bridge);
            var parts = new List<Object>();
            var fires = new List<Object>();
            for (int i = 0; i < 9; i++)
            {
                var part = Group(bridge, "Part");
                part.localPosition = new Vector3(155.5f + i * 3.9f, 0f, 17f);
                if (i > 1 && i < 8) Shape(part, "Boat", HullMesh(false), new Vector3(0f, -0.85f, 0f), Vector3.zero, Vector3.one * 1.1f, Paint("DarkWood", "#3A281B"), Paint("Deck", "#805E3B", 0.2f));
                Box(part, "Planks", new Vector3(0f, 0.12f, 0f), new Vector3(3.9f, 0.16f, 3.6f), Paint("Deck", "#805E3B", 0.2f));
                foreach (float s in new[] { 1f, -1f }) Box(part, "Rope", new Vector3(0f, 0.8f, 1.8f * s), new Vector3(3.9f, 0.07f, 0.07f), Paint("Sack", "#A08C62"));
                parts.Add(part);
                fires.Add(WarKit.Fire(part, new Vector3(0f, 0.2f, 0f), 1.7f, 7, i % 3 == 1, 0.8f));
            }
            var arrows = new List<Object>();
            for (int i = 0; i < 18; i++)
            {
                var arrow = Group(bridge, "FireArrow");
                Box(arrow, "Shaft", Vector3.zero, new Vector3(0.04f, 0.04f, 1f), bamboo);
                Shape(arrow, "Tip", Mound(5), new Vector3(0f, 0f, 0.5f), Vector3.zero, Vector3.one * 0.3f, Paint("FlameHot", "#FFC24A", 0f, 0f, 2.4f));
                arrows.Add(arrow);
            }
            var archers = Troop(root, new Vector3(150f, 0f, 21f), 90f, 1, 6, lyCloth, 1.4f);
            archers.name = "Archers";
            archers.localRotation = Quaternion.identity;
            var burn = two.gameObject.AddComponent<BridgeFire>();
            WarKit.Fill(burn, "parts", parts);
            WarKit.Fill(burn, "fires", fires);
            WarKit.Fill(burn, "arrows", arrows);
            SceneBuilder.SetSerialized(burn, "archers", archers);
            two.moment = burn;
            burn.lookAt = parts.Count > 3 ? (Transform)parts[3] : null;
            burn.glanceSeconds = 4.5f;

            // The crossing: other boats, reeds, and the lights of the far camp.
            var crossing = Group(root, "Crossing");
            foreach (var p in new[] { new Vector3(171f, 0f, -9f), new Vector3(176f, 0f, -19f), new Vector3(169f, 0f, -31f), new Vector3(180f, 0f, -42f) }) SmallBoat(crossing, new Vector3(p.x, -0.72f, p.z), 90f, null, lyCloth);
            foreach (float x in new[] { Bank - 0.5f, FarBank + 0.5f })
                for (float z = -60f; z < 60f; z += 3f)
                    if (Mathf.Abs(z) > 4.5f && Mathf.Abs(z - 17f) > 4f)
                        Shape(crossing, "Bank", Mound(3), new Vector3(x + R(-0.5f, 0.5f), -0.6f, z), new Vector3(0f, R(0f, 360f), 0f), new Vector3(4f, 1.6f, 4f), bank);

            // The Song camp by night.
            var song = Group(root, "SongCamp");
            Banks(root, 202f, 242f, 16.8f, bank);
            Banks(root, 278f, 312f, 12.8f, bank);
            foreach (var p in new[] { new Vector3(204f, 0f, 22f), new Vector3(214f, 0f, 24f), new Vector3(226f, 0f, 22f), new Vector3(238f, 0f, 25f), new Vector3(208f, 0f, -23f), new Vector3(220f, 0f, -22f), new Vector3(233f, 0f, -25f), new Vector3(250f, 0f, 12f), new Vector3(262f, 0f, 13f), new Vector3(255f, 0f, -12f), new Vector3(268f, 0f, -13f) })
                Tent(song, p, p.z > 0f ? 180f : 0f, 1.25f, songTent);
            Tent(song, new Vector3(320.5f, 0f, 0f), -90f, 3f, Paint("CommandTent", "#C23A2C"));
            foreach (var p in new[] { new Vector3(200f, 0f, 6f), new Vector3(200f, 0f, -6f), new Vector3(246f, 0f, 6f), new Vector3(246f, 0f, -6f), new Vector3(276f, 0f, 6f), new Vector3(276f, 0f, -6f), new Vector3(313.5f, 0f, 7f), new Vector3(313.5f, 0f, -7f) }) Brazier(song, p);
            for (float x = 248f; x < 312f; x += 12f) foreach (float s in new[] { 1f, -1f }) Flag(song, new Vector3(x, 0f, (x > 276f ? 12.4f : 6.4f) * s), Paint("SongCloth", "#7A2A24"), 6f);
            Troop(song, new Vector3(300f, 0f, 15.5f), 180f, 9, 2, songCloth);
            Troop(song, new Vector3(300f, 0f, -15.5f), 0f, 9, 2, songCloth);
            three.entry = Gate(root, 205.4f, g => Shields(g, LaneWidth, songCloth));
            three.exit = Gate(root, 243.2f, g => Fence(g, LaneWidth, Paint("DarkWood", "#3A281B")));
            Crates(three.transform, new Vector3(-7f, 0f, 8f));
            Cart(three.transform, new Vector3(2f, 0f, -9f), 15f, false, true);
            Crates(three.transform, new Vector3(9f, 0f, 8.5f));
            WarKit.Fire(three.transform, new Vector3(-2f, 0f, 12.6f), 1.3f);
            WarKit.Fire(three.transform, new Vector3(11f, 0f, -12.6f), 1.3f);
            Strikes(three, false);
            three.banner = Banner(root, 256f, lyRed);
            last.entry = Gate(root, 281.4f, g => Shields(g, LaneWidth, songCloth));
            Strikes(last, false);

            // Trees and low hills hide the edge of the world.
            Scatter(root, -8f, 48f, 4.4f, 9f, bank, Paint("Stone", "#5C5B56"));
            Scatter(root, 84f, 116f, 4.4f, 9f, bank, Paint("Stone", "#5C5B56"));
            Scatter(root, 190f, 204f, 4.4f, 9f, bank, Paint("Stone", "#5C5B56"));
            Scatter(root, 243f, 280f, 4.4f, 9f, bank, Paint("Stone", "#5C5B56"));
            var far = Group(root, "Far");
            Trees(far, -20f, 160f, 24f, 60f, 7f, false, Paint("Bark", "#4A3A2A"), Paint("Leaves", "#4C5F36"));
            Trees(far, 192f, 330f, 32f, 70f, 9f, false, Paint("Bark", "#4A3A2A"), Paint("Leaves", "#4C5F36"));
            for (float x = -16f; x < 150f; x += 9f) foreach (float s in new[] { 1f, -1f }) Bamboo(far, new Vector3(x + R(-3f, 3f), 0f, R(17.5f, 23f) * s));
            for (float x = -40f; x < 460f; x += 45f) foreach (float s in new[] { 1f, -1f }) Hill(far, new Vector3(x, -3f, R(95f, 140f) * s), R(70f, 110f), R(16f, 34f), Paint("FarHill", "#56634F", 0.02f));
            for (float z = -80f; z <= 80f; z += 40f) Hill(far, new Vector3(R(390f, 420f), -3f, z), 90f, R(20f, 40f), Paint("FarHill", "#56634F", 0.02f));
        }
    }
}
