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
            new[] { "Open palm, hold, release. Magic is just patience.", "Point to shoot. Pointing is rude, but effective." },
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
                        CreatePortal(room, "DungeonPortal", true);
                        break;
                }
            }
        }

        public static void PopulateHub(RoomRuntime room)
        {
            CreatePortal(room, "StartPortal", false);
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
            // §3.10: stone plaque with best time and win count (world-space TMP text).
            Vector3 centre = CenterOf(room);
            LHAN.UI.HubPlaque.Create(room.transform, centre + new Vector3(-6f, 0f, 2.5f), centre);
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

        public static DungeonPortal CreatePortal(RoomRuntime room, string objectName, bool dungeonPortal)
        {
            Vector3 position = room.PortalPoints.Count > 0 ? room.PortalPoints[0] : CenterOf(room);
            WorldPrefabs library = WorldPrefabs.Load();
            GameObject go;
            if (library != null && library.portal != null)
            {
                go = UnityEngine.Object.Instantiate(library.portal, room.transform);
                go.transform.position = position;
            }
            else
            {
                go = new GameObject(objectName);
                go.transform.SetParent(room.transform, true);
                go.transform.position = position;
                CreateCubeChild(go.transform, "Visual", new Vector3(0f, 1.2f, 0f), new Vector3(1.2f, 2.4f, 1.2f), new Color(0.1f, 0.55f, 1f));
                var lightObject = new GameObject("PortalLight");
                lightObject.transform.SetParent(go.transform, false);
                lightObject.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(0.1f, 0.55f, 1f);
                light.intensity = 4f;
                light.range = 6f;
            }
            go.name = objectName;
            if (dungeonPortal)
            {
                var portal = go.GetComponent<DungeonPortal>();
                if (portal == null) portal = go.AddComponent<DungeonPortal>();
                return portal;
            }
            if (go.GetComponent<StartPortal>() == null) go.AddComponent<StartPortal>();
            return null;
        }

        public static void PopulateShop(RoomRuntime room, int seed, int floor)
        {
            var random = Rng.For(seed, floor, RngStream.Loot, 900 + room.Node.Id);
            var weapons = FindAssets<WeaponDef>();
            var spells = FindAssets<SpellDef>();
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

            // Slot 3: random potion (Blue 50 / Green 50), 15 gold.
            string potionId = random.Next(2) == 0 ? "c_blue_potion" : "c_green_potion";
            var randomPotion = FindPotion(potions, potionId) ?? LootResolver.Choose(potions, random);
            var slot3 = CreatePedestal(points[2], 2, room.transform);
            if (randomPotion != null) slot3.SetOffer(randomPotion, 15);

            // Slot 4: Spell (50 %) or random Common/Rare boon (50 %).
            var slot4 = CreatePedestal(points[3], 3, room.transform);
            if (random.Next(2) == 0)
            {
                var spell = LootResolver.Choose(spells, random);
                if (spell != null) slot4.SetOffer(spell, spell.rarity == Rarity.Epic ? 55 : 40);
            }
            else
            {
                var pool = new List<BoonDef>();
                foreach (var boon in boons)
                    if (boon != null && (boon.rarity == Rarity.Common || boon.rarity == Rarity.Rare)) pool.Add(boon);
                var boonPick = pool.Count > 0 ? pool[random.Next(pool.Count)] : null;
                if (boonPick != null) slot4.SetOffer(boonPick, 60);
            }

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
