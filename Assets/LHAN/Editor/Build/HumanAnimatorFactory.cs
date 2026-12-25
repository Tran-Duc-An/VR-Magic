using System.Collections.Generic;
using System.Linq;
using LHAN.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LHAN.EditorTools
{
    /// <summary>
    /// One humanoid controller for every fighter (GDD §4.4): guard stepping in four directions, attacks in three parts per type and
    /// grip, defence and reactions. States are entered by name from <see cref="FighterAnimator"/>.
    /// </summary>
    public static class HumanAnimatorFactory
    {
        public const string Folder = "Assets/LHAN/Art/Characters/Animations";
        public const string CombatPath = Folder + "/RR_Combat.fbx", LibraryPath = Folder + "/RR_Library.fbx";
        public const string FighterPath = "Assets/LHAN/Animation/Fighter.controller", NpcPath = "Assets/LHAN/Animation/HubPerson.controller";
        private const string MaskPath = "Assets/LHAN/Animation/HumanUpperBody.mask", ClipsPath = "Assets/LHAN/Resources/LHAN/FighterClips.asset";
        private const float Fps = 30f;
        private static Dictionary<string, AnimationClip> clips;
        private static bool library;

        // state -> source clip (library), whole length
        private static readonly (string state, string clip)[] Whole =
        {
            ("Block_1H", "Block_1H"), ("Block_2H", "Block_2H"), ("BlockHit_1H", "BlockHit_1H"), ("BlockHit_2H", "BlockHit_2H"),
            ("Duck_1H", "Duck_1H"), ("Duck_2H", "Duck_2H"), ("Dash_L", "Dash_L"), ("Dash_R", "Dash_R"), ("Dash_B", "Dash_B"), ("Dash_F", "Dash_F"),
            ("Jump", "Jump"), ("Stagger", "Stagger"), ("Hurt", "Hit_Chest"), ("Death", "Death01"), ("Spawn", "LayToIdle"), ("Roar", "Yes"),
            ("Raise", "Spell_Simple_Enter"),
            ("Throw", "OverhandThrow"), ("Shoot", "Pistol_Shoot"), ("Aim", "Pistol_Idle_Loop"), ("Bow", "Bow_Loose"), ("Bow_Draw", "Bow_Draw"),
            ("Drink", "Consume"), ("Interact", "Interact")
        };
        private static readonly string[] Attacks = { "Slash", "Overhead", "Thrust", "Sweep" };
        private static readonly string[] Grips = { "_1H", "_2H" };
        private const float WalkLeft = 0f, JogLeft = 0.95f, SprintLeft = 0.85f;

        public static void Rebuild()
        {
            ImportClips(CombatPath);
            ImportClips(LibraryPath);
            clips = new Dictionary<string, AnimationClip>();
            foreach (var path in new[] { CombatPath, LibraryPath })
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>())
                    if (!clip.name.StartsWith("__preview__")) clips[clip.name] = clip;
            BuildFighter();
            BuildNpc();
            AssetDatabase.SaveAssets();
        }

        private static AnimationClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            throw new System.IO.FileNotFoundException("Missing human clip " + name);
        }

        private static void ImportClips(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            library = path == LibraryPath;
            // Same skeleton and root as every character, so the clips use the knight's avatar.
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = AssetDatabase.LoadAllAssetsAtPath(CharacterFactory.ModelFolder + "/h_knight.fbx").OfType<Avatar>().First();
            importer.importAnimation = true;
            // Takes can only be split once the file has its avatar.
            importer.SaveAndReimport();
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            var result = new List<ModelImporterClipAnimation>();
            foreach (var take in importer.defaultClipAnimations)
            {
                string name = take.takeName.Contains("|") ? take.takeName.Substring(take.takeName.LastIndexOf('|') + 1) : take.takeName;
                string attack = Attacks.FirstOrDefault(a => name.StartsWith(a + "_"));
                if (attack == null)
                {
                    bool loop = name.EndsWith("_Loop") || name.StartsWith("Step_") || name.StartsWith("Guard");
                    result.Add(Make(take, name, take.firstFrame, take.lastFrame, loop));
                    continue;
                }
                result.Add(Make(take, name + "_Windup", 0f, 24f, false));
                result.Add(Make(take, name + "_Strike", 24f, 36f, false));
                result.Add(Make(take, name + "_Recover", 36f, 60f, false));
            }
            importer.clipAnimations = result.ToArray();
            importer.SaveAndReimport();
        }

        private static ModelImporterClipAnimation Make(ModelImporterClipAnimation take, string name, float first, float last, bool loop)
            => new ModelImporterClipAnimation
            {
                name = name, takeName = take.takeName, firstFrame = first, lastFrame = last, loopTime = loop,
                // The game moves the body; the clip keeps its lean and lunge inside the pose.
                lockRootRotation = true, lockRootHeightY = true, lockRootPositionXZ = true,
                // The Quaternius clips were made facing the other way.
                rotationOffset = take.takeName.Contains("|") && library ? 180f : 0f,
                keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true
            };

        /// <summary>An empty controller under the same GUID, so prefabs keep their reference (NFR-MNT-06).</summary>
        private static AnimatorController Fresh(string path)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) return AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.layers = new AnimatorControllerLayer[0];
            controller.parameters = new AnimatorControllerParameter[0];
            foreach (var part in AssetDatabase.LoadAllAssetsAtPath(path))
                if (part != null && part != controller) Object.DestroyImmediate(part, true);
            controller.AddLayer("Base");
            return controller;
        }

        private static void BuildFighter()
        {
            var controller = Fresh(FighterPath);
            foreach (var name in new[] { "MoveX", "MoveZ" }) controller.AddParameter(name, AnimatorControllerParameterType.Float);
            foreach (var name in new[] { "ActionSpeed", "UpperSpeed", "MoveRate" })
                controller.AddParameter(new AnimatorControllerParameter { name = name, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

            var machine = controller.layers[0].stateMachine;
            foreach (var grip in Grips)
            {
                var guard = machine.AddState("Guard" + grip);
                guard.motion = Walk(controller, "Guard" + grip, grip);
                Paced(guard);
                if (grip == "_1H") machine.defaultState = guard;
            }
            var relaxed = machine.AddState("Relaxed");
            var calm = Tree(controller, "Relaxed", BlendTreeType.Simple1D);
            calm.blendParameter = "MoveZ";
            calm.useAutomaticThresholds = false;
            calm.AddChild(Clip("Idle_Loop"), 0f);
            calm.AddChild(Clip("Walk_Loop"), Stride.Walk);
            calm.AddChild(Clip("Jog_Fwd_Loop"), Stride.Jog);
            calm.AddChild(Clip("Sprint_Loop"), Stride.Sprint);
            InStep(calm);
            relaxed.motion = calm;
            Paced(relaxed);

            controller.AddLayer("Upper");
            var layers = controller.layers;
            layers[1].avatarMask = UpperMask();
            layers[1].defaultWeight = 0f;
            controller.layers = layers;
            var upper = controller.layers[1].stateMachine;
            upper.defaultState = upper.AddState("Empty");

            var names = new List<string>();
            var lengths = new List<float>();
            void Add(string state, AnimationClip clip)
            {
                names.Add(state);
                lengths.Add(clip.length);
                foreach (var (target, speed) in new[] { (machine, "ActionSpeed"), (upper, "UpperSpeed") })
                {
                    var added = target.AddState(state);
                    added.motion = clip;
                    added.speedParameterActive = true;
                    added.speedParameter = speed;
                }
            }
            foreach (var (state, clip) in Whole) Add(state, Clip(clip));
            foreach (var attack in Attacks)
                foreach (var grip in Grips)
                    foreach (var part in new[] { "_Windup", "_Strike", "_Recover" })
                        Add(attack + grip + part, Clip(attack + grip + part));
            EditorUtility.SetDirty(controller);

            var table = AssetDatabase.LoadAssetAtPath<FighterClips>(ClipsPath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<FighterClips>();
                AssetDatabase.CreateAsset(table, ClipsPath);
            }
            table.states = names.ToArray();
            table.seconds = lengths.ToArray();
            EditorUtility.SetDirty(table);
        }

        private static BlendTree Tree(AnimatorController owner, string name, BlendTreeType type)
        {
            var tree = new BlendTree { name = name, blendType = type, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, owner);
            return tree;
        }

        private static BlendTree Walk(AnimatorController owner, string name, string grip)
        {
            var tree = Tree(owner, name, BlendTreeType.FreeformCartesian2D);
            tree.blendParameter = "MoveX";
            tree.blendParameterY = "MoveZ";
            tree.AddChild(Clip("Guard" + grip), Vector2.zero);
            tree.AddChild(Clip("Step_F" + grip), new Vector2(0f, Stride.Step));
            tree.AddChild(Clip("Step_B" + grip), new Vector2(0f, -Stride.Step));
            tree.AddChild(Clip("Step_L" + grip), new Vector2(-Stride.Step, 0f));
            tree.AddChild(Clip("Step_R" + grip), new Vector2(Stride.Step, 0f));
            tree.AddChild(Clip("Jog_Fwd_Loop"), new Vector2(0f, Stride.Jog));
            tree.AddChild(Clip("Sprint_Loop"), new Vector2(0f, Stride.Sprint));
            InStep(tree);
            return tree;
        }

        /// <summary>The steps follow the speed on the ground (Stride).</summary>
        private static void Paced(AnimatorState state)
        {
            state.speedParameterActive = true;
            state.speedParameter = "MoveRate";
        }

        /// <summary>Lines the clips up, so the left foot comes down at the same moment in all of them and blends do not shuffle.</summary>
        private static void InStep(BlendTree tree)
        {
            var children = tree.children;
            for (int i = 0; i < children.Length; i++)
                children[i].cycleOffset = LeftFootAt(children[i].motion.name);
            tree.children = children;
        }

        /// <summary>When the left foot is furthest forward, as a share of the clip. Step_F_1H and Step_F_2H start with it.</summary>
        private static float LeftFootAt(string clip) => clip == "Walk_Loop" ? WalkLeft : clip == "Jog_Fwd_Loop" ? JogLeft : clip == "Sprint_Loop" ? SprintLeft : 0f;

        private static AvatarMask UpperMask()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
            bool created = mask == null;
            if (created) mask = new AvatarMask();
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head ||
                    part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm ||
                    part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers);
            if (created) AssetDatabase.CreateAsset(mask, MaskPath);
            else EditorUtility.SetDirty(mask);
            return mask;
        }

        private static void BuildNpc()
        {
            var controller = Fresh(NpcPath);
            controller.AddParameter("Waving", AnimatorControllerParameterType.Trigger);
            var machine = controller.layers[0].stateMachine;
            var idle = machine.AddState("Idle");
            idle.motion = Clip("Idle_Loop");
            machine.defaultState = idle;
            var folded = machine.AddState("Folded");
            folded.motion = Clip("Idle_FoldArms_Loop");
            var talk = machine.AddState("Talk");
            talk.motion = Clip("Idle_Talking_Loop");
            Exit(idle, folded, 3f);
            Exit(folded, idle, 2f);
            Exit(talk, idle, 1f);
            var any = machine.AddAnyStateTransition(talk);
            any.AddCondition(AnimatorConditionMode.If, 0f, "Waving");
            any.duration = 0.2f;
            any.canTransitionToSelf = false;
            EditorUtility.SetDirty(controller);
        }

        private static void Exit(AnimatorState from, AnimatorState to, float time)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = time;
            transition.duration = 0.3f;
        }
    }
}
