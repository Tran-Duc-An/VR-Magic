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
            var upperLayer = controller.AddLayerStateMachine("UpperBody");
            upperLayer.syncedLayerIndex = -1;

            // Create idle state in base layer
            var idleState = baseLayer.stateMachine.AddState("Idle");
            var walkState = baseLayer.stateMachine.AddState("Walk");
            var runState = baseLayer.stateMachine.AddState("Run");

            // Transitions in base layer
            baseLayer.stateMachine.AddTransition(idleState, walkState, false);
            baseLayer.stateMachine.AddTransition(walkState, runState, false);
            baseLayer.stateMachine.AddTransition(runState, walkState, false);
            baseLayer.stateMachine.AddTransition(walkState, idleState, false);

            // Upper body states
            var upperIdle = upperLayer.stateMachine.AddState("UpperIdle");
            var attackState = upperLayer.stateMachine.AddState("Attack");
            var chargeState = upperLayer.stateMachine.AddState("Charge");
            var castState = upperLayer.stateMachine.AddState("Cast");
            var interactState = upperLayer.stateMachine.AddState("Interact");

            // Upper body transitions
            upperLayer.stateMachine.AddTransition(upperIdle, attackState, false);
            upperLayer.stateMachine.AddTransition(attackState, upperIdle, false);
            upperLayer.stateMachine.AddTransition(upperIdle, chargeState, false);
            upperLayer.stateMachine.AddTransition(chargeState, upperIdle, false);
            upperLayer.stateMachine.AddTransition(upperIdle, castState, false);
            upperLayer.stateMachine.AddTransition(castState, upperIdle, false);
            upperLayer.stateMachine.AddTransition(upperIdle, interactState, false);
            upperLayer.stateMachine.AddTransition(interactState, upperIdle, false);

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
