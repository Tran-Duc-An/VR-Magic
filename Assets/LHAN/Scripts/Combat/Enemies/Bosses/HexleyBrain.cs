using System.Collections;
using System.Linq;
using LHAN.Combat;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class HexleyBrain : BossBrain
    {
        protected override IEnumerator PhaseLoop(int phase)
        {
            if (phase == 1)
            {
                while (IsAlive && Phase == 1)
                {
                    yield return TaxVolley(3);
                    yield return Teleport();
                    yield return PaperTrail();
                }
            }
            else if (phase == 2)
            {
                float nextTeleport = Time.time + 6f;
                while (IsAlive && Phase == 2)
                {
                    yield return FloorFine();
                    if (Time.time >= nextTeleport) { yield return Teleport(); nextTeleport = Time.time + 6f; }
                }
            }
            else
            {
                while (IsAlive && Phase == 3)
                {
                    yield return BoltSpiral();
                    yield return TaxVolley(1);
                    yield return FloorFine();
                }
            }
        }

        private IEnumerator TaxVolley(int volleys)
        {
            Fighter?.Play("Cast_Hold", 0.8f * Tempo);
            yield return new WaitForSeconds(0.8f * Tempo);
            for (int volley = 0; volley < volleys; volley++)
            {
                FacePlayer();
                Fighter?.Play("Cast", 0.45f);
                FireFan(5, 50f, 11f, 1);
                if (volley + 1 < volleys) yield return new WaitForSeconds(0.5f);
            }
            yield return new WaitForSeconds(1.2f);
        }

        private IEnumerator Teleport()
        {
            yield return new WaitForSeconds(0.5f);
            var player = PlayerTransform;
            if (player != null)
            {
                Vector2 offset = Random.insideUnitCircle.normalized * 8f;
                transform.position = player.position + new Vector3(offset.x, 0f, offset.y);
            }
            yield return new WaitForSeconds(0.8f);
        }

        private IEnumerator PaperTrail()
        {
            Fighter?.Play("Cast_Raise", 1.1f);
            yield return new WaitForSeconds(0.6f);
            for (int i = 0; i < 6; i++)
            {
                FacePlayer();
                FireFan(1, 0f, 7f, 1, 90f);
                yield return new WaitForSeconds(0.08f);
            }
            yield return new WaitForSeconds(1f);
        }

        private IEnumerator FloorFine()
        {
            Fighter?.Play("Cast_Raise", 0.8f * Tempo);
            yield return new WaitForSeconds(0.8f * Tempo);
            Vector3 centre = PlayerTransform != null ? PlayerTransform.position : transform.position;
            for (int i = 0; i < 5; i++)
            {
                Vector2 offset = Random.insideUnitCircle * 2f;
                StartCoroutine(FineAt(centre + new Vector3(offset.x, 0f, offset.y)));
            }
            yield return new WaitForSeconds(1.2f);
            yield return new WaitForSeconds(0.4f);
        }

        private IEnumerator FineAt(Vector3 position)
        {
            // The circle fills up until it blows, so there is always time to walk out of it.
            const float fuse = 1.2f;
            var circle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            circle.name = "FloorFine";
            Destroy(circle.GetComponent<Collider>());
            circle.GetComponent<Renderer>().material.color = new Color(0.55f, 0.20f, 0.75f);
            for (float t = 0f; t < fuse; t += Time.deltaTime)
            {
                float size = 4f * Mathf.Lerp(0.35f, 1f, t / fuse);
                circle.transform.position = new Vector3(position.x, 0.02f, position.z);
                circle.transform.localScale = new Vector3(size, 0.01f, size);
                yield return null;
            }
            Destroy(circle);
            DamagePlayerArea(position, 2f, 2);
        }

        private IEnumerator BoltSpiral()
        {
            Fighter?.Play("Cast_Hold", 3.8f);
            yield return new WaitForSeconds(0.8f);
            float duration = 3f;
            float elapsed = 0f;
            int shot = 0;
            while (elapsed < duration)
            {
                transform.Rotate(Vector3.up, 12f);
                FireFan(1, 0f, 8f, 1);
                yield return new WaitForSeconds(0.08f);
                elapsed += 0.08f;
                shot++;
            }
        }

        private void FireFan(int count, float spread, float speed, int damage, float turnRate = 0f)
        {
            Vector3 origin = transform.position + Vector3.up * 1.4f;
            Vector3 forward = PlayerTransform != null
                ? (PlayerTransform.position + Vector3.up - origin).normalized : transform.forward;
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : i / (float)(count - 1) - 0.5f;
                Vector3 dir = Quaternion.AngleAxis(t * spread, Vector3.up) * forward;
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "HexleyBolt";
                go.transform.position = origin;
                go.transform.localScale = Vector3.one * 0.2f;
                var collider = go.GetComponent<Collider>();
                if (collider != null) collider.isTrigger = true;
                var projectile = go.AddComponent<Projectile>();
                projectile.Launch(new ProjectileSpec
                {
                    speed = speed, radius = 0.2f, homingTurnRate = turnRate, lifetime = 4f
                }, origin, dir, null, Team.Enemy, damage, DamageKind.Projectile, null, 0f, SfxId.Zap,
                    false, transform);
            }
        }
    }
}
