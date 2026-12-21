using System.Collections;
using LHAN.Audio;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Combat
{
    public abstract class BossBrain : MonoBehaviour, IAimTarget, IDamageable
    {
        [SerializeField] private Transform aimPoint;
        [SerializeField] private Health health;
        [SerializeField] private StatusEffects statuses;
        private Coroutine phaseRoutine;
        private float invulnerableUntil;
        private Transform playerTransform;
        private IDamageable player;
        private bool defeated;

        public BossDef Def;
        public int Phase { get; private set; }
        public Transform AimPoint => aimPoint != null ? aimPoint : transform;
        public Health Vitals => health;
        public string DisplayName => Def != null ? Def.nameLine : name;
        public bool IsAlive => !defeated && health != null && health.IsAlive;
        public float AimPriority => 2f;
        public Team Team => LHAN.Combat.Team.Enemy;
        protected Health BossHealth => health;
        protected Transform PlayerTransform => playerTransform;
        protected IDamageable Player => player;
        protected abstract IEnumerator PhaseLoop(int phase);

        protected virtual void Awake()
        {
            if (health == null) health = GetComponent<Health>();
            if (health == null) health = gameObject.AddComponent<Health>();
            if (statuses == null) statuses = GetComponent<StatusEffects>();
            if (statuses == null) statuses = gameObject.AddComponent<StatusEffects>();
            if (aimPoint == null) aimPoint = transform;
            health.Died += OnDeath;
        }

        protected virtual void OnEnable() => AimTargets.Register(this);
        protected virtual void OnDisable() => AimTargets.Unregister(this);

        protected virtual void Start()
        {
            if (Def != null)
            {
                health.Configure(LHAN.Combat.Team.Enemy, Mathf.Max(1, Def.hp));
                SetPhase(1);
            }
        }

        protected virtual void Update()
        {
            if (defeated) return;
            FindPlayer();
            if (!health.IsAlive) { OnDeath(); return; }
            float fraction = health.Current / (float)Mathf.Max(1, health.Max);
            float[] thresholds = Def != null && Def.phaseThresholds != null && Def.phaseThresholds.Length >= 2
                ? Def.phaseThresholds : new[] { 0.6f, 0.25f };
            if (Phase == 1 && fraction <= thresholds[0]) SetPhase(2);
            else if (Phase == 2 && fraction <= thresholds[1]) SetPhase(3);
        }

        public virtual void ApplyDamage(in DamageInfo info)
        {
            if (!IsAlive || info.Source == LHAN.Combat.Team.Enemy || Time.time < invulnerableUntil) return;
            if (info.Status == StatusKind.Freeze) return;
            health.ApplyDamage(info);
        }

        protected void SetPhase(int phase)
        {
            if (defeated || phase == Phase) return;
            Phase = Mathf.Clamp(phase, 1, 3);
            if (phaseRoutine != null) StopCoroutine(phaseRoutine);
            phaseRoutine = StartCoroutine(BeginPhaseAfterRoar(Phase));
        }

        private IEnumerator BeginPhaseAfterRoar(int phase)
        {
            if (phase > 1)
            {
                invulnerableUntil = Time.time + 1.5f;
                AudioManager.Instance?.Play(SfxId.BossRoar, transform.position);
                if (playerTransform != null)
                    playerTransform.position += (playerTransform.position - transform.position).normalized * 4f;
                yield return new WaitForSeconds(1.5f);
            }
            if (IsAlive) yield return PhaseLoop(phase);
        }

        protected void DealPlayerDamage(int amount, DamageKind kind, Vector3 point, Vector3 direction)
        {
            FindPlayer();
            if (player == null || !player.IsAlive) return;
            player.ApplyDamage(new DamageInfo(amount, LHAN.Combat.Team.Enemy, kind, point, direction, 0f, null, false));
        }

        protected void DamagePlayerArea(Vector3 centre, float radius, int amount)
        {
            FindPlayer();
            if (playerTransform != null && Vector3.Distance(playerTransform.position, centre) <= radius)
                DealPlayerDamage(amount, DamageKind.Melee, playerTransform.position + Vector3.up,
                    (playerTransform.position - centre).normalized);
        }

        protected void FacePlayer()
        {
            FindPlayer();
            if (playerTransform == null) return;
            Vector3 direction = playerTransform.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(direction);
        }

        protected void MoveTowardPlayer(float speed)
        {
            FindPlayer();
            if (playerTransform == null) return;
            Vector3 delta = playerTransform.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.001f) return;
            transform.position += delta.normalized * speed * Time.deltaTime;
            FacePlayer();
        }

        private void FindPlayer()
        {
            if (playerTransform != null && player != null && player.IsAlive) return;
            var all = FindObjectsByType<Health>(FindObjectsSortMode.None);
            foreach (var target in all)
            {
                if (target == null || target.Team != LHAN.Combat.Team.Player || !target.IsAlive) continue;
                playerTransform = target.transform;
                player = target;
                break;
            }
        }

        private void OnDeath()
        {
            if (defeated) return;
            defeated = true;
            if (phaseRoutine != null) StopCoroutine(phaseRoutine);
            AimTargets.Unregister(this);
            AudioManager.Instance?.Play(SfxId.EnemyDie, transform.position);
            RunManager.Instance?.NotifyBossDefeated();
            Died?.Invoke();
        }

        public event System.Action Died;
    }
}
