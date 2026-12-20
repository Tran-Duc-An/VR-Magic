using System;
using System.Collections.Generic;
using System.IO;
using LHAN.Combat;
using LHAN.Dungeon;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools
{
    public static class DataAssetFactory
    {
        private const string ManifestPath = "Assets/LHAN/Editor/Import/lhan_data_manifest.json";
        private const string Root = "Assets/LHAN/ScriptableObjects";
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
            CreateRows<HeroSkillDef>(manifest, "heroSkills", "Skills");
            CreateRows<ConsumableDef>(manifest, "consumables", "Consumables");
            Dictionary<string, EnemyDef> enemies = CreateRows<EnemyDef>(manifest, "enemies", "Enemies");
            CreateRows<BossDef>(manifest, "bosses", "Bosses");
            CreateRows<BoonDef>(manifest, "boons", "Boons");
            CreateRows<SpecialEventDef>(manifest, "events", "Events");
            CreateRows<LootTable>(manifest, "lootTables", "LootTables");
            CreateFloors(manifest, enemies);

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
