using System.Collections;
using System.Collections.Generic;
using LHAN.Audio;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class SpellCaster : MonoBehaviour
    {
        [SerializeField] private Inventory inventory;
        [SerializeField] private AimResolver aimResolver;
        [SerializeField] private Transform castPoint;
        [SerializeField] private ProjectilePool projectilePool;
        [SerializeField] private Animator animator;
        [SerializeField, Min(0.01f)] private float minimumCharge = 0.6f;
        [SerializeField, Min(0.02f)] private float maximumCharge = 1.5f;
        private float chargeStarted, cooldownUntil;
        private bool charging;
        private readonly Dictionary<string, int> castsByFloor = new Dictionary<string, int>();
        private int currentFloor;

        public float CooldownReady => Mathf.Clamp01(1f - (cooldownUntil - Time.time) / 1.5f);

        public void Bind(Animator value, Transform cast)
        {
            animator = value;
            castPoint = cast;
        }

        public void ResetForNewRun()
        {
            StopAllCoroutines();
            CancelCharge();
            cooldownUntil = 0f;
            castsByFloor.Clear();
            currentFloor = 0;
        }

        public float ChargeNormalized => !charging ? 0f
            : Mathf.Clamp01((Time.time - chargeStarted - minimumCharge) / Mathf.Max(0.01f, maximumCharge - minimumCharge));
        public bool IsCharging => charging;

        private void Awake()
        {
            if (inventory == null) inventory = GetComponent<Inventory>();
            if (aimResolver == null) aimResolver = GetComponent<AimResolver>();
            if (projectilePool == null) projectilePool = ProjectilePool.FindOrCreate();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        private void PlayCastAnimation(SpellDef spell)
        {
            if (animator == null) return;
            string clipName = "Ranged_Magic_Spellcasting";
            if (spell != null)
            {
                switch (spell.effect)
                {
                    case SpellEffectKind.Meteor: clipName = "Ranged_Magic_Raise"; break;
                    case SpellEffectKind.Chain: clipName = "Ranged_Magic_Shoot"; break;
                    case SpellEffectKind.Mend:
                    case SpellEffectKind.Barrier: clipName = "Ranged_Magic_Spellcasting_Long"; break;
                }
            }
            animator.SetFloat("AttackSpeed", 1f);
            animator.CrossFadeInFixedTime(clipName, 0.05f, 1, 0f);
        }

        private void Update()
        {
            if (charging && Time.time - chargeStarted >= 4f) ReleaseCharge();
        }

        public void BeginCharge()
        {
            if (Time.time < cooldownUntil || inventory == null || inventory.Spell == null) return;
            charging = true;
            chargeStarted = Time.time;
            minimumCharge = inventory.QuickChargeMultiplier < 1f ? 0.35f : 0.6f;
            maximumCharge = inventory.QuickChargeMultiplier < 1f ? 1f : 1.5f;
            AudioManager.Instance?.PlayLoop(SfxId.ChargeLoop, transform.position);
        }

        public void ReleaseCharge()
        {
            if (!charging) return;
            if (RunManager.Instance != null) SetFloor(RunManager.Instance.Context.FloorIndex);
            float held = Time.time - chargeStarted;
            charging = false;
            AudioManager.Instance?.StopLoop(SfxId.ChargeLoop);
            if (held < minimumCharge || Time.time < cooldownUntil) return;
            var spell = inventory != null ? inventory.Spell : null;
            if (spell == null) return;
            if (spell.maxCastsPerFloor > 0 && GetCastCount(spell.id) >= spell.maxCastsPerFloor) return;
            int cost = spell.energyCost; // Spark Plug covers ranged weapons only (§2.16).
            if (!inventory.ConsumeEnergy(cost))
            {
                LHAN.UI.Toasts.Show(LHAN.UI.Strings.LowEnergy);
                return;
            }
            float p = Mathf.Lerp(1f, 1.5f, Mathf.Clamp01((held - minimumCharge) /
                Mathf.Max(0.01f, maximumCharge - minimumCharge)));
            cooldownUntil = Time.time + (inventory.FreeEnergy ? 0.5f : 1.5f);
            IncrementCastCount(spell.id);
            PlayCastAnimation(spell);
            AudioManager.Instance?.Play(ResolveCastSfx(spell), transform.position);
            StartCoroutine(CastAfterAnimation(spell, p));
            if (inventory.EchoSpell) StartCoroutine(EchoCast(spell, p * 0.6f));
        }

        private IEnumerator EchoCast(SpellDef spell, float power)
        {
            yield return new WaitForSeconds(0.3f);
            if (spell == null) yield break;
            yield return CastAfterAnimation(spell, power);
        }

        public void CancelCharge()
        {
            charging = false;
            AudioManager.Instance?.StopLoop(SfxId.ChargeLoop);
        }

        private void OnDisable() => CancelCharge();

        private static SfxId ResolveCastSfx(SpellDef spell)
        {
            if (spell == null) return SfxId.UiTick;
            switch (spell.effect)
            {
                case SpellEffectKind.Fireball: return SfxId.Fireball;
                case SpellEffectKind.Nova: return SfxId.FrostCast;
                case SpellEffectKind.Chain: return SfxId.Zap;
                case SpellEffectKind.Meteor: return SfxId.Explosion;
                case SpellEffectKind.Mend: return SfxId.Heal;
                case SpellEffectKind.Barrier: return SfxId.FrostCast;
                default: return spell.castSfx;
            }
        }

        public void SetFloor(int floor)
        {
            if (currentFloor == floor) return;
            currentFloor = floor;
            castsByFloor.Clear();
        }

        private IEnumerator CastAfterAnimation(SpellDef spell, float power)
        {
            yield return new WaitForSeconds(0.45f);
            if (spell == null || this == null) yield break;
            switch (spell.effect)
            {
                case SpellEffectKind.Fireball:
                    CastFireball(spell, power);
                    break;
                case SpellEffectKind.Nova:
                    DamageArea(transform.position, spell.radius * power, spell.damage * power, spell.status);
                    break;
                case SpellEffectKind.Chain:
                    CastChain(spell, power);
                    break;
                case SpellEffectKind.Meteor:
                    CastMeteor(spell, power);
                    break;
                case SpellEffectKind.Barrier:
                    GetComponent<Health>()?.GrantTemporaryArmor(spell.amount, spell.duration * power);
                    break;
                case SpellEffectKind.Mend:
                    GetComponent<Health>()?.Heal(power >= 1.4f ? 3 : 2);
                    break;
            }
        }

        private void CastFireball(SpellDef spell, float power)
        {
            Vector3 from = castPoint != null ? castPoint.position : transform.position + Vector3.up;
            Vector3 direction = aimResolver != null ? aimResolver.DirectionTo(spell.range, out var _) : transform.forward;
            IAimTarget target = aimResolver != null ? aimResolver.Resolve(spell.range) : null;
            var projectile = CreateProjectile(from, direction, spell.radius * power);
            var spec = new ProjectileSpec
            {
                speed = 18f, radius = Mathf.Max(0.1f, spell.radius * 0.1f),
                explodeRadius = spell.radius * power, lifetime = spell.range / 18f
            };
            projectile.Launch(spec, from, direction, target, Team.Player, Mathf.RoundToInt(spell.damage * power),
                DamageKind.Spell, spell.status, 0f, SfxId.Explosion, false, castPoint != null ? castPoint : transform);
        }

        private void CastChain(SpellDef spell, float power)
        {
            Vector3 origin = castPoint != null ? castPoint.position : transform.position + Vector3.up;
            var first = aimResolver != null ? aimResolver.Resolve(spell.range) : null;
            if (first == null || !first.IsAlive || first.AimPoint == null) return;
            var hit = new HashSet<IAimTarget> { first };
            IAimTarget current = first;
            int maxTargets = Mathf.Max(1, spell.chainCount + 1);
            for (int i = 0; i < maxTargets && current != null; i++)
            {
                if (current is Component component)
                {
                    var targetHealth = component.GetComponent<Health>();
                    if (targetHealth != null)
                    {
                        var info = new DamageInfo(Mathf.RoundToInt(spell.damage * power), Team.Player, DamageKind.Spell,
                            current.AimPoint.position, Vector3.zero, 0f, spell.status, false);
                        int shockBonus = component.GetComponent<StatusEffects>()?.ConsumeShockBonus() ?? 0;
                        targetHealth.ApplyDamage(info.WithAmount(info.Amount + shockBonus));
                        if (spell.status.HasValue) component.GetComponent<StatusEffects>()?.Apply(spell.status.Value, Team.Player);
                    }
                }
                Vector3 from = current.AimPoint.position;
                IAimTarget next = null;
                float nearest = 6f;
                foreach (var candidate in AimTargets.All)
                {
                    if (hit.Contains(candidate) || !candidate.IsAlive || candidate.AimPoint == null) continue;
                    float distance = Vector3.Distance(from, candidate.AimPoint.position);
                    if (distance < nearest) { next = candidate; nearest = distance; }
                }
                if (next != null) hit.Add(next);
                current = next;
            }
            AudioManager.Instance?.Play(SfxId.Zap, origin);
        }

        private void CastMeteor(SpellDef spell, float power)
        {
            Vector3 origin = castPoint != null ? castPoint.position : transform.position + Vector3.up;
            Vector3 direction = aimResolver != null ? aimResolver.AimDirection : transform.forward;
            Vector3 target = origin + direction * spell.range;
            if (aimResolver != null)
            {
                var aim = aimResolver.Resolve(spell.range);
                if (aim != null && aim.AimPoint != null) target = aim.AimPoint.position;
            }
            StartCoroutine(MeteorImpact(target, spell, power));
        }

        private IEnumerator MeteorImpact(Vector3 target, SpellDef spell, float power)
        {
            yield return new WaitForSeconds(Mathf.Max(0f, spell.delay));
            DamageArea(target, spell.radius, spell.damage * power, spell.status);
            AudioManager.Instance?.Play(SfxId.Explosion, target);
        }

        private void DamageArea(Vector3 centre, float radius, float amount, StatusKind? status)
        {
            var seen = new HashSet<IDamageable>();
            foreach (var collider in Physics.OverlapSphere(centre, Mathf.Max(0.1f, radius), ~0,
                         QueryTriggerInteraction.Ignore))
            {
                var target = DamageUtility.Find(collider);
                if (target == null || !target.IsAlive || target.Team == Team.Player || target.Team == Team.Neutral
                    || !seen.Add(target)) continue;
                Vector3 point = collider.ClosestPoint(centre);
                var info = new DamageInfo(Mathf.Max(0, Mathf.RoundToInt(amount)), Team.Player, DamageKind.Spell,
                    point, (point - centre).normalized, 0f, status, false);
                if (target is Component component)
                {
                    var effects = component.GetComponent<StatusEffects>();
                    int shockBonus = effects != null ? effects.ConsumeShockBonus() : 0;
                    target.ApplyDamage(info.WithAmount(info.Amount + shockBonus));
                    if (status.HasValue) effects?.Apply(status.Value, Team.Player);
                }
                else target.ApplyDamage(info);
            }
        }

        private Projectile CreateProjectile(Vector3 origin, Vector3 direction, float radius)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "SpellProjectile";
            go.transform.position = origin;
            go.transform.localScale = Vector3.one * Mathf.Max(0.15f, radius * 0.25f);
            var collider = go.GetComponent<Collider>();
            if (collider != null) collider.isTrigger = true;
            return go.AddComponent<Projectile>();
        }

        private int GetCastCount(string id) => castsByFloor.TryGetValue(id ?? string.Empty, out int count) ? count : 0;
        private void IncrementCastCount(string id)
        {
            string key = id ?? string.Empty;
            castsByFloor[key] = GetCastCount(key) + 1;
        }
    }
}
