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
    public sealed class PlayerController : MonoBehaviour, IDamageable, WeaponRunner.PlayerControllerLink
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
        /// <summary>W A S D, in m/s. Slower sideways and backwards, so you cannot outrun a fight without turning your back.</summary>
        public const float WalkSpeed = 3.65f, RunSpeed = 5.95f, StrafeFactor = 0.85f, BackFactor = 0.7f, KeyAccel = 24f, KeyBrake = 30f;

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
        private float sprintTimer, pedalSpeed;
        private Vector2 keyMove;
        private double lastCrankTimestamp = double.NegativeInfinity;
        private float lastValidRpm;
        private double crankStaleSince = -1;
        private Coroutine dodgeRoutine;
        private AimResolver aimResolver;
        private FighterAnimator fighter;
        private PlayerDefense defense;
        private WeaponRunner weaponRunner;
        private Coroutine pushRoutine;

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
            fighter = GetComponent<FighterAnimator>();
            if (fighter == null) fighter = gameObject.AddComponent<FighterAnimator>();
            defense = GetComponent<PlayerDefense>();
            if (defense == null) defense = gameObject.AddComponent<PlayerDefense>();
            weaponRunner = GetComponent<WeaponRunner>();
            weaponRunner?.Link(this, fighter);
            BuildVisual();
        }

        public HeroDef Hero { get; private set; }
        public PlayerDefense Defense => defense;
        public int DodgeCharges => vitals != null ? vitals.DodgeChargesAvailable : 2;
        public bool Walking => speed > 0.6f;
        public bool CanAttack => IsAlive && State != PlayerState.Dodging && (defense == null || !defense.Staggered && !defense.Blocking);
        public void SpendStamina(float amount) => defense?.Spend(Mathf.Min(amount, defense.Stamina));

        /// <summary>A short shove or lunge that respects walls.</summary>
        public void Push(Vector3 direction, float distance)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f || distance <= 0f || !isActiveAndEnabled) return;
            if (pushRoutine != null) StopCoroutine(pushRoutine);
            pushRoutine = StartCoroutine(PushRoutine(direction.normalized, distance));
        }

        private IEnumerator PushRoutine(Vector3 direction, float distance)
        {
            const float seconds = 0.14f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                characterController.Move(direction * (distance * Mathf.Min(Time.deltaTime, seconds - t) / seconds));
                yield return null;
            }
            pushRoutine = null;
        }

        private void OnFrostDodge(Vector3 position) => StartCoroutine(FrostPuddle(position));

        /// <summary>Cold Feet (§2.16): a 2 m puddle that chills for 2 s.</summary>
        private IEnumerator FrostPuddle(Vector3 position)
        {
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "FrostPuddle";
            Destroy(disc.GetComponent<Collider>());
            disc.transform.position = new Vector3(position.x, 0.02f, position.z);
            disc.transform.localScale = new Vector3(4f, 0.01f, 4f);
            disc.GetComponent<Renderer>().material.color = new Color32(0x64, 0xD2, 0xFF, 0xFF);
            Destroy(disc, 2f);
            for (float until = Time.time + 2f; Time.time < until;)
            {
                foreach (var effects in FindObjectsByType<StatusEffects>(FindObjectsSortMode.None))
                {
                    var target = DamageUtility.Find(effects);
                    if (target != null && target.Team == Team.Enemy &&
                        Vector3.Distance(effects.transform.position, position) <= 2f)
                        effects.Apply(StatusKind.Chill, Team.Player);
                }
                yield return new WaitForSeconds(0.25f);
            }
        }

        /// <summary>GDD §2.20: take the hero's model, stats and loadout.</summary>
        public SkinDef Skin { get; private set; }

        public void ApplyHero(HeroDef hero, HeroSkillDef skill, Loadout loadout = null)
        {
            if (hero == null) return;
            var skin = loadout != null ? loadout.Skin : null;
            var model = skin != null && skin.modelPrefab != null ? skin.modelPrefab : hero.modelPrefab;
            bool newModel = model != shownModel;
            shownModel = model;
            Skin = skin;
            Hero = hero;
            if (vitals != null) vitals.SetBaseStats(hero.maxHp, hero.maxArmor, hero.maxEnergy);
            if (inventory != null)
                inventory.SetStartLoadout(loadout != null ? loadout.Active(hero) : hero.activeWeapon,
                    loadout != null ? loadout.Secondary(hero) : hero.secondaryWeapon, hero.spell, hero.maxArmor, hero.maxEnergy);
            if (heroSkill != null) heroSkill.SetSkill(skill != null ? skill : hero.SkillOrDefault(null));
            if (newModel) SwapModel(model);
            ResetForNewRun();
        }

        private GameObject shownModel;

        private void SwapModel(GameObject prefab)
        {
            if (prefab == null || visual == null) return;
            var model = Instantiate(prefab, visual, false);
            model.name = "Model";
            var next = model.GetComponentInChildren<Animator>();
            var armMirror = GetComponent<ArmMirror>();
            // Rebind first so the hand glows move off the old model before it is destroyed.
            armMirror?.Bind(next, model.transform);
            for (int i = visual.childCount - 1; i >= 0; i--)
            {
                var child = visual.GetChild(i);
                if (child == model.transform || child.name == "Lantern") continue;
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }
            animator = next;
            fighter?.Bind(next);
            var right = HeroRig.Find(model.transform, HeroRig.RightSlot);
            var left = HeroRig.Find(model.transform, HeroRig.LeftSlot);
            GetComponent<WeaponRunner>()?.Bind(next, right);
            GetComponent<SpellCaster>()?.Bind(next, right);
            GetComponent<WeaponVisual>()?.Bind(right, left);
            LhanLayers.SetRecursive(model, LhanLayers.Player);
        }

        private void Start()
        {
            if (inventory != null) inventory.FrostDodgeRequested += OnFrostDodge;
            hub = TrackingInputHub.Instance;
            cameraRig = FindFirstObjectByType<ThirdPersonCameraRig>();
            if (hub != null)
            {
                hub.HeadGestures.SideDodge += OnSideDodge;
                hub.HeadGestures.BackDodge += OnBackDodge;
                hub.DashRequested += OnDash;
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
                hub.DashRequested -= OnDash;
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
                // Model-backed prefab (CharacterFactory): use its visual as-is.
                visual = existing;
                if (animator == null) animator = GetComponentInChildren<Animator>();
                fighter.Bind(animator);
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
            lantern.transform.localPosition = new Vector3(0f, 2.5f, 0.3f);
            var light = lantern.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.82f, 0.58f);
            light.range = 12f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;
        }

        private void Update()
        {
            if (State == PlayerState.Dead) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (RunManager.Instance != null && (RunManager.Instance.State == RunState.Title || RunManager.Instance.State == RunState.Loadout))
            {
                Halt();
                fighter.Relaxed = false;
                fighter.TwoHanded = inventory != null && inventory.ActiveWeapon != null && inventory.ActiveWeapon.twoHanded;
                fighter.SetMove(Vector3.zero);
                return;
            }
            ApplyGazeAim();

            float now = Time.time;
            for (int i = 0; i < dodgeReadyAt.Length; i++)
                if (dodgeReadyAt[i] > 0f && now >= dodgeReadyAt[i]) dodgeReadyAt[i] = 0f;

            if (hub == null) hub = TrackingInputHub.Instance;
            float rawRpm = ResolveRawRpm(TrackingInputHub.Now);
            rpm = Mathf.Lerp(rpm, rawRpm, 1f - Mathf.Exp(-dt / CrankEmaSeconds));

            float turnRate = hub != null ? hub.HeadGestures.SteeringTurnRate : 0f;
            yaw = Mathf.Repeat(yaw + Mathf.Clamp(turnRate, -MaxTurnRate, MaxTurnRate) * dt + MouseLook.TakeTurn(), 360f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            float target = CrankLocomotion.SpeedAtRpm(rpm);
            float toward = target > pedalSpeed ? Accel : (rpm < 12f ? Coast : Brake);
            pedalSpeed = Mathf.MoveTowards(pedalSpeed, target, toward * dt);
            var keys = hub != null ? hub.Keys : null;
            Vector2 wanted = keys != null ? KeyVelocity(keys.Move, keys.Run) : Vector2.zero;
            keyMove = Vector2.MoveTowards(keyMove, wanted, (wanted == Vector2.zero ? KeyBrake : KeyAccel) * dt);
            // The crank pushes forward; the keys add to it, but both together are never faster than the crank's top speed.
            Vector2 local = Vector2.ClampMagnitude(keyMove + Vector2.up * pedalSpeed, Mathf.Max(RunSpeed, pedalSpeed));
            speed = local.magnitude;
            float effectiveSpeed = speed * SpeedMultiplier();
            Vector2 effective = local * SpeedMultiplier();

            if (State != PlayerState.Dodging)
            {
                Vector3 move = Quaternion.Euler(0f, yaw, 0f) * new Vector3(effective.x, 0f, effective.y) * dt;
                if (!characterController.isGrounded) move.y = Gravity * dt;
                characterController.Move(move);
            }

            if (visual != null)
            {
                if (animator == null) animator = GetComponentInChildren<Animator>();
                bool realModel = animator != null;
                if (realModel)
                {
                    // Drive the imported animator's Speed blend (§4.4).
                    var run = RunManager.Instance;
                    fighter.Relaxed = run != null && run.State == RunState.Hub;
                    fighter.TwoHanded = inventory != null && inventory.ActiveWeapon != null && inventory.ActiveWeapon.twoHanded;
                    fighter.SetMove(State == PlayerState.Dodging ? Vector3.zero : new Vector3(effective.x, 0f, effective.y));
                    visual.localPosition = new Vector3(0f, defense != null ? defense.JumpOffset : 0f, 0f);
                }
                else
                {
                    float bob = effectiveSpeed > 0.2f ? Mathf.Sin(Time.time * (speed > 4f ? 10f : 7f)) * 0.035f : 0f;
                    visual.localPosition = new Vector3(0f, bob, 0f);
                }
            }

            bool running = keys != null && keys.Run && keys.Move.y > 0f;
            if (rpm >= 100f || running) sprintTimer += dt;
            else if (rpm < 95f) sprintTimer = 0f;
            if (State == PlayerState.Idle || State == PlayerState.Moving || State == PlayerState.Sprinting)
            {
                if (sprintTimer >= 0.6f) State = PlayerState.Sprinting;
                else if (State == PlayerState.Sprinting && (rpm >= 95f || running)) State = PlayerState.Sprinting;
                else State = speed > 0.2f ? PlayerState.Moving : PlayerState.Idle;
            }

            if (RunManager.Instance != null && RunManager.Instance.State == RunState.Paused)
                Halt();
        }

        /// <summary>FR-INP-05: eye gaze biases the aim by up to 20 degrees.</summary>
        private void ApplyGazeAim()
        {
            if (aimResolver == null) aimResolver = GetComponent<AimResolver>();
            if (hub == null || aimResolver == null) return;
            var eyes = hub.Current.Eyes;
            aimResolver.SetAim(0f, eyes.Valid ? eyes.Gaze - hub.ActiveCalibration.Gaze0 : Vector2.zero);
        }

        // Crank timestamps are wall-clock (TrackingInputHub.Now), which drifts from Time.time after any pause.
        private float ResolveRawRpm(double now)
        {
            if (hub == null) return 0f;
            LegCrankFrame crank = hub.Current.Crank;
            if (crank.Valid && System.Math.Abs(now - crank.Timestamp) < 1.0)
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
            if (defense != null) multiplier *= defense.MoveMultiplier;
            if (weaponRunner != null) multiplier *= weaponRunner.MoveMultiplier;
            return multiplier;
        }

        private void OnSideDodge(int side) => TryDodge(side < 0 ? DodgeDirection.Left : DodgeDirection.Right);
        private void OnBackDodge() => TryDodge(DodgeDirection.Back);
        private void OnDash() => TryDodge(DashFor(hub != null && hub.Keys != null ? hub.Keys.Move : Vector2.zero));

        /// <summary>Z dashes the way you walk, and back when you stand still.</summary>
        public static DodgeDirection DashFor(Vector2 move)
            => move.y > 0f ? DodgeDirection.Forward : move.y < 0f || move.x == 0f ? DodgeDirection.Back : move.x < 0f ? DodgeDirection.Left : DodgeDirection.Right;

        /// <summary>Metres per second to the right (x) and forward (y). Running only works with a step forward in it.</summary>
        public static Vector2 KeyVelocity(Vector2 move, bool run)
        {
            if (move == Vector2.zero) return Vector2.zero;
            float factor = move.y < 0f ? BackFactor : move.y > 0f ? 1f : StrafeFactor;
            return move.normalized * ((run && move.y > 0f ? RunSpeed : WalkSpeed) * factor);
        }

        private void Halt()
        {
            speed = pedalSpeed = 0f;
            keyMove = Vector2.zero;
        }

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
            if (weaponRunner == null || !weaponRunner.Committed) fighter?.Play("Hurt", 0.35f, upperOnly: true);
        }

        private void OnDied()
        {
            State = PlayerState.Dead;
            Halt();
            weaponRunner?.ResetForNewRun();
            fighter?.SetMove(Vector3.zero);
            fighter?.Die();
            RunManager.Instance?.NotifyPlayerDied();
        }

        /// <summary>FR-RUN-06: a new run starts with a living knight at full health, armor and energy.</summary>
        public void ResetForNewRun()
        {
            if (dodgeRoutine != null) { StopCoroutine(dodgeRoutine); dodgeRoutine = null; }
            CancelInvoke(nameof(ResetFromHurt));
            if (vitals != null) vitals.ResetForNewRun();
            GetComponent<HeroSkill>()?.ResetForNewRun();
            GetComponent<PlayerStateMachine>()?.SetState(PlayerState.Idle);
            GetComponent<SpellCaster>()?.ResetForNewRun();
            GetComponent<WeaponRunner>()?.ResetForNewRun();
            defense?.ResetForNewRun();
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
            Halt();
            State = PlayerState.Idle;
            if (animator != null)
            {
                // Leave the death pose.
                if (animator.isActiveAndEnabled) animator.Rebind();
                fighter?.Revive();
            }
        }

#if UNITY_EDITOR
        /// <summary>Lets the playtest bot turn the player.</summary>
        public void BotYaw(float value) => yaw = value;
#endif

        public void Teleport(Vector3 position, float yawDeg)
        {
            if (characterController != null) characterController.enabled = false;
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            yaw = yawDeg;
            Halt();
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
            if (defense != null && (defense.Staggered || defense.Airborne)) return false;
            if (weaponRunner != null && weaponRunner.Committed) return false;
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
            weaponRunner?.CancelWindup();
            fighter?.Play(dir == DodgeDirection.Left ? "Dash_L" : dir == DodgeDirection.Right ? "Dash_R"
                : dir == DodgeDirection.Back ? "Dash_B" : "Dash_F", DodgeDuration + 0.15f, false, 0.03f);
            dodgeRoutine = StartCoroutine(DodgeRoutine(direction));
            health?.GrantDashProtection(0.30f); // FR-CMB-03: arrows and blasts only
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
                // Ease out: same distance, but it starts fast and settles instead of stopping dead.
                float before = 1f - (elapsed - dt) / DodgeDuration, after = 1f - elapsed / DodgeDuration;
                if (dt > 0f) characterController.Move(direction * (DodgeDistance * (before * before - after * after)));
                yield return null;
            }
            if (State == PlayerState.Dodging) State = speed > 0.2f ? PlayerState.Moving : PlayerState.Idle;
            dodgeRoutine = null;
        }
    }
}
