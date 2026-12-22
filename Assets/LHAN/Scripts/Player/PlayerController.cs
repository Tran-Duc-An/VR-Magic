using System.Collections;
using LHAN.Audio;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Tracking;
using UnityEngine;

namespace LHAN.Player
{
    public enum PlayerState { Idle, Moving, Sprinting, Attacking, Charging, Casting, Dodging, Interacting, Hurt, Dead }

    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour, IDamageable
    {
        public const float CrankEmaSeconds = 0.30f;
        public const float Accel = 9f;
        public const float Brake = 10f;
        public const float Coast = 7f;
        public const float Gravity = -20f;
        public const float MaxTurnRate = 140f;
        public const float DodgeDistance = 3.5f;
        public const float DodgeDuration = 0.25f;
        public const float DodgeRechargeSeconds = 2f;
        public const float CrankDecayPerSecond = 60f;

        [SerializeField] private float yaw;
        [SerializeField] private float speed;
        [SerializeField] private int hp = 6;
        [SerializeField] private int armor = 4;
        [SerializeField] private int energy = 180;
        [SerializeField] private int gold;
        [SerializeField] private float rpm;

        public PlayerState State { get; private set; } = PlayerState.Idle;
        public float Rpm => rpm;
        public float Speed => speed;
        public float Yaw => yaw;
        public Vector3 Forward => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        public int Hp => health != null ? health.Current : hp;
        public int Armor => health != null ? health.Armor : armor;
        public int Energy => health != null ? health.Energy : energy;
        // Current maxima, including boon increases (Health holds the live values).
        public int MaxHp => health != null ? health.Max : hp;
        public int MaxArmor => health != null ? health.MaxArmor : armor;
        public int MaxEnergy => health != null ? health.MaxEnergy : energy;
        public int Gold => inventory != null ? inventory.Gold : gold;

        public static float SteeringTurnRate(float yawRelativeDegrees)
        {
            float n = Mathf.Clamp01((Mathf.Abs(yawRelativeDegrees) - 5f) / 20f);
            float sign = Mathf.Sign(yawRelativeDegrees);
            return sign * MaxTurnRate * Mathf.Pow(n, 1.5f);
        }

        [SerializeField] private Animator animator;
        private CharacterController characterController;
        private Transform visual;
        private Health health;
        private Inventory inventory;
        private PlayerVitals vitals;
        private HeroSkill heroSkill;
        private ThirdPersonCameraRig cameraRig;
        private TrackingInputHub hub;
        private float[] dodgeReadyAt;
        private float sprintTimer;
        private double lastCrankTimestamp = double.NegativeInfinity;
        private float lastValidRpm;
        private double crankStaleSince = -1;
        private Coroutine dodgeRoutine;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            inventory = GetComponent<Inventory>();
            vitals = GetComponent<PlayerVitals>();
            heroSkill = GetComponent<HeroSkill>();
            if (health == null && hp > 0)
            {
                health = gameObject.AddComponent<Health>();
                health.Configure(Team.Player, 6, 4, 180);
            }
            dodgeReadyAt = new float[2];
            BuildVisual();
        }

        private void Start()
        {
            hub = TrackingInputHub.Instance;
            cameraRig = FindFirstObjectByType<ThirdPersonCameraRig>();
            if (hub != null)
            {
                hub.HeadGestures.SideDodge += OnSideDodge;
                hub.HeadGestures.BackDodge += OnBackDodge;
                hub.CrankDashRequested += OnCrankDash;
            }
            if (health != null)
            {
                health.Damaged += OnDamaged;
                health.Died += OnDied;
            }
        }

        private void OnDestroy()
        {
            if (hub != null)
            {
                hub.HeadGestures.SideDodge -= OnSideDodge;
                hub.HeadGestures.BackDodge -= OnBackDodge;
                hub.CrankDashRequested -= OnCrankDash;
            }
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
        }

        private void BuildVisual()
        {
            Transform existing = transform.Find("Visual");
            if (existing != null)
            {
                // Model-backed prefab (PrefabFactory): use the imported Knight visual as-is.
                visual = existing;
                if (animator == null) animator = GetComponentInChildren<Animator>();
                if (existing.Find("Lantern") == null) AddLantern(existing);
                return;
            }
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Knight";
            body.transform.SetParent(visual, false);
            body.transform.localPosition = Vector3.up * 0.95f;
            body.transform.localScale = new Vector3(0.72f, 0.72f, 0.72f);
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().material.color = new Color(0.60f, 0.66f, 0.78f);

            var helm = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            helm.name = "Helm";
            helm.transform.SetParent(visual, false);
            helm.transform.localPosition = new Vector3(0f, 1.78f, 0f);
            helm.transform.localScale = Vector3.one * 0.44f;
            Destroy(helm.GetComponent<Collider>());
            helm.GetComponent<Renderer>().material.color = new Color(0.48f, 0.52f, 0.62f);

            var sword = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sword.name = "Sword";
            sword.transform.SetParent(visual, false);
            sword.transform.localPosition = new Vector3(0.42f, 1.08f, 0.18f);
            sword.transform.localScale = new Vector3(0.08f, 1.1f, 0.08f);
            Destroy(sword.GetComponent<Collider>());
            sword.GetComponent<Renderer>().material.color = new Color(0.78f, 0.80f, 0.86f);

            AddLantern(visual);
        }

        private static void AddLantern(Transform parent)
        {
            var lantern = new GameObject("Lantern");
            lantern.transform.SetParent(parent, false);
            // The imported Knight model is about 2.6 m tall, so keep the lantern above the helmet.
            lantern.transform.localPosition = new Vector3(0f, 3.2f, 0f);
            var light = lantern.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.82f, 0.58f);
            light.range = 10f;
            light.intensity = 1.5f;
            light.shadows = LightShadows.None;
        }

        private void Update()
        {
            if (State == PlayerState.Dead) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float now = Time.time;
            for (int i = 0; i < dodgeReadyAt.Length; i++)
                if (dodgeReadyAt[i] > 0f && now >= dodgeReadyAt[i]) dodgeReadyAt[i] = 0f;

            if (hub == null) hub = TrackingInputHub.Instance;
            float rawRpm = ResolveRawRpm(now);
            rpm = Mathf.Lerp(rpm, rawRpm, 1f - Mathf.Exp(-dt / CrankEmaSeconds));

            float turnRate = hub != null ? hub.HeadGestures.SteeringTurnRate : 0f;
            yaw = Mathf.Repeat(yaw + Mathf.Clamp(turnRate, -MaxTurnRate, MaxTurnRate) * dt, 360f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            float target = CrankLocomotion.SpeedAtRpm(rpm);
            float toward = target > speed ? Accel : (rpm < 12f ? Coast : Brake);
            speed = Mathf.MoveTowards(speed, target, toward * dt);
            float effectiveSpeed = speed * SpeedMultiplier();

            if (State != PlayerState.Dodging)
            {
                Vector3 move = Forward * effectiveSpeed * dt;
                if (!characterController.isGrounded) move.y = Gravity * dt;
                characterController.Move(move);
            }

            if (visual != null)
            {
                if (animator == null) animator = GetComponentInChildren<Animator>();
                bool realModel = visual.Find("Knight") != null && visual.Find("Knight").GetComponent<Animator>() != null;
                if (realModel)
                {
                    // Drive the imported animator's Speed blend (§4.4).
                    if (animator != null) animator.SetFloat("Speed", effectiveSpeed);
                    visual.localPosition = Vector3.zero;
                }
                else
                {
                    float bob = effectiveSpeed > 0.2f ? Mathf.Sin(Time.time * (speed > 4f ? 10f : 7f)) * 0.035f : 0f;
                    visual.localPosition = new Vector3(0f, bob, 0f);
                }
            }

            if (rpm >= 100f) sprintTimer += dt;
            else if (rpm < 95f) sprintTimer = 0f;
            if (State == PlayerState.Idle || State == PlayerState.Moving || State == PlayerState.Sprinting)
            {
                if (sprintTimer >= 0.6f) State = PlayerState.Sprinting;
                else if (State == PlayerState.Sprinting && rpm >= 95f) State = PlayerState.Sprinting;
                else State = speed > 0.2f ? PlayerState.Moving : PlayerState.Idle;
            }

            if (RunManager.Instance != null && RunManager.Instance.State == RunState.Paused)
                speed = 0f;
        }

        private float ResolveRawRpm(float now)
        {
            if (hub == null) return 0f;
            LegCrankFrame crank = hub.Current.Crank;
            if (crank.Valid && Mathf.Abs(now - (float)crank.Timestamp) < 1.0f)
            {
                lastCrankTimestamp = crank.Timestamp;
                lastValidRpm = Mathf.Max(0f, crank.Rpm);
                crankStaleSince = -1;
                return lastValidRpm;
            }
            if (double.IsNegativeInfinity(lastCrankTimestamp)) return 0f;
            if (now - lastCrankTimestamp > 1.0f)
            {
                if (crankStaleSince < 0) crankStaleSince = now;
                lastValidRpm = Mathf.MoveTowards(lastValidRpm, 0f, CrankDecayPerSecond * Time.deltaTime);
            }
            return lastValidRpm;
        }

        private float SpeedMultiplier()
        {
            float multiplier = 1f;
            switch (State)
            {
                case PlayerState.Dead: return 0f;
                case PlayerState.Interacting: multiplier *= 0.3f; break;
                case PlayerState.Casting: multiplier *= 0.5f; break;
                case PlayerState.Charging: multiplier *= 0.8f; break;
            }
            if (inventory != null) multiplier *= inventory.MoveMultiplier;
            if (heroSkill != null) multiplier *= heroSkill.MoveMultiplier;
            return multiplier;
        }

        private void OnSideDodge(int side) => TryDodge(side < 0 ? DodgeDirection.Left : DodgeDirection.Right);
        private void OnBackDodge() => TryDodge(DodgeDirection.Back);
        private void OnCrankDash() => TryDodge(DodgeDirection.Forward);

        public static float LocomotionSpeed(float rpmValue)
            => CrankLocomotion.SpeedAtRpm(rpmValue);

        public Team Team => LHAN.Combat.Team.Player;
        public bool IsAlive => State != PlayerState.Dead && (health == null || health.IsAlive);

        public void ApplyDamage(in DamageInfo info)
        {
            if (health != null) health.ApplyDamage(info);
            else TakeDamage(info.Amount);
        }

        private void OnDamaged(DamageInfo info)
        {
            cameraRig?.ShakePlayerHit();
            if (animator != null) animator.SetTrigger("Hurt");
        }

        private void OnDied()
        {
            State = PlayerState.Dead;
            speed = 0f;
            if (animator != null)
            {
                animator.SetFloat("Speed", 0f);
                animator.SetTrigger("Dead");
            }
            RunManager.Instance?.NotifyPlayerDied();
        }

        /// <summary>FR-RUN-06: a new run starts with a living knight at full health, armor and energy.</summary>
        public void ResetForNewRun()
        {
            if (dodgeRoutine != null) { StopCoroutine(dodgeRoutine); dodgeRoutine = null; }
            CancelInvoke(nameof(ResetFromHurt));
            if (vitals != null) vitals.ResetForNewRun();
            // Boons from the previous run must not carry over: reset loadout, gold, boon effects first.
            if (inventory != null) inventory.ResetForNewRun();
            if (health != null)
            {
                int baseHp = vitals != null ? vitals.MaxHp : hp;
                int baseArmor = vitals != null ? vitals.MaxArmor : armor;
                int baseEnergy = vitals != null ? vitals.MaxEnergy : energy;
                health.Configure(LHAN.Combat.Team.Player, baseHp, baseArmor, baseEnergy);
                // Health keeps boon-raised maxima, so put them back to the base values.
                health.SetArmorMaximum(baseArmor);
                health.MaxEnergy = baseEnergy;
                health.SetArmorRegeneration(
                    inventory != null ? inventory.ArmorRegenDelay : 2.5f,
                    inventory != null ? inventory.ArmorRegenInterval : 0.8f);
            }
            else
            {
                hp = 6;
                armor = 4;
                energy = 180;
            }
            speed = 0f;
            State = PlayerState.Idle;
            if (animator != null)
            {
                animator.ResetTrigger("Dead");
                animator.ResetTrigger("Hurt");
                animator.SetFloat("Speed", 0f);
            }
        }

        public void Teleport(Vector3 position, float yawDeg)
        {
            if (characterController != null) characterController.enabled = false;
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            yaw = yawDeg;
            speed = 0f;
            if (characterController != null) characterController.enabled = true;
        }

        public void TakeDamage(int amount)
        {
            if (State == PlayerState.Dead || amount <= 0) return;
            if (health != null)
            {
                health.ApplyDamage(new DamageInfo(amount, Team.Enemy, DamageKind.Contact, transform.position,
                    Vector3.zero, 0f, null, false));
                return;
            }
            int remaining = amount;
            if (armor > 0)
            {
                int absorbed = Mathf.Min(armor, remaining);
                armor -= absorbed;
                remaining -= absorbed;
            }
            if (remaining > 0)
            {
                hp = Mathf.Max(0, hp - remaining);
                if (State != PlayerState.Charging && State != PlayerState.Dead)
                    State = PlayerState.Hurt;
                Invoke(nameof(ResetFromHurt), 0.25f);
            }
            FindFirstObjectByType<AudioManager>()?.Play(SfxId.HitPlayer, transform.position);
            if (hp <= 0)
            {
                State = PlayerState.Dead;
                RunManager.Instance?.NotifyPlayerDied();
            }
            GameEvents.RaiseVitalsChanged(new VitalsSnapshot
            {
                Hp = hp,
                MaxHp = health != null ? health.Max : hp,
                Armor = armor,
                Energy = energy
            });
        }

        private void ResetFromHurt()
        {
            if (State == PlayerState.Hurt) State = PlayerState.Idle;
        }

        public bool TryDodge(DodgeDirection dir)
        {
            if (State == PlayerState.Dead || State == PlayerState.Dodging) return false;
            if (vitals != null)
            {
                if (!vitals.TrySpendDodgeCharge()) return false;
            }
            else
            {
                float now = Time.time;
                bool spent = false;
                for (int i = 0; i < dodgeReadyAt.Length; i++)
                {
                    if (dodgeReadyAt[i] > 0f && now < dodgeReadyAt[i]) continue;
                    dodgeReadyAt[i] = now + DodgeRechargeSeconds;
                    spent = true;
                    break;
                }
                if (!spent) return false;
            }

            Vector3 direction;
            switch (dir)
            {
                case DodgeDirection.Left: direction = -transform.right; break;
                case DodgeDirection.Right: direction = transform.right; break;
                case DodgeDirection.Back: direction = -transform.forward; break;
                default: direction = transform.forward; break;
            }
            if (dodgeRoutine != null) StopCoroutine(dodgeRoutine);
            if (animator != null)
            {
                animator.SetInteger("DodgeDir", (int)dir);
                animator.SetTrigger("Dodge");
            }
            dodgeRoutine = StartCoroutine(DodgeRoutine(direction));
            inventory?.NotifyDodge(transform.position);
            FindFirstObjectByType<AudioManager>()?.Play(SfxId.Dodge, transform.position);
            return true;
        }

        private IEnumerator DodgeRoutine(Vector3 direction)
        {
            State = PlayerState.Dodging;
            float elapsed = 0f;
            while (elapsed < DodgeDuration)
            {
                float dt = Mathf.Min(Time.deltaTime, DodgeDuration - elapsed);
                elapsed += dt;
                if (dt > 0f) characterController.Move(direction * (DodgeDistance / DodgeDuration) * dt);
                yield return null;
            }
            if (State == PlayerState.Dodging) State = speed > 0.2f ? PlayerState.Moving : PlayerState.Idle;
            dodgeRoutine = null;
        }
    }
}
