using System.Collections;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Player;
using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Arrows, catapult stones or rocks that fall on marked circles. The mark always comes first (§3.7).</summary>
    public sealed class StrikeZone : MonoBehaviour
    {
        public Vector2 size = new Vector2(28f, 20f);
        public float radius = 2f, warning = 1.2f, every = 12f;
        public int count = 3, playerDamage = 1, enemyDamage;
        /// <summary>Friendly rocks: the circles lie on enemies instead of near the player.</summary>
        public bool atEnemies;
        /// <summary>Volleys stop when this many enemies or fewer are left.</summary>
        public int quietBelow = 3;
        [SerializeField] private GameObject mark, missile;

        private float nextAt = -1f;
        private int volley;
        private PlayerController player;
        public bool Raining { get; private set; }

        public void Rain(bool on)
        {
            if (on == Raining) return;
            Raining = on;
            nextAt = Time.time + 2f;
        }

        private void Update()
        {
            if (!Raining || Time.time < nextAt) return;
            nextAt = Time.time + every;
            if (EnemyBrain.Alive.Count > quietBelow) Volley(count);
        }

        /// <summary>One circle near the player, the rest anywhere in the area.</summary>
        public void Volley(int circles)
        {
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            int seed = RunManager.Instance != null ? RunManager.Instance.Context.Seed : 1;
            var random = Rng.For(seed, 1, RngStream.Combat, 700 + volley++);
            float R(float half) => ((float)random.NextDouble() * 2f - 1f) * half;
            for (int i = 0; i < circles; i++)
            {
                Vector3 at = transform.position + new Vector3(R(size.x * 0.5f), 0f, R(size.y * 0.5f));
                if (atEnemies && EnemyBrain.Alive.Count > 0 && EnemyBrain.Alive[random.Next(EnemyBrain.Alive.Count)] is EnemyBrain foe && foe != null)
                    at = Clamp(foe.transform.position + new Vector3(R(1f), 0f, R(1f)));
                else if (!atEnemies && i == 0 && player != null) at = Clamp(player.transform.position + new Vector3(R(1.2f), 0f, R(1.2f)));
                if (atEnemies && player != null)
                {
                    // Friends aim away from the player, and the fallen rock must not stand around them.
                    Vector3 away = at - player.transform.position;
                    away.y = 0f;
                    float clear = radius + 1.8f;
                    if (away.magnitude < clear) at = player.transform.position + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right) * clear;
                }
                StartCoroutine(Fall(at, i * 0.12f, (float)random.NextDouble() * 360f));
            }
        }

        private Vector3 Clamp(Vector3 at)
        {
            Vector3 delta = at - transform.position;
            return transform.position + new Vector3(Mathf.Clamp(delta.x, -size.x * 0.5f, size.x * 0.5f), 0f, Mathf.Clamp(delta.z, -size.y * 0.5f, size.y * 0.5f));
        }

        private IEnumerator Fall(Vector3 at, float delay, float turn)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            var ring = Instantiate(mark, at + Vector3.up * 0.06f, Quaternion.identity, transform);
            ring.transform.localScale = new Vector3(radius, 1f, radius);
            ring.SetActive(true);
            var thing = Instantiate(missile, at + Vector3.up * 40f, Quaternion.Euler(0f, turn, 0f), transform);
            thing.SetActive(true);
            for (float t = 0f; t < warning; t += Time.deltaTime)
            {
                float left = warning - t;
                thing.transform.position = at + Vector3.up * (left * 34f);
                ring.transform.localScale = new Vector3(radius, 1f, radius) * (0.94f + 0.06f * Mathf.Sin(t * 22f));
                yield return null;
            }
            thing.transform.position = at;
            Destroy(ring);
            Strike(at);
            yield return new WaitForSeconds(3f);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime) { thing.transform.position = at + Vector3.down * (t * 3f); yield return null; }
            Destroy(thing);
        }

        private void Strike(Vector3 at)
        {
            if (player != null && player.IsAlive && Flat(player.transform.position, at) <= radius)
                player.ApplyDamage(new DamageInfo(playerDamage, Team.Neutral, DamageKind.Trap, at, Vector3.zero, 0f, null, false));
            if (enemyDamage <= 0) return;
            for (int i = EnemyBrain.Alive.Count - 1; i >= 0; i--)
            {
                var enemy = EnemyBrain.Alive[i];
                if (enemy != null && enemy.IsAlive && Flat(enemy.transform.position, at) <= radius)
                    enemy.ApplyDamage(new DamageInfo(enemyDamage, Team.Neutral, DamageKind.Trap, at, (enemy.transform.position - at).normalized, 1f, null, false));
            }
        }

        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }
}
