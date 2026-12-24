using System.Collections.Generic;
using LHAN.Campaign;
using LHAN.Core;
using UnityEditor;
using UnityEngine;
using static LHAN.EditorTools.WarKit;

namespace LHAN.EditorTools
{
    /// <summary>Siege camp, outer wall that falls, burning street, market square, palace gate (docs/CAMPAIGN_MODE.md §7).</summary>
    internal static class ThangLongScene
    {
        private const float WallX = 80.5f, WallHeight = 7.5f, Gap = 6.4f;

        [MenuItem("LHAN/Campaign/Create Scene/Thang Long")]
        public static void Create() => Build(SceneId.War_ThangLong, 1592, new[]
        {
            Mood("#262C46", 0.0070f, "#B4C0F0", 1.25f, 44f, 215f, "#6C7698", "#5E6078", "#3A3A46"),
            Mood("#342C40", 0.0070f, "#C8BEE0", 1.25f, 42f, 215f, "#706E8C", "#665E70", "#3E383E"),
            Mood("#5C3224", 0.0080f, "#FFB888", 1.35f, 38f, 210f, "#7E6E7C", "#80604E", "#463630"),
            Mood("#483038", 0.0072f, "#F0C0A8", 1.3f, 40f, 205f, "#787084", "#725E62", "#42383A"),
            Mood("#6B4A4C", 0.0080f, "#FFC4A0", 1.05f, 16f, 200f, "#7A6672", "#6E5450", "#3A2C2A")
        }, Fill);

        private static void Fill(Transform root, WarDirector war)
        {
            var ash = Paint("AshGround", "#4E4640", 0.08f);
            var stone = Paint("StreetStone", "#7A6A5C", 0.12f);
            var brick = Paint("Brick", "#8A4632", 0.08f);
            var brickDark = Paint("BrickDark", "#6B3527", 0.08f);
            var plaster = Paint("Plaster", "#A08870", 0.05f);
            var tile = Paint("RoofTile", "#5A3226");
            var leRed = Paint("LeRed", "#A8241C");
            var leCloth = Paint("LeCloth", "#7A4630");
            var mac = Paint("MacCloth", "#355A40");
            var wood = Paint("DarkWood", "#3A281B");

            var land = Group(root, "Land");
            Ground(land, "Ground", -140f, 440f, -150f, 150f, ash);
            Ground(land, "Road", -12f, 304f, -3.9f, 3.9f, stone, 0.03f, false, 0.04f);
            Ground(land, "Market", 194f, 230f, -16f, 16f, stone, 0.02f, false, 0.03f);
            Ground(land, "Court", 270f, 300f, -11f, 11f, Paint("CourtStone", "#94857A", 0.2f), 0.045f, false, 0.03f);

            Wall(root, "Start", new Vector3(-10.5f, 0f, 0f), new Vector3(1f, 0f, 10f));
            Path(root, -10f, 50f);
            var one = Area(root, "Area1_OuterWall", 64f, 28f, 24f);
            Path(root, 78f, 118f);
            var two = Area(root, "Area2_BurningStreet", 136f, 36f, 28f);
            Path(root, 154f, 194f);
            var three = Area(root, "Area3_Market", 212f, 36f, 32f);
            Path(root, 230f, 270f);
            var last = Area(root, "Boss_PalaceGate", 285f, 30f, 22f, false);
            war.zones = new[] { one, two, three, last };

            // Siege camp with cannon.
            var camp = Group(root, "SiegeCamp");
            foreach (var p in new[] { new Vector3(-4f, 0f, 13f), new Vector3(8f, 0f, 15f), new Vector3(-2f, 0f, -14f), new Vector3(12f, 0f, -15f), new Vector3(24f, 0f, 16f), new Vector3(26f, 0f, -16f) }) Tent(camp, p, p.z > 0f ? 180f : 0f, 1.1f, Paint("LeTent", "#8E7452"));
            Troop(camp, new Vector3(4f, 0f, 7f), 90f, 2, 5, leCloth);
            Troop(camp, new Vector3(16f, 0f, -7f), 90f, 2, 5, Paint("TrinhCloth", "#4E3A5A"));
            Troop(camp, new Vector3(-6f, 0f, -7f), 90f, 1, 3, Paint("BauCloth", "#5A5A34"));
            foreach (float x in new[] { -6f, 10f, 28f }) { Flag(camp, new Vector3(x, 0f, 5.8f), leRed, 5.5f); Flag(camp, new Vector3(x + 5f, 0f, -5.8f), leRed, 5.5f); Brazier(camp, new Vector3(x + 2f, 0f, 5.6f)); }
            var muzzles = new List<Object>();
            foreach (var p in new[] { new Vector3(44f, 0f, 9f), new Vector3(43f, 0f, 15f), new Vector3(44f, 0f, -9f), new Vector3(43f, 0f, -15f) })
            {
                Cannon(camp, p, 0f);
                muzzles.Add(WarKit.Fire(camp, p + new Vector3(2f, 1.3f, 0f), 1.4f, 5, true, 0.35f));
                Troop(camp, p + new Vector3(-2.4f, 0f, 0f), 90f, 1, 2, leCloth);
            }

            // Area 1: ditch, barricade, wall.
            one.entry = Gate(root, 49.4f, g => Shields(g, LaneWidth, leRed));
            one.exit = Gate(root, 79f, null);
            foreach (float s in new[] { 1f, -1f })
            {
                Ground(root, "Ditch", 71f, 76f, Mathf.Min(5f * s, 12f * s), Mathf.Max(5f * s, 12f * s), Paint("DeepMud", "#33291C", 0.2f), 0.02f, false, 0.03f);
                Box(root, "WallLong", new Vector3(WallX, WallHeight * 0.5f, (Gap + 40f) * s), new Vector3(3f, WallHeight, 80f), brick);
                for (float z = Gap + 1f; z < 78f; z += 2.6f) Box(root, "Merlon", new Vector3(WallX - 1.1f, WallHeight + 0.5f, z * s), new Vector3(0.7f, 1f, 1.4f), brickDark);
                Shape(root, "Rubble", Mound(7), new Vector3(WallX - 1f, 0f, (Gap - 0.8f) * s), new Vector3(0f, 30f, 0f), new Vector3(4.5f, 2.6f, 2.4f), brickDark);
                Troop(root, new Vector3(WallX - 0.2f, WallHeight, 14f * s), 270f, 5, 1, mac, 2.4f);
                Fence(Offset(one.transform, new Vector3(7f, 0f, 8.4f * s)), 5f, wood, 1.5f);
                Wall(one.transform, "Barricade", new Vector3(7f, 0f, 8.4f * s), new Vector3(0.5f, 0f, 5f));
            }
            Crates(one.transform, new Vector3(-4f, 0f, 7f));
            Cart(one.transform, new Vector3(-3f, 0f, -7.5f), 30f, true, true);
            var breach = Group(root, "Breach");
            Moves(breach);
            breach.localPosition = new Vector3(WallX, 0f, 0f);
            var bricks = new List<Object>();
            for (int row = 0; row < 6; row++)
                for (int column = 0; column < 7; column++)
                {
                    float z = (column - 3f) * (Gap * 2f / 7f) + (row % 2 == 0 ? 0.12f : -0.12f);
                    bricks.Add(Box(breach, "Block", new Vector3(0f, (row + 0.5f) * WallHeight / 6f, z), new Vector3(2.6f, WallHeight / 6f - 0.03f, Gap * 2f / 7f - 0.03f), (row + column) % 2 == 0 ? brick : brickDark).transform);
                }
            var dust = Group(breach, "Dust");
            for (int i = 0; i < 16; i++) Shape(dust, "Puff", Mound(5), new Vector3(R(-2f, 5f), R(0f, 2.4f), R(-7f, 7f)), new Vector3(0f, R(0f, 360f), 0f), Vector3.one * R(1f, 2.2f), Glass(Paint("Dust", "#8E7C6C", 0f), 0.3f)).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var fall = one.gameObject.AddComponent<WallFall>();
            fall.lateLine = "The wall is down!";
            fall.lookAt = breach;
            fall.glanceSeconds = 4.2f;
            WarKit.Fill(fall, "bricks", bricks);
            WarKit.Fill(fall, "muzzles", muzzles);
            SceneBuilder.SetSerialized(fall, "dust", dust);
            one.moment = fall;
            one.banner = Banner(root, 92f, leRed);

            // Streets: houses along both sides of the whole way.
            var city = Group(root, "City");
            for (float x = 90f; x < 262f; x += 10.5f)
                foreach (float s in new[] { 1f, -1f })
                {
                    float near = x > 112f && x < 160f ? 19f : x > 188f && x < 236f ? 21.5f : 11.5f;
                    bool shop = R(0f, 1f) > 0.6f;
                    var house = new Vector3(R(7.4f, 9f), shop ? 5.6f : 3.6f, 6f);
                    var front = House(city, new Vector3(x + R(-0.8f, 0.8f), 0f, near * s), s > 0f ? 180f : 0f, house, R(0f, 1f) > 0.5f ? plaster : Paint("OldWood", "#5E4433"), tile);
                    if (x > 105f && x < 205f && (Mathf.RoundToInt(x) + (s > 0f ? 0 : 1)) % 2 == 0) Burn(front, house);
                    House(city, new Vector3(x + R(-2f, 2f), 0f, (near + 13f) * s), s > 0f ? 180f : 0f, new Vector3(9f, R(3.6f, 6f), 7f), plaster, tile);
                }

            // Area 2: patches burn in a fixed order; the middle lane never does.
            var patches = new List<Object>();
            var fires = new List<Object>();
            foreach (var c in new[] { new Vector3(-10f, 0f, 9f), new Vector3(3f, 0f, -9f), new Vector3(12f, 0f, 9f), new Vector3(-10f, 0f, -9f) })
            {
                var patch = Hazard(two.transform, HazardKind.Fire, new Vector2(8f, 7f), c);
                patch.live = false;
                patches.Add(patch);
                Ground(root, "Scorched", 136f + c.x - 4f, 136f + c.x + 4f, c.z - 3.5f, c.z + 3.5f, Paint("Scorched", "#2A211D", 0.02f), 0.025f, false, 0.03f);
                fires.Add(WarKit.Fire(two.transform, c, 1.1f, 16, true, 1.15f));
            }
            var street = two.gameObject.AddComponent<FireStreet>();
            WarKit.Fill(street, "patches", patches);
            WarKit.Fill(street, "fires", fires);
            two.moment = street;
            street.lookAt = ((Flames)fires[1]).transform;
            street.glanceSeconds = 2.6f;
            two.entry = Gate(root, 117.4f, g => { Cart(g, new Vector3(0f, 0f, 2f), 85f, true, false); Cart(g, new Vector3(0f, 0f, -2.2f), 95f, true, false); });
            two.exit = Gate(root, 155.2f, g => Shields(g, LaneWidth, mac));
            Crates(two.transform, new Vector3(-3f, 0f, 7.6f));
            Cart(two.transform, new Vector3(12f, 0f, -8f), 20f, true, true);
            two.banner = Banner(root, 168f, leRed);

            // Area 3: an empty market.
            foreach (var p in new[] { new Vector3(-10f, 0f, 9.5f), new Vector3(0f, 0f, 10.5f), new Vector3(10f, 0f, 9.5f), new Vector3(-8f, 0f, -10f), new Vector3(8f, 0f, -10f) }) Stall(three.transform, p, R(0f, 1f) > 0.5f ? leRed : Paint("StallCloth", "#B08A4A"));
            for (int i = 0; i < 16; i++) Shape(three.transform, "Basket", Mound(5), new Vector3(R(-16f, 16f), 0f, R(5f, 14f) * (i % 2 == 0 ? 1f : -1f)), new Vector3(R(-40f, 40f), R(0f, 360f), 0f), new Vector3(0.8f, 0.7f, 0.8f), Paint("Sack", "#A08C62"));
            three.entry = Gate(root, 193.4f, g => Shields(g, LaneWidth, mac));
            three.exit = Gate(root, 231.2f, g => Fence(g, LaneWidth, wood, 2.6f));
            foreach (float x in new[] { 196f, 212f, 228f }) foreach (float s in new[] { 1f, -1f }) Brazier(root, new Vector3(x, 0f, 17.4f * s));
            Strikes(three, false);
            three.banner = Banner(root, 244f, leRed);

            // The palace gate.
            last.entry = Gate(root, 269.4f, g => Fence(g, LaneWidth, wood, 2.6f));
            foreach (float s in new[] { 1f, -1f })
            {
                Box(root, "CourtWall", new Vector3(286f, 2f, 13f * s), new Vector3(36f, 4f, 1f), brick);
                for (float x = 270f; x <= 302f; x += 8f) { Box(root, "Pillar", new Vector3(x, 2.4f, 12.6f * s), new Vector3(1f, 4.8f, 1f), brickDark); Brazier(root, new Vector3(x + 4f, 0f, 11.7f * s)); }
                Troop(root, new Vector3(301.8f, 0f, 7f * s), 270f, 4, 1, mac, 1.6f);
                Flag(root, new Vector3(303f, 0f, 10f * s), mac, 8f);
            }
            var gate = Group(root, "PalaceGate");
            gate.localPosition = new Vector3(309f, 0f, 0f);
            foreach (float z in new[] { -9f, 9f }) Box(gate, "Tower", new Vector3(0f, 4f, z), new Vector3(8f, 8f, 11f), brick);
            Box(gate, "Lintel", new Vector3(0f, 6.6f, 0f), new Vector3(8f, 2.8f, 9f), brick);
            foreach (float z in new[] { -1.75f, 1.75f }) Box(gate, "Door", new Vector3(-2.6f, 2.6f, z), new Vector3(0.4f, 5.2f, 3.4f), Paint("RedDoor", "#7E1F18", 0.3f));
            Box(gate, "Hall", new Vector3(0.5f, 10f, 0f), new Vector3(6f, 4f, 20f), Paint("RedWood", "#6E261C", 0.2f));
            Shape(gate, "RoofLow", Keep("Roof", LowPoly.Roof), new Vector3(0f, 11.6f, 0f), new Vector3(0f, 90f, 0f), new Vector3(28f, 3.4f, 12f), Paint("PalaceTile", "#A8702C", 0.25f));
            Box(gate, "HallTop", new Vector3(0.5f, 15f, 0f), new Vector3(4.4f, 2.6f, 13f), Paint("RedWood", "#6E261C", 0.2f));
            Shape(gate, "RoofHigh", Keep("Roof", LowPoly.Roof), new Vector3(0f, 16f, 0f), new Vector3(0f, 90f, 0f), new Vector3(20f, 3.6f, 9.5f), Paint("PalaceTile", "#A8702C", 0.25f));

            // Low ground beyond the walls keeps the horizon closed.
            for (float x = -60f; x < 420f; x += 60f) foreach (float s in new[] { 1f, -1f }) Hill(root, new Vector3(x, -3f, R(100f, 125f) * s), R(60f, 90f), R(8f, 16f), Paint("NightHill", "#3A3438", 0.02f));
            Trees(root, -20f, 70f, 22f, 60f, 8f, false, Paint("Bark", "#4A3A2A"), Paint("NightLeaves", "#38422C"));
        }

        private static Transform Offset(Transform parent, Vector3 at)
        {
            var group = Group(parent, "Barricade");
            group.localPosition = at;
            return group;
        }

        private static void Stall(Transform parent, Vector3 at, Material cloth)
        {
            var stall = Group(parent, "Stall");
            stall.localPosition = at;
            var wood = Paint("DarkWood", "#3A281B");
            Box(stall, "Table", new Vector3(0f, 0.55f, 0f), new Vector3(3.2f, 1.1f, 1.5f), Paint("Crate", "#73502E", 0.15f), LhanLayers.Cover, true);
            foreach (var p in new[] { new Vector3(1.6f, 0f, 0.8f), new Vector3(-1.6f, 0f, 0.8f), new Vector3(1.6f, 0f, -0.8f), new Vector3(-1.6f, 0f, -0.8f) }) Box(stall, "Post", p + Vector3.up * 1.25f, new Vector3(0.1f, 2.5f, 0.1f), wood);
            Box(stall, "Awning", new Vector3(0f, 2.55f, 0f), new Vector3(3.7f, 0.08f, 2.3f), cloth).transform.localRotation = Quaternion.Euler(at.z > 0f ? -14f : 14f, 0f, 0f);
        }
    }
}
