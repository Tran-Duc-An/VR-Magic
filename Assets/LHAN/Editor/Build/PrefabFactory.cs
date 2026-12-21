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
            var aimResolver = go.AddComponent<AimResolver>();
            var gestureRouter = go.AddComponent<GestureRouter>();

            var animator = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            SetSerialized(armMirror, "animator", animator);
            SetSerialized(weaponRunner, "inventory", inventory);
            SetSerialized(weaponRunner, "aimResolver", aimResolver);
            SetSerialized(spellCaster, "inventory", inventory);
            SetSerialized(spellCaster, "aimResolver", aimResolver);
            SetSerialized(heroSkill, "weaponRunner", weaponRunner);
            SetSerialized(heroSkill, "inventory", inventory);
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

            // Add bone placeholder transforms for ArmMirror IK
            var root = new GameObject("Bones");
            root.transform.SetParent(go.transform, false);

            var rightShoulder = AddBone(root, "RightShoulder", new Vector3(0.18f, 1.45f, 0f));
            var leftShoulder = AddBone(root, "LeftShoulder", new Vector3(-0.18f, 1.45f, 0f));
            var rightUpperarm = AddBone(root, "RightUpperarm", new Vector3(0.32f, 1.2f, 0f));
            var rightLowerarm = AddBone(root, "RightLowerarm", new Vector3(0.5f, 1.0f, 0f));
            var rightWrist = AddBone(root, "RightWrist", new Vector3(0.6f, 0.85f, 0f));
            var rightHand = AddBone(root, "RightHand", new Vector3(0.65f, 0.8f, 0f));
            var leftUpperarm = AddBone(root, "LeftUpperarm", new Vector3(-0.32f, 1.2f, 0f));
            var leftLowerarm = AddBone(root, "LeftLowerarm", new Vector3(-0.5f, 1.0f, 0f));
            var leftWrist = AddBone(root, "LeftWrist", new Vector3(-0.6f, 0.85f, 0f));
            var leftHand = AddBone(root, "LeftHand", new Vector3(-0.65f, 0.8f, 0f));
            var rightHandSlot = AddBone(root, "RightHandSlot", new Vector3(0.65f, 0.8f, 0f));
            var leftHandSlot = AddBone(root, "LeftHandSlot", new Vector3(-0.65f, 0.8f, 0f));

            var glowRight = new GameObject("HandGlowRight");
            glowRight.transform.SetParent(rightHand.transform, false);
            glowRight.transform.localPosition = Vector3.zero;
            var glowLeft = new GameObject("HandGlowLeft");
            glowLeft.transform.SetParent(leftHand.transform, false);
            glowLeft.transform.localPosition = Vector3.zero;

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
            SetSerialized(armMirror, "handGlowRight", glowRight.transform);
            SetSerialized(armMirror, "handGlowLeft", glowLeft.transform);

            var health = go.AddComponent<Health>();
            health.Configure(Team.Player, 6, 4, 180);
            SetSerialized(vitals, "health", health);

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static Transform AddBone(GameObject parent, string name, Vector3 localPos)
        {
            var bone = new GameObject(name);
            bone.transform.SetParent(parent.transform, false);
            bone.transform.localPosition = localPos;
            return bone.transform;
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
