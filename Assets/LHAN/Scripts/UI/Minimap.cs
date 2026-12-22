using System.Collections.Generic;
using LHAN.Core;
using LHAN.Dungeon;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class Minimap : MonoBehaviour
    {
        private readonly HashSet<int> visited = new HashSet<int>();
        private RectTransform content;
        private int currentRoomId = -1;
        private float refreshAt;

        private void Awake()
        {
            content = transform.Find("MapContents") as RectTransform;
        }

        private void Update()
        {
            if (Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + 0.25f;
            Rebuild();
        }

        public void Rebuild()
        {
            if (content == null || RunManager.Instance == null || RunManager.Instance.CurrentPlan == null)
                return;
            var plan = RunManager.Instance.CurrentPlan;
            var rooms = FindFirstObjectByType<DungeonBuilder>()?.Rooms;
            var player = FindFirstObjectByType<LHAN.Player.PlayerController>();
            if (rooms != null && player != null)
            {
                foreach (var room in rooms)
                    if (room != null && room.Interior.Contains(player.transform.position))
                    {
                        currentRoomId = room.Node.Id;
                        visited.Add(currentRoomId);
                        break;
                    }
            }
            if (currentRoomId < 0 && plan.Spawn != null)
            {
                currentRoomId = plan.Spawn.Id;
                visited.Add(currentRoomId);
            }

            for (int i = content.childCount - 1; i >= 0; i--)
                Destroy(content.GetChild(i).gameObject);
            var current = plan.Rooms.Find(r => r.Id == currentRoomId) ?? plan.Spawn;
            if (current == null) return;

            var visible = new HashSet<int>(visited);
            foreach (var edge in plan.Edges)
            {
                int other = edge.a == currentRoomId ? edge.b : edge.b == currentRoomId ? edge.a : -1;
                if (other >= 0) visible.Add(other);
            }

            foreach (var edge in plan.Edges)
            {
                if (!visible.Contains(edge.a) || !visible.Contains(edge.b)) continue;
                var a = plan.Rooms.Find(r => r.Id == edge.a);
                var b = plan.Rooms.Find(r => r.Id == edge.b);
                if (a == null || b == null) continue;
                AddCorridor(a.Cell, b.Cell, current.Cell);
            }
            foreach (var room in plan.Rooms)
            {
                if (!visible.Contains(room.Id)) continue;
                int dx = room.Cell.x - current.Cell.x;
                int dz = room.Cell.y - current.Cell.y;
                if (Mathf.Abs(dx) > 2 || Mathf.Abs(dz) > 2) continue;
                AddRoom(room, dx, dz, visited.Contains(room.Id), room.Id == currentRoomId);
            }
        }

        private void AddCorridor(Vector2Int a, Vector2Int b, Vector2Int center)
        {
            Vector2 start = new Vector2((a.x - center.x) * 56f, (a.y - center.y) * 56f);
            Vector2 end = new Vector2((b.x - center.x) * 56f, (b.y - center.y) * 56f);
            var line = UiFactory.Image(content, "Corridor", new Vector2(8f, Vector2.Distance(start, end)),
                (start + end) * 0.5f, color: new Color32(0x4B, 0x2E, 0x22, 0xB0), centered: true);
            line.rectTransform.localRotation = Quaternion.Euler(0f, 0f,
                Mathf.Atan2(end.y - start.y, end.x - start.x) * Mathf.Rad2Deg - 90f);
        }

        private void AddRoom(RoomNode room, int dx, int dz, bool isVisited, bool isCurrent)
        {
            Vector2 point = new Vector2(dx * 56f, dz * 56f);
            var color = isVisited ? new Color32(0x4B, 0x2E, 0x22, 0x99)
                : new Color32(0x4B, 0x2E, 0x22, 0x35);
            var node = UiFactory.Image(content, "Room_" + room.Id, new Vector2(40f, 40f), point,
                color: color, centered: true);
            node.raycastTarget = false;
            if (!isVisited)
            {
                var outline = node.gameObject.AddComponent<Outline>();
                outline.effectColor = UiTheme.Ink;
                outline.effectDistance = new Vector2(2f, -2f);
            }
            if (isCurrent)
            {
                var marker = UiFactory.Image(content, "PlayerMarker", new Vector2(24f, 24f), point,
                    color: UiTheme.Ember, centered: true);
                marker.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            }
            else if (isVisited || room.Type == RoomType.Boss || room.Type == RoomType.Portal)
            {
                var icon = UiFactory.Text(content, "RoomIcon_" + room.Id, RoomGlyph(room.Type),
                    new Vector2(32f, 32f), point, 22, UiTheme.Ink, TMPro.TextAlignmentOptions.Center, true);
            }
        }

        private static string RoomGlyph(RoomType type)
        {
            switch (type)
            {
                case RoomType.Spawn: return Strings.MapSpawn;
                case RoomType.Combat: return Strings.MapCombat;
                case RoomType.Champion: return Strings.MapChampion;
                case RoomType.Chest: return Strings.MapChest;
                case RoomType.Shop: return Strings.MapShop;
                case RoomType.Special: return Strings.MapSpecial;
                case RoomType.Portal: return Strings.MapPortal;
                case RoomType.Boss: return Strings.MapBoss;
                default: return Strings.MapUnknown;
            }
        }
    }
}
