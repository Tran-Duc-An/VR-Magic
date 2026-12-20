using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class ProjectilePool : MonoBehaviour
    {
        [SerializeField, Min(1)] private int capacityPerPrefab = 64;
        private readonly Dictionary<GameObject, Queue<Projectile>> available = new Dictionary<GameObject, Queue<Projectile>>();
        private readonly Dictionary<Projectile, GameObject> origins = new Dictionary<Projectile, GameObject>();

        public Projectile Get(GameObject prefab)
        {
            if (prefab == null) return null;
            if (!available.TryGetValue(prefab, out var queue))
            {
                queue = new Queue<Projectile>(capacityPerPrefab);
                available.Add(prefab, queue);
            }

            while (queue.Count > 0)
            {
                var cached = queue.Dequeue();
                if (cached != null) { cached.gameObject.SetActive(true); return cached; }
            }
            var instance = Instantiate(prefab, transform);
            var projectile = instance.GetComponent<Projectile>();
            if (projectile == null) projectile = instance.AddComponent<Projectile>();
            origins[projectile] = prefab;
            return projectile;
        }

        public Projectile GetOrCreate(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            var projectile = Get(prefab);
            if (projectile != null) projectile.transform.SetPositionAndRotation(position, rotation);
            return projectile;
        }

        public void Release(Projectile projectile)
        {
            if (projectile == null) return;
            projectile.ResetForPool();
            projectile.gameObject.SetActive(false);
            if (!origins.TryGetValue(projectile, out var prefab) || prefab == null)
            {
                Destroy(projectile.gameObject);
                return;
            }
            if (!available.TryGetValue(prefab, out var queue))
                available[prefab] = queue = new Queue<Projectile>();
            if (queue.Count < capacityPerPrefab) queue.Enqueue(projectile);
            else Destroy(projectile.gameObject);
        }

        public static ProjectilePool FindOrCreate()
        {
            var pool = FindFirstObjectByType<ProjectilePool>();
            if (pool != null) return pool;
            var root = new GameObject("ProjectilePool");
            return root.AddComponent<ProjectilePool>();
        }
    }
}
