using System;
using System.Collections;
using LHAN.Audio;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class HeroSkill : MonoBehaviour
    {
        [SerializeField] private WeaponRunner weaponRunner;
        [SerializeField] private Inventory inventory;
        [SerializeField, Min(0f)] private float cooldown = 15f;
        [SerializeField, Min(0f)] private float duration = 5f;
        private float readyAt;
        private bool active;
        private GameObject rallyRing;

        public bool IsReady => !active && Time.time >= readyAt;
        public bool IsActive => active;
        public float MoveMultiplier { get; private set; } = 1f;
        public event Action Activated;
        public event Action Ready;
        public event Action<int> RefillDodgeChargesRequested;

        private void Awake()
        {
            if (weaponRunner == null) weaponRunner = GetComponent<WeaponRunner>();
            if (inventory == null) inventory = GetComponent<Inventory>();
            readyAt = Time.time;
        }

        public bool Activate()
        {
            if (!IsReady) return false;
            RefillDodgeChargesRequested?.Invoke(2 + (inventory != null ? inventory.DodgeChargeBonus : 0));
            StartCoroutine(Rally());
            return true;
        }

        public void ReduceCooldown(float seconds)
        {
            if (!active) readyAt = Mathf.Max(Time.time, readyAt - Mathf.Max(0f, seconds));
        }

        private IEnumerator Rally()
        {
            active = true;
            MoveMultiplier = 1.2f;
            if (weaponRunner != null) weaponRunner.RateMultiplier *= 1.6f;
            var health = GetComponent<Health>();
            if (health != null) { }
            CreateRing();
            AudioManager.Instance?.Play(SfxId.SkillRally, transform.position);
            Activated?.Invoke();
            yield return new WaitForSeconds(duration);
            if (weaponRunner != null) weaponRunner.RateMultiplier /= 1.6f;
            MoveMultiplier = 1f;
            active = false;
            readyAt = Time.time + cooldown * (inventory != null ? inventory.SkillCooldownMultiplier : 1f);
            if (rallyRing != null) Destroy(rallyRing);
            rallyRing = null;
            StartCoroutine(ReadyNotification());
        }

        private IEnumerator ReadyNotification()
        {
            while (Time.time < readyAt) yield return null;
            Ready?.Invoke();
        }

        private void CreateRing()
        {
            if (rallyRing != null) Destroy(rallyRing);
            rallyRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rallyRing.name = "RallyRing";
            rallyRing.transform.SetParent(transform, false);
            rallyRing.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            rallyRing.transform.localScale = new Vector3(1.7f, 0.015f, 1.7f);
            var collider = rallyRing.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = rallyRing.GetComponent<Renderer>();
            if (renderer != null && renderer.material.HasProperty("_BaseColor"))
                renderer.material.SetColor("_BaseColor", new Color(1f, 0.75f, 0.1f, 0.65f));
        }
    }
}
