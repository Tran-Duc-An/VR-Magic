using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Eye-tracking style look control for Crank Knight, from Mac camera face tracking (UdpFaceTracker):
    ///  - Where you look is where you turn: eyes (gaze x) and head turn (yaw) make one "look" value.
    ///    Look left/right and the knight turns that way at up to full turn speed, so pedalling carries
    ///    you in the new direction. The camera swings a little toward the look too (camera lead) and
    ///    spells aim along the camera, so you aim where you look.
    ///  - Look up/down (head pitch + gaze y) tilts the camera up/down.
    ///  - Blink (both eyes closed briefly) = Blink Dash forward, briefly invulnerable.
    ///  - Hold mouth open = Shout: pushes and stuns nearby enemies.
    /// Nothing fires unless a face is tracked and the game is Playing.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class CrankFaceController : MonoBehaviour
    {
        [Header("References (set by CrankKnightSetup)")]
        [SerializeField] private UdpFaceTracker face;
        [SerializeField] private CrankKnightGame game;

        [Header("Look = turn (eyes + head, eye-tracking game style)")]
        [SerializeField] private bool enableLookSteer = true;
        [Tooltip("If looking left/right turns the wrong way, tick this.")]
        [SerializeField] private bool flipLookX;
        [Tooltip("Head turn (degrees) that counts as a full look left/right.")]
        [SerializeField] private float headYawFull = 26f;
        [Tooltip("How much head turn adds to the look (0..1).")]
        [Range(0f, 1f)] [SerializeField] private float headYawWeight = 0.7f;
        [Tooltip("How much eye gaze adds to the look (0..1, gaze is -1..1).")]
        [Range(0f, 1f)] [SerializeField] private float gazeWeight = 0.7f;
        [Tooltip("Small look values near the centre are ignored (0..1).")]
        [Range(0f, 0.9f)] [SerializeField] private float lookDeadzone = 0.12f;
        [Tooltip("Seconds-ish smoothing for the look value.")]
        [SerializeField] private float lookSmooth = 0.10f;
        [Tooltip("Full look = this share of the knight's turn speed (1 = same as holding A/D).")]
        [Range(0f, 1f)] [SerializeField] private float maxTurnAssist = 1f;
        [Tooltip("The camera swings toward where you look, without waiting for the knight to finish turning.")]
        [SerializeField] private bool enableCameraLead = true;
        [SerializeField] private float cameraLeadDegrees = 14f;

        [Header("Look up / down = camera tilt")]
        [SerializeField] private bool enableCameraPitch = true;
        [Tooltip("If looking up moves the camera down, tick this.")]
        [SerializeField] private bool flipLookY;
        [Tooltip("Head pitch (degrees, + = up) that counts as a full look up/down.")]
        [SerializeField] private float headPitchFull = 16f;
        [Tooltip("How much eye gaze (vertical) adds to the look (0..1).")]
        [Range(0f, 1f)] [SerializeField] private float gazeYWeight = 0.5f;
        [SerializeField] private float cameraPitchDegrees = 14f;

        [Header("Blink = dash")]
        [SerializeField] private bool enableBlinkDash = true;
        [Tooltip("Eye openness below this counts as closed.")]
        [SerializeField] private float blinkClosedBelow = 0.22f;
        [SerializeField] private float blinkMinClosedSeconds = 0.05f;
        [SerializeField] private float blinkMaxClosedSeconds = 0.8f;

        [Header("Mouth open = shout")]
        [SerializeField] private bool enableShout = true;
        [Tooltip("Mouth openness above this counts as open.")]
        [SerializeField] private float shoutOpenAbove = 0.55f;
        [SerializeField] private float shoutHoldSeconds = 0.25f;
        [SerializeField] private float shoutCooldown = 3.5f;
        [SerializeField] private float shoutRadius = 6.5f;
        [SerializeField] private float shoutPush = 11f;

        private float closedTime, shoutHold, nextBlink, nextShout;
        private float lookX, lookY, turnAssist, cameraLead, pitchOffset;

        /// <summary>-1..1 look left/right this frame (smoothed, after deadzone).</summary>
        public float LookX => lookX;
        /// <summary>-1..1 look down/up this frame (smoothed, after deadzone).</summary>
        public float LookY => lookY;
        /// <summary>-1..1 extra turn input for the player this frame.</summary>
        public float TurnAssist => turnAssist;
        /// <summary>Camera yaw lead in degrees toward the look direction.</summary>
        public float CameraLead => cameraLead;
        /// <summary>Camera look pitch offset in degrees (positive = look up).</summary>
        public float PitchOffset => pitchOffset;
        /// <summary>One-line state for the HUD.</summary>
        public string Status { get; private set; } = "Face: waiting for the Mac tracker";

        public void Setup(UdpFaceTracker faceTracker, CrankKnightGame owner)
        {
            face = faceTracker;
            game = owner;
        }

        private static float Deadzone(float v, float dz)
        {
            float a = Mathf.Abs(v);
            if (a <= dz) return 0f;
            return Mathf.Sign(v) * Mathf.Min(1f, (a - dz) / (1f - dz));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            var p = game != null ? game.Player : null;
            bool playing = game != null && game.State == CrankGameState.Playing && p != null && p.Alive;
            bool tracked = face != null && face.Tracked;

            if (!playing || !tracked)
            {
                lookX = Mathf.MoveTowards(lookX, 0f, dt * 6f);
                lookY = Mathf.MoveTowards(lookY, 0f, dt * 6f);
                turnAssist = Mathf.MoveTowards(turnAssist, 0f, dt * 6f);
                cameraLead = Mathf.MoveTowards(cameraLead, 0f, dt * 60f);
                pitchOffset = Mathf.MoveTowards(pitchOffset, 0f, dt * 60f);
                closedTime = 0f;
                shoutHold = 0f;
                if (p != null) { p.TurnAssist = turnAssist; p.CameraYawOffset = cameraLead; p.CameraPitchOffset = pitchOffset; }
                if (face != null && !face.Connected) Status = "Face: tracker not sending (udp 5066)";
                else if (face != null && !face.Tracked) Status = "Face: no face in view";
                return;
            }

            float yaw = flipLookX ? -face.Yaw : face.Yaw;
            float gx = flipLookX ? -face.GazeX : face.GazeX;
            float pitch = flipLookY ? -face.Pitch : face.Pitch;
            float gy = flipLookY ? -face.GazeY : face.GazeY;

            // One "look" value per axis: eyes plus head, in -1..1, after a small centre deadzone.
            float rawX = Mathf.Clamp((yaw / Mathf.Max(1f, headYawFull)) * headYawWeight + gx * gazeWeight, -1f, 1f);
            float rawY = Mathf.Clamp((pitch / Mathf.Max(1f, headPitchFull)) * 0.8f + gy * gazeYWeight, -1f, 1f);
            float targetX = allowLook ? Deadzone(rawX, lookDeadzone) : 0f;
            float targetY = allowLook ? Deadzone(rawY, lookDeadzone) : 0f;

            float k = lookSmooth <= 0.001f ? 1f : 1f - Mathf.Exp(-dt / lookSmooth);
            lookX = Mathf.Lerp(lookX, targetX, k);
            lookY = Mathf.Lerp(lookY, targetY, k);

            // Look left/right = turn the knight (and so the direction the pedals carry you) and lead the camera.
            turnAssist = enableLookSteer ? lookX * maxTurnAssist : 0f;
            cameraLead = enableCameraLead && enableLookSteer ? cameraLeadDegrees * lookX : 0f;
            // Look up/down = tilt the camera.
            pitchOffset = enableCameraPitch ? cameraPitchDegrees * lookY : 0f;

            p.TurnAssist = turnAssist;
            p.CameraYawOffset = cameraLead;
            p.CameraPitchOffset = pitchOffset;

            // Blink: eyes closed for a short moment, then opened again.
            if (enableBlinkDash)
            {
                bool closed = face.EyeOpen < blinkClosedBelow;
                if (closed) closedTime += dt;
                else
                {
                    if (closedTime >= blinkMinClosedSeconds && closedTime <= blinkMaxClosedSeconds && Time.time >= nextBlink)
                    {
                        if (p.BlinkDash()) nextBlink = Time.time + 2.5f;
                    }
                    closedTime = 0f;
                }
            }
            else closedTime = 0f;

            // Shout: hold the mouth open.
            if (enableShout)
            {
                bool open = face.MouthOpen > shoutOpenAbove;
                shoutHold = open ? shoutHold + dt : 0f;
                if (shoutHold >= shoutHoldSeconds && Time.time >= nextShout)
                {
                    if (Shout(p, shoutRadius, shoutPush)) nextShout = Time.time + shoutCooldown;
                    shoutHold = 0f;
                }
            }
            else shoutHold = 0f;

            Status = $"Face: tracked  look X {lookX:+0.00;-0.00;0.00} Y {lookY:+0.00;-0.00;0.00}  (yaw {yaw:0}° pitch {pitch:0}°)";
        }

        private bool allowLook => enableLookSteer || enableCameraPitch;

        private bool Shout(CrankKnightPlayer p, float radius, float push)
        {
            Vector3 origin = p.transform.position;
            var enemies = FindObjectsByType<CrankEnemy>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var e in enemies)
            {
                if (!e.Fighting) continue;
                Vector3 away = e.transform.position - origin;
                away.y = 0f;
                float dist = away.magnitude;
                if (dist > radius) continue;
                Vector3 dir = dist > 0.05f ? away / dist : -p.transform.forward;
                float falloff = Mathf.Lerp(1f, 0.5f, dist / radius);
                e.Push(dir * push * falloff);
                e.Statuses.Add(StatusKind.Stun, 0.9f, 1f, null);
            }
            ProceduralAudio.Play(SfxKind.Rumble, p.Center, 0.9f, 0.85f);
            FloatingText.Spawn(p.Center + Vector3.up * 1.3f, "SHOUT!", new Color(1f, 0.9f, 0.55f), 1.5f);
            return true;
        }
    }
}
