using System.Collections.Generic;
using System.Linq;
using LHAN.Campaign;
using LHAN.Core;
using UnityEditor;
using UnityEngine;
using static LHAN.EditorTools.WarKit;

namespace LHAN.EditorTools
{
    /// <summary>Cove, mangrove landing, stake field, stranded fleet, flagship deck (docs/CAMPAIGN_MODE.md §5).</summary>
    internal static class BachDangScene
    {
        [MenuItem("LHAN/Campaign/Create Scene/Bach Dang")]
        public static void Create() => Build(SceneId.War_BachDang, 1288, new[]
        {
            Mood("#D9AFA6", 0.0085f, "#FFC4A8", 1.0f, 14f, 235f, "#9C8E98", "#8A7470", "#453830"),
            Mood("#D9BE94", 0.0080f, "#FFD69C", 1.3f, 26f, 225f, "#9C968C", "#83745F", "#43362A"),
            Mood("#CCBD9E", 0.0062f, "#FFDB9E", 1.5f, 40f, 215f, "#9E9E99", "#807361", "#423529"),
            Mood("#CFA06C", 0.0085f, "#FFBC74", 1.4f, 22f, 200f, "#948577", "#806449", "#402E22"),
            Mood("#C9744A", 0.0080f, "#FF9550", 1.5f, 11f, 190f, "#80686A", "#7C5344", "#3C2822")
        }, Fill);

        private static void Fill(Transform root, WarDirector war)
        {
            var mud = Paint("Mud", "#54402B", 0.35f);
            var sand = Paint("FirmSand", "#6E5839", 0.12f);
            var bank = Paint("MudBank", "#4A4D2B", 0.15f);
            var red = Paint("TranRed", "#B81A14");
            var cloth = Paint("TranCloth", "#4D261A");
            var yuan = Paint("YuanCloth", "#4A5A74");

            var land = Group(root, "Land");
            Ground(land, "MudFlat", -40f, 268f, -22f, 22f, mud);
            Ground(land, "UnderShip", 268f, 330f, -22f, 22f, mud, -0.6f, false);
            Ground(land, "Lane", -12f, 268f, -3.8f, 3.8f, sand, 0.03f, false, 0.04f);
            Ground(land, "CrossPath", 134.1f, 137.9f, -16f, 16f, sand, 0.02f, false, 0.03f);
            Ground(land, "RiverBottom", -350f, 650f, -500f, 500f, Paint("DeepMud", "#33291C", 0.2f), -3.1f, false, 0.2f);

            Wall(root, "Start", new Vector3(-10.5f, 0f, 0f), new Vector3(1f, 0f, 10f));
            Path(root, -10f, 50f);
            var one = Area(root, "Area1_MangroveLanding", 64f, 28f, 24f);
            Path(root, 78f, 118f);
            var two = Area(root, "Area2_StakeField", 136f, 36f, 32f, true, StakeFieldLayout.Find('S'));
            Path(root, 154f, 194f);
            var three = Area(root, "Area3_StrandedFleet", 212f, 36f, 24f);
            Path(root, 230f, 270f);
            var last = Area(root, "Boss_Flagship", 285f, 30f, 18f, false);
            war.zones = new[] { one, two, three, last };

            // Area 1.
            var barrier = Paint("WetWood", "#3D291A", 0.4f);
            one.entry = Gate(root, 49.4f, g =>
            {
                Shape(g, "FallenTree", Keep("Mangrove1", () => LowPoly.Tree(1, true)), new Vector3(0f, 0.7f, 5.5f), new Vector3(-88f, 0f, 0f), new Vector3(1.3f, 2.4f, 1.3f), Paint("MangroveWood", "#4A3626", 0.2f), Paint("MangroveLeaf", "#46562E"));
                Fence(g, LaneWidth, barrier, 1.8f);
            });
            one.exit = Gate(root, 79.2f, g => Shields(g, LaneWidth, yuan));
            Crates(one.transform, new Vector3(-5f, 0f, 7.5f));
            Crates(one.transform, new Vector3(6f, 0f, -7.5f));
            var turned = Group(one.transform, "OverturnedBoat");
            turned.localPosition = new Vector3(-4f, 1.5f, -8f);
            turned.localRotation = Quaternion.Euler(0f, 30f, 180f);
            Shape(turned, "Hull", HullMesh(false), Vector3.zero, Vector3.zero, new Vector3(1.2f, 1.6f, 0.8f), Paint("TranHull", "#5C331F", 0.3f), Paint("Deck", "#805E3B", 0.2f));
            turned.gameObject.layer = LhanLayers.Cover;
            var solid = turned.gameObject.AddComponent<BoxCollider>();
            solid.center = new Vector3(0f, 0.75f, 0f);
            solid.size = new Vector3(2.2f, 1.5f, 6f);
            one.banner = Banner(root, 92f, red);

            // Area 2.
            var tide = two.gameObject.AddComponent<TideController>();
            tide.lateLine = "Watch the stakes!";
            two.moment = tide;
            var stakesView = Group(two.transform, "StakesView");
            stakesView.localPosition = new Vector3(6f, 0f, 8f);
            tide.lookAt = stakesView;
            tide.glanceSeconds = 4.5f;
            var hazard = Hazard(two.transform, HazardKind.Stakes, Vector2.one * StakeFieldLayout.Tile, StakeFieldLayout.Find('K').ToArray());
            hazard.live = false;
            Stakes(two.transform, StakeFieldLayout.Find('K'), 1.5f);
            foreach (var c in StakeFieldLayout.Find('C')) Crates(two.transform, c);
            foreach (var c in StakeFieldLayout.Find('R')) Rocks(two.transform, c);
            two.entry = Gate(root, 117.2f, g => BoatAcross(g, red, cloth));
            two.exit = Gate(root, 155.2f, g => Shields(g, LaneWidth, yuan));
            two.banner = Banner(root, 168f, red);
            // Tall stakes in deeper water beside the path.
            for (float x = 156f; x < 196f; x += 2.4f)
                foreach (float s in new[] { 1f, -1f })
                    Shape(root, "TallStake", Keep("Stake", LowPoly.Stake), new Vector3(x + R(-0.6f, 0.6f), 0f, R(6.5f, 20f) * s), new Vector3(R(-8f, 8f), 0f, R(10f, 24f)), new Vector3(1.8f, R(2.2f, 3.2f), 1.8f), barrier, Paint("IronTip", "#1B1B1F", 0.22f, 0f));

            // Area 3: a street between two hulls.
            Stakes(three.transform, new List<Vector3> { new Vector3(-7f, 0f, 9f), new Vector3(8f, 0f, 9f), new Vector3(-7f, 0f, -9f), new Vector3(8f, 0f, -9f) }, 1.5f);
            Hazard(three.transform, HazardKind.Stakes, Vector2.one * 4f, new Vector3(-7f, 0f, 9f), new Vector3(8f, 0f, 9f), new Vector3(-7f, 0f, -9f), new Vector3(8f, 0f, -9f));
            Crates(three.transform, new Vector3(0f, 0f, 8f));
            var mast = Box(three.transform, "BrokenMast", new Vector3(1f, 0.45f, -7.4f), new Vector3(9f, 0.7f, 0.7f), barrier, LhanLayers.Cover, true);
            mast.transform.localRotation = Quaternion.Euler(0f, 12f, 3f);
            Shape(three.transform, "TornSail", Keep("Sail", () => LowPoly.Sail(6f, 8f)), new Vector3(-14f, 0.08f, 6f), new Vector3(90f, 40f, 0f), new Vector3(1f, 0.9f, 0.15f), Paint("YuanSail", "#8C949E", 0.05f));
            three.entry = Gate(root, 193.4f, g => BoatAcross(g, red, cloth));
            three.exit = Gate(root, 231.2f, g => Shields(g, LaneWidth, yuan));
            Strikes(three, false);
            three.banner = Banner(root, 244f, red);

            Flagship(root, last, yuan);

            Banks(root, -8f, 46f, 8f, bank, 1.6f);
            Banks(root, 48f, 80f, 14.6f, bank);
            Banks(root, 84f, 114f, 7.4f, bank, 1.5f);
            Banks(root, 118f, 154f, 18.6f, bank);

            // The cove and the mangrove, with friends hidden behind it.
            var cove = Group(root, "Mangrove");
            Trees(cove, -14f, 88f, 8.5f, 21f, 4.2f, true, Paint("MangroveWood", "#4A3626", 0.2f), Paint("MangroveLeaf", "#46562E"));
            Troop(cove, new Vector3(3f, 0f, 5.2f), 170f, 3, 1, cloth);
            Troop(cove, new Vector3(3f, 0f, -5.2f), 10f, 3, 1, cloth);
            foreach (var p in new[] { new Vector3(14f, 0f, 24f), new Vector3(30f, 0f, -25f), new Vector3(44f, 0f, 26f) }) SmallBoat(cove, p, 80f + R(-15f, 15f), red, cloth);

            // The river. The holder moves with the tide.
            var level = Group(root, "WaterLevel");
            Moves(level);
            level.localPosition = Vector3.up * TideController.HighLevel;
            var sheet = Box(level, "Water", new Vector3(150f, 0f, 0f), new Vector3(1000f, 0.01f, 1000f), Glass(Paint("River", "#5E4729", 0.38f), 0.86f), LhanLayers.Ground);
            sheet.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var foam = Group(level, "Foam");
            for (int i = 0; i < 70; i++) Box(foam, "Foam", new Vector3(R(70f, 170f), 0f, R(-36f, 36f)), new Vector3(R(0.8f, 2.4f), 0.01f, R(0.04f, 0.1f)), Paint("Foam", "#DBD1B8"), LhanLayers.Ground);
            foam.gameObject.SetActive(false);

            var ships = new List<Object>();
            foreach (var p in new[]
            {
                new Vector4(174f, 30f, 200f, 1f), new Vector4(170f, -34f, 335f, 1.1f), new Vector4(196f, 52f, 250f, 1.1f), new Vector4(204f, -48f, 285f, 1.2f), new Vector4(236f, 38f, 300f, 1f),
                new Vector4(250f, -36f, 260f, 1.2f), new Vector4(284f, 46f, 280f, 1.2f), new Vector4(300f, -50f, 230f, 1f), new Vector4(330f, 20f, 270f, 1.2f), new Vector4(344f, -18f, 250f, 1.1f), new Vector4(150f, 62f, 220f, 1f)
            }) ships.Add(YuanShip(root, new Vector3(p.x, -1.6f, p.y), p.z, p.w));
            // The two hulls that make the street.
            ships.Add(YuanShip(root, new Vector3(211f, -1f, 19.5f), 88f, 1.6f));
            ships.Add(YuanShip(root, new Vector3(214f, -1f, -19.5f), 272f, 1.6f));
            var boats = new List<Object>();
            foreach (var p in new[] { new Vector3(116f, 48f, 125f), new Vector3(104f, 40f, 110f), new Vector3(132f, 56f, 130f), new Vector3(118f, -46f, 50f), new Vector3(102f, -38f, 65f), new Vector3(136f, -54f, 45f), new Vector3(186f, 27f, 95f), new Vector3(184f, -27f, 85f) })
                boats.Add(SmallBoat(root, new Vector3(p.x, -0.35f, p.y), p.z, red, cloth));
            WarKit.Fire(root, new Vector3(236f, 3f, 38f), 4f, 7, false, 0.9f).name = "BurningShip";

            Scatter(root, -8f, 48f, 4.4f, 9f, bank, Paint("Stone", "#5C5B56"), 0.7f);
            Scatter(root, 156f, 192f, 4.6f, 18f, bank, Paint("Stone", "#5C5B56"));
            Scatter(root, 232f, 262f, 4.6f, 18f, bank, Paint("Stone", "#5C5B56"));
            var far = Group(root, "Far");
            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2f;
                Hill(far, new Vector3(155f + Mathf.Cos(a) * R(230f, 290f), -3f, Mathf.Sin(a) * R(105f, 160f)), R(38f, 56f), R(28f, 52f), Paint("Limestone", "#576954", 0.05f));
            }

            SceneBuilder.SetSerialized(tide, "water", level);
            SceneBuilder.SetSerialized(tide, "foam", foam);
            SceneBuilder.SetSerialized(tide, "ironTips", Paint("IronTip", "#1B1B1F", 0.22f, 0f));
            SceneBuilder.SetSerialized(tide, "stakes", hazard);
            WarKit.Fill(tide, "yuanShips", ships);
            WarKit.Fill(tide, "tranBoats", boats);
        }

        private static void BoatAcross(Transform gate, Material flag, Material cloth)
            => Shape(gate, "Boat", HullMesh(false), Vector3.zero, Vector3.zero, new Vector3(1f, 1.3f, 1.1f), Paint("TranHull", "#5C331F", 0.3f), Paint("Deck", "#805E3B", 0.2f));

        private static void Stakes(Transform parent, IEnumerable<Vector3> tiles, float half)
        {
            var stake = Keep("Stake", LowPoly.Stake);
            foreach (var centre in tiles)
                for (int x = 0; x < 4; x++)
                    for (int z = 0; z < 4; z++)
                    {
                        // They lean west, against ships leaving for the sea in the east.
                        var one = Shape(parent, "Stake", stake, centre + new Vector3((x - half) * 0.95f + R(-0.34f, 0.34f), 0f, (z - half) * 0.95f + R(-0.34f, 0.34f)), Vector3.zero, Vector3.one, Paint("WetWood", "#3D291A", 0.4f), Paint("IronTip", "#1B1B1F", 0.22f, 0f));
                        one.transform.localRotation = Quaternion.Euler(R(-12f, 12f), 0f, R(12f, 30f)) * Quaternion.Euler(0f, R(0f, 60f), 0f);
                    }
        }

        /// <summary>A flat deck to fight on; masts and rigging lean, so it looks stranded.</summary>
        private static void Flagship(Transform root, WarZone last, Material yuan)
        {
            var ship = Group(root, "Flagship");
            var hull = Paint("YuanHull", "#382B24", 0.25f);
            var deck = Paint("Deck", "#805E3B", 0.2f);
            Ground(ship, "Deck", 268f, 301f, -10f, 10f, deck, 0.02f, true, 0.5f);
            Ground(ship, "Ramp", 262f, 269f, -4f, 4f, deck, 0.05f, false, 0.12f);
            for (float x = 270f; x < 301f; x += 2.2f) Ground(ship, "Seam", x, x + 0.06f, -9.6f, 9.6f, hull, 0.03f, false, 0.02f);
            foreach (float s in new[] { 1f, -1f })
            {
                Box(ship, "Side", new Vector3(285f, -0.4f, 10f * s), new Vector3(33f, 2.6f, 0.5f), hull);
                Box(ship, "Rail", new Vector3(285f, 1.35f, 10f * s), new Vector3(33f, 0.14f, 0.3f), deck);
                for (float x = 270f; x <= 300f; x += 3f) Box(ship, "RailPost", new Vector3(x, 1.1f, 10f * s), new Vector3(0.16f, 0.6f, 0.2f), hull);
                Box(ship, "Bow", new Vector3(268.6f, -0.2f, 7.2f * s), new Vector3(0.5f, 2.2f, 5.6f), hull);
                Troop(ship, new Vector3(285f, 0f, 14.5f * s), s > 0f ? 180f : 0f, 8, 2, Paint("TranCloth", "#4D261A"), 1.8f);
            }
            Box(ship, "Stern", new Vector3(303.5f, 1.8f, 0f), new Vector3(4f, 4.4f, 19f), hull);
            Box(ship, "SternDeck", new Vector3(303.5f, 4.1f, 0f), new Vector3(4.6f, 0.2f, 20f), deck);
            Shape(ship, "SternRoof", Keep("Roof", LowPoly.Roof), new Vector3(304f, 6f, 0f), new Vector3(0f, 90f, 0f), new Vector3(12f, 3f, 6f), Paint("RoofTile", "#5A3226"));
            for (float z = -4f; z <= 4f; z += 4f) Box(ship, "Post", new Vector3(303f, 5f, z), new Vector3(0.25f, 2.2f, 0.25f), hull);
            foreach (var p in new[] { new Vector3(278f, 0f, 6.2f), new Vector3(291f, 0f, -6.2f) })
            {
                var mast = Box(ship, "Mast", new Vector3(p.x, 1.6f, p.z), new Vector3(0.8f, 3.2f, 0.8f), Paint("WetWood", "#3D291A", 0.4f), LhanLayers.Cover, true);
                Box(ship, "MastTop", new Vector3(p.x - 1.1f, 8f, p.z + 1.4f), new Vector3(0.6f, 11f, 0.6f), Paint("WetWood", "#3D291A", 0.4f)).transform.localRotation = Quaternion.Euler(14f, 0f, 11f);
                Shape(ship, "Sail", Keep("Sail", () => LowPoly.Sail(6f, 8f)), new Vector3(p.x - 0.7f, 5f, p.z + 1f), new Vector3(14f, 78f, 11f), Vector3.one * 1.1f, Paint("YuanSail", "#8C949E", 0.05f));
            }
            Box(ship, "FallenMast", new Vector3(296f, 0.4f, 6.8f), new Vector3(7f, 0.6f, 0.6f), Paint("WetWood", "#3D291A", 0.4f), LhanLayers.Cover, true).transform.localRotation = Quaternion.Euler(0f, 8f, 0f);
            foreach (float z in new[] { 8.8f, -8.8f }) Brazier(ship, new Vector3(300f, 0f, z));
            last.entry = Gate(root, 269.4f, g => Shields(g, LaneWidth, yuan));
            Strikes(last, false);
        }
    }
}
