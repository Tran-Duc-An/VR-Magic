using System;
using System.Collections.Generic;
using LHAN.Combat;
using LHAN.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LHAN.EditorTools
{
    /// <summary>Not used since v1.3 (HumanAnimatorFactory replaced it). Old KayKit controllers (§4.4): player, enemy and NPC controllers from the imported Rig_Medium clips.</summary>
    public static class AnimatorFactory
    {
        public const string PlayerControllerPath = "Assets/LHAN/Animation/CrankKnight.controller";
        public const string EnemyControllerPath = "Assets/LHAN/Animation/Enemy.controller";
        public const string NpcControllerPath = "Assets/LHAN/Animation/Npc.controller";
        public const string UpperBodyMaskPath = "Assets/LHAN/Animation/UpperBody.mask";
        private const string AnimationFolder = "Assets/LHAN/Animation";
        private const string EnemyOverrideFolder = AnimationFolder + "/Enemies";
        private const string ClipRoot = "Assets/LHAN/Imported/Models/Animations";
        private const string KnightModelPath = "Assets/LHAN/Imported/Models/Characters/Knight.fbx";

        private static Dictionary<string, AnimationClip> clips;

        [MenuItem("LHAN/Legacy/Rebuild KayKit Animator")]
        public static void RebuildAll()
        {
            EnsureFolder(AnimationFolder);
            EnsureFolder(EnemyOverrideFolder);
            clips = LoadClips();
            BuildPlayerAnimator();
            BuildEnemyAnimator();
            BuildNpcAnimator();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LHAN] Rebuilt animator controllers (player, enemy, NPC).");
        }

        public static string EnemyOverridePath(string id)
        {
            return EnemyOverrideFolder + "/" + id + ".overrideController";
        }

        public static AnimationClip Clip(string name)
        {
            if (clips == null) clips = LoadClips();
            if (clips.TryGetValue(name, out AnimationClip clip)) return clip;
            Debug.LogWarning("[LHAN] AnimatorFactory: clip not found: " + name);
            return null;
        }

        private static Dictionary<string, AnimationClip> LoadClips()
        {
            var result = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            if (!AssetDatabase.IsValidFolder(ClipRoot)) return result;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ClipRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (!(asset is AnimationClip clip)) continue;
                    if (clip.name.StartsWith("__preview__", StringComparison.Ordinal)) continue;
                    if (clip.name == "T-Pose") continue;
                    if (!result.ContainsKey(clip.name)) result.Add(clip.name, clip);
                }
            }
            return result;
        }

        public static AnimatorController BuildPlayerAnimator()
        {
            EnsureFolder(AnimationFolder);
            if (clips == null) clips = LoadClips();
            var controller = AnimatorController.CreateAnimatorControllerAtPath(PlayerControllerPath);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("AttackSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("DodgeDir", AnimatorControllerParameterType.Int);
            foreach (string trigger in new[] { "Attack", "Dodge", "Hurt", "Dead", "Victory", "IdleB", "Cast", "Interact", "Swap", "Skill", "PickUp" })
                controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);

            // Base layer: locomotion blend plus full-body one-shots.
            var baseLayer = controller.layers[0];
            baseLayer.name = "Locomotion";
            AnimatorStateMachine baseSm = baseLayer.stateMachine;
            baseSm.name = "Locomotion";

            var blend = new BlendTree
            {
                name = "LocomotionBlend",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(blend, controller);
            AddBlendChild(blend, "Idle_A", 0f);
            AddBlendChild(blend, "Walking_A", 1.6f);
            AddBlendChild(blend, "Running_A", 4.0f);
            AddBlendChild(blend, "Running_B", 6.0f);
            var loco = baseSm.AddState("Locomotion", new Vector3(300f, 0f, 0f));
            loco.motion = blend;
            baseSm.defaultState = loco;

            // Dodge states: speed 0.4 s clip to 0.25 s (§4.4).
            AddAnyTriggeredState(baseSm, "Dodge_Forward", "Dodge_F", loco, 1.6f, "Dodge", "DodgeDir", (int)DodgeDirection.Forward);
            AddAnyTriggeredState(baseSm, "Dodge_Left", "Dodge_L", loco, 1.6f, "Dodge", "DodgeDir", (int)DodgeDirection.Left);
            AddAnyTriggeredState(baseSm, "Dodge_Right", "Dodge_R", loco, 1.6f, "Dodge", "DodgeDir", (int)DodgeDirection.Right);
            AddAnyTriggeredState(baseSm, "Dodge_Backward", "Dodge_B", loco, 1.6f, "Dodge", "DodgeDir", (int)DodgeDirection.Back);

            AddAnyTriggeredState(baseSm, "Hit_A", "Hurt", loco, 1f, "Hurt");
            AddAnyTriggeredState(baseSm, "Idle_B", "IdleB", loco, 1f, "IdleB");
            AddAnyTriggeredState(baseSm, "Cheering", "Victory", loco, 1f, "Victory");

            var death = baseSm.AddState("Death", new Vector3(900f, 0f, 0f));
            death.motion = Clip("Death_A");
            var deathPose = baseSm.AddState("DeathPose", new Vector3(1150f, 0f, 0f));
            deathPose.motion = Clip("Death_A_Pose");
            var deathExit = death.AddTransition(deathPose);
            deathExit.hasExitTime = true;
            deathExit.exitTime = 0.95f;
            deathExit.hasFixedDuration = true;
            deathExit.duration = 0.1f;
            AddAnyTriggered(baseSm, death, "Dead");

            var layers = controller.layers;
            layers[0] = baseLayer;
            controller.layers = layers;

            // Upper-body layer: one state per clip, selected at runtime by clip name (§4.4).
            controller.AddLayer("UpperBody");
            layers = controller.layers;
            layers[1].name = "UpperBody";
            layers[1].avatarMask = BuildUpperBodyMask();
            layers[1].defaultWeight = 1f;
            controller.layers = layers;
            AnimatorStateMachine upperSm = controller.layers[1].stateMachine;
            upperSm.name = "UpperBody";
            var upperIdle = upperSm.AddState("UpperIdle", new Vector3(300f, 0f, 0f));
            upperSm.defaultState = upperIdle;

            var upperClips = new List<string>
            {
                "Ranged_Magic_Spellcasting_Long", "Ranged_Magic_Spellcasting", "Ranged_Magic_Raise",
                "Ranged_1H_Shoot", "Ranged_Bow_Release", "Ranged_Magic_Shoot", "Throw",
                "Interact", "PickUp", "Use_Item"
            };
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponDef", new[] { "Assets/LHAN/ScriptableObjects/Weapons" }))
            {
                var def = AssetDatabase.LoadAssetAtPath<WeaponDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (def != null && !string.IsNullOrEmpty(def.animClip) && !upperClips.Contains(def.animClip))
                    upperClips.Add(def.animClip);
            }
            int row = 0;
            foreach (string clipName in upperClips)
            {
                AnimationClip clip = Clip(clipName);
                if (clip == null) continue;
                var state = upperSm.AddState(clipName, new Vector3(600f, row * 50f, 0f));
                state.motion = clip;
                state.speedParameterActive = true;
                state.speedParameter = "AttackSpeed";
                row++;
                var exit = state.AddTransition(upperIdle);
                exit.hasExitTime = true;
                exit.exitTime = 0.95f;
                exit.hasFixedDuration = true;
                exit.duration = 0.1f;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        public static AnimatorController BuildEnemyAnimator()
        {
            EnsureFolder(AnimationFolder);
            EnsureFolder(EnemyOverrideFolder);
            if (clips == null) clips = LoadClips();
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(EnemyControllerPath) != null)
                AssetDatabase.DeleteAsset(EnemyControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(EnemyControllerPath);
            controller.AddParameter("Moving", AnimatorControllerParameterType.Bool);
            foreach (string trigger in new[] { "Spawning", "Chase", "Telegraph", "Attack", "Recover", "Hurt", "Dead" })
                controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);

            var layer = controller.layers[0];
            layer.name = "Base";
            AnimatorStateMachine sm = layer.stateMachine;
            sm.name = "Enemy";

            var spawn = sm.AddState("Spawn", new Vector3(100f, -150f, 0f));
            spawn.motion = Clip("Skeletons_Awaken_Floor");
            var idle = sm.AddState("Idle", new Vector3(400f, 0f, 0f));
            idle.motion = Clip("Skeletons_Idle");
            sm.defaultState = idle;
            var chase = sm.AddState("Chase", new Vector3(650f, 0f, 0f));
            chase.motion = Clip("Skeletons_Walking");
            var telegraph = sm.AddState("Telegraph", new Vector3(400f, 120f, 0f));
            telegraph.motion = Clip("Melee_2H_Idle");
            var attack = sm.AddState("Attack", new Vector3(650f, 120f, 0f));
            attack.motion = Clip("Melee_1H_Attack_Chop");
            var recover = sm.AddState("Recover", new Vector3(900f, 0f, 0f));
            recover.motion = Clip("Idle_B");
            var hurt = sm.AddState("Hurt", new Vector3(400f, 220f, 0f));
            hurt.motion = Clip("Hit_B");
            var death = sm.AddState("Death", new Vector3(900f, -150f, 0f));
            death.motion = Clip("Skeletons_Death");

            AddExit(spawn, idle, 0.95f);
            AddExit(attack, idle, 0.9f);
            AddExit(recover, idle, 0.9f);
            AddExit(hurt, idle, 0.9f);
            var toChase = idle.AddTransition(chase);
            toChase.hasExitTime = false;
            toChase.duration = 0.1f;
            toChase.AddCondition(AnimatorConditionMode.If, 0f, "Moving");
            var toIdle = chase.AddTransition(idle);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.1f;
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "Moving");

            AddAnyTriggered(sm, spawn, "Spawning");
            AddAnyTriggered(sm, chase, "Chase");
            AddAnyTriggered(sm, telegraph, "Telegraph");
            AddAnyTriggered(sm, attack, "Attack");
            AddAnyTriggered(sm, recover, "Recover");
            AddAnyTriggered(sm, hurt, "Hurt");
            AddAnyTriggered(sm, death, "Dead");

            var layers = controller.layers;
            layers[0] = layer;
            controller.layers = layers;
            EditorUtility.SetDirty(controller);

            // Per-enemy override controllers (§4.4 enemy animator table).
            CreateEnemyOverride("e_bonelet", new Dictionary<string, string>
            {
                { "Attack", "Melee_Unarmed_Attack_Punch_A" }
            });
            CreateEnemyOverride("e_rattle_guard", new Dictionary<string, string>());
            CreateEnemyOverride("e_sneak_bones", new Dictionary<string, string>
            {
                { "Chase", "Running_A" }, { "Telegraph", "Crouching" }, { "Attack", "Melee_Dualwield_Attack_Stab" }
            });
            CreateEnemyOverride("e_bone_archer", new Dictionary<string, string>
            {
                { "Idle", "Ranged_1H_Aiming" }, { "Telegraph", "Ranged_1H_Aiming" }, { "Attack", "Ranged_1H_Shoot" }
            });
            CreateEnemyOverride("e_hex_skull", new Dictionary<string, string>
            {
                { "Telegraph", "Ranged_Magic_Raise" }, { "Attack", "Ranged_Magic_Shoot" }
            });
            CreateEnemyOverride("e_bone_brute", new Dictionary<string, string>
            {
                { "Spawn", "Skeletons_Awaken_Standing" }, { "Chase", "Walking_C" }, { "Attack", "Melee_2H_Attack_Chop" }
            });
            CreateEnemyOverride("b_rattlebones", new Dictionary<string, string>
            {
                { "Spawn", "Skeletons_Awaken_Floor_Long" }, { "Attack", "Melee_2H_Attack_Chop" }
            });
            CreateEnemyOverride("b_hexley", new Dictionary<string, string>
            {
                { "Spawn", "Skeletons_Awaken_Floor_Long" }, { "Attack", "Ranged_Magic_Shoot" }
            });
            return controller;
        }

        public static AnimatorController BuildNpcAnimator()
        {
            EnsureFolder(AnimationFolder);
            if (clips == null) clips = LoadClips();
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(NpcControllerPath) != null)
                AssetDatabase.DeleteAsset(NpcControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(NpcControllerPath);
            controller.AddParameter("Waving", AnimatorControllerParameterType.Trigger);
            var layer = controller.layers[0];
            layer.name = "Base";
            AnimatorStateMachine sm = layer.stateMachine;
            sm.name = "Npc";
            var idleA = sm.AddState("Idle_A", new Vector3(300f, 0f, 0f));
            idleA.motion = Clip("Idle_A");
            sm.defaultState = idleA;
            var idleB = sm.AddState("Idle_B", new Vector3(550f, 0f, 0f));
            idleB.motion = Clip("Idle_B");
            var waving = sm.AddState("Waving", new Vector3(550f, 130f, 0f));
            waving.motion = Clip("Waving");
            AddExit(idleA, idleB, 1f);
            AddExit(idleB, idleA, 1f);
            AddAnyTriggered(sm, waving, "Waving");
            AddExit(waving, idleA, 0.95f);
            var layers = controller.layers;
            layers[0] = layer;
            controller.layers = layers;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void CreateEnemyOverride(string id, Dictionary<string, string> replacements)
        {
            var baseController = AssetDatabase.LoadAssetAtPath<AnimatorController>(EnemyControllerPath);
            if (baseController == null) return;
            string path = EnemyOverridePath(id);
            if (AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path) != null)
                AssetDatabase.DeleteAsset(path);
            var overrideController = new AnimatorOverrideController(baseController) { name = id + "Controller" };
            var baseClips = new Dictionary<string, string>
            {
                ["Spawn"] = "Skeletons_Awaken_Floor", ["Idle"] = "Skeletons_Idle", ["Chase"] = "Skeletons_Walking",
                ["Telegraph"] = "Melee_2H_Idle", ["Attack"] = "Melee_1H_Attack_Chop", ["Recover"] = "Idle_B",
                ["Hurt"] = "Hit_B", ["Death"] = "Skeletons_Death"
            };
            foreach (var replacement in replacements)
            {
                if (!baseClips.TryGetValue(replacement.Key, out string baseName)) continue;
                AnimationClip baseClip = Clip(baseName);
                AnimationClip newClip = Clip(replacement.Value);
                if (baseClip != null && newClip != null) overrideController[baseClip] = newClip;
            }
            AssetDatabase.CreateAsset(overrideController, path);
            EditorUtility.SetDirty(overrideController);
        }

        private static void AddBlendChild(BlendTree tree, string clipName, float threshold)
        {
            AnimationClip clip = Clip(clipName);
            if (clip != null) tree.AddChild(clip, threshold);
        }

        private static AnimatorState AddAnyTriggeredState(AnimatorStateMachine sm, string clipName, string stateName,
            AnimatorState returnState, float speed, string trigger, string intName = null, int intValue = 0)
        {
            AnimationClip clip = Clip(clipName);
            var state = sm.AddState(stateName, new Vector3(900f, 80f * sm.states.Length, 0f));
            state.motion = clip;
            state.speed = speed;
            AddAnyTriggered(sm, state, trigger, intName, intValue);
            AddExit(state, returnState, 0.95f);
            return state;
        }

        private static void AddAnyTriggered(AnimatorStateMachine sm, AnimatorState target, string trigger,
            string intName = null, int intValue = 0)
        {
            AnimatorStateTransition transition = sm.AddAnyStateTransition(target);
            transition.hasExitTime = false;
            transition.exitTime = 0f;
            transition.hasFixedDuration = true;
            transition.duration = 0.05f;
            transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            if (!string.IsNullOrEmpty(intName))
                transition.AddCondition(AnimatorConditionMode.Equals, intValue, intName);
        }

        private static void AddExit(AnimatorState from, AnimatorState to, float exitTime)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = exitTime;
            transition.hasFixedDuration = true;
            transition.duration = 0.1f;
        }

        private static AvatarMask BuildUpperBodyMask()
        {
            if (AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath) != null)
                AssetDatabase.DeleteAsset(UpperBodyMaskPath);
            var mask = new AvatarMask();
            AssetDatabase.CreateAsset(mask, UpperBodyMaskPath);
            GameObject knight = AssetDatabase.LoadAssetAtPath<GameObject>(KnightModelPath);
            if (knight != null)
            {
                GameObject instance = UnityEngine.Object.Instantiate(knight);
                try
                {
                    Transform spine = FindDeep(instance.transform, "spine");
                    Transform chest = FindDeep(instance.transform, "chest");
                    if (spine != null) mask.AddTransformPath(spine, false);
                    if (chest != null) mask.AddTransformPath(chest, true);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }
            EditorUtility.SetDirty(mask);
            return mask;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
