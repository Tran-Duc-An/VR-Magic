using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    public sealed class RoomTemplateValidator : EditorWindow
    {
        private string[] templates;
        private string selectedTemplate;
        private string validationReport = "No validation run";
        private Vector2 scroll;

        [MenuItem("LHAN/Dungeon/Room Template Validator %#6")]
        private static void Open() => GetWindow<RoomTemplateValidator>("Room Template Validator");

        private void OnEnable()
        {
            titleContent = new GUIContent("Room Validator");
            RefreshTemplateList();
        }

        private void RefreshTemplateList()
        {
            var guids = AssetDatabase.FindAssets("t:RoomTemplate");
            templates = guids.Select(AssetDatabase.GUIDToAssetPath).ToArray();
            selectedTemplate = templates.Length > 0 ? templates[0] : null;
        }

        private void OnGUI()
        {
            GUILayout.Label("Room Template Validator", EditorStyles.boldLabel);
            if (templates == null || templates.Length == 0)
            {
                GUILayout.Label("No RoomTemplate assets found.");
                if (GUILayout.Button("Refresh")) RefreshTemplateList();
                return;
            }

            GUILayout.BeginHorizontal();
            selectedTemplate = templates[GUILayout.SelectionGrid(System.Array.IndexOf(templates, selectedTemplate), templates, templates.Length, EditorStyles.toolbarButton)];
            if (GUILayout.Button("Refresh", GUILayout.Width(70))) RefreshTemplateList();
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            if (GUILayout.Button("Validate Selected"))
                RunValidation(selectedTemplate);

            GUILayout.Space(10);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(250));
            GUILayout.Label(validationReport, EditorStyles.wordWrappedLabel);
            GUILayout.EndScrollView();
        }

        private void RunValidation(string path)
        {
            var template = AssetDatabase.LoadAssetAtPath<RoomTemplate>(path);
            var errors = new List<string>();
            var warnings = new List<string>();
            if (template == null) { validationReport = "Failed to load template."; return; }

            if (string.IsNullOrEmpty(template.RoomName)) errors.Add("Room name is empty.");
            if (template.Width <= 0 || template.Height <= 0) errors.Add("Invalid room dimensions.");
            if (template.Entrances == null || template.Entrances.Length == 0)
                warnings.Add("No entrances defined.");
            if (template.Prefabs == null || template.Prefabs.Length == 0)
                warnings.Add("No prefabs assigned.");

            validationReport = $"Template: {template.RoomName}\n" +
                               $"Errors: {errors.Count}\n" +
                               $"Warnings: {warnings.Count}\n" +
                               (errors.Count > 0 ? "Errors:\n" + string.Join("\n", errors) : "") +
                               (warnings.Count > 0 ? "Warnings:\n" + string.Join("\n", warnings) : "") +
                               (errors.Count == 0 && warnings.Count == 0 ? "Template is valid." : "");
        }
    }
}
