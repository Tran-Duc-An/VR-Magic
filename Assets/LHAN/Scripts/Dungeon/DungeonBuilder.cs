using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Builds the physical floor from a DungeonGraph: instantiates one RoomTile per node, wires
    /// doors/walls from the graph connections, spawns the player in the spawn room, and exposes the
    /// room controllers. Falls back to primitive geometry if no RoomTile prefab is assigned.
    /// </summary>
    public class DungeonBuilder : MonoBehaviour
    {
        [Header("Room prefab")]
        [Tooltip("RoomTile prefab with floor, 4 walls, 4 doors and a RoomController. If null, rooms are built from primitives.")]
        public GameObject roomTilePrefab;

        [Header("Materials")]
        public Material floorMat, floorAltMat, wallMat, pillarMat, doorMat, torchMat;

        [Header("Enemies")]
        public GameObject[] enemyPrefabs;

        [Header("Lights")]
        public bool placeTorches = true;
        public float torchRange = 15f;
        public float torchIntensity = 5.5f;

        private Transform root, enemiesRoot;
        private readonly List<RoomController> rooms = new List<RoomController>();
        private RoomController spawnRoom, bossRoom;

        public IReadOnlyList<RoomController> Rooms => rooms;
        public RoomController SpawnRoom => spawnRoom;
        public RoomController BossRoom => bossRoom;

        public void Build(DungeonGraphGenerator graph, CrankKnightPlayer player)
        {
            Clear();
            root = new GameObject("Dungeon").transform;
            enemiesRoot = new GameObject("Enemies").transform;
            enemiesRoot.SetParent(root, false);

            foreach (var node in graph.Rooms)
            {
                var rc = InstantiateRoom(node);
                rc.Init(node, node.connections);
                rc.enemyPrefabs = enemyPrefabs;
                rooms.Add(rc);
                if (node.type == RoomType.Spawn) spawnRoom = rc;
                if (node.type == RoomType.Boss) bossRoom = rc;
            }

            // Spawn player in the spawn room.
            if (player != null && spawnRoom != null)
            {
                player.ResetTo(spawnRoom.transform.position + Vector3.up * 0.06f, 90f);
            }
        }

        public void Clear()
        {
            foreach (var rc in rooms)
                if (rc != null && rc.gameObject != null) Destroy(rc.gameObject);
            rooms.Clear();
            spawnRoom = bossRoom = null;
            if (root != null) Destroy(root.gameObject);
            root = null;
            enemiesRoot = null;
        }

        private RoomController InstantiateRoom(RoomNode node)
        {
            GameObject go;
            RoomController rc;
            if (roomTilePrefab != null)
            {
                go = Instantiate(roomTilePrefab, node.center, Quaternion.identity, root);
                rc = go.GetComponent<RoomController>();
                if (rc == null) rc = go.AddComponent<RoomController>();
            }
            else
            {
                go = BuildPrimitiveRoom(node);
                rc = go.GetComponent<RoomController>();
                if (rc == null) rc = go.AddComponent<RoomController>();
            }
            return rc;
        }

        private GameObject BuildPrimitiveRoom(RoomNode node)
        {
            var go = new GameObject("Room");
            go.transform.position = node.center;
            go.transform.SetParent(root, false);

            var rc = go.AddComponent<RoomController>();
            rc.floor = AddBox(rc.transform, "Floor", Vector3.down * 0.25f,
                new Vector3(DungeonGraphGenerator.RoomSize + 1f, 0.5f, DungeonGraphGenerator.RoomSize + 1f), floorMat, true);
            AddBox(rc.transform, "Inlay", Vector3.up * 0.02f,
                new Vector3(DungeonGraphGenerator.RoomSize * 0.52f, 0.03f, DungeonGraphGenerator.RoomSize * 0.52f), floorAltMat, false);
            AddBox(rc.transform, "Inlay2", Vector3.up * 0.035f,
                new Vector3(DungeonGraphGenerator.RoomSize * 0.28f, 0.03f, DungeonGraphGenerator.RoomSize * 0.28f), floorMat, false);

            float wallH = 4.6f;
            rc.wallEast = AddBox(rc.transform, "Wall East", new Vector3(DungeonGraphGenerator.RoomSize * 0.5f, wallH * 0.5f, 0f),
                new Vector3(1f, wallH, DungeonGraphGenerator.RoomSize + 1f), wallMat, true);
            rc.wallWest = AddBox(rc.transform, "Wall West", new Vector3(-DungeonGraphGenerator.RoomSize * 0.5f, wallH * 0.5f, 0f),
                new Vector3(1f, wallH, DungeonGraphGenerator.RoomSize + 1f), wallMat, true);
            rc.wallNorth = AddBox(rc.transform, "Wall North", new Vector3(0f, wallH * 0.5f, DungeonGraphGenerator.RoomSize * 0.5f),
                new Vector3(DungeonGraphGenerator.RoomSize + 1f, wallH, 1f), wallMat, true);
            rc.wallSouth = AddBox(rc.transform, "Wall South", new Vector3(0f, wallH * 0.5f, -DungeonGraphGenerator.RoomSize * 0.5f),
                new Vector3(DungeonGraphGenerator.RoomSize + 1f, wallH, 1f), wallMat, true);

            rc.wallEast = rc.wallEast; rc.wallWest = rc.wallWest; rc.wallNorth = rc.wallNorth; rc.wallSouth = rc.wallSouth;

            // Doors (one per wall center) - enabled/disabled by RoomController per connection.
            rc.doorEast = AddBox(rc.transform, "Door East", new Vector3(DungeonGraphGenerator.RoomSize * 0.5f, 0f, 0f),
                new Vector3(0.4f, 3.7f, 3.4f), doorMat, true).gameObject;
            rc.doorWest = AddBox(rc.transform, "Door West", new Vector3(-DungeonGraphGenerator.RoomSize * 0.5f, 0f, 0f),
                new Vector3(0.4f, 3.7f, 3.4f), doorMat, true).gameObject;
            rc.doorNorth = AddBox(rc.transform, "Door North", new Vector3(0f, 0f, DungeonGraphGenerator.RoomSize * 0.5f),
                new Vector3(3.4f, 3.7f, 0.4f), doorMat, true).gameObject;
            rc.doorSouth = AddBox(rc.transform, "Door South", new Vector3(0f, 0f, -DungeonGraphGenerator.RoomSize * 0.5f),
                new Vector3(3.4f, 3.7f, 0.4f), doorMat, true).gameObject;

            // Torches.
            if (placeTorches)
            {
                rc.torchRoot = new GameObject("Torches");
                rc.torchRoot.transform.SetParent(rc.transform, false);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        var p = node.center + new Vector3(sx * 8.1f, 2.75f, sz * 8.1f);
                        AddBox(rc.torchRoot.transform, "Torch", p, new Vector3(0.24f, 0.34f, 0.24f), torchMat, false);
                        var lgo = new GameObject("Torch Light");
                        lgo.transform.SetParent(rc.torchRoot.transform, false);
                        lgo.transform.position = p + Vector3.up * 0.25f;
                        var l = lgo.AddComponent<Light>();
                        l.type = LightType.Point;
                        l.color = new Color(1f, 0.62f, 0.32f);
                        l.range = torchRange;
                        l.intensity = torchIntensity;
                        l.shadows = LightShadows.None;
                    }
            }

            rc.enemiesRoot = enemiesRoot;
            return go;
        }

        private GameObject AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (!collider && col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat != null ? mat : Fallback(Color.grey);
            return go;
        }

        private static Material fallback;
        private static Material Fallback(Color c)
        {
            if (fallback == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                fallback = new Material(sh != null ? sh : Shader.Find("Standard"));
            }
            fallback.SetColor("_BaseColor", c);
            return fallback;
        }
    }
}
