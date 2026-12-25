using System;
using System.Collections;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Listens for GestureEvents, resolves them with the hands' elements (HandLoadout) through the
    /// SpellBook and spawns the technique's effect.
    /// Also owns global game-feel services (hit-stop).
    ///
    /// Hardware feedback (ESP32-C6 vibration, brake pulse via ICyclingBridge.SetBrakeForce) is NOT
    /// referenced here, so this module stays independent of the main project: subscribe to
    /// SpellCast / SpellImpact from an adapter script in the main assembly instead.
    /// </summary>
    public class SpellCaster : MonoBehaviour
    {
        [SerializeField] private GestureEngine engine;
        [SerializeField] private SpellBook spellBook;
        [SerializeField] private HandLoadout loadout;
        [SerializeField] private LayerMask hitMask = ~0;
        [Tooltip("When set (e.g. a third-person player), spells start from this transform instead of the tracked hand.")]
        [SerializeField] private Transform castOrigin;

        [Header("Game feel")]
        [Tooltip("Optional scanned rocks and materials for spell bodies. Empty = procedural art.")]
        [SerializeField] private VfxLibrary vfxLibrary;
        [SerializeField] private bool enableHitstop = true;
        [SerializeField] private float hitstopTimeScale = 0.05f;

        /// <summary>A spell was cast. Hook haptics / brake pulse / analytics here.</summary>
        public static event Action<SpellSpec> SpellCast;
        /// <summary>A spell hit something. Argument = impact strength (~0.5..4).</summary>
        public static event Action<Vector3, float> SpellImpact;

        public SpellSpec? LastSpell { get; private set; }
        public float LastSpellTime { get; private set; } = -10f;
        public string LastMessage { get; private set; } = "";
        public LayerMask HitMask => hitMask;
        public Transform CastOrigin { get => castOrigin; set => castOrigin = value; }
        public GestureEngine Engine => engine;
        public HandLoadout Loadout => loadout;
        public SpellBook Book => spellBook;

        private float hitstopUntil;
        private bool hitstopRunning;

        public Transform Head => engine != null && engine.Hub != null && engine.Hub.Head != null
            ? engine.Hub.Head
            : (Camera.main != null ? Camera.main.transform : transform);

        public Vector3 BodyForward
        {
            get
            {
                Vector3 f = Vector3.ProjectOnPlane(Head.forward, Vector3.up);
                return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            }
        }

        private void Awake()
        {
            // Without a library of our own, never inherit another scene's realistic look.
            if (vfxLibrary != null || VfxArt.Realistic) VfxArt.Lib = vfxLibrary;
            VfxArt.Warmup();
            MagicCircle.Warmup();
            ProceduralAudio.Warmup();
            if (engine == null) engine = FindAnyObjectByType<GestureEngine>();
            if (loadout == null) loadout = FindAnyObjectByType<HandLoadout>();
            SpellHits.Reactions.Clear();
            if (spellBook != null) SpellHits.Reactions.AddRange(spellBook.reactions);
        }

        private void OnEnable()
        {
            if (engine != null) engine.GestureRecognized += OnGesture;
        }

        private void OnDisable()
        {
            if (engine != null) engine.GestureRecognized -= OnGesture;
            if (hitstopRunning) Time.timeScale = 1f;
            hitstopRunning = false;
        }

        private void OnGesture(GestureEvent e)
        {
            ElementDef primary = loadout != null ? loadout.Get(e.PrimarySide) : null;
            ElementDef secondary = e.HandCount == 2 && loadout != null
                ? loadout.Get(e.PrimarySide == HandSide.Left ? HandSide.Right : HandSide.Left)
                : null;
            if (spellBook != null && spellBook.TryResolve(e, primary, secondary, out var spec)) Cast(spec);
            else LastMessage = "No spell for: " + e;
        }

        public void Cast(SpellSpec spec)
        {
            if (castOrigin != null)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(castOrigin.forward, Vector3.up);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                spec.Origin = castOrigin.position + Vector3.up * 1.35f + fwd.normalized * 0.5f;
            }
            spec.AimPoint = ResolveAim(out bool locked);
            // Gaze-aimed moves travel from the hand to what the player looks at, not parallel to
            // the gaze (which would hit the floor a few meters ahead of a low hand).
            if (spec.Ability == null || spec.Ability.aim == AimMode.Gaze)
            {
                Vector3 d = spec.AimPoint - spec.Origin;
                if (!locked) d.y = Mathf.Max(d.y, -0.15f * d.magnitude);
                if (d.sqrMagnitude > 0.01f) spec.Direction = d.normalized;
            }

            var go = new GameObject("Spell: " + spec.DisplayName);
            go.transform.position = spec.Origin;
            SpellEffect fx;
            switch (spec.Technique.kind)
            {
                case TechniqueKind.Area: fx = go.AddComponent<AreaEffect>(); break;
                case TechniqueKind.Sweep: fx = go.AddComponent<SweepEffect>(); break;
                case TechniqueKind.Cone: fx = go.AddComponent<ConeEffect>(); break;
                case TechniqueKind.Wall: fx = go.AddComponent<WallEffect>(); break;
                case TechniqueKind.Vortex: fx = go.AddComponent<VortexEffect>(); break;
                case TechniqueKind.Shield: fx = go.AddComponent<ShieldEffect>(); break;
                case TechniqueKind.Beam: fx = go.AddComponent<BeamEffect>(); break;
                case TechniqueKind.Crush: fx = go.AddComponent<CrushEffect>(); break;
                default: fx = go.AddComponent<ProjectileEffect>(); break;
            }
            fx.Init(spec, this);

            LastSpell = spec;
            LastSpellTime = Time.unscaledTime;
            LastMessage = $"{spec.DisplayName}  (power {spec.Power:0.00})";
            SpellCast?.Invoke(spec);
        }

        [Header("Aim")]
        [SerializeField] private float aimAssistAngle = 15f;
        [SerializeField] private float aimRange = 30f;

        /// <summary>
        /// Aim-assisted gaze target: the live target closest to the gaze ray within
        /// <see cref="aimAssistAngle"/>, else where the gaze ray lands, else a point far ahead.
        /// </summary>
        public Vector3 ResolveAim(out bool locked)
        {
            Vector3 eye = Head.position;
            Vector3 gaze = Head.forward;
            locked = false;
            IAimTarget best = null;
            float bestAngle = aimAssistAngle;
            foreach (var t in AimTargets.All)
            {
                if (t == null || !t.Alive) continue;
                Vector3 to = t.Center - eye;
                if (to.magnitude > aimRange) continue;
                float a = Vector3.Angle(gaze, to);
                if (a < bestAngle) { bestAngle = a; best = t; }
            }
            if (best != null) { locked = true; return best.Center; }

            if (Physics.Raycast(eye + gaze * 1.5f, gaze, out var hit, aimRange, hitMask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return eye + gaze * aimRange;
        }

        internal void ReportImpact(Vector3 point, float strength) => SpellImpact?.Invoke(point, strength);

        /// <summary>Brief world freeze on impact. Head tracking is unaffected (VR-safe).</summary>
        public void Hitstop(float seconds)
        {
            if (!enableHitstop || seconds <= 0f) return;
            if (VfxArt.Realistic) seconds = Mathf.Min(seconds * 0.6f, 0.05f);
            hitstopUntil = Mathf.Max(hitstopUntil, Time.unscaledTime + seconds);
            if (!hitstopRunning) StartCoroutine(HitstopRoutine());
        }

        private IEnumerator HitstopRoutine()
        {
            hitstopRunning = true;
            Time.timeScale = hitstopTimeScale;
            while (Time.unscaledTime < hitstopUntil) yield return null;
            Time.timeScale = 1f;
            hitstopRunning = false;
        }
    }
}
