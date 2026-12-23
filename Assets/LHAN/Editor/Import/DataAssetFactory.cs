using System;
using System.Collections.Generic;
using System.IO;
using LHAN.Combat;
using LHAN.Dungeon;
using LHAN.Tracking;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LHAN.EditorTools
{
    public static class DataAssetFactory
    {
        private const string ManifestPath = "Assets/LHAN/Editor/Import/lhan_data_manifest.json";
        private const string Root = "Assets/LHAN/ScriptableObjects";
        public const string VolumeProfilePath = "Assets/LHAN/Settings/LHAN_Volume.asset";
        private const string TrackingProfileFolder = Root + "/Tracking";
        private const string RoomTemplateFolder = Root + "/Rooms";
        private static readonly List<AssetCheck> GeneratedAssets = new List<AssetCheck>();

        [Serializable]
        private sealed class RowInfo
        {
            public string id;
            public int floorIndex;
            public bool hasStatus;
            public int status;
            public string[] enemyIds;
        }

        private sealed class AssetCheck
        {
            public string path;
            public Type type;

            public AssetCheck(string assetPath, Type assetType)
            {
                path = assetPath;
                type = assetType;
            }
        }

        [MenuItem("LHAN/Build/Rebuild Data Assets")]
        public static void Rebuild()
        {
            GeneratedAssets.Clear();
            EnsureFolder(Root);

            string manifestAbsolutePath = Path.GetFullPath(ManifestPath);
            if (!File.Exists(manifestAbsolutePath))
                throw new FileNotFoundException("LHAN data manifest was not found.", manifestAbsolutePath);

            string manifest = File.ReadAllText(manifestAbsolutePath);
            CreateRows<WeaponDef>(manifest, "weapons", "Weapons");
            CreateRows<SpellDef>(manifest, "spells", "Spells");
            CreateRows<SkinDef>(manifest, "skins", "Skins");
            CreateRows<HeroSkillDef>(manifest, "heroSkills", "Skills");
            CreateRows<ConsumableDef>(manifest, "consumables", "Consumables");
            Dictionary<string, EnemyDef> enemies = CreateRows<EnemyDef>(manifest, "enemies", "Enemies");
            CreateRows<BossDef>(manifest, "bosses", "Bosses");
            CreateRows<BoonDef>(manifest, "boons", "Boons");
            CreateRows<SpecialEventDef>(manifest, "events", "Events");
            CreateRows<LootTable>(manifest, "lootTables", "LootTables");
            CreateFloors(manifest, enemies);
            CreateRoomTemplates();
            AssignFloorTemplates();
            CreateHeroes();
            CreateTrackingProfiles();
            CreateVolumeProfile();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ValidateGeneratedAssets();
            Debug.Log("[LHAN] Data asset generation complete. Valid assets: " + GeneratedAssets.Count);
        }

        private static Dictionary<string, T> CreateRows<T>(string manifest, string section, string folder)
            where T : ScriptableObject
        {
            EnsureFolder(Root + "/" + folder);
            var assetsById = new Dictionary<string, T>(StringComparer.Ordinal);
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            string[] rows = JsonObjectArray.Read(manifest, section);

            foreach (string rowJson in rows)
            {
                RowInfo info = JsonUtility.FromJson<RowInfo>(rowJson);
                if (info == null || string.IsNullOrWhiteSpace(info.id))
                    throw new InvalidDataException("A row in manifest section '" + section + "' has no id.");
                if (!seenIds.Add(info.id))
                    throw new InvalidDataException("Duplicate id '" + info.id + "' in manifest section '" + section + "'.");

                string path = Root + "/" + folder + "/" + SafeFileName(info.id) + ".asset";
                T asset = GetOrCreate<T>(path);
                JsonUtility.FromJsonOverwrite(rowJson, asset);
                SetOptionalStatus(asset, info);
                asset.name = info.id;
                EditorUtility.SetDirty(asset);
                assetsById.Add(info.id, asset);
                GeneratedAssets.Add(new AssetCheck(path, typeof(T)));
            }

            return assetsById;
        }

        private static void CreateFloors(string manifest, IDictionary<string, EnemyDef> enemies)
        {
            EnsureFolder(Root + "/Floors");
            var seen = new HashSet<int>();

            foreach (string rowJson in JsonObjectArray.Read(manifest, "floors"))
            {
                RowInfo info = JsonUtility.FromJson<RowInfo>(rowJson);
                if (info == null || info.floorIndex < 1)
                    throw new InvalidDataException("A floor recipe row has an invalid floorIndex.");
                if (!seen.Add(info.floorIndex))
                    throw new InvalidDataException("Duplicate floorIndex " + info.floorIndex + " in manifest.");

                string path = Root + "/Floors/floor_" + info.floorIndex + ".asset";
                FloorRecipe asset = GetOrCreate<FloorRecipe>(path);
                JsonUtility.FromJsonOverwrite(rowJson, asset);

                var pool = new List<EnemyDef>();
                if (info.enemyIds != null)
                {
                    foreach (string enemyId in info.enemyIds)
                    {
                        EnemyDef enemy;
                        if (!enemies.TryGetValue(enemyId, out enemy))
                            throw new InvalidDataException("Floor " + info.floorIndex + " references missing enemy '" + enemyId + "'.");
                        pool.Add(enemy);
                    }
                }
                asset.enemyPool = pool.ToArray();
                asset.name = "floor_" + info.floorIndex;
                EditorUtility.SetDirty(asset);
                GeneratedAssets.Add(new AssetCheck(path, typeof(FloorRecipe)));
            }
        }

        private static void CreateHeroes()
        {
            EnsureFolder(Root + "/Heroes");
            Hero(0, "h_knight", "Crank Knight", "Good at everything. Ask anyone.", 6, 4, 180, "w_rusty_sword", "w_appr_wand", "s_ember_burst",
                "rally_crank", "iron_curtain", "I was here first. Technically.", "Pedals are just stairs that gave up.");
            Hero(1, "h_barbarian", "Barbarian", "Armor is for people who miss.", 8, 2, 140, "w_rusty_sword", "w_throw_axes", "s_ember_burst",
                "bone_blender", "big_stomp", "Pedal harder. Then pedal more.", "I bench-pressed a shieldman once.");
            Hero(2, "h_mage", "Mage", "Glass cannon. Mostly glass.", 4, 3, 240, "w_appr_wand", "w_rusty_sword", "s_chain_zap",
                "free_refill", "static_field", "Open palm, hold, release. Magic is just patience.", "Point to shoot. Pointing is rude, but effective.");
            Hero(3, "h_ranger", "Ranger", "Would rather not be near you.", 5, 4, 180, "w_crossbow", "w_rusty_sword", "s_ember_burst",
                "arrow_forecast", "eagle_eye", "Tall swings: step aside. Wide swings: duck.", "Look at what you want to hit. Eyes are aim.");
            Hero(4, "h_rogue", "Rogue", "Was never here.", 5, 3, 160, "w_twin_daggers", "w_appr_wand", "s_ember_burst",
                "smoke_break", "knife_party", "Shops take gold. Guards drop gold. Circle of life.", "Thumbs up drinks a potion. Very positive.");
        }

        private static void Hero(int order, string id, string displayName, string tagline, int hp, int armor, int energy,
            string active, string secondary, string spell, string skillA, string skillB, params string[] lines)
        {
            string path = Root + "/Heroes/" + id + ".asset";
            HeroDef hero = GetOrCreate<HeroDef>(path);
            hero.id = id;
            hero.name = id;
            hero.order = order;
            hero.displayName = displayName;
            hero.tagline = tagline;
            hero.maxHp = hp;
            hero.maxArmor = armor;
            hero.maxEnergy = energy;
            hero.activeWeapon = Required<WeaponDef>("Weapons/" + active);
            hero.secondaryWeapon = Required<WeaponDef>("Weapons/" + secondary);
            hero.spell = Required<SpellDef>("Spells/" + spell);
            hero.skills = new[] { Required<HeroSkillDef>("Skills/" + skillA), Required<HeroSkillDef>("Skills/" + skillB) };
            hero.lines = lines;
            EditorUtility.SetDirty(hero);
            GeneratedAssets.Add(new AssetCheck(path, typeof(HeroDef)));
        }

        private static T Required<T>(string relative) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Root + "/" + relative + ".asset");
            if (asset == null) throw new InvalidDataException("Missing hero reference " + relative);
            return asset;
        }

        private static void CreateRoomTemplates()
        {
            EnsureFolder(RoomTemplateFolder);
            foreach (RoomTemplates.Definition definition in RoomTemplates.All)
            {
                string path = RoomTemplateFolder + "/" + definition.Id + ".asset";
                RoomTemplate asset = GetOrCreate<RoomTemplate>(path);
                asset.id = definition.Id;
                asset.size = definition.Size;
                asset.rows = (string[])definition.Rows.Clone();
                asset.name = definition.Id;
                EditorUtility.SetDirty(asset);
                GeneratedAssets.Add(new AssetCheck(path, typeof(RoomTemplate)));
            }
        }

        private static void AssignFloorTemplates()
        {
            var combat = new RoomTemplate[RoomTemplates.CombatIds.Length];
            for (int i = 0; i < combat.Length; i++)
                combat[i] = LoadTemplate(RoomTemplates.CombatIds[i]);
            var small = new RoomTemplate[RoomTemplates.SmallIds.Length];
            for (int i = 0; i < small.Length; i++)
                small[i] = LoadTemplate(RoomTemplates.SmallIds[i]);
            RoomTemplate special = LoadTemplate("SP7");
            RoomTemplate boss = LoadTemplate("BOSS1");
            RoomTemplate hub = LoadTemplate("HUB1");

            for (int floor = 1; floor <= 3; floor++)
            {
                string path = Root + "/Floors/floor_" + floor + ".asset";
                FloorRecipe recipe = AssetDatabase.LoadAssetAtPath<FloorRecipe>(path);
                if (recipe == null) continue;
                recipe.combatTemplates = combat;
                recipe.smallTemplates = small;
                recipe.specialTemplate = special;
                recipe.bossTemplate = boss;
                recipe.hubTemplate = hub;
                EditorUtility.SetDirty(recipe);
            }
        }

        private static RoomTemplate LoadTemplate(string id)
        {
            RoomTemplate template = AssetDatabase.LoadAssetAtPath<RoomTemplate>(RoomTemplateFolder + "/" + id + ".asset");
            if (template == null) throw new InvalidDataException("Missing room template asset: " + id);
            return template;
        }

        private static void CreateTrackingProfiles()
        {
            EnsureFolder(TrackingProfileFolder);
            const TrackingChannels all = TrackingChannels.Crank | TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands;
            const TrackingChannels vision = TrackingChannels.Head | TrackingChannels.Eyes | TrackingChannels.Hands;
            var entriesByProfile = new Dictionary<string, TrackingProfile.Entry[]>
            {
                ["Profile_LiveRig"] = new[]
                {
                    new TrackingProfile.Entry { kind = TrackingSourceKind.VisionCamera, channels = vision, priority = 20 },
                    new TrackingProfile.Entry { kind = TrackingSourceKind.CrankHttp, channels = TrackingChannels.Crank, priority = 20 },
                    new TrackingProfile.Entry { kind = TrackingSourceKind.KeyboardMouse, channels = all, priority = 0 }
                },
                ["Profile_VideoSim"] = new[]
                {
                    new TrackingProfile.Entry { kind = TrackingSourceKind.VisionVideo, channels = vision, priority = 20 },
                    new TrackingProfile.Entry { kind = TrackingSourceKind.KeyboardMouse, channels = all, priority = 0 }
                },
                ["Profile_Recording"] = new[]
                {
                    new TrackingProfile.Entry { kind = TrackingSourceKind.Recording, channels = all, priority = 20 },
                    new TrackingProfile.Entry { kind = TrackingSourceKind.KeyboardMouse, channels = all, priority = 0 }
                },
                ["Profile_KeyboardOnly"] = new[]
                {
                    new TrackingProfile.Entry { kind = TrackingSourceKind.KeyboardMouse, channels = all, priority = 0 }
                }
            };

            foreach (var pair in entriesByProfile)
            {
                string path = TrackingProfileFolder + "/" + pair.Key + ".asset";
                TrackingProfile asset = GetOrCreate<TrackingProfile>(path);
                asset.sources = pair.Value;
                asset.ProfileName = pair.Key;
                asset.videoPath = string.Empty;
                asset.crankUrl = "http://localhost:8765/latest";
                asset.dataPort = 5070;
                asset.controlPort = 5071;
                asset.previewPort = 5072;
                asset.name = pair.Key;
                EditorUtility.SetDirty(asset);
                GeneratedAssets.Add(new AssetCheck(path, typeof(TrackingProfile)));
            }
        }

        private static void CreateVolumeProfile()
        {
            string settingsFolder = Path.GetDirectoryName(VolumeProfilePath)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(settingsFolder)) EnsureFolder(settingsFolder);
            VolumeProfile profile = GetOrCreate<VolumeProfile>(VolumeProfilePath);

            var tonemapping = EnsureVolumeComponent<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var bloom = EnsureVolumeComponent<Bloom>(profile);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.6f);
            bloom.scatter.Override(0.65f);

            var vignette = EnsureVolumeComponent<Vignette>(profile);
            vignette.intensity.Override(0.32f);
            vignette.smoothness.Override(0.4f);

            var color = EnsureVolumeComponent<ColorAdjustments>(profile);
            color.postExposure.Override(-0.2f);
            color.contrast.Override(15f);
            color.saturation.Override(-15f);

            var grain = EnsureVolumeComponent<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.15f);

            EditorUtility.SetDirty(profile);
        }

        private static T EnsureVolumeComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            foreach (VolumeComponent component in profile.components)
                if (component is T existing) return existing;
            return profile.Add<T>(true);
        }

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;

            string absolutePath = Path.GetFullPath(path);
            if (File.Exists(absolutePath) || AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                if (!AssetDatabase.DeleteAsset(path))
                    throw new IOException("Unable to remove invalid ScriptableObject asset at " + path);
            }

            asset = ScriptableObject.CreateInstance<T>();
            asset.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(asset, path);
            if (!AssetDatabase.Contains(asset))
                throw new InvalidOperationException("Unity did not persist ScriptableObject asset at " + path);
            return asset;
        }

        private static void SetOptionalStatus(ScriptableObject asset, RowInfo info)
        {
            if (asset is WeaponDef weapon)
            {
                weapon.status = info.hasStatus ? (StatusKind?)info.status : null;
            }
            else if (asset is SpellDef spell)
            {
                spell.status = info.hasStatus ? (StatusKind?)info.status : null;
            }
        }

        private static void ValidateGeneratedAssets()
        {
            foreach (AssetCheck check in GeneratedAssets)
            {
                var asset = AssetDatabase.LoadAssetAtPath(check.path, check.type) as ScriptableObject;
                if (asset == null)
                    throw new InvalidDataException("Generated asset could not be loaded as " + check.type.Name + ": " + check.path);

                MonoScript script = MonoScript.FromScriptableObject(asset);
                if (script == null || script.GetClass() != check.type)
                    throw new InvalidDataException("Generated asset has no valid MonoScript binding: " + check.path);

                var serialized = new SerializedObject(asset);
                SerializedProperty scriptProperty = serialized.FindProperty("m_Script");
                if (scriptProperty == null || scriptProperty.objectReferenceValue != script)
                    throw new InvalidDataException("Generated asset has an empty m_Script reference: " + check.path);
            }
        }

        private static string SafeFileName(string id)
        {
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '-'))
                    throw new InvalidDataException("Unsafe asset id: " + id);
            }
            return id;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(parent))
                throw new InvalidOperationException("Invalid Unity asset folder path: " + path);
            EnsureFolder(parent);
            if (!AssetDatabase.IsValidFolder(path))
                AssetDatabase.CreateFolder(parent, name);
        }

        private static class JsonObjectArray
        {
            public static string[] Read(string json, string propertyName)
            {
                int arrayStart = FindArray(json, propertyName);
                var objects = new List<string>();
                int index = arrayStart + 1;
                SkipWhitespace(json, ref index);

                while (index < json.Length && json[index] != ']')
                {
                    if (json[index] != '{')
                        throw new InvalidDataException("Expected an object in manifest array '" + propertyName + "'.");

                    int objectStart = index;
                    int objectEnd = FindValueEnd(json, ref index);
                    objects.Add(json.Substring(objectStart, objectEnd - objectStart));
                    SkipWhitespace(json, ref index);
                    if (index < json.Length && json[index] == ',')
                    {
                        index++;
                        SkipWhitespace(json, ref index);
                    }
                    else if (index >= json.Length || json[index] != ']')
                    {
                        throw new InvalidDataException("Expected ',' or ']' after manifest row in '" + propertyName + "'.");
                    }
                }

                if (index >= json.Length || json[index] != ']')
                    throw new InvalidDataException("Unterminated manifest array '" + propertyName + "'.");
                return objects.ToArray();
            }

            private static int FindArray(string json, string propertyName)
            {
                int index = 0;
                SkipWhitespace(json, ref index);
                if (index >= json.Length || json[index++] != '{')
                    throw new InvalidDataException("Manifest root must be a JSON object.");

                while (index < json.Length)
                {
                    SkipWhitespace(json, ref index);
                    if (json[index] == '}')
                        break;
                    string key = ReadString(json, ref index);
                    SkipWhitespace(json, ref index);
                    if (index >= json.Length || json[index++] != ':')
                        throw new InvalidDataException("Expected ':' after manifest property '" + key + "'.");
                    SkipWhitespace(json, ref index);
                    if (key == propertyName)
                    {
                        if (index >= json.Length || json[index] != '[')
                            throw new InvalidDataException("Manifest property '" + propertyName + "' must be an array.");
                        return index;
                    }

                    FindValueEnd(json, ref index);
                    SkipWhitespace(json, ref index);
                    if (index < json.Length && json[index] == ',')
                        index++;
                    else if (index < json.Length && json[index] == '}')
                        break;
                }

                throw new InvalidDataException("Manifest is missing array '" + propertyName + "'.");
            }

            private static int FindValueEnd(string json, ref int index)
            {
                SkipWhitespace(json, ref index);
                int start = index;
                if (index >= json.Length)
                    throw new InvalidDataException("Unexpected end of manifest.");

                if (json[index] == '{' || json[index] == '[')
                {
                    char opening = json[index++];
                    char closing = opening == '{' ? '}' : ']';
                    int depth = 1;
                    bool inString = false;
                    bool escaped = false;
                    while (index < json.Length && depth > 0)
                    {
                        char c = json[index++];
                        if (inString)
                        {
                            if (escaped)
                                escaped = false;
                            else if (c == '\\')
                                escaped = true;
                            else if (c == '"')
                                inString = false;
                            continue;
                        }
                        if (c == '"')
                            inString = true;
                        else if (c == opening)
                            depth++;
                        else if (c == closing)
                            depth--;
                        else if ((opening == '{' && c == '[') || (opening == '[' && c == '{'))
                        {
                            char nestedClose = c == '{' ? '}' : ']';
                            SkipNestedValue(json, ref index, c, nestedClose);
                        }
                    }
                    if (depth != 0)
                        throw new InvalidDataException("Unterminated JSON value in manifest.");
                    return index;
                }

                if (json[index] == '"')
                {
                    ReadString(json, ref index);
                    return index;
                }

                while (index < json.Length && json[index] != ',' && json[index] != ']' && json[index] != '}' &&
                       !char.IsWhiteSpace(json[index]))
                    index++;
                if (index == start)
                    throw new InvalidDataException("Invalid JSON value in manifest.");
                return index;
            }

            private static void SkipNestedValue(string json, ref int index, char opening, char closing)
            {
                int depth = 1;
                bool inString = false;
                bool escaped = false;
                while (index < json.Length && depth > 0)
                {
                    char c = json[index++];
                    if (inString)
                    {
                        if (escaped)
                            escaped = false;
                        else if (c == '\\')
                            escaped = true;
                        else if (c == '"')
                            inString = false;
                        continue;
                    }
                    if (c == '"')
                        inString = true;
                    else if (c == opening)
                        depth++;
                    else if (c == closing)
                        depth--;
                    else if ((opening == '{' && c == '[') || (opening == '[' && c == '{'))
                    {
                        char nestedClose = c == '{' ? '}' : ']';
                        SkipNestedValue(json, ref index, c, nestedClose);
                    }
                }
                if (depth != 0)
                    throw new InvalidDataException("Unterminated nested JSON value in manifest.");
            }

            private static string ReadString(string json, ref int index)
            {
                if (index >= json.Length || json[index++] != '"')
                    throw new InvalidDataException("Expected a JSON string in manifest.");
                var value = new System.Text.StringBuilder();
                bool escaped = false;
                while (index < json.Length)
                {
                    char c = json[index++];
                    if (escaped)
                    {
                        switch (c)
                        {
                            case '"': value.Append('"'); break;
                            case '\\': value.Append('\\'); break;
                            case '/': value.Append('/'); break;
                            case 'b': value.Append('\b'); break;
                            case 'f': value.Append('\f'); break;
                            case 'n': value.Append('\n'); break;
                            case 'r': value.Append('\r'); break;
                            case 't': value.Append('\t'); break;
                            case 'u':
                                if (index + 4 > json.Length)
                                    throw new InvalidDataException("Invalid Unicode escape in manifest.");
                                value.Append((char)Convert.ToInt32(json.Substring(index, 4), 16));
                                index += 4;
                                break;
                            default: throw new InvalidDataException("Invalid JSON string escape.");
                        }
                        escaped = false;
                    }
                    else if (c == '\\')
                        escaped = true;
                    else if (c == '"')
                        return value.ToString();
                    else
                        value.Append(c);
                }
                throw new InvalidDataException("Unterminated JSON string in manifest.");
            }

            private static void SkipWhitespace(string json, ref int index)
            {
                while (index < json.Length && char.IsWhiteSpace(json[index]))
                    index++;
            }
        }
    }
}
