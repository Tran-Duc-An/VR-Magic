using System;
using System.Collections.Generic;
using LHAN.Dungeon;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    /// <summary>LHAN ▸ Dungeon ▸ Validate Room Templates (§3.5, §7.4).</summary>
    public sealed class RoomTemplateValidator : EditorWindow
    {
        private RoomTemplate[] templates = Array.Empty<RoomTemplate>();
        private string validationReport = "No validation run";
        private Vector2 scroll;

        [MenuItem("LHAN/Dungeon/Validate Room Templates %#6")]
        private static void Open() => GetWindow<RoomTemplateValidator>("Room Template Validator");

        private void OnEnable()
        {
            titleContent = new GUIContent("Room Validator");
            RefreshTemplateList();
        }

        private void RefreshTemplateList()
        {
            var guids = AssetDatabase.FindAssets("t:RoomTemplate");
            var list = new List<RoomTemplate>(guids.Length);
            foreach (string guid in guids)
            {
                var template = AssetDatabase.LoadAssetAtPath<RoomTemplate>(AssetDatabase.GUIDToAssetPath(guid));
                if (template != null) list.Add(template);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            templates = list.ToArray();
        }

        private void OnGUI()
        {
            GUILayout.Label("Room Template Validator", EditorStyles.boldLabel);
            GUILayout.Space(6f);
            if (GUILayout.Button("Validate All Templates"))
            {
                RefreshTemplateList();
                validationReport = ValidateAll(templates);
            }

            GUILayout.Space(6f);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(validationReport, EditorStyles.wordWrappedLabel);
            GUILayout.EndScrollView();
        }

        public static string ValidateAll(IReadOnlyList<RoomTemplate> all)
        {
            if (all == null || all.Count == 0) return "No RoomTemplate assets found.";
            var report = new System.Text.StringBuilder();
            int failed = 0;
            foreach (RoomTemplate template in all)
            {
                List<string> errors = RoomTemplateRules.Validate(template);
                if (errors.Count == 0)
                {
                    report.AppendLine("PASS " + template.id + " (" + template.size + ")");
                }
                else
                {
                    failed++;
                    report.AppendLine("FAIL " + template.id + " (" + template.size + ")");
                    foreach (string error in errors) report.AppendLine("  - " + error);
                }
            }
            report.Insert(0, "Validated " + all.Count + " templates: " + (all.Count - failed) + " passed, " + failed + " failed.\n");
            return report.ToString();
        }
    }
}
