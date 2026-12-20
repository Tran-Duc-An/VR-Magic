using LHAN.Audio;
using LHAN.Combat;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Player
{
    public enum PlayerState { Idle, Moving, Sprinting, Attacking, Charging, Casting, Dodging, Interacting, Hurt, Dead }

    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour, IDamageable
    {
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
        public int Hp => hp;
        public int Armor => armor;
        public int Energy => energy;
        public int Gold => gold;
        public float Yaw => yaw;
        public Vector3 Forward => transform.forward;

        public static float SteeringTurnRate(float yawRelativeDegrees)
        {
            float normalized = Mathf.Clamp01(Mathf.Abs(yawRelativeDegrees) / 30f);
            float sign = Mathf.Sign(yawRelativeDegrees);
            return sign * 140f * Mathf.Pow(normalized, 1.5f);
        }

        private CharacterController characterController;
        private Transform visual;
        private float dodgeCooldownA = 2f;
        private float dodgeCooldownB = 2f;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            BuildVisual();
        }

        private void BuildVisual()
        {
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

            var lantern = new GameObject("Lantern");
            lantern.transform.SetParent(visual, false);
            lantern.transform.localPosition = new Vector3(0f, 2.5f, 0f);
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
            dodgeCooldownA = Mathf.Min(2f, dodgeCooldownA + Time.deltaTime);
            dodgeCooldownB = Mathf.Min(2f, dodgeCooldownB + Time.deltaTime);

            float rawRpm = 0f;
            bool forward = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
            bool crankForward = Input.GetKey(KeyCode.RightShift) || Input.GetKey(KeyCode.LeftShift);
            if (forward) rawRpm = 75f;
            if (crankForward) rawRpm = Mathf.Max(rawRpm, 105f);
            rpm = Mathf.MoveTowards(rpm, rawRpm, 180f * Time.deltaTime);

            float turn = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) turn -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) turn += 1f;
            yaw = Mathf.Repeat(yaw + turn * 140f * Time.deltaTime, 360f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            float target = LocomotionSpeed(rpm);
            speed = Mathf.MoveTowards(speed, target, (target > speed ? 9f : 10f) * Time.deltaTime);

            Vector3 move = transform.forward * speed * Time.deltaTime;
            if (!characterController.isGrounded) move.y = -20f * Time.deltaTime;
            characterController.Move(move);

            if (visual != null)
            {
                float bob = speed > 0.2f ? Mathf.Sin(Time.time * (speed > 4f ? 10f : 7f)) * 0.035f : 0f;
                visual.localPosition = new Vector3(0f, bob, 0f);
            }

            if (rpm >= 100f) State = speed > 0.2f ? PlayerState.Sprinting : PlayerState.Idle;
            else State = speed > 0.2f ? PlayerState.Moving : PlayerState.Idle;

            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.E))
                TryDodge(Input.GetKey(KeyCode.Q) ? -1 : 1);
            if (Input.GetKeyDown(KeyCode.Mouse0)) Attack();

            if (RunManager.Instance != null && RunManager.Instance.State == RunState.Paused)
                speed = 0f;
        }

        public static float LocomotionSpeed(float rpmValue)
            => CrankLocomotion.SpeedAtRpm(rpmValue);

        public Team Team => LHAN.Combat.Team.Player;
        public bool IsAlive => State != PlayerState.Dead;

        public void ApplyDamage(in DamageInfo info)
        {
            TakeDamage(info.Amount);
        }

        public void Teleport(Vector3 position, float yawDeg)
        {
            characterController.enabled = false;
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            yaw = yawDeg;
            characterController.enabled = true;
        }

        public void TakeDamage(int amount)
        {
            if (State == PlayerState.Dead) return;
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
                MaxHp = 6,
                Armor = armor,
                Energy = energy
            });
        }

        private void ResetFromHurt()
        {
            if (State == PlayerState.Hurt) State = PlayerState.Idle;
        }

        private void TryDodge(int side)
        {
            float available = Mathf.Max(dodgeCooldownA, dodgeCooldownB);
            if (available < 2f) return;
            characterController.Move(transform.right * (side * 3.5f));
            if (dodgeCooldownA > 1f)
            {
                dodgeCooldownA = 0f;
            }
            else dodgeCooldownB = 0f;
            FindFirstObjectByType<AudioManager>()?.Play(SfxId.Dodge, transform.position);
        }

        private void Attack()
        {
            State = PlayerState.Attacking;
            FindFirstObjectByType<AudioManager>()?.Play(SfxId.Swing, transform.position);
            Invoke(nameof(ResetAttack), 0.45f);
        }

        private void ResetAttack()
        {
            if (State == PlayerState.Attacking) State = PlayerState.Idle;
        }

    }
}
