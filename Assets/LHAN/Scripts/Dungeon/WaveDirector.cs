using System.Collections;
using System.Collections.Generic;
using LHAN.Combat;
using LHAN.Combat.Loot;
using LHAN.Core;
using LHAN.Dungeon.Interactables;
using UnityEngine;

namespace LHAN.Dungeon
{
    public sealed class WaveDirector : MonoBehaviour
    {
        [SerializeField] private Transform enemyRoot;
        [SerializeField, Range(1, 12)] private int maxAlive = 12;
        private readonly List<EnemyBrain> spawned = new List<EnemyBrain>();
        private Coroutine waveRoutine;

        private const int AmbushBudget = 6;

        public bool Running => waveRoutine != null;
        /// <summary>Wave now, counted from 1, and how many this room has; 0 before the first one.</summary>
        public int Wave { get; private set; }
        public int WaveCount { get; private set; }
        public event System.Action<RoomRuntime> RoomCleared;

        public void Begin(RoomRuntime room, FloorRecipe recipe, bool champion)
        {
            if (room == null || recipe == null || Running) return;
            if (enemyRoot == null) enemyRoot = transform;
            room.Lock();
            if (room.GetComponent<RoomFlowField>() == null)
            {
                var flow = room.gameObject.AddComponent<RoomFlowField>();
                flow.Bake(room.Interior, LayerMask.GetMask("LHAN_Wall", "LHAN_Cover", "Wall", "Cover"));
            }
            waveRoutine = StartCoroutine(RunWaves(room, recipe, champion));
        }

        /// <summary>§2.18: Ambush = 1 champion Rattle Guard plus a budget-6 wave; reward is a gold chest.</summary>
        public void BeginAmbush(RoomRuntime room, FloorRecipe recipe)
        {
            if (room == null || recipe == null || Running) return;
            if (enemyRoot == null) enemyRoot = transform;
            room.Lock();
            if (room.GetComponent<RoomFlowField>() == null)
            {
                var flow = room.gameObject.AddComponent<RoomFlowField>();
                flow.Bake(room.Interior, LayerMask.GetMask("LHAN_Wall", "LHAN_Cover", "Wall", "Cover"));
            }
            waveRoutine = StartCoroutine(RunAmbush(room, recipe));
        }

        private IEnumerator RunAmbush(RoomRuntime room, FloorRecipe recipe)
        {
            int runSeed = RunManager.Instance != null ? RunManager.Instance.Context.Seed : 1;
            int floorIndex = RunManager.Instance != null ? RunManager.Instance.Context.FloorIndex : recipe.floorIndex;
            var random = Rng.For(runSeed, floorIndex, RngStream.Waves, room.Node != null ? room.Node.Id * 97 + 5 : 5);
            var guard = FindEnemyDef("e_rattle_guard");
            if (guard != null)
            {
                SpawnEnemy(guard, recipe.enemyHpScale, true, room, random);
                yield return new WaitForSeconds(0.25f);
            }
            Wave = WaveCount = 1;
            yield return SpawnWave(room, recipe, AmbushBudget, false, 0);
            while (CountAlive(room) > 0) yield return new WaitForSeconds(0.1f);
            room.Unlock();
            GrantAmbushReward(room);
            RunManager.Instance?.NotifyRoomCleared(room);
            RoomCleared?.Invoke(room);
            waveRoutine = null;
        }

        public static EnemyDef FindEnemyDef(string id)
        {
            EnemyDef[] all = DataCatalog.FindAll<EnemyDef>();
            foreach (var def in all)
                if (def != null && def.id == id) return def;
            foreach (var def in all)
                if (def != null && def.displayName == "Rattle Guard") return def;
            return null;
        }

        private void GrantAmbushReward(RoomRuntime room)
        {
            if (room == null) return;
            SpawnRewardChest(room, ChestType.Gold);
        }

        // Campaign battles choose every enemy by hand and run their own order of waves.
        public void Prepare(RoomRuntime room)
        {
            if (enemyRoot == null) enemyRoot = transform;
            room.Lock();
            if (room.GetComponent<RoomFlowField>() != null) return;
            room.gameObject.AddComponent<RoomFlowField>()
                .Bake(room.Interior, LayerMask.GetMask("LHAN_Wall", "LHAN_Cover", "Wall", "Cover"));
        }

        public int AliveCount => CountAlive(null);
        public event System.Action<EnemyBrain> Spawned;

        public IEnumerator SpawnList(RoomRuntime room, IReadOnlyList<EnemyDef> list, float hpScale, int waveIndex)
        {
            int runSeed = RunManager.Instance != null ? RunManager.Instance.Context.Seed : 1;
            var random = Rng.For(runSeed, 1, RngStream.Waves, waveIndex);
            foreach (var def in list)
            {
                while (CountGlobalAlive() >= maxAlive) yield return new WaitForSeconds(0.1f);
                SpawnEnemy(def, hpScale, false, room, random);
                yield return new WaitForSeconds(0.2f);
            }
        }

        public void StopWaves()
        {
            if (waveRoutine != null) StopCoroutine(waveRoutine);
            waveRoutine = null;
            Wave = WaveCount = 0;
        }

        private IEnumerator RunWaves(RoomRuntime room, FloorRecipe recipe, bool champion)
        {
            int[] budgets = recipe.waveBudgets ?? new int[0];
            for (int index = 0; index < budgets.Length; index++)
            {
                Wave = index + 1;
                WaveCount = budgets.Length;
                yield return SpawnWave(room, recipe, budgets[index], champion, index);
                bool last = index + 1 >= budgets.Length;
                // §2.14: the next wave starts when one enemy is left or 20 s after spawning; the last must be cleared.
                float deadline = Time.time + 20f;
                while (CountAlive(room) > (last ? 0 : 1) && (last || Time.time < deadline))
                    yield return new WaitForSeconds(0.1f);
                if (!last) yield return new WaitForSeconds(0.75f);
            }
            Wave = WaveCount = 0;
            room.Unlock();
            GrantClearReward(room);
            RunManager.Instance?.NotifyRoomCleared(room);
            RoomCleared?.Invoke(room);
            waveRoutine = null;
        }

        private IEnumerator SpawnWave(RoomRuntime room, FloorRecipe recipe, int budget, bool champion, int waveIndex)
        {
            int runSeed = RunManager.Instance != null ? RunManager.Instance.Context.Seed : 1;
            int floorIndex = RunManager.Instance != null ? RunManager.Instance.Context.FloorIndex : recipe.floorIndex;
            var random = Rng.For(runSeed, floorIndex, RngStream.Waves, room.Node != null ? room.Node.Id * 31 + waveIndex : waveIndex);
            int remaining = Mathf.Max(0, budget);
            int guard = 0;
            var picked = new Dictionary<EnemyDef, int>();
            while (remaining > 0 && guard++ < budget * 4 + 8)
            {
                while (CountGlobalAlive() >= maxAlive) yield return new WaitForSeconds(0.1f);
                var def = ChooseEnemy(recipe.enemyPool, remaining, random, picked);
                if (def == null) break;
                picked[def] = picked.TryGetValue(def, out int soFar) ? soFar + 1 : 1;
                int cost = Mathf.Max(1, def.budget);
                remaining = Mathf.Max(0, remaining - cost);
                SpawnEnemy(def, recipe.enemyHpScale, champion && waveIndex == 0, room, random);
                yield return new WaitForSeconds(0.2f);
            }
        }

        private EnemyDef ChooseEnemy(EnemyDef[] pool, int remaining, System.Random random, Dictionary<EnemyDef, int> picked)
        {
            if (pool == null || pool.Length == 0) return null;
            var eligible = new List<EnemyDef>();
            foreach (var def in pool)
                if (def != null && def.budget <= remaining &&
                    (def.maxPerWave <= 0 || !picked.TryGetValue(def, out int count) || count < def.maxPerWave))
                    eligible.Add(def);
            return eligible.Count == 0 ? null : eligible[random.Next(eligible.Count)];
        }

        private void GrantClearReward(RoomRuntime room)
        {
            if (room == null || room.Node == null) return;
            bool champion = room.Node.Type == RoomType.Champion;
            if (!champion && room.Node.Type != RoomType.Combat) return;
            var inventory = FindFirstObjectByType<Inventory>();
            if (inventory == null) return;
            int baseGold = champion ? 10 : 5;
            inventory.AddGold(inventory.ScaleRoomClearGold(baseGold));
            int seed = RunManager.Instance != null ? RunManager.Instance.Context.Seed : 1;
            int floor = RunManager.Instance != null ? RunManager.Instance.Context.FloorIndex : 1;
            var random = Rng.For(seed, floor, RngStream.Loot, room.Node.Id);
            if (champion || random.NextDouble() < 0.30)
                SpawnRewardChest(room, champion ? ChestType.Gold : ChestType.Small);
        }

        private void SpawnRewardChest(RoomRuntime room, ChestType type)
        {
            Vector3 centre = new Vector3(room.Interior.center.x, 0f, room.Interior.center.z);
            DungeonPopulator.CreateChest(centre, type, room.transform);
        }

        private void SpawnEnemy(EnemyDef def, float hpScale, bool champion, RoomRuntime room, System.Random random)
        {
            Vector3 position;
            if (room.SpawnPoints.Count > 0)
                position = room.SpawnPoints[random.Next(room.SpawnPoints.Count)];
            else
                position = room.Interior.center + new Vector3((float)(random.NextDouble() - 0.5) * 8f,
                    0f, (float)(random.NextDouble() - 0.5) * 8f);
            GameObject enemy;
            if (def.prefab != null) enemy = Instantiate(def.prefab, position, Quaternion.identity, enemyRoot);
            else
            {
                enemy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                enemy.name = def.displayName;
                enemy.transform.SetParent(enemyRoot, true);
                enemy.transform.position = position;
            }
            var brain = enemy.GetComponent<EnemyBrain>();
            if (brain == null) brain = enemy.AddComponent<EnemyBrain>();
            spawned.Add(brain);
            brain.Died += () => spawned.Remove(brain);
            brain.Init(def, hpScale, champion, room);
            Spawned?.Invoke(brain);
        }

        private int CountAlive(RoomRuntime room)
        {
            spawned.RemoveAll(enemy => enemy == null || !enemy.IsAlive);
            int count = 0;
            foreach (var enemy in spawned)
                if (enemy != null && enemy.IsAlive && (room == null || enemy.transform.IsChildOf(enemyRoot))) count++;
            return count;
        }

        private static int CountGlobalAlive()
        {
            int count = 0;
            foreach (var enemy in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
                if (enemy != null && enemy.IsAlive) count++;
            return count;
        }
    }
}
