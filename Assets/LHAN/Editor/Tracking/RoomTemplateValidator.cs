using System.Collections.Generic;
using System.IO;
using System.Linq;
using LHAN.Dungeon;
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

            if (string.IsNullOrEmpty(template.id)) errors.Add("Template id is empty.");
            if (template.rows == null || template.rows.Length == 0)
                errors.Add("No rows defined.");
            else
            {
                var rowLen = template.rows[0].Length;
                for (int i = 0; i < template.rows.Length; i++)
                {
                    if (template.rows[i].Length != rowLen)
                        errors.Add($"Row {i} length {template.rows[i].Length} != {rowLen}");
                }
                var expectedSize = template.size == RoomSize.Small ? 5 :
                                   template.size == RoomSize.Boss ? 9 : 7;
                if (template.rows.Length != expectedSize || rowLen != expectedSize)
                    errors.Add($"Grid {template.rows.Length}x{rowLen} != expected {expectedSize}x{expectedSize} for {template.size}");
            }

            validationReport = $"Template: {template.id}\n" +
                               $"Size: {template.size}\n" +
                               $"Errors: {errors.Count}\n" +
                               $"Warnings: {warnings.Count}\n" +
                               (errors.Count > 0 ? "Errors:\n" + string.Join("\n", errors) : "") +
                               (warnings.Count > 0 ? "Warnings:\n" + string.Join("\n", warnings) : "") +
                               (errors.Count == 0 && warnings.Count == 0 ? "Template is valid." : "");
        }
    }
}
