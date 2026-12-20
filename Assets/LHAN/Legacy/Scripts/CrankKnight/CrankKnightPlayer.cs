using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Third-person knight moved by the bike crank (CrankFeedClient):
    /// cadence drives forward speed, backward pedalling moves back, A/D (or arrows) turn.
    /// W/S also work as a fallback for testing without the crank. The follow camera is also
    /// HandTrackingHub.head, so "push forward" / "sweep" gestures follow the knight's facing.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class CrankKnightPlayer : MonoBehaviour
    {
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float turnSpeed = 135f;
        [Tooltip("Wheel surface speed = cadence/60 * 2*pi*radius * gear. 70 rpm -> about 4.8 m/s.")]
        [SerializeField] private float wheelRadius = 0.33f;
        [SerializeField] private float gear = 2.0f;
        [SerializeField] private float reverseFactor = 0.55f;
        [SerializeField] private float keyboardCadence = 75f;
        [SerializeField] private float acceleration = 14f;
        [SerializeField] private float hitInvulnerability = 0.5f;
        [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 3.6f, -5.8f);
        [SerializeField] private float cameraLookHeight = 1.4f;
        [SerializeField] private float cameraLookAhead = 1.6f;
        [SerializeField] private float cameraSmooth = 0.07f;
        [Header("View (V toggles first / third person)")]
        [Tooltip("First-person: camera in the knight's eyes, seeing its own right arm and hand repeat your gesture.")]
        [SerializeField] private bool firstPerson = false;
        [SerializeField] private float firstPersonEyeHeight = 1.9f;
        [Tooltip("How far ahead of the head the first-person camera sits (keeps the helmet out of the view).")]
        [SerializeField] private float firstPersonForward = 0.28f;

        private CrankFeedClient crank;
        private Transform cam;
        private CharacterController cc;
        private Transform visual;
        private Vector3 camVelocity;
        private float health, speed, yaw, invulnerableUntil, visualRoll, distanceTravelled;
        private Vector3 camPos;
        private bool camInit;

        public event Action<float> Damaged;
        public event Action Died;

        public float Health => health;
        public float MaxHealth => maxHealth;
        public float Yaw => yaw;
        public bool Alive => health > 0f;
        public int Coins { get; private set; }
        public float Speed => speed;
        public bool Backpedaling { get; private set; }
        public float CadenceUsed { get; private set; }
        public Vector3 Center => transform.position + Vector3.up * 1.0f;
        public float SpeedMetersPerSecond => speed;
        public bool FirstPerson
        {
            get => firstPerson;
            set
            {
                if (firstPerson == value) return;
                firstPerson = value;
                camInit = false;
            }
        }
        public void ToggleView() => FirstPerson = !FirstPerson;

        /// <summary>Extra turn input -1..1 from face tracking (CrankFaceController), added to A/D.</summary>
        public float TurnAssist { get; set; }
        /// <summary>Camera yaw lead in degrees from gaze / head tracking (positive = camera swings right).</summary>
        public float CameraYawOffset { get; set; }
        /// <summary>Camera look pitch offset in degrees from head tracking (positive = look up).</summary>
        public float CameraPitchOffset { get; set; }

        public void Setup(CrankFeedClient feed, Transform cameraTransform)
        {
            crank = feed;
            cam = cameraTransform;
            cc = GetComponent<CharacterController>();
        }

        public void BindVisual(Transform visualTransform) => visual = visualTransform;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            health = maxHealth;
        }

        public void ResetTo(Vector3 position, float yawDegrees)
        {
            if (cc == null) cc = GetComponent<CharacterController>();
            cc.enabled = false;
            transform.position = position;
            cc.enabled = true;
            yaw = yawDegrees;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            speed = 0f;
            camInit = false;
        }

        public void TakeDamage(float amount, Vector3 from)
        {
            if (!Alive || amount <= 0f || Time.time < invulnerableUntil) return;
            health = Mathf.Max(0f, health - amount);
            invulnerableUntil = Time.time + hitInvulnerability;
            FloatingText.Spawn(Center + Vector3.up * 0.9f, "-" + Mathf.RoundToInt(amount), new Color(1f, 0.35f, 0.3f), 1.3f);
            ProceduralAudio.Play(SfxKind.Thump, Center, 0.7f, 1.4f);
            Vector3 away = transform.position - from;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-4f) cc.Move(away.normalized * 0.35f);
            Damaged?.Invoke(amount);
            if (health <= 0f)
            {
                ProceduralAudio.Play(SfxKind.Thump, Center, 1f, 0.6f);
                Died?.Invoke();
            }
        }

        /// <summary>Shout: push and stun nearby enemies (debug key M, or mouth open on Mac camera).</summary>
        public void Shout()
        {
            if (!Alive) return;
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + 0.5f);
            FloatingText.Spawn(Center + Vector3.up * 1.0f, "SHOUT!", new Color(1f, 0.8f, 0.3f), 1.3f);
            ProceduralAudio.Play(SfxKind.Rumble, Center, 0.9f, 0.8f);
            // Push enemies within range.
            for (int i = AimTargets.All.Count - 1; i >= 0; i--)
            {
                var t = AimTargets.All[i];
                if (t == null || !t.Alive) continue;
                if (!(t is CrankEnemy e)) continue;
                Vector3 to = t.Center - Center;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist > 0f && dist < 6.5f)
                {
                    e.Push(to.normalized * 8f);
                    e.Statuses.Add(StatusKind.Stun, 1.5f, 1f, null);
                    FloatingText.Spawn(t.Center + Vector3.up * 0.4f, "STUN", new Color(1f, 0.3f, 0.3f), 1f);
                }
            }
        }

        public void Heal(float amount) => health = Mathf.Min(maxHealth, health + amount);
        public void AddCoins(int n) => Coins += n;
        public void AddMaxHealth(float amount) => maxHealth += amount;

        private void Update()
        {
            float dt = Time.deltaTime;
            if (cc == null) cc = GetComponent<CharacterController>();

            float turn = 0f;
            if (Input.GetKeyDown(KeyCode.V)) ToggleView();
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) turn -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) turn += 1f;
            turn = Mathf.Clamp(turn + Mathf.Clamp(TurnAssist, -1f, 1f), -1f, 1f);

            float cadence = 0f;
            int dir = 0;
            Backpedaling = false;
            if (crank != null && crank.Connected && crank.Cadence > 1.5f)
            {
                cadence = crank.Cadence;
                dir = crank.Rpm < 0f ? -1 : 1;
            }
            // Keyboard fallback (testing without the crank, or walking while the board sleeps).
            bool keyForward = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
            bool keyBack = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
            if (keyForward) { cadence = keyboardCadence; dir = 1; }
            else if (keyBack) { cadence = keyboardCadence; dir = -1; }

            CadenceUsed = cadence;
            if (Alive)
            {
                yaw += turn * turnSpeed * dt;
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            float surface = (cadence / 60f) * 2f * Mathf.PI * wheelRadius * gear;
            float targetSpeed = Alive ? surface * dir * (dir < 0 ? reverseFactor : 1f) : 0f;
            speed = Mathf.MoveTowards(speed, targetSpeed, acceleration * dt);
            Backpedaling = speed < -0.2f;

            if (Alive && cc.enabled)
            {
                Vector3 move = transform.forward * (speed * dt);
                if (!cc.isGrounded) move.y = -9.8f * dt * 0.2f;
                cc.Move(move);
            }
            distanceTravelled += Mathf.Abs(speed) * dt;
            UpdateVisual(turn, dt);
            UpdateCamera(dt);
        }

        private void UpdateVisual(float turn, float dt)
        {
            if (visual == null) return;
            float targetRoll = -turn * 10f + Mathf.Sin(distanceTravelled * 2.2f) * 1.6f * Mathf.Clamp01(Mathf.Abs(speed) / 3f);
            visualRoll = Mathf.Lerp(visualRoll, targetRoll, 1f - Mathf.Exp(-10f * dt));
            float bob = Mathf.Abs(Mathf.Sin(distanceTravelled * 2.2f)) * 0.06f * Mathf.Clamp01(Mathf.Abs(speed) / 3f);
            visual.localRotation = Quaternion.Euler(0f, 0f, visualRoll);
            visual.localPosition = new Vector3(0f, bob, 0f);
        }

        private void UpdateCamera(float dt)
        {
            if (cam == null) return;
            float yawLead = yaw + Mathf.Clamp(CameraYawOffset, -25f, 25f);
            float pitch = Mathf.Clamp(CameraPitchOffset, -15f, 15f);
            if (firstPerson)
            {
                // Eyes of the knight: own arm / hand stay in view in front of the camera.
                cam.position = transform.position + Vector3.up * firstPersonEyeHeight +
                               Quaternion.Euler(0f, yawLead, 0f) * Vector3.forward * firstPersonForward;
                cam.rotation = Quaternion.Euler(-pitch, yawLead, 0f);
                camVelocity = Vector3.zero;
                return;
            }
            // Camera yaw = knight yaw + look lead (the camera swings toward where the eyes / head look).
            Quaternion rot = Quaternion.Euler(0f, yawLead, 0f);
            Vector3 desiredPos = transform.position + rot * cameraOffset;
            Vector3 lookAt = transform.position + Vector3.up * (cameraLookHeight + pitch * 0.06f) + rot * Vector3.forward * cameraLookAhead;
            if (!camInit)
            {
                camPos = desiredPos;
                camInit = true;
                camVelocity = Vector3.zero;
            }
            camPos = Vector3.SmoothDamp(camPos, desiredPos, ref camVelocity, cameraSmooth, 100f, dt);
            cam.position = camPos;
            Vector3 dir = lookAt - camPos;
            if (dir.sqrMagnitude > 1e-4f)
                cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-12f * dt));
        }

        /// <summary>Builds the knight from primitives (no colliders: CharacterController handles collisions).</summary>
        public static Transform BuildKnightVisual(Transform parent, Material armor, Material accent, Material dark)
        {
            var root = new GameObject("Visual").transform;
            root.SetParent(parent, false);

            // Keep the visual capsule slightly narrower than the controller (radius 0.4).
            AddPart(root, PrimitiveType.Capsule, "Body", new Vector3(0f, 1.0f, 0f), new Vector3(0.72f, 0.72f, 0.56f), armor);
            AddPart(root, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.85f, 0f), new Vector3(0.42f, 0.44f, 0.42f), armor);
            AddPart(root, PrimitiveType.Cube, "HelmCrest", new Vector3(0f, 2.08f, 0f), new Vector3(0.08f, 0.16f, 0.55f), accent);
            AddPart(root, PrimitiveType.Cube, "Visor", new Vector3(0f, 1.87f, 0.2f), new Vector3(0.3f, 0.07f, 0.06f), dark);
            AddPart(root, PrimitiveType.Cube, "Cape", new Vector3(0f, 1.15f, -0.28f), new Vector3(0.62f, 1.25f, 0.07f), accent);
            // Shield on the left side; the right arm is built and driven by CrankKnightHandRig.
            AddPart(root, PrimitiveType.Cube, "Shield", new Vector3(-0.42f, 1.15f, 0.16f), new Vector3(0.1f, 0.62f, 0.5f), accent);
            // Sword on the back.
            AddPart(root, PrimitiveType.Cube, "Blade", new Vector3(-0.24f, 1.35f, -0.34f), new Vector3(0.07f, 1.15f, 0.03f), armor).localRotation = Quaternion.Euler(0f, 0f, 22f);
            AddPart(root, PrimitiveType.Cube, "Hilt", new Vector3(-0.42f, 0.85f, -0.34f), new Vector3(0.26f, 0.07f, 0.07f), dark);
            // Shoulders.
            AddPart(root, PrimitiveType.Sphere, "ShoulderL", new Vector3(-0.4f, 1.55f, 0f), new Vector3(0.3f, 0.26f, 0.34f), accent);
            AddPart(root, PrimitiveType.Sphere, "ShoulderR", new Vector3(0.4f, 1.55f, 0f), new Vector3(0.3f, 0.26f, 0.34f), accent);
            return root;
        }

        public static Transform AddPart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            return go.transform;
        }
    }
}
