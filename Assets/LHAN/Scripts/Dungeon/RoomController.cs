using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// One instanced dungeon room: floor, 4 wall segments (E/W/N/S), 4 doorway sockets, doors and
    /// lights. Walls are auto-walled on unconnected sockets; doors block movement while the room
    /// is locked (combat wave) and open on clear. The room's enemy spawner handles waves.
    /// </summary>
    public class RoomController : MonoBehaviour
    {
        [Header("Sockets (world directions from room center)")]
        public Transform socketEast;
        public Transform socketWest;
        public Transform socketNorth;
        public Transform socketSouth;

        [Header("Parts (optional; builder assigns if missing)")]
        public GameObject floor;
        public Transform wallsRoot;
        public GameObject wallEast, wallWest, wallNorth, wallSouth;
        public GameObject doorEast, doorWest, doorNorth, doorSouth;
        public GameObject torchRoot;
        public GameObject centerLight;

        [Header("Combat")]
        public Transform enemiesRoot;
        public GameObject[] enemyPrefabs;
        public int enemyCount = 3;
        public float spawnRadius = 6f;
        public bool startLocked;
        public bool autoSpawnOnEnter = true;

        private readonly List<GameObject> spawnedEnemies = new List<GameObject>();
        private readonly List<GameObject> doors = new List<GameObject>();
        private readonly List<GameObject> walls = new List<GameObject>();
        private bool locked;
        private bool cleared;
        private bool active;
        private RoomNode node;

        public RoomNode Node => node;
        public bool Locked => locked;
        public bool Cleared => cleared;
        public bool Active => active;
        public int EnemiesRemaining => spawnedEnemies.Count;

        public void Init(RoomNode node, bool[] connections)
        {
            this.node = node;
            gameObject.name = "Room " + node.displayName + " (" + node.cell.x + "," + node.cell.y + ")";
            transform.position = node.center;

            // Build sockets if missing (centered on the room's door edges).
            EnsureSockets();

            // Walls: disable wall segments that have an open connection (doorway).
            SetWall(wallEast, socketEast, connections[0]);
            SetWall(wallWest, socketWest, connections[1]);
            SetWall(wallNorth, socketNorth, connections[2]);
            SetWall(wallSouth, socketSouth, connections[3]);

            // Doors: one per connected socket.
            AddDoor(doorEast, socketEast, connections[0]);
            AddDoor(doorWest, socketWest, connections[1]);
            AddDoor(doorNorth, socketNorth, connections[2]);
            AddDoor(doorSouth, socketSouth, connections[3]);

            locked = startLocked || node.locked;
            cleared = node.cleared;
            active = false;
            RefreshDoors();

            if (!locked && cleared) OpenAllDoors();
        }

        /// <summary>Called when the player enters this room: lock + spawn a combat wave.</summary>
        public void OnPlayerEnter(CrankKnightPlayer player)
        {
            if (node.type == RoomType.Spawn || node.type == RoomType.Chest || node.type == RoomType.Shop || node.type == RoomType.Special)
                return; // safe rooms: no combat
            Activate(player);
        }

        /// <summary>Called when the player leaves the room.</summary>
        public void OnPlayerLeft() { }

        private void EnsureSockets()
        {
            if (socketEast == null) socketEast = MakeSocket("Socket East", new Vector3(DungeonGraphGenerator.RoomSize * 0.5f, 0f, 0f));
            if (socketWest == null) socketWest = MakeSocket("Socket West", new Vector3(-DungeonGraphGenerator.RoomSize * 0.5f, 0f, 0f));
            if (socketNorth == null) socketNorth = MakeSocket("Socket North", new Vector3(0f, 0f, DungeonGraphGenerator.RoomSize * 0.5f));
            if (socketSouth == null) socketSouth = MakeSocket("Socket South", new Vector3(0f, 0f, -DungeonGraphGenerator.RoomSize * 0.5f));
        }

        private Transform MakeSocket(string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private void SetWall(GameObject wall, Transform socket, bool open)
        {
            if (wall == null) return;
            wall.SetActive(!open); // auto-wall when unconnected
            if (socket != null) wall.transform.SetPositionAndRotation(socket.position, socket.rotation);
            walls.Add(wall);
        }

        private void AddDoor(GameObject door, Transform socket, bool connected)
        {
            if (door == null) return;
            door.SetActive(connected);
            if (socket != null) door.transform.SetPositionAndRotation(socket.position, socket.rotation);
            var col = door.GetComponent<Collider>();
            if (col != null) col.enabled = false; // doors open by default; locked state set via Lock()
            doors.Add(door);
        }

        public void Lock()
        {
            locked = true;
            RefreshDoors();
        }

        public void Unlock()
        {
            locked = false;
            cleared = true;
            if (node != null) node.cleared = true;
            RefreshDoors();
            OpenAllDoors();
        }

        private void RefreshDoors()
        {
            foreach (var d in doors)
            {
                if (d == null) continue;
                var col = d.GetComponent<Collider>();
                if (col != null) col.enabled = locked;
                var r = d.GetComponent<Renderer>();
                if (r != null) r.enabled = locked;
            }
        }

        private void OpenAllDoors()
        {
            foreach (var d in doors)
            {
                if (d == null) continue;
                var col = d.GetComponent<Collider>();
                if (col != null) col.enabled = false;
                var r = d.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
            }
        }

        public void Activate(CrankKnightPlayer player)
        {
            if (active || cleared) return;
            active = true;
            Lock();
            SpawnEnemies(player);
        }

        private void SpawnEnemies(CrankKnightPlayer player)
        {
            if (enemiesRoot == null) enemiesRoot = transform;
            if (player == null) return;
            for (int i = 0; i < enemyCount; i++)
            {
                var prefab = enemyPrefabs.Length > 0 ? enemyPrefabs[Random.Range(0, enemyPrefabs.Length)] : null;
                Vector2 c = Random.insideUnitCircle * spawnRadius;
                GameObject go;
                Transform visual;
                if (prefab == null)
                {
                    go = new GameObject("Enemy");
                    go.transform.position = transform.position + new Vector3(c.x, 0f, c.y);
                    go.transform.SetParent(enemiesRoot);
                    var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    cap.name = "Visual";
                    cap.transform.SetParent(go.transform, false);
                    cap.transform.localPosition = Vector3.up * 1f;
                    cap.transform.localScale = new Vector3(0.6f, 1.2f, 0.6f);
                    var mr = cap.GetComponent<MeshRenderer>();
                    var sh = Shader.Find("Universal Render Pipeline/Lit");
                    if (mr != null && sh != null)
                    {
                        mr.sharedMaterial = new Material(sh);
                        mr.sharedMaterial.SetColor("_BaseColor", new Color(0.33f, 0.42f, 0.28f, 1f));
                    }
                    var col = cap.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    visual = cap.transform;
                }
                else
                {
                    go = Instantiate(prefab, transform.position + new Vector3(c.x, 0f, c.y), Quaternion.identity, enemiesRoot);
                    visual = go.transform.Find("Visual");
                }
                var enemy = go.GetComponent<CrankEnemy>();
                if (enemy == null) enemy = go.AddComponent<CrankEnemy>();
                float hp = 55f * node.difficulty, speed = 3.1f, dmg = 7f;
                enemy.Setup(CrankEnemy.Kind.Melee, 0, player, null, visual, hp, speed, dmg, 1f);
                enemy.Died += OnEnemyDied;
                enemy.Activate();
                spawnedEnemies.Add(go);
            }
        }

        private void OnEnemyDied(CrankEnemy enemy)
        {
            enemy.Died -= OnEnemyDied;
            LHANGameManager.Instance?.RegisterKill();
            RegisterEnemyDeath(enemy.gameObject);
        }

        public void RegisterEnemyDeath(GameObject enemy)
        {
            spawnedEnemies.Remove(enemy);
            if (spawnedEnemies.Count == 0 && active)
            {
                active = false;
                Unlock();
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0f, 1f, 0f, 0.2f);
            Gizmos.DrawWireCube(transform.position, new Vector3(DungeonGraphGenerator.RoomSize, 0.1f, DungeonGraphGenerator.RoomSize));
        }
    }
}
