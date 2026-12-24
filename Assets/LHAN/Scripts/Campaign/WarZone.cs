using LHAN.Dungeon;
using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>One flat fight area in a battle scene. Move, resize and fill it by hand; the waves are in the WarDef.</summary>
    public sealed class WarZone : MonoBehaviour
    {
        public const float Margin = 2.5f;
        public Vector2 size = new Vector2(28f, 24f);
        public WarGate entry, exit;
        public Transform[] enemyEntries = new Transform[0];
        public BattleMoment moment;
        public StrikeZone strikes;
        /// <summary>The checkpoint banner on the path after this area.</summary>
        public WarBanner banner;

        public RoomRuntime Room { get; private set; }

        public void Prepare()
        {
            // RoomRuntime lives in DungeonBuilder.cs, so Unity cannot save it in a scene; it is added here.
            Room = gameObject.AddComponent<RoomRuntime>();
            Room.Interior = new Bounds(transform.position + Vector3.up * 2f, new Vector3(size.x, 4f, size.y));
            Room.CentreAnchor = transform.position + Vector3.right * (size.x * 0.2f);
            foreach (var point in enemyEntries) Room.SpawnPoints.Add(point.position);
            entry?.Set(false, true);
            exit?.Set(true, true);
        }

        public bool Inside(Vector3 at)
        {
            Vector3 delta = at - transform.position;
            return Mathf.Abs(delta.x) < size.x * 0.5f - Margin && Mathf.Abs(delta.z) < size.y * 0.5f - Margin;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(transform.position + Vector3.up, new Vector3(size.x, 2f, size.y));
            Gizmos.color = Color.red;
            foreach (var point in enemyEntries) if (point != null) Gizmos.DrawSphere(point.position, 0.4f);
        }
    }
}
