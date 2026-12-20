using LHAN.Audio;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Player;
using LHAN.Tracking;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools
{
    public static class PrefabFactory
    {
        private const string PrefabPath = "Assets/LHAN/Prefabs/Player/CrankKnight.prefab";

        [MenuItem("LHAN/Build/Rebuild Prefabs")]
        public static void RebuildAll()
        {
            BuildPlayerPrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LHAN] Rebuilt prefabs.");
        }

        public static GameObject BuildPlayerPrefab()
        {
            EnsureFolder("Assets/LHAN/Prefabs");
            EnsureFolder("Assets/LHAN/Prefabs/Player");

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

            var animator = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            SetSerialized(armMirror, "animator", animator);

            var health = go.AddComponent<Health>();
            health.Configure(Team.Player, 6, 4, 180);
            SetSerialized(vitals, "health", health);

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void SetSerialized(Object target, string fieldName, Object value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(fieldName);
            if (property == null) return;
            property.objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            var name = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
