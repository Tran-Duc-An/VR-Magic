using LHAN.Dungeon;
using UnityEditor;
using UnityEngine;

namespace LHAN.EditorTools.Tracking
{
    /// <summary>LHAN ▸ Dungeon ▸ Floor Preview (§7.4).</summary>
    public sealed class FloorPreviewWindow : EditorWindow
    {
        private int seed = 12345;
        private int floor = 1;
        private string planReport = "Generate a plan to preview it.";
        private Vector2 scroll;

        [MenuItem("LHAN/Dungeon/Floor Preview %#5")]
        private static void ShowWindow() => GetWindow<FloorPreviewWindow>("Floor Preview");

        private void OnEnable() => titleContent = new GUIContent("Floor Preview");

        private void OnGUI()
        {
            GUILayout.Label("Floor Preview", EditorStyles.boldLabel);
            seed = EditorGUILayout.IntField("Seed", seed);
            floor = EditorGUILayout.IntSlider("Floor", floor, 1, 3);
            if (GUILayout.Button("Random Seed")) seed = Random.Range(1, 1000000);
            if (GUILayout.Button("Generate"))
            {
                var recipe = LoadRecipe();
                if (recipe == null)
                {
                    planReport = "Missing floor recipe asset. Run LHAN ▸ Build ▸ Rebuild Data Assets.";
                }
                else
                {
                    var plan = DungeonGraphGenerator.Generate(seed, floor, recipe);
                    planReport = Describe(plan);
                }
            }
            if (GUILayout.Button("Build in Scene") && !EditorApplication.isPlaying)
            {
                var recipe = LoadRecipe();
                if (recipe != null)
                {
                    var plan = DungeonGraphGenerator.Generate(seed, floor, recipe);
                    var host = new GameObject("LHAN Floor Preview (temporary)");
                    host.AddComponent<DungeonBuilder>().Build(plan, recipe);
                }
            }

            GUILayout.Space(8f);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(planReport, EditorStyles.wordWrappedLabel);
            GUILayout.EndScrollView();
        }

        private FloorRecipe LoadRecipe()
            => AssetDatabase.LoadAssetAtPath<FloorRecipe>(
                "Assets/LHAN/ScriptableObjects/Floors/floor_" + floor + ".asset");

        private static string Describe(FloorPlan plan)
        {
            var builder = new System.Text.StringBuilder();
            builder.AppendLine("Seed " + plan.Seed + " · Floor " + plan.FloorIndex +
                (plan.UsedFallback ? " · FALLBACK" : ""));
            builder.AppendLine("Rooms: " + plan.Rooms.Count + " · Edges: " + plan.Edges.Count);
            foreach (RoomNode room in plan.Rooms)
            {
                builder.AppendLine("  #" + room.Id + " " + room.Type + " cell(" + room.Cell.x + "," + room.Cell.y +
                    ") depth " + room.Depth + (room.OnMainPath ? " main" : " side") +
                    " template " + room.TemplateId + " rot " + room.Rotation + (room.Mirror ? " mirrored" : ""));
            }
            builder.AppendLine("Plan hash: " + plan.GetHashCode());
            return builder.ToString();
        }
    }
}
