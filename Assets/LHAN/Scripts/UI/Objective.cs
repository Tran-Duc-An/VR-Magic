using System.Collections.Generic;
using LHAN.Campaign;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon;
using LHAN.Dungeon.Interactables;
using LHAN.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>One line that always says what to do next, and a marker over the place where you do it (docs/UX_FLOW.md §5).</summary>
    public sealed class Objective : MonoBehaviour
    {
        private const float EdgeX = 0.09f, EdgeY = 0.16f;
        private TMP_Text line, distance;
        private Image plate, marker;
        private RectTransform arrow;
        private CanvasGroup markerGroup;
        private PlayerController player;
        private DungeonBuilder builder;
        private WaveDirector waves;
        private Camera view;
        private Vector3? target;
        private float nextLook;

        public static Objective Create(Transform hud)
        {
            var go = new GameObject("Objective", typeof(RectTransform));
            go.transform.SetParent(hud, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return go.AddComponent<Objective>();
        }

        private void Awake()
        {
            plate = UiFactory.Image(transform, "Plate", new Vector2(500f, 44f), Vector2.zero, null, new Color(0.03f, 0.03f, 0.04f, 0.62f), true);
            var rect = plate.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -126f);
            line = UiFactory.Text(plate.transform, "Line", string.Empty, new Vector2(900f, 40f), Vector2.zero, 25, UiTheme.Ink, TextAlignmentOptions.Center, true);
            marker = UiFactory.Image(transform, "Marker", new Vector2(46f, 46f), Vector2.zero, "disc", new Color(0.05f, 0.05f, 0.06f, 0.8f), true);
            markerGroup = marker.gameObject.AddComponent<CanvasGroup>();
            markerGroup.alpha = 0f;
            var ring = UiFactory.Image(marker.transform, "Ring", new Vector2(50f, 50f), Vector2.zero, "ring", UiTheme.Gold, true);
            ring.raycastTarget = false;
            arrow = UiFactory.Image(marker.transform, "Arrow", new Vector2(28f, 28f), Vector2.zero, "minimap_player_arrow", UiTheme.Gold, true).rectTransform;
            distance = UiFactory.Text(marker.transform, "Distance", string.Empty, new Vector2(120f, 30f), new Vector2(0f, -40f), 21, UiTheme.Ink, TextAlignmentOptions.Center, true);
            distance.fontStyle = FontStyles.Bold;
            distance.outlineWidth = 0.22f;
            distance.outlineColor = Color.black;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 0.15f;
            string text = Look(out target);
            plate.gameObject.SetActive(text.Length > 0);
            if (line.text == text) return;
            line.text = text;
            plate.rectTransform.sizeDelta = new Vector2(line.GetPreferredValues(text).x + 64f, 44f);
        }

        private string Look(out Vector3? where)
        {
            where = null;
            var run = RunManager.Instance;
            if (run == null) return string.Empty;
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            if (player == null) return string.Empty;
            if (run.State == RunState.Hub)
            {
                var gate = FindFirstObjectByType<StartPortal>();
                if (gate != null) where = GateMark(gate.transform);
                return Strings.GoalHub;
            }
            if (run.State != RunState.FloorPlay && run.State != RunState.RoomCombat) return string.Empty;
            if (waves == null) waves = FindFirstObjectByType<WaveDirector>();
            int left = 0;
            foreach (var enemy in EnemyBrain.Alive) if (enemy != null && enemy.IsAlive) left++;
            var war = WarDirector.Current;
            if (run.Context.War != null)
            {
                if (war == null || war.def == null) return string.Empty;
                if (war.Fighting) return war.Wave > 0 && war.Next < war.def.areas.Length ? string.Format(Strings.GoalWave, war.Wave, war.def.areas[war.Next].waves.Length, left) : string.Empty;
                where = war.Goal + Vector3.up * 2f;
                return war.ToBanner ? Strings.GoalBanner : Strings.GoalWay;
            }
            if (run.State == RunState.RoomCombat)
                return waves == null || waves.Wave == 0 ? Strings.GoalReady : waves.WaveCount > 1 ? string.Format(Strings.GoalWave, waves.Wave, waves.WaveCount, left) : string.Format(Strings.GoalLeft, left);
            return NextRoom(run, out where);
        }

        private static Vector3 GateMark(Transform gate) => gate.position + gate.forward * 1.8f + Vector3.up * 2.4f;

        private string NextRoom(RunManager run, out Vector3? where)
        {
            where = null;
            var plan = run.CurrentPlan;
            if (builder == null) builder = FindFirstObjectByType<DungeonBuilder>();
            if (plan == null || plan.Exit == null || builder == null) return string.Empty;
            var steps = StepsTo(plan, plan.Exit.Id);
            var here = builder.RoomAt(player.transform.position);
            if (here != null && here.Node.Id == plan.Exit.Id)
            {
                var gate = FindFirstObjectByType<DungeonPortal>();
                if (gate == null) return string.Empty;
                where = GateMark(gate.transform);
                return string.Format(Strings.GoalExit, run.Context.FloorIndex + 1);
            }
            RoomRuntime best = null;
            float bestScore = float.MaxValue;
            foreach (var room in builder.Rooms)
            {
                if (room == null || room.Node == null || !steps.TryGetValue(room.Node.Id, out int far)) continue;
                float score;
                if (here != null)
                {
                    if (far >= steps[here.Node.Id] || !Joined(plan, here.Node.Id, room.Node.Id)) continue;
                    score = far;
                }
                // Between two rooms: the nearer to the exit of the two you stand between.
                else score = Vector3.Distance(room.Interior.ClosestPoint(player.transform.position), player.transform.position) + far * 2f;
                if (score < bestScore) { bestScore = score; best = room; }
            }
            if (best == null) return string.Empty;
            Vector3 goal = best.Interior.center;
            if (here != null)
            {
                Vector3 way = (goal - here.Interior.center).normalized;
                goal = here.Interior.center + Vector3.Scale(way, here.Interior.extents);
            }
            where = new Vector3(goal.x, 2.4f, goal.z);
            return best.Node.Type == RoomType.Boss ? Strings.GoalBoss : Strings.GoalNext;
        }

        private static bool Joined(FloorPlan plan, int one, int other)
        {
            foreach (var (a, b) in plan.Edges) if (a == one && b == other || a == other && b == one) return true;
            return false;
        }

        /// <summary>How many rooms every room is away from the exit.</summary>
        public static Dictionary<int, int> StepsTo(FloorPlan plan, int exit)
        {
            var steps = new Dictionary<int, int> { [exit] = 0 };
            var queue = new Queue<int>();
            queue.Enqueue(exit);
            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                foreach (var (a, b) in plan.Edges)
                {
                    int next = a == at ? b : b == at ? a : -1;
                    if (next < 0 || steps.ContainsKey(next)) continue;
                    steps[next] = steps[at] + 1;
                    queue.Enqueue(next);
                }
            }
            return steps;
        }

        private void LateUpdate()
        {
            if (view == null) view = Camera.main;
            markerGroup.alpha = Mathf.MoveTowards(markerGroup.alpha, target.HasValue && view != null ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            if (!target.HasValue || view == null || player == null) return;
            Vector3 at = view.WorldToViewportPoint(target.Value);
            bool behind = at.z < 0f;
            if (behind) at = new Vector3(1f - at.x, 1f - at.y, at.z);
            bool outside = behind || at.x < EdgeX || at.x > 1f - EdgeX || at.y < EdgeY || at.y > 1f - EdgeY;
            if (outside)
            {
                // Slide along the line from the middle of the screen to the edge.
                var off = new Vector2(at.x - 0.5f, at.y - 0.5f);
                if (behind && off.sqrMagnitude < 0.01f) off = Vector2.right;
                float scale = Mathf.Min((0.5f - EdgeX) / Mathf.Max(0.001f, Mathf.Abs(off.x)), (0.5f - EdgeY) / Mathf.Max(0.001f, Mathf.Abs(off.y)));
                off *= behind ? scale : Mathf.Min(1f, scale);
                at = new Vector3(0.5f + off.x, 0.5f + off.y, 1f);
                arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(off.y * Screen.height, off.x * Screen.width) * Mathf.Rad2Deg - 90f);
            }
            else arrow.localRotation = Quaternion.Euler(0f, 0f, 180f);
            marker.rectTransform.position = new Vector3(at.x * Screen.width, at.y * Screen.height, 0f);
            Vector3 flat = target.Value - player.transform.position;
            distance.SetText("{0:0} m", new Vector2(flat.x, flat.z).magnitude);
        }
    }
}
