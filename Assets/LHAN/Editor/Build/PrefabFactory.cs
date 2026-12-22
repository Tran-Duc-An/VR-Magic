using System;
using System.Collections.Generic;
using System.IO;
using LHAN.Audio;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon.Interactables;
using LHAN.Player;
using LHAN.Tracking;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools
{
    public static class PrefabFactory
    {
        private const string PrefabRoot = "Assets/LHAN/Prefabs";
        private const string PlayerPrefabPath = PrefabRoot + "/Player/CrankKnight.prefab";
        private const string ModelRoot = "Assets/LHAN/Imported/Models/";
        private const string KnightModelPath = ModelRoot + "Characters/Knight.fbx";

        private static readonly Dictionary<string, string> PackFolders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Dungeon", "Dungeon" }, { "Adventurers", "Adventurers" }, { "Skeletons", "Skeletons" },
            { "FantasyWeapons", "FantasyWeapons" }, { "Halloween", "Halloween" }, { "Holiday", "Holiday" },
            { "Board Game", "BoardGame" }, { "BoardGame", "BoardGame" }, { "Resource", "Resource" }
        };

        [MenuItem("LHAN/Build/Rebuild Prefabs")]
        public static void RebuildAll()
        {
            EnsureFolder(PrefabRoot);
            AnimatorFactory.RebuildAll();
            BuildPlayerPrefab();
            BuildEnemyPrefabs();
            BuildBossPrefabs();
            BuildWeaponPrefabs();
            BuildPickupPrefabs();
            BuildNpcPrefabs();
            BuildHeroPrefabs();
            BuildInteractablePrefabs();
            BuildEventPrefabs();
            BuildWorldPrefabsAsset();
            AssignPrefabReferences();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LHAN] Rebuilt prefabs.");
        }

        public static GameObject BuildPlayerPrefab()
        {
            EnsureFolder(PrefabRoot + "/Player");

            var go = new GameObject("CrankKnight");
            go.tag = "Player";

            var character = go.AddComponent<CharacterController>();
            character.height = 1.8f;
            character.radius = 0.35f;
            character.center = new Vector3(0f, 0.9f, 0f);
            character.stepOffset = 0.3f;
            character.slopeLimit = 35f;
            character.skinWidth = 0.05f;

            var controller = go.AddComponent<PlayerController>();
            var vitals = go.AddComponent<PlayerVitals>();
            var inventory = go.AddComponent<Inventory>();
            var weaponRunner = go.AddComponent<WeaponRunner>();
            var spellCaster = go.AddComponent<SpellCaster>();
            var armMirror = go.AddComponent<ArmMirror>();
            var stateMachine = go.AddComponent<PlayerStateMachine>();
            var heroSkill = go.AddComponent<HeroSkill>();
            var aimResolver = go.AddComponent<AimResolver>();
            var gestureRouter = go.AddComponent<GestureRouter>();
            var weaponVisual = go.AddComponent<WeaponVisual>();

            var animator = go.GetComponent<Animator>();
            SetSerialized(stateMachine, "controller", controller);
            SetSerialized(stateMachine, "vitals", vitals);
            SetSerialized(stateMachine, "heroSkill", heroSkill);
            SetSerialized(stateMachine, "weaponRunner", weaponRunner);
            SetSerialized(stateMachine, "spellCaster", spellCaster);
            SetSerialized(gestureRouter, "stateMachine", stateMachine);
            SetSerialized(gestureRouter, "weaponRunner", weaponRunner);
            SetSerialized(gestureRouter, "spellCaster", spellCaster);
            SetSerialized(gestureRouter, "inventory", inventory);
            SetSerialized(gestureRouter, "heroSkill", heroSkill);
            SetSerialized(gestureRouter, "vitals", vitals);
            SetSerialized(weaponRunner, "inventory", inventory);
            SetSerialized(weaponRunner, "aimResolver", aimResolver);
            SetSerialized(spellCaster, "inventory", inventory);
            SetSerialized(spellCaster, "aimResolver", aimResolver);
            SetSerialized(heroSkill, "weaponRunner", weaponRunner);
            SetSerialized(heroSkill, "inventory", inventory);

            // §4.3: player uses the imported KayKit Knight model.
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            GameObject knight = InstantiateModel(KnightModelPath, visual, "Knight");
            Animator modelAnimator = null;
            Transform rightShoulder = null, leftShoulder = null, rightUpperarm = null, leftUpperarm = null;
            Transform rightLowerarm = null, leftLowerarm = null, rightWrist = null, leftWrist = null;
            Transform rightHand = null, leftHand = null, rightHandSlot = null, leftHandSlot = null;
            if (knight != null)
            {
                modelAnimator = knight.GetComponent<Animator>();
                if (modelAnimator == null) modelAnimator = knight.AddComponent<Animator>();
                modelAnimator.avatar = LoadKnightAvatar();
                modelAnimator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorFactory.PlayerControllerPath);
                modelAnimator.applyRootMotion = false;
                modelAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rightUpperarm = FindDeep(knight.transform, "upperarm.r");
                rightLowerarm = FindDeep(knight.transform, "lowerarm.r");
                rightWrist = FindDeep(knight.transform, "wrist.r");
                rightHand = FindDeep(knight.transform, "hand.r");
                rightHandSlot = FindDeep(knight.transform, "handslot.r");
                leftUpperarm = FindDeep(knight.transform, "upperarm.l");
                leftLowerarm = FindDeep(knight.transform, "lowerarm.l");
                leftWrist = FindDeep(knight.transform, "wrist.l");
                leftHand = FindDeep(knight.transform, "hand.l");
                leftHandSlot = FindDeep(knight.transform, "handslot.l");
                rightShoulder = rightUpperarm;
                leftShoulder = leftUpperarm;
            }
            Transform glowRight = CreateGlow(rightHandSlot, "HandGlowRight");
            Transform glowLeft = CreateGlow(leftHandSlot, "HandGlowLeft");

            SetSerialized(armMirror, "animator", modelAnimator);
            SetSerialized(armMirror, "rightShoulder", rightShoulder);
            SetSerialized(armMirror, "leftShoulder", leftShoulder);
            SetSerialized(armMirror, "rightUpperarm", rightUpperarm);
            SetSerialized(armMirror, "rightLowerarm", rightLowerarm);
            SetSerialized(armMirror, "rightWrist", rightWrist);
            SetSerialized(armMirror, "rightHand", rightHand);
            SetSerialized(armMirror, "leftUpperarm", leftUpperarm);
            SetSerialized(armMirror, "leftLowerarm", leftLowerarm);
            SetSerialized(armMirror, "leftWrist", leftWrist);
            SetSerialized(armMirror, "leftHand", leftHand);
            SetSerialized(armMirror, "rightHandSlot", rightHandSlot);
            SetSerialized(armMirror, "leftHandSlot", leftHandSlot);
            SetSerialized(armMirror, "handGlowRight", glowRight);
            SetSerialized(armMirror, "handGlowLeft", glowLeft);

            SetSerialized(controller, "animator", modelAnimator);
            SetSerialized(weaponRunner, "animator", modelAnimator);
            SetSerialized(weaponRunner, "firePoint", rightHandSlot);
            SetSerialized(spellCaster, "animator", modelAnimator);
            SetSerialized(spellCaster, "castPoint", rightHandSlot);
            SetSerialized(weaponVisual, "inventory", inventory);
            SetSerialized(weaponVisual, "rightHandSlot", rightHandSlot);
            SetSerialized(weaponVisual, "leftHandSlot", leftHandSlot);

            var health = go.AddComponent<Health>();
            health.Configure(Team.Player, 6, 4, 180);
            SetSerialized(vitals, "health", health);

            // §2.7 start loadout: Rusty Sword, Apprentice Wand, Ember Burst, 1 Red Potion.
            SetSerialized(inventory, "health", health);
            SetSerialized(inventory, "activeWeapon", LoadAsset<WeaponDef>("Assets/LHAN/ScriptableObjects/Weapons/w_rusty_sword.asset"));
            SetSerialized(inventory, "secondaryWeapon", LoadAsset<WeaponDef>("Assets/LHAN/ScriptableObjects/Weapons/w_appr_wand.asset"));
            SetSerialized(inventory, "spell", LoadAsset<SpellDef>("Assets/LHAN/ScriptableObjects/Spells/s_ember_burst.asset"));
            SetSerialized(inventory, "potion", LoadAsset<ConsumableDef>("Assets/LHAN/ScriptableObjects/Consumables/c_red_potion.asset"));
            SetSerialized(inventory, "potionCount", 1);
            SetSerialized(inventory, "gold", 0);

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PlayerPrefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void BuildEnemyPrefabs()
        {
            EnsureFolder(PrefabRoot + "/Enemies");
            foreach (EnemyDef def in LoadAllAssets<EnemyDef>("Assets/LHAN/ScriptableObjects/Enemies"))
            {
                string path = PrefabRoot + "/Enemies/" + def.id + ".prefab";
                var root = new GameObject(def.id);
                LhanLayers.SetRecursive(root, LhanLayers.Enemy);
                root.transform.localScale = Vector3.one * Mathf.Max(0.1f, def.scale);

                var health = root.AddComponent<Health>();
                var statuses = root.AddComponent<StatusEffects>();
                var attacks = root.AddComponent<EnemyAttacks>();
                var brain = root.AddComponent<EnemyBrain>();

                bool character = !string.IsNullOrEmpty(def.modelKey) && !def.modelKey.Contains("/");
                string modelPath = ResolveModelPath(def.modelKey);
                GameObject model = InstantiateModel(modelPath, root.transform, modelPath != null ? Path.GetFileNameWithoutExtension(modelPath) : "Model");
                Animator animator = null;
                if (model != null && character)
                {
                    animator = AttachAnimator(model, AnimatorFactory.EnemyOverridePath(def.id));
                    AttachProp(def.rightHandProp, model.transform, "handslot.r", "Skeletons");
                    AttachProp(def.leftHandProp, model.transform, "handslot.l", "Skeletons");
                }

                if (character)
                {
                    var capsule = root.AddComponent<CapsuleCollider>();
                    capsule.height = 1.8f;
                    capsule.radius = 0.4f;
                    capsule.center = new Vector3(0f, 0.9f, 0f);
                }
                else
                {
                    var box = root.AddComponent<BoxCollider>();
                    box.size = new Vector3(0.9f, 1.0f, 0.9f);
                    box.center = new Vector3(0f, 0.5f, 0f);
                }

                var aimPoint = new GameObject("AimPoint");
                aimPoint.transform.SetParent(root.transform, false);
                aimPoint.transform.localPosition = new Vector3(0f, 1.1f, 0f);

                SetSerialized(brain, "aimPoint", aimPoint.transform);
                SetSerialized(brain, "health", health);
                SetSerialized(brain, "statuses", statuses);
                SetSerialized(brain, "attacks", attacks);
                SetSerialized(brain, "animator", animator);

                PrefabUtility.SaveAsPrefabAsset(root, path);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BuildBossPrefabs()
        {
            EnsureFolder(PrefabRoot + "/Bosses");
            foreach (BossDef def in LoadAllAssets<BossDef>("Assets/LHAN/ScriptableObjects/Bosses"))
            {
                string path = PrefabRoot + "/Bosses/" + def.id + ".prefab";
                var root = new GameObject(def.id);
                LhanLayers.SetRecursive(root, LhanLayers.Enemy);
                root.transform.localScale = Vector3.one * Mathf.Max(0.1f, def.modelScale);

                var health = root.AddComponent<Health>();
                var statuses = root.AddComponent<StatusEffects>();
                BossBrain brain = def.id.Contains("hexley") ? (BossBrain)root.AddComponent<HexleyBrain>() : root.AddComponent<RattlebonesBrain>();

                bool character = !string.IsNullOrEmpty(def.modelKey) && !def.modelKey.Contains("/");
                string modelPath = ResolveModelPath(def.modelKey);
                GameObject model = InstantiateModel(modelPath, root.transform, modelPath != null ? Path.GetFileNameWithoutExtension(modelPath) : "Model");
                if (model != null && character)
                {
                    AttachAnimator(model, AnimatorFactory.EnemyOverridePath(def.id));
                    AttachProp(def.rightHandProp, model.transform, "handslot.r", "Skeletons");
                    AttachProp(def.leftHandProp, model.transform, "handslot.l", "Skeletons");
                }

                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.height = 1.8f;
                capsule.radius = 0.5f;
                capsule.center = new Vector3(0f, 0.9f, 0f);

                var aimPoint = new GameObject("AimPoint");
                aimPoint.transform.SetParent(root.transform, false);
                aimPoint.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                SetSerialized(brain, "aimPoint", aimPoint.transform);
                SetSerialized(brain, "health", health);
                SetSerialized(brain, "statuses", statuses);

                PrefabUtility.SaveAsPrefabAsset(root, path);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BuildWeaponPrefabs()
        {
            EnsureFolder(PrefabRoot + "/Weapons");
            foreach (WeaponDef def in LoadAllAssets<WeaponDef>("Assets/LHAN/ScriptableObjects/Weapons"))
            {
                string modelPath = ResolveModelPath(def.modelKey);
                if (modelPath == null) continue;

                // Held version.
                var heldRoot = new GameObject(def.id + "_Held");
                InstantiateModel(modelPath, heldRoot.transform, "Model");
                PrefabUtility.SaveAsPrefabAsset(heldRoot, PrefabRoot + "/Weapons/" + def.id + "_Held.prefab");
                UnityEngine.Object.DestroyImmediate(heldRoot);

                // World pickup version (fitted to ~0.65 m).
                var pickupRoot = new GameObject(def.id);
                GameObject model = InstantiateModel(modelPath, pickupRoot.transform, "Model");
                if (model != null)
                {
                    Bounds bounds = ComputeBounds(model);
                    float maxExtent = Mathf.Max(0.01f, Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)));
                    float fit = Mathf.Min(1f, 0.65f / maxExtent);
                    model.transform.localScale *= fit;
                    var collider = pickupRoot.AddComponent<BoxCollider>();
                    collider.center = bounds.center * fit;
                    collider.size = bounds.size * fit;
                }
                PrefabUtility.SaveAsPrefabAsset(pickupRoot, PrefabRoot + "/Weapons/" + def.id + ".prefab");
                UnityEngine.Object.DestroyImmediate(pickupRoot);
            }
        }

        private static void BuildPickupPrefabs()
        {
            EnsureFolder(PrefabRoot + "/Pickups");
            EnsureFolder("Assets/LHAN/Art/Materials");

            // Gold coin: Dungeon/coin, 1.5x spin.
            var coin = new GameObject("Coin");
            GameObject coinModel = InstantiateModel(ResolveModelPath("Dungeon/coin"), coin.transform, "Model");
            if (coinModel != null) coinModel.transform.localScale *= 1.5f;
            var coinCollider = coin.AddComponent<SphereCollider>();
            coinCollider.radius = 0.35f;
            coinCollider.isTrigger = true;
            PrefabUtility.SaveAsPrefabAsset(coin, PrefabRoot + "/Pickups/Coin.prefab");
            UnityEngine.Object.DestroyImmediate(coin);

            CreateOrbPrefab("EnergyOrb", new Color(0x0A / 255f, 0x84 / 255f, 0xFF / 255f));
            CreateOrbPrefab("HpOrb", new Color(0xFF / 255f, 0x45 / 255f, 0x3A / 255f));

            // Potions: Dungeon bottles, 0.6x scale (§2.13).
            NormalizePotionPrefab("c_red_potion", "Dungeon/bottle_A_labeled_brown", new Color(1f, 0.27f, 0.23f));
            NormalizePotionPrefab("c_blue_potion", "Dungeon/bottle_C_brown", new Color(0.04f, 0.52f, 1f));
            NormalizePotionPrefab("c_green_potion", "Dungeon/bottle_B_green", new Color(0.19f, 0.8f, 0.35f));
        }

        private static void CreateOrbPrefab(string name, Color color)
        {
            var root = new GameObject(name);
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "Orb";
            orb.transform.SetParent(root.transform, false);
            orb.transform.localScale = Vector3.one * 0.24f;
            var collider = orb.GetComponent<SphereCollider>();
            if (collider != null) collider.isTrigger = true;
            var renderer = orb.GetComponent<Renderer>();
            renderer.sharedMaterial = CreateOrUpdateMaterial("Assets/LHAN/Art/Materials/LHAN_" + name + ".mat", color, 2.2f);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabRoot + "/Pickups/" + name + ".prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void NormalizePotionPrefab(string id, string modelKey, Color tint)
        {
            var root = new GameObject(id);
            GameObject model = InstantiateModel(ResolveModelPath(modelKey), root.transform, "Model");
            if (model != null) model.transform.localScale *= 0.6f;
            var collider = root.AddComponent<SphereCollider>();
            collider.radius = 0.3f;
            collider.center = new Vector3(0f, 0.25f, 0f);
            collider.isTrigger = true;
            var lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = tint;
            light.intensity = 1.2f;
            light.range = 1.8f;
            light.shadows = LightShadows.None;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabRoot + "/Pickups/Potion_" + id + ".prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void BuildNpcPrefabs()
        {
            EnsureFolder(PrefabRoot + "/NPC");
            foreach (string character in new[] { "Barbarian", "Mage", "Ranger", "Rogue", "Rogue_Hooded" })
            {
                var root = new GameObject(character);
                root.AddComponent<Npc>();
                string modelPath = ModelRoot + "Characters/" + character + ".fbx";
                GameObject model = InstantiateModel(modelPath, root.transform, character);
                if (model != null) AttachAnimator(model, AnimatorFactory.NpcControllerPath);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabRoot + "/NPC/" + character + ".prefab");
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>GDD §4.3: one model-only prefab per hero, swapped under the player's Visual and used in the Hub.</summary>
        [MenuItem("LHAN/Build/Rebuild Heroes")]
        public static void RebuildHeroes()
        {
            BuildHeroPrefabs();
            BuildDataCatalog();
            AssetDatabase.SaveAssets();
            Debug.Log("[LHAN] Rebuilt hero prefabs.");
        }

        private static void BuildHeroPrefabs()
        {
            EnsureFolder(PrefabRoot + "/Heroes");
            foreach (HeroDef hero in LoadAllAssets<HeroDef>("Assets/LHAN/ScriptableObjects/Heroes"))
            {
                string character = hero.id == "h_knight" ? "Knight" : char.ToUpperInvariant(hero.id[2]) + hero.id.Substring(3);
                var root = new GameObject(hero.id);
                string modelPath = ModelRoot + "Characters/" + character + ".fbx";
                GameObject model = InstantiateModel(modelPath, root.transform, "Rig");
                if (model != null) AttachAnimator(model, AnimatorFactory.PlayerControllerPath);
                hero.modelPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabRoot + "/Heroes/" + hero.id + ".prefab");
                hero.hubController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorFactory.NpcControllerPath);
                EditorUtility.SetDirty(hero);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BuildInteractablePrefabs()
        {
            EnsureFolder(PrefabRoot + "/Interactables");

            BuildPropPrefab("Chest", "Dungeon/chest", new Vector3(0.9f, 0.8f, 0.8f), new Vector3(0f, 0.4f, 0f));
            BuildPropPrefab("GoldChest", "Dungeon/chest_gold", new Vector3(0.95f, 0.85f, 0.85f), new Vector3(0f, 0.42f, 0f));

            // Shop pedestal: Dungeon/table_small + floating ItemAnchor 1.0 m above (§2.17).
            var pedestal = new GameObject("ShopPedestal");
            InstantiateModel(ResolveModelPath("Dungeon/table_small"), pedestal.transform, "Table");
            var pedestalCollider = pedestal.AddComponent<BoxCollider>();
            pedestalCollider.size = new Vector3(1.1f, 0.9f, 1.1f);
            pedestalCollider.center = new Vector3(0f, 0.45f, 0f);
            var anchor = new GameObject("ItemAnchor");
            anchor.transform.SetParent(pedestal.transform, false);
            anchor.transform.localPosition = new Vector3(0f, 1.7f, 0f);
            PrefabUtility.SaveAsPrefabAsset(pedestal, PrefabRoot + "/Interactables/ShopPedestal.prefab");
            UnityEngine.Object.DestroyImmediate(pedestal);

            // Portal: ring of 8 candles + purple swirl disc + point light #AF52DE (§4.8 gap).
            var portal = new GameObject("Portal");
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 2f / 8f;
                InstantiateModel(ResolveModelPath("Dungeon/candle_lit"), portal.transform, "Candle",
                    new Vector3(Mathf.Cos(angle) * 1.6f, 0f, Mathf.Sin(angle) * 1.6f));
            }
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "SwirlDisc";
            disc.transform.SetParent(portal.transform, false);
            disc.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            disc.transform.localScale = new Vector3(2.8f, 0.02f, 2.8f);
            var discCollider = disc.GetComponent<Collider>();
            if (discCollider != null) UnityEngine.Object.DestroyImmediate(discCollider);
            var purple = new Color(0xAF / 255f, 0x52 / 255f, 0xDE / 255f);
            disc.GetComponent<Renderer>().sharedMaterial = CreateOrUpdateMaterial("Assets/LHAN/Art/Materials/LHAN_Portal.mat", purple, 2.4f);
            var lightGo = new GameObject("PortalLight");
            lightGo.transform.SetParent(portal.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = purple;
            light.intensity = 8f;
            light.range = 8f;
            light.shadows = LightShadows.None;
            PrefabUtility.SaveAsPrefabAsset(portal, PrefabRoot + "/Interactables/Portal.prefab");
            UnityEngine.Object.DestroyImmediate(portal);
        }

        private static void BuildPropPrefab(string name, string modelKey, Vector3 colliderSize, Vector3 colliderCenter)
        {
            var root = new GameObject(name);
            InstantiateModel(ResolveModelPath(modelKey), root.transform, "Model");
            var collider = root.AddComponent<BoxCollider>();
            collider.size = colliderSize;
            collider.center = colliderCenter;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabRoot + "/Interactables/" + name + ".prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void BuildEventPrefabs()
        {
            EnsureFolder(PrefabRoot + "/Interactables");
            foreach (SpecialEventDef def in LoadAllAssets<SpecialEventDef>("Assets/LHAN/ScriptableObjects/Events"))
            {
                var root = new GameObject("Event_" + def.id);
                string key = def.centrepieceKey ?? string.Empty;
                var placements = new List<(string pack, string model, int count, float offset)>();
                string currentPack = "Dungeon";
                foreach (string rawChunk in key.Split(new[] { ',', '+' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string chunk = rawChunk.Trim();
                    if (chunk.Length == 0) continue;
                    string first = chunk.Split(new[] { ' ', '\t' }[0], StringSplitOptions.RemoveEmptyEntries)[0];
                    string pack = currentPack;
                    string model = first;
                    if (first.Contains("/"))
                    {
                        int slash = first.IndexOf('/');
                        pack = NormalizePackName(first.Substring(0, slash));
                        model = first.Substring(slash + 1);
                    }
                    if (string.IsNullOrEmpty(model) || model == "on" || model == "point" || model.StartsWith("blue")) continue;
                    if (ResolveModelPath(pack + "/" + model) == null) continue;
                    int count = 1;
                    int times = chunk.IndexOf('\u00d7');
                    if (times >= 0 && int.TryParse(chunk.Substring(times + 1).Trim(), out int parsed)) count = Mathf.Clamp(parsed, 1, 8);
                    currentPack = pack;
                    placements.Add((pack, model, count, placements.Count * 1.2f));
                }
                int index = 0;
                foreach (var placement in placements)
                {
                    for (int c = 0; c < placement.count; c++)
                    {
                        float angle = placement.count > 1 ? (Mathf.PI * 2f * c / placement.count) : 0f;
                        float radius = placement.count > 1 ? 0.9f : 0f;
                        Vector3 local = placement.count > 1
                            ? new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius)
                            : new Vector3(0f, 0f, index * 0.9f);
                        GameObject model = InstantiateModel(ResolveModelPath(placement.pack + "/" + placement.model), root.transform, placement.model, local);
                        if (model != null && placement.model == "D20") model.transform.localScale *= 4f;
                        index++;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, PrefabRoot + "/Interactables/Event_" + def.id + ".prefab");
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void BuildWorldPrefabsAsset()
        {
            EnsureFolder("Assets/LHAN/Resources");
            EnsureFolder("Assets/LHAN/Resources/LHAN");
            const string path = "Assets/LHAN/Resources/LHAN/WorldPrefabs.asset";
            WorldPrefabs library = AssetDatabase.LoadAssetAtPath<WorldPrefabs>(path);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<WorldPrefabs>();
                AssetDatabase.CreateAsset(library, path);
            }
            library.hubNpcs = new[]
            {
                LoadPrefab(PrefabRoot + "/NPC/Barbarian.prefab"), LoadPrefab(PrefabRoot + "/NPC/Mage.prefab"),
                LoadPrefab(PrefabRoot + "/NPC/Ranger.prefab"), LoadPrefab(PrefabRoot + "/NPC/Rogue.prefab")
            };
            library.shopkeeper = LoadPrefab(PrefabRoot + "/NPC/Rogue_Hooded.prefab");
            library.chest = LoadPrefab(PrefabRoot + "/Interactables/Chest.prefab");
            library.goldChest = LoadPrefab(PrefabRoot + "/Interactables/GoldChest.prefab");
            library.portal = LoadPrefab(PrefabRoot + "/Interactables/Portal.prefab");
            library.shopPedestal = LoadPrefab(PrefabRoot + "/Interactables/ShopPedestal.prefab");
            library.coin = LoadPrefab(PrefabRoot + "/Pickups/Coin.prefab");
            library.energyOrb = LoadPrefab(PrefabRoot + "/Pickups/EnergyOrb.prefab");
            library.hpOrb = LoadPrefab(PrefabRoot + "/Pickups/HpOrb.prefab");
            EditorUtility.SetDirty(library);
            WorldPrefabs.ResetCache();
        }

        /// <summary>Writes Resources/LHAN/DataCatalog so runtime code can load defs that the scene does not reference.</summary>
        private static void BuildDataCatalog()
        {
            const string path = "Assets/LHAN/Resources/LHAN/DataCatalog.asset";
            DataCatalog catalog = AssetDatabase.LoadAssetAtPath<DataCatalog>(path);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<DataCatalog>();
                AssetDatabase.CreateAsset(catalog, path);
            }
            catalog.weapons = LoadAllAssets<WeaponDef>("Assets/LHAN/ScriptableObjects/Weapons").ToArray();
            catalog.spells = LoadAllAssets<SpellDef>("Assets/LHAN/ScriptableObjects/Spells").ToArray();
            catalog.consumables = LoadAllAssets<ConsumableDef>("Assets/LHAN/ScriptableObjects/Consumables").ToArray();
            catalog.boons = LoadAllAssets<BoonDef>("Assets/LHAN/ScriptableObjects/Boons").ToArray();
            catalog.enemies = LoadAllAssets<EnemyDef>("Assets/LHAN/ScriptableObjects/Enemies").ToArray();
            catalog.bosses = LoadAllAssets<BossDef>("Assets/LHAN/ScriptableObjects/Bosses").ToArray();
            catalog.events = LoadAllAssets<SpecialEventDef>("Assets/LHAN/ScriptableObjects/Events").ToArray();
            catalog.heroes = LoadAllAssets<HeroDef>("Assets/LHAN/ScriptableObjects/Heroes").ToArray();
            catalog.skills = LoadAllAssets<HeroSkillDef>("Assets/LHAN/ScriptableObjects/Skills").ToArray();
            EditorUtility.SetDirty(catalog);
            DataCatalog.ResetCache();
        }

        /// <summary>Assigns prefab references on the data assets (safe to call after DataAssetFactory.Rebuild).</summary>
        public static void AssignPrefabReferences()
        {
            BuildDataCatalog();
            foreach (EnemyDef def in LoadAllAssets<EnemyDef>("Assets/LHAN/ScriptableObjects/Enemies"))
            {
                def.prefab = LoadPrefab(PrefabRoot + "/Enemies/" + def.id + ".prefab");
                EditorUtility.SetDirty(def);
            }
            foreach (BossDef def in LoadAllAssets<BossDef>("Assets/LHAN/ScriptableObjects/Bosses"))
            {
                def.prefab = LoadPrefab(PrefabRoot + "/Bosses/" + def.id + ".prefab");
                EditorUtility.SetDirty(def);
            }
            foreach (WeaponDef def in LoadAllAssets<WeaponDef>("Assets/LHAN/ScriptableObjects/Weapons"))
            {
                def.pickupPrefab = LoadPrefab(PrefabRoot + "/Weapons/" + def.id + ".prefab");
                def.heldPrefab = LoadPrefab(PrefabRoot + "/Weapons/" + def.id + "_Held.prefab");
                EditorUtility.SetDirty(def);
            }
            foreach (ConsumableDef def in LoadAllAssets<ConsumableDef>("Assets/LHAN/ScriptableObjects/Consumables"))
            {
                def.pickupPrefab = LoadPrefab(PrefabRoot + "/Pickups/Potion_" + def.id + ".prefab");
                EditorUtility.SetDirty(def);
            }
            foreach (SpecialEventDef def in LoadAllAssets<SpecialEventDef>("Assets/LHAN/ScriptableObjects/Events"))
            {
                def.centrepiecePrefab = LoadPrefab(PrefabRoot + "/Interactables/Event_" + def.id + ".prefab");
                EditorUtility.SetDirty(def);
            }
            AssetDatabase.SaveAssets();
        }

        private static GameObject LoadPrefab(string path)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static T LoadAsset<T>(string path) where T : UnityEngine.Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        private static List<T> LoadAllAssets<T>(string folder) where T : UnityEngine.Object
        {
            var list = new List<T>();
            if (!AssetDatabase.IsValidFolder(folder)) return list;
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { folder }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) list.Add(asset);
            }
            return list;
        }

        private static string NormalizePackName(string pack)
        {
            return PackFolders.TryGetValue(pack.Trim(), out string folder) ? folder : pack.Trim();
        }

        private static string ResolveModelPath(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return null;
            string path;
            if (token.Contains("/"))
            {
                int slash = token.IndexOf('/');
                string pack = NormalizePackName(token.Substring(0, slash));
                string file = token.Substring(slash + 1);
                path = ModelRoot + pack + "/" + file + ".fbx";
            }
            else
            {
                path = ModelRoot + "Characters/" + token + ".fbx";
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path) != null ? path : null;
        }

        private static GameObject InstantiateModel(string assetPath, Transform parent, string name, Vector3 localPosition = default)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null) return null;
            GameObject instance = UnityEngine.Object.Instantiate(asset, parent);
            instance.name = name;
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);
            var animator = instance.GetComponent<Animator>();
            if (animator != null) animator.applyRootMotion = false;
            return instance;
        }

        private static void AttachProp(string prop, Transform modelRoot, string handSlotName, string defaultPack)
        {
            if (string.IsNullOrWhiteSpace(prop)) return;
            Transform slot = FindDeep(modelRoot, handSlotName);
            if (slot == null) return;
            string token = prop.Contains("/") ? prop : defaultPack + "/" + prop;
            string path = ResolveModelPath(token);
            if (path == null) return;
            InstantiateModel(path, slot, prop.Contains("/") ? prop.Substring(prop.IndexOf('/') + 1) : prop);
        }

        private static Animator AttachAnimator(GameObject model, string controllerPath)
        {
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.avatar = LoadKnightAvatar();
            var overrideController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
            if (overrideController == null)
                overrideController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorFactory.EnemyControllerPath);
            if (overrideController == null)
                overrideController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorFactory.NpcControllerPath);
            animator.runtimeAnimatorController = overrideController;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return animator;
        }

        private static Avatar LoadKnightAvatar()
        {
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(KnightModelPath))
                if (asset is Avatar avatar) return avatar;
            return null;
        }

        private static Transform CreateGlow(Transform handSlot, string name)
        {
            if (handSlot == null) return null;
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            glow.name = name;
            UnityEngine.Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.transform.SetParent(handSlot, false);
            glow.transform.localPosition = Vector3.zero;
            glow.transform.localScale = Vector3.one * 0.12f;
            var renderer = glow.GetComponent<Renderer>();
            renderer.sharedMaterial = CreateOrUpdateMaterial("Assets/LHAN/Art/Materials/LHAN_HandGlow.mat", Color.white, 0f);
            glow.SetActive(false);
            return glow.transform;
        }

        private static Material CreateOrUpdateMaterial(string assetPath, Color color, float emission)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
                material = new Material(shader) { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(material, assetPath);
            }
            if (shader != null) material.shader = shader;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            else material.color = color;
            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color * emission);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Bounds ComputeBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one * 0.5f);
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            // Convert from world space to root local space (root is at the origin, unscaled).
            return new Bounds(root.transform.InverseTransformPoint(bounds.center), bounds.size);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private static void SetSerialized(UnityEngine.Object target, string fieldName, object value)
        {
            if (target == null) return;
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(fieldName);
            if (property == null) return;
            switch (value)
            {
                case null: property.objectReferenceValue = null; break;
                case UnityEngine.Object unityObject: property.objectReferenceValue = unityObject; break;
                case int intValue: property.intValue = intValue; break;
                case float floatValue: property.floatValue = floatValue; break;
                case bool boolValue: property.boolValue = boolValue; break;
                case string stringValue: property.stringValue = stringValue; break;
                default: return;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
