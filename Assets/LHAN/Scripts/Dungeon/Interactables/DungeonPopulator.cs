using System;
using System.Collections.Generic;
using LHAN.Combat;
using LHAN.Combat.Loot;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Dungeon.Interactables
{
    /// <summary>Places chests, shop pedestals, special events, portals, NPCs and the boss spawn per §2.17, §2.18, §3.10.</summary>
    public static class DungeonPopulator
    {
        private static readonly string[][] HubNpcQuips =
        {
            new[] { "Pedal harder. Then pedal more.", "I bench-pressed a shieldman once." },
            new[] { "Tall swings: step aside. Wide swings: duck.", "Look at what you want to hit. Eyes are aim." },
            new[] { "Shops take gold. Guards drop gold. Circle of life.", "Thumbs up drinks a potion. Very positive." }
        };

        public const string ShopkeeperQuip = "Coins in, goods out. No refunds.";

        public static void Populate(IReadOnlyList<RoomRuntime> rooms, FloorRecipe recipe, int seed, int floor, HashSet<string> usedEvents)
        {
            if (rooms == null) return;
            usedEvents ??= new HashSet<string>();
            foreach (var room in rooms)
            {
                if (room == null || room.Node == null) continue;
                if (room.Node.Type == RoomType.Spawn && room.Node.TemplateId == "HUB1")
                {
                    PopulateHub(room);
                    continue;
                }
                switch (room.Node.Type)
                {
                    case RoomType.Chest:
                        CreateChest(CenterOf(room), ChestType.Weapon, room.transform);
                        break;
                    case RoomType.Shop:
                        PopulateShop(room, seed, floor);
                        break;
                    case RoomType.Special:
                        PopulateSpecial(room, seed, floor, usedEvents);
                        break;
                    case RoomType.Portal:
                        CreateGate(room, "ExitGate", true);
                        break;
                }
            }
        }

        public static void PopulateHub(RoomRuntime room)
        {
            CreateGate(room, "CourtyardGate", false);
            var manager = RunManager.Instance;
            var heroes = new System.Collections.Generic.List<HeroDef>();
            foreach (var hero in DataCatalog.FindAll<HeroDef>())
                if (hero != null) heroes.Add(hero);
            heroes.Sort((x, y) => x.order.CompareTo(y.order));
            HeroDef played = manager != null && manager.SelectedHero != null ? manager.SelectedHero
                : heroes.Count > 0 ? heroes[0] : null;
            int point = 0;
            foreach (var hero in heroes)
            {
                if (hero == played || point >= room.NpcPoints.Count) continue;
                SpawnHubHero(hero, room.NpcPoints[point++], CenterOf(room), room.transform);
            }
            DressCourtyard(room.transform);
        }

        /// <summary>§3.10: shade trees, benches and stores along the walls; the way from the spawn to the gate stays open.</summary>
        private static void DressCourtyard(Transform room)
        {
            var kit = DungeonKit.Load();
            var random = Rng.For(0, 0, RngStream.Decor, 21);
            void Put(string id, float x, float z, float yaw, float size, Vector3 block)
            {
                var item = kit.Place(id, room, new Vector3(x, 0f, z), yaw, random, size);
                if (item == null || block == Vector3.zero) return;
                item.layer = LhanLayers.Cover;
                var box = item.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, block.y * 0.5f, 0f);
                box.size = block;
            }
            var trunk = new Vector3(0.9f, 3f, 0.9f);
            Put("Tree", -9.5f, 9.5f, 40f, 0.75f, trunk);
            Put("Tree", 9.8f, 9f, 200f, 0.8f, trunk);
            Put("Tree", -10.5f, -7f, 120f, 0.7f, trunk);
            Put("Table", 10.6f, 1.5f, 0f, 1f, new Vector3(2f, 1f, 2f));
            Put("SmallCrate", 10.8f, 4.2f, 15f, 1f, Vector3.one);
            Put("Crates", 11.4f, -6.5f, 8f, 1f, new Vector3(2f, 2f, 2f));
            Put("BarrelCluster", 9f, -11.6f, 0f, 1f, new Vector3(1.9f, 1.8f, 1.6f));
            Put("Shelves", -13.4f, 2f, 90f, 1.1f, new Vector3(2f, 2f, 0.6f));
            Put("BarrelCluster", -12.4f, -1.4f, 30f, 0.9f, new Vector3(1.9f, 1.8f, 1.6f));
            foreach (var at in new[] { new Vector2(-6.5f, 12.6f), new Vector2(6.3f, 12.8f), new Vector2(-12.6f, 6f), new Vector2(12.7f, 6.6f), new Vector2(-12.8f, -11f), new Vector2(5f, -12.9f), new Vector2(-4f, -13f) })
                Put("Bush", at.x, at.y, random.Next(360), 0.8f, Vector3.zero);
            for (int i = 0; i < 26; i++)
            {
                float side = random.Next(2) * 2 - 1, along = (float)random.NextDouble() * 24f - 12f;
                if (i % 2 == 0) Put("Grass", side * (12.6f + (float)random.NextDouble() * 0.9f), along, random.Next(360), 0.8f, Vector3.zero);
                else if (Mathf.Abs(along) > 4.5f) Put("Grass", along, side * (12.6f + (float)random.NextDouble() * 0.9f), random.Next(360), 0.8f, Vector3.zero);
            }
        }

        /// <summary>§3.10: an unplayed hero standing on an N tile.</summary>
        public static Npc SpawnHubHero(HeroDef hero, Vector3 position, Vector3 centre, Transform parent)
        {
            var go = new GameObject("Hero_" + hero.id);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            if (hero.modelPrefab != null)
            {
                var model = UnityEngine.Object.Instantiate(hero.modelPrefab, go.transform, false);
                var animator = model.GetComponentInChildren<Animator>();
                if (animator != null && hero.hubController != null) animator.runtimeAnimatorController = hero.hubController;
            }
            var npc = go.AddComponent<Npc>();
            npc.Hero = hero;
            npc.ConfigureLines(hero.lines);
            Vector3 toCentre = centre - position;
            toCentre.y = 0f;
            if (toCentre.sqrMagnitude > 0.001f) go.transform.rotation = Quaternion.LookRotation(toCentre);
            return npc;
        }

        /// <summary>Swaps the player with a hub hero; the previous hero takes the freed tile.</summary>
        public static void SwapHubHero(Npc npc)
        {
            var manager = RunManager.Instance;
            if (manager == null || npc == null || npc.Hero == null) return;
            HeroDef previous = manager.SelectedHero;
            HeroDef next = npc.Hero;
            Vector3 position = npc.transform.position;
            Transform parent = npc.transform.parent;
            Vector3 centre = parent != null ? parent.position : Vector3.zero;
            npc.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(npc.gameObject);
            manager.SelectHero(next);
            if (previous != null) SpawnHubHero(previous, position, centre, parent);
            LHAN.Audio.AudioManager.Instance?.Play(SfxId.UiConfirm);
        }

        public static Chest CreateChest(Vector3 position, ChestType type, Transform parent = null)
        {
            WorldPrefabs library = WorldPrefabs.Load();
            GameObject prefab = library != null ? (type == ChestType.Gold ? library.goldChest : library.chest) : null;
            if (prefab == null && type == ChestType.Small && library != null) prefab = library.chest;
            GameObject go;
            if (prefab != null)
            {
                go = UnityEngine.Object.Instantiate(prefab, parent);
                go.transform.position = position;
            }
            else
            {
                go = new GameObject(type + "Chest");
                if (parent != null) go.transform.SetParent(parent, true);
                go.transform.position = position + new Vector3(0f, 0.5f, 0f);
                CreateCubeChild(go.transform, "Body", new Vector3(0f, -0.1f, 0f), new Vector3(0.9f, 0.9f, 0.9f),
                    type == ChestType.Gold ? new Color(0.95f, 0.78f, 0.2f) : new Color(0.42f, 0.28f, 0.16f));
            }
            var chest = go.GetComponent<Chest>();
            if (chest == null) chest = go.AddComponent<Chest>();
            chest.Configure(type);
            return chest;
        }

        /// <summary>
        /// The way out: a walled gate on a side without a doorway, across from where the player comes in (§3.6, §3.10).
        /// Its origin is the slab in front of the door.
        /// </summary>
        public static DungeonPortal CreateGate(RoomRuntime room, string objectName, bool leavesFloor)
        {
            var node = room.Node;
            int side = 0;
            for (int d = 0; d < 4; d++) if (node.Door[d]) { side = (d + 2) % 4; break; }
            for (int tries = 0; tries < 4 && node.Door[side]; tries++) side = (side + 1) % 4;
            var outward = Quaternion.Euler(0f, side * 90f, 0f);
            float reach = room.Interior.extents.x - 2.6f;
            var go = UnityEngine.Object.Instantiate(DungeonKit.Load().exitGate, room.transform);
            go.transform.SetPositionAndRotation(new Vector3(room.Interior.center.x, 0f, room.Interior.center.z) + outward * Vector3.forward * reach, outward);
            go.name = objectName;
            if (leavesFloor) return go.AddComponent<DungeonPortal>();
            go.AddComponent<StartPortal>();
            return null;
        }

        public static void PopulateShop(RoomRuntime room, int seed, int floor)
        {
            var random = Rng.For(seed, floor, RngStream.Loot, 900 + room.Node.Id);
            var weapons = FindAssets<WeaponDef>();
            var potions = FindAssets<ConsumableDef>();
            var boons = FindAssets<BoonDef>();

            var points = new List<Vector3>(room.PedestalPoints);
            Vector3 centre = CenterOf(room);
            while (points.Count < 4)
            {
                float angle = (points.Count - 4) * 90f * Mathf.Deg2Rad;
                points.Add(centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 3f);
            }

            // Slot 1: weapon by floor rarity table; prices Common 25 / Rare 45 / Epic 70.
            Rarity weaponRarity = LootResolver.RollWeaponRarity(floor, random);
            var weapon = PickOfRarity(weapons, weaponRarity, random) ?? PickOfRarity(weapons, Rarity.Common, random) ?? LootResolver.Choose(weapons, random);
            int weaponPrice = weaponRarity == Rarity.Common ? 25 : weaponRarity == Rarity.Rare ? 45 : 70;
            var slot1 = CreatePedestal(points[0], 0, room.transform);
            if (weapon != null) slot1.SetOffer(weapon, weaponPrice);

            // Slot 2: Red Potion, 15 gold.
            var red = FindPotion(potions, "c_red_potion") ?? LootResolver.Choose(potions, random);
            var slot2 = CreatePedestal(points[1], 1, room.transform);
            if (red != null) slot2.SetOffer(red, 15);

            // Slot 3: Green Potion, 15 gold.
            var randomPotion = FindPotion(potions, "c_green_potion") ?? LootResolver.Choose(potions, random);
            var slot3 = CreatePedestal(points[2], 2, room.transform);
            if (randomPotion != null) slot3.SetOffer(randomPotion, 15);

            // Slot 4: random Common/Rare boon.
            var slot4 = CreatePedestal(points[3], 3, room.transform);
            var pool = new List<BoonDef>();
            foreach (var boon in boons)
                if (boon != null && (boon.rarity == Rarity.Common || boon.rarity == Rarity.Rare)) pool.Add(boon);
            var boonPick = pool.Count > 0 ? pool[random.Next(pool.Count)] : null;
            if (boonPick != null) slot4.SetOffer(boonPick, 60);

            // Shopkeeper NPC quip.
            WorldPrefabs library = WorldPrefabs.Load();
            GameObject keeper = library != null && library.shopkeeper != null
                ? UnityEngine.Object.Instantiate(library.shopkeeper, room.transform)
                : new GameObject("Shopkeeper");
            keeper.name = "Shopkeeper";
            keeper.transform.position = centre;
            var keeperNpc = keeper.GetComponent<Npc>();
            if (keeperNpc == null) keeperNpc = keeper.AddComponent<Npc>();
            keeperNpc.Configure(ShopkeeperQuip);
            Vector3 toPlayer = centre - room.transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.001f) keeper.transform.rotation = Quaternion.LookRotation(toPlayer);
        }

        public static ShopPedestal CreatePedestal(Vector3 position, int index, Transform parent = null)
        {
            var root = new GameObject("ShopPedestal_" + index);
            if (parent != null) root.transform.SetParent(parent, true);
            root.transform.position = position;
            WorldPrefabs library = WorldPrefabs.Load();
            if (library != null && library.shopPedestal != null)
            {
                GameObject visual = UnityEngine.Object.Instantiate(library.shopPedestal, root.transform);
                visual.name = "Visual";
                visual.transform.localPosition = Vector3.zero;
                foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = true;
            }
            else
            {
                CreateCubeChild(root.transform, "Table", new Vector3(0f, 0.45f, 0f), new Vector3(1.1f, 0.9f, 1.1f), new Color(0.36f, 0.29f, 0.22f));
                CreateCubeChild(root.transform, "Item", new Vector3(0f, 1.7f, 0f), new Vector3(0.35f, 0.35f, 0.35f), new Color(1f, 0.85f, 0.3f));
            }
            var pedestal = root.AddComponent<ShopPedestal>();
            // §2.17: price label above the pedestal.
            pedestal.SetLabel(LHAN.UI.WorldLabel.Create(root.transform, "ItemLabel", new Vector3(0f, 2.5f, 0f),
                string.Empty, 30, new Color(1f, 0.9f, 0.5f), new Vector2(360f, 120f)));
            return pedestal;
        }

        public static EventObject PopulateSpecial(RoomRuntime room, int seed, int floor, HashSet<string> usedEvents)
        {
            var events = FindAssets<SpecialEventDef>();
            if (events.Length == 0) return null;
            var random = Rng.For(seed, floor, RngStream.Layout, 700 + room.Node.Id);
            var unused = new List<SpecialEventDef>();
            foreach (var def in events)
                if (def != null && !usedEvents.Contains(def.id)) unused.Add(def);
            var pool = unused.Count > 0 ? unused : new List<SpecialEventDef>(events);
            int total = 0;
            foreach (var def in pool) if (def != null) total += Mathf.Max(0, def.weight);
            SpecialEventDef chosen = null;
            if (total > 0)
            {
                int roll = random.Next(total);
                foreach (var def in pool)
                {
                    if (def == null) continue;
                    roll -= Mathf.Max(0, def.weight);
                    if (roll < 0) { chosen = def; break; }
                }
            }
            chosen ??= pool[random.Next(pool.Count)];
            if (chosen == null) return null;
            usedEvents.Add(chosen.id);
            room.Node.EventId = chosen.id;

            Vector3 position = room.CentreAnchor != Vector3.zero ? room.CentreAnchor : CenterOf(room);
            var go = new GameObject("Event_" + chosen.id);
            go.transform.SetParent(room.transform, true);
            go.transform.position = position;
            if (chosen.centrepiecePrefab != null)
            {
                GameObject centrepiece = UnityEngine.Object.Instantiate(chosen.centrepiecePrefab, go.transform);
                centrepiece.name = "Centrepiece";
                centrepiece.transform.localPosition = Vector3.zero;
            }
            else
            {
                CreateCubeChild(go.transform, "Centrepiece", new Vector3(0f, 0.5f, 0f), new Vector3(1.4f, 1.0f, 1.4f), new Color(0.55f, 0.32f, 0.45f));
            }
            LHAN.UI.WorldLabel.Create(go.transform, "EventName", new Vector3(0f, 2.0f, 0f), chosen.displayName,
                30, new Color(1f, 0.85f, 0.4f), new Vector2(420f, 90f));
            var eventObject = go.AddComponent<EventObject>();
            eventObject.Configure(chosen, null);
            eventObject.EventTriggered += kind =>
            {
                if (kind == SpecialEventKind.Ambush) RunManager.Instance?.NotifyAmbush(room);
            };
            return eventObject;
        }

        private static T[] FindAssets<T>() where T : UnityEngine.Object
        {
            var all = DataCatalog.FindAll<T>();
            var list = new List<T>(all.Length);
            foreach (var item in all)
                if (item != null) list.Add(item);
            return list.ToArray();
        }

        private static T PickOfRarity<T>(T[] items, Rarity rarity, System.Random random) where T : UnityEngine.Object
        {
            var filtered = new List<T>();
            foreach (var item in items)
            {
                if (item is WeaponDef weapon && weapon.rarity == rarity) filtered.Add(item);
            }
            return filtered.Count == 0 ? null : filtered[random.Next(filtered.Count)];
        }

        private static ConsumableDef FindPotion(ConsumableDef[] potions, string id)
        {
            foreach (var potion in potions)
                if (potion != null && potion.id == id) return potion;
            return null;
        }

        private static Vector3 CenterOf(RoomRuntime room)
            => room.CentreAnchor != Vector3.zero
                ? room.CentreAnchor
                : new Vector3(room.Interior.center.x, 0f, room.Interior.center.z);

        private static GameObject CreateCubeChild(Transform parent, string name, Vector3 localPosition, Vector3 scale, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            var filter = go.AddComponent<MeshFilter>();
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            filter.sharedMesh = cube.GetComponent<MeshFilter>().sharedMesh;
            var cubeCollider = cube.GetComponent<Collider>();
            if (Application.isPlaying) UnityEngine.Object.Destroy(cube); else UnityEngine.Object.DestroyImmediate(cube);
            if (cubeCollider != null) { }
            var renderer = go.AddComponent<MeshRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var material = new Material(shader) { color = color };
            renderer.sharedMaterial = material;
            return go;
        }
    }
}
