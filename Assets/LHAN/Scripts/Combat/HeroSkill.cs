using System;
using System.Collections;
using System.Collections.Generic;
using LHAN.Audio;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class HeroSkill : MonoBehaviour
    {
        [SerializeField] private WeaponRunner weaponRunner;
        [SerializeField] private Inventory inventory;
        [SerializeField] private HeroSkillDef def;
        private SpellCaster spellCaster;
        private AimResolver aim;
        private Health health;
        private float readyAt;
        private bool active;
        private GameObject ring;

        public HeroSkillDef Def => def;
        public bool IsReady => def != null && !active && Time.time >= readyAt;
        public bool IsActive => active;
        /// <summary>Bone Blender: other hand actions are ignored while spinning.</summary>
        public bool BlocksActions => active && def != null && def.id == "bone_blender";
        public float MoveMultiplier { get; private set; } = 1f;
        /// <summary>1 when ready, 0 right after use.</summary>
        public float ReadyFraction => def == null || active ? 0f
            : Mathf.Clamp01(1f - (readyAt - Time.time) / Mathf.Max(0.01f, EffectiveCooldown));
        public float EffectiveCooldown => def == null ? 0f
            : def.cooldown * (inventory != null ? inventory.SkillCooldownMultiplier : 1f);
        public event Action Activated;
        public event Action Ready;
        public event Action<int> RefillDodgeChargesRequested;

        private void Awake()
        {
            if (weaponRunner == null) weaponRunner = GetComponent<WeaponRunner>();
            if (inventory == null) inventory = GetComponent<Inventory>();
        }

        private void Resolve()
        {
            if (spellCaster == null) spellCaster = GetComponent<SpellCaster>();
            if (aim == null) aim = GetComponent<AimResolver>();
            if (health == null) health = GetComponent<Health>();
        }

        public void SetSkill(HeroSkillDef value)
        {
            ResetForNewRun();
            def = value;
        }

        public void ResetForNewRun()
        {
            StopAllCoroutines();
            EndEffect();
            readyAt = 0f;
        }

        public bool Activate()
        {
            if (!IsReady) return false;
            Resolve();
            if (def.refillDodgeCharges)
            {
                RefillDodgeChargesRequested?.Invoke(2 + (inventory != null ? inventory.DodgeChargeBonus : 0));
                GetComponent<LHAN.Player.PlayerVitals>()?.RefillDodgeCharges();
            }
            AudioManager.Instance?.Play(SfxId.SkillRally, transform.position);
            StartCoroutine(Run());
            Activated?.Invoke();
            return true;
        }

        public void ReduceCooldown(float seconds)
        {
            if (!active) readyAt = Mathf.Max(Time.time, readyAt - Mathf.Max(0f, seconds));
        }

        private IEnumerator Run()
        {
            active = true;
            CreateRing();
            float duration = Mathf.Max(0.5f, def.duration);
            switch (def.id)
            {
                case "rally_crank":
                    MoveMultiplier = def.moveSpeedMultiplier;
                    if (weaponRunner != null) weaponRunner.RateMultiplier = def.weaponRateMultiplier;
                    break;
                case "iron_curtain":
                    MoveMultiplier = def.moveSpeedMultiplier;
                    if (health != null) health.DamageFilter = BlocksFrontal;
                    break;
                case "bone_blender":
                    weaponRunner?.EndHold();
                    spellCaster?.CancelCharge();
                    StartCoroutine(Pulse(() => AreaDamage(transform.position, def.radius, def.damage, def.knockback)));
                    break;
                case "big_stomp":
                    AreaDamage(transform.position, def.radius, def.damage, def.knockback, stagger: true);
                    break;
                case "free_refill":
                    if (inventory != null) inventory.FreeEnergy = true;
                    break;
                case "static_field":
                    StartCoroutine(Pulse(ZapNearest));
                    break;
                case "arrow_forecast":
                    StartCoroutine(ArrowRain());
                    break;
                case "eagle_eye":
                    if (weaponRunner != null) { weaponRunner.AlwaysCritRanged = true; weaponRunner.BonusPierce = def.count; }
                    break;
                case "smoke_break":
                    EnemyBrain.PlayerHidden = true;
                    if (weaponRunner != null)
                    {
                        weaponRunner.NextAttackMultiplier = def.count;
                        float until = Time.time + duration;
                        while (Time.time < until && weaponRunner.NextAttackMultiplier > 1) yield return null;
                        duration = 0f;
                    }
                    break;
                case "knife_party":
                    ThrowKnives();
                    break;
            }
            if (duration > 0f) yield return new WaitForSeconds(duration);
            EndEffect();
            readyAt = Time.time + EffectiveCooldown;
            while (Time.time < readyAt) yield return null;
            Ready?.Invoke();
        }

        private void EndEffect()
        {
            if (active && def != null)
            {
                if (weaponRunner != null)
                {
                    weaponRunner.RateMultiplier = 1f;
                    weaponRunner.AlwaysCritRanged = false;
                    weaponRunner.BonusPierce = 0;
                    weaponRunner.NextAttackMultiplier = 1;
                }
                if (inventory != null) inventory.FreeEnergy = false;
                if (health != null) health.DamageFilter = null;
            }
            EnemyBrain.PlayerHidden = false;
            MoveMultiplier = 1f;
            active = false;
            if (ring != null) Destroy(ring);
            ring = null;
        }

        private bool BlocksFrontal(DamageInfo info)
        {
            Vector3 toSource = info.Direction.sqrMagnitude > 0.001f ? -info.Direction : info.Point - transform.position;
            toSource.y = 0f;
            return toSource.sqrMagnitude > 0.001f && Vector3.Angle(transform.forward, toSource) <= 60f;
        }

        private IEnumerator Pulse(Action pulse)
        {
            float interval = Mathf.Max(0.1f, def.interval);
            int pulses = Mathf.RoundToInt(def.duration / interval);
            for (int i = 0; i < pulses; i++)
            {
                pulse();
                yield return new WaitForSeconds(interval);
            }
        }

        private void ZapNearest()
        {
            var near = new List<EnemyTargetHit>();
            foreach (var hit in FindEnemies(transform.position, def.radius)) near.Add(hit);
            near.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            for (int i = 0; i < near.Count && i < def.count; i++) Damage(near[i], def.damage, 0f, StatusKind.Shock);
        }

        private IEnumerator ArrowRain()
        {
            var target = aim != null ? aim.Resolve(def.range) : null;
            Vector3 centre = target != null && target.AimPoint != null
                ? target.AimPoint.position : transform.position + transform.forward * 8f;
            centre.y = 0.05f;
            var marker = CreateDisc("ArrowRain", centre, def.radius, new Color(1f, 0.3f, 0.2f, 0.5f));
            yield return new WaitForSeconds(0.5f);
            float interval = Mathf.Max(0.1f, def.interval);
            for (int i = 0; i < Mathf.RoundToInt(def.duration / interval); i++)
            {
                AreaDamage(centre + Vector3.up, def.radius, def.damage, 0f);
                yield return new WaitForSeconds(interval);
            }
            if (marker != null) Destroy(marker);
        }

        private void ThrowKnives()
        {
            if (weaponRunner == null) return;
            for (int i = 0; i < def.count; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, i * 360f / def.count, 0f) * transform.forward;
                weaponRunner.LaunchSkillProjectile(direction, def.damage, 26f, def.range);
            }
        }

        private struct EnemyTargetHit
        {
            public IDamageable Target;
            public Component Component;
            public Vector3 Point;
            public float Distance;
        }

        private static IEnumerable<EnemyTargetHit> FindEnemies(Vector3 centre, float radius)
        {
            var seen = new HashSet<IDamageable>();
            foreach (var collider in Physics.OverlapSphere(centre, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                var target = DamageUtility.Find(collider);
                if (target == null || !target.IsAlive || target.Team != Team.Enemy || !seen.Add(target)) continue;
                Vector3 point = collider.bounds.center;
                yield return new EnemyTargetHit
                {
                    Target = target, Component = target as Component, Point = point,
                    Distance = Vector3.Distance(centre, point)
                };
            }
        }

        private void AreaDamage(Vector3 centre, float radius, int damage, float knockback, bool stagger = false)
        {
            foreach (var hit in FindEnemies(centre, radius))
            {
                Damage(hit, damage, knockback, null);
                if (stagger && hit.Component != null) hit.Component.GetComponent<EnemyBrain>()?.ForceStagger();
            }
        }

        private void Damage(EnemyTargetHit hit, int damage, float knockback, StatusKind? status)
        {
            var effects = hit.Component != null ? hit.Component.GetComponent<StatusEffects>() : null;
            int bonus = effects != null ? effects.ConsumeShockBonus() : 0;
            Vector3 direction = hit.Point - transform.position;
            direction.y = 0f;
            hit.Target.ApplyDamage(new DamageInfo(damage + bonus, Team.Player, DamageKind.Spell, hit.Point,
                direction.normalized, knockback, status, false));
            if (status.HasValue) effects?.Apply(status.Value, Team.Player);
        }

        private void CreateRing()
        {
            if (ring != null) Destroy(ring);
            float radius = def.radius > 0f && def.id != "arrow_forecast" ? def.radius : 0.85f;
            ring = CreateDisc("SkillRing", transform.position + Vector3.up * 0.03f, radius,
                new Color(1f, 0.75f, 0.1f, 0.65f));
            ring.transform.SetParent(transform, true);
            if (def.duration <= 0f) Destroy(ring, 0.5f);
        }

        private static GameObject CreateDisc(string name, Vector3 position, float radius, Color color)
        {
            var disc = new GameObject(name);
            disc.transform.position = position;
            var line = disc.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.widthMultiplier = 0.08f;
            line.positionCount = 48;
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48f;
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                line.material = new Material(shader);
                line.material.SetColor("_BaseColor", color);
            }
            return disc;
        }

        private void OnDisable() => EnemyBrain.PlayerHidden = false;
    }
}
