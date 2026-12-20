using UnityEngine;
using UnityEngine.Rendering;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Slow glowing orb fired by enemy casters and the boss. Hurts the player on touch.</summary>
    public class CrankEnemyProjectile : MonoBehaviour
    {
        private Vector3 direction;
        private float speed, damage, life = 5f;
        private CrankKnightPlayer target;
        private Vector3 knock;

        public static void Spawn(Vector3 position, Vector3 direction, float speed, float damage,
            CrankKnightPlayer target, Material material, float size = 0.34f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "Enemy Projectile";
            go.transform.position = position;
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var p = go.AddComponent<CrankEnemyProjectile>();
            p.direction = direction.sqrMagnitude > 1e-5f ? direction.normalized : Vector3.forward;
            p.speed = speed;
            p.damage = damage;
            p.target = target;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            transform.position += direction * (speed * dt);
            life -= dt;
            if (life <= 0f) { Destroy(gameObject); return; }
            if (target == null || !target.Alive) return;
            Vector3 to = target.Center - transform.position;
            if (to.sqrMagnitude < 0.85f * 0.85f)
            {
                target.TakeDamage(damage, transform.position);
                VfxKit.Burst(transform.position, Quaternion.identity, new BurstSpec
                {
                    Count = 12, ColorA = new Color(1f, 0.6f, 1f), ColorB = new Color(0.8f, 0.2f, 0.9f),
                    Speed = new Vector2(1.5f, 4f), Size = new Vector2(0.04f, 0.1f), Life = new Vector2(0.15f, 0.35f),
                    Radius = 0.2f, Stretched = true, Drag = 2f, Material = VfxKit.Hot
                });
                Destroy(gameObject);
            }
        }
    }
}
