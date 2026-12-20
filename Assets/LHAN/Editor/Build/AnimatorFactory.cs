using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LHAN.EditorTools
{
    public static class AnimatorFactory
    {
        private const string ControllerPath = "Assets/LHAN/Animation/CrankKnight.controller";

        [MenuItem("LHAN/Build/Rebuild Animator")]
        public static void RebuildAll()
        {
            BuildPlayerAnimator();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LHAN] Rebuilt animator controller.");
        }

        public static AnimatorController BuildPlayerAnimator()
        {
            EnsureFolder("Assets/LHAN/Animation");

            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            // Base layer: locomotion (idle/walk/run)
            var baseLayer = controller.layers[0];
            baseLayer.stateMachine.name = "Locomotion";

            // Upper body layer: attack, charge, cast, interact
            controller.AddLayer("UpperBody");
            var upperLayer = controller.layers[1];
            AnimatorStateMachine upperSM = upperLayer.stateMachine;

            // Create idle state in base layer
            var idleState = baseLayer.stateMachine.AddState("Idle");
            var walkState = baseLayer.stateMachine.AddState("Walk");
            var runState = baseLayer.stateMachine.AddState("Run");

            // Transitions in base layer
            idleState.AddTransition(walkState);
            walkState.AddTransition(runState);
            runState.AddTransition(walkState);
            walkState.AddTransition(idleState);

            // Upper body states
            var upperIdle = upperSM.AddState("UpperIdle");
            var attackState = upperSM.AddState("Attack");
            var chargeState = upperSM.AddState("Charge");
            var castState = upperSM.AddState("Cast");
            var interactState = upperSM.AddState("Interact");

            // Upper body transitions
            upperIdle.AddTransition(attackState);
            attackState.AddTransition(upperIdle);
            upperIdle.AddTransition(chargeState);
            chargeState.AddTransition(upperIdle);
            upperIdle.AddTransition(castState);
            castState.AddTransition(upperIdle);
            upperIdle.AddTransition(interactState);
            interactState.AddTransition(upperIdle);

            AssetDatabase.SaveAssets();
            Debug.Log("[LHAN] Built animator controller: " + ControllerPath);
            return controller;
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
