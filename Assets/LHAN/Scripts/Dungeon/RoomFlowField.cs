using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Dungeon
{
    public sealed class RoomFlowField : MonoBehaviour
    {
        [SerializeField, Min(0.25f)] private float cellSize = 1f;
        [SerializeField] private float refreshInterval = 0.25f;
        private Bounds bounds;
        private LayerMask obstacleMask;
        private int width, height;
        private bool[,] blocked;
        private int[,] distance;
        private readonly Queue<Vector2Int> queue = new Queue<Vector2Int>();
        private Vector2Int goal = new Vector2Int(-1, -1);
        private float nextBake;

        public void Bake(Bounds interior, int layerMask)
        {
            bounds = interior;
            obstacleMask = layerMask;
            width = Mathf.Max(1, Mathf.CeilToInt(interior.size.x / cellSize));
            height = Mathf.Max(1, Mathf.CeilToInt(interior.size.z / cellSize));
            blocked = new bool[width, height];
            distance = new int[width, height];
            for (int x = 0; x < width; x++)
            for (int z = 0; z < height; z++)
            {
                Vector3 centre = CellToWorld(new Vector2Int(x, z));
                blocked[x, z] = Physics.CheckBox(centre, new Vector3(0.45f, 0.9f, 0.45f),
                    Quaternion.identity, obstacleMask, QueryTriggerInteraction.Ignore);
            }
            goal = new Vector2Int(-1, -1);
            nextBake = 0f;
        }

        public void UpdateField(Vector3 playerPos)
        {
            if (blocked == null || Time.time < nextBake) return;
            nextBake = Time.time + Mathf.Max(0.05f, refreshInterval);
            Vector2Int newGoal = WorldToCell(playerPos);
            if (newGoal == goal) return;
            goal = newGoal;
            BuildDistances();
        }

        public Vector3 NextStep(Vector3 from)
        {
            if (distance == null || goal.x < 0) return Vector3.zero;
            Vector2Int cell = WorldToCell(from);
            if (!InBounds(cell)) return Vector3.zero;
            Vector2Int best = cell;
            int bestDistance = distance[cell.x, cell.y];
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                if (x == 0 && z == 0) continue;
                var next = new Vector2Int(cell.x + x, cell.y + z);
                if (!InBounds(next) || blocked[next.x, next.y]) continue;
                int value = distance[next.x, next.y];
                if (value >= 0 && (bestDistance < 0 || value < bestDistance))
                {
                    best = next;
                    bestDistance = value;
                }
            }
            return best == cell ? Vector3.zero : CellToWorld(best);
        }

        private void BuildDistances()
        {
            for (int x = 0; x < width; x++)
            for (int z = 0; z < height; z++)
                distance[x, z] = -1;
            queue.Clear();
            if (!InBounds(goal)) return;
            if (blocked[goal.x, goal.y]) blocked[goal.x, goal.y] = false;
            distance[goal.x, goal.y] = 0;
            queue.Enqueue(goal);
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    if (x == 0 && z == 0) continue;
                    Vector2Int next = new Vector2Int(cell.x + x, cell.y + z);
                    if (!InBounds(next) || blocked[next.x, next.y] || distance[next.x, next.y] >= 0) continue;
                    distance[next.x, next.y] = distance[cell.x, cell.y] + 1;
                    queue.Enqueue(next);
                }
            }
        }

        private Vector2Int WorldToCell(Vector3 world)
        {
            Vector3 min = bounds.min;
            return new Vector2Int(Mathf.FloorToInt((world.x - min.x) / cellSize),
                Mathf.FloorToInt((world.z - min.z) / cellSize));
        }

        private Vector3 CellToWorld(Vector2Int cell)
            => new Vector3(bounds.min.x + (cell.x + 0.5f) * cellSize, bounds.center.y,
                bounds.min.z + (cell.y + 0.5f) * cellSize);

        private bool InBounds(Vector2Int cell)
            => cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < height;
    }
}
