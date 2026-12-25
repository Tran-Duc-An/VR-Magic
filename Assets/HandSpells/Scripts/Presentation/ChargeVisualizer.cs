using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Anticipation beat: while a seal charges, a glyph circle draws itself in front of the palm. The circle
    /// is complete exactly when the seal arms; only then do moves trigger (the engine ignores motion before
    /// ChargedAt). Seals with a Hold move grow an outer ring while held; the move fires when that ring closes.
    /// </summary>
    public class ChargeVisualizer : MonoBehaviour
    {
        [SerializeField] private GestureEngine engine;
        [Tooltip("Optional: the right-hand transform of a character that mirrors the tracked hand (e.g. CrankKnightHandRig). " +
                 "When set, right-hand charge FX comes from that hand instead of the tracked palm's world position.")]
        [SerializeField] private Transform rightHandAnchor;
        [Tooltip("Palm point in the anchor's space (+Z along the fingers, +Y out of the back of the hand).")]
        [SerializeField] private Vector3 anchorPalmOffset = new Vector3(0f, 0f, 0.05f);

        public Transform RightHandAnchor { get => rightHandAnchor; set => rightHandAnchor = value; }

        private bool TryAnchor(HandSide side, out Vector3 position, out Vector3 palmNormal, out Quaternion rotation)
        {
            if (side == HandSide.Right && rightHandAnchor != null)
            {
                rotation = rightHandAnchor.rotation;
                position = rightHandAnchor.position + rotation * anchorPalmOffset;
                palmNormal = -(rotation * Vector3.up);
                return true;
            }
            position = default;
            palmNormal = Vector3.forward;
            rotation = default;
            return false;
        }

        private class HandFx
        {
            public Transform Root;
            public ParticleSystem Converge;
            public ParticleSystem Aura;
            public Light Light;
            public MagicCircle Circle;
            public AudioLoop Hum;
        }

        private readonly HandFx[] fx = new HandFx[2];

        private void Awake()
        {
            if (engine == null) engine = FindAnyObjectByType<GestureEngine>();
            for (int i = 0; i < 2; i++) fx[i] = Build(((HandSide)i).ToString());
        }

        private void OnEnable()
        {
            if (engine == null) return;
            engine.Charged += OnCharged;
            engine.GestureRecognized += OnReleased;
            engine.Fizzled += OnFizzled;
        }

        private void OnDisable()
        {
            if (engine == null) return;
            engine.Charged -= OnCharged;
            engine.GestureRecognized -= OnReleased;
            engine.Fizzled -= OnFizzled;
        }

        private HandFx Build(string name)
        {
            var root = new GameObject("ChargeFx " + name).transform;
            root.SetParent(transform, false);

            var converge = VfxKit.NewSystem("Converge", VfxKit.Hot, root);
            var main = converge.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 0.28f;
            main.startSpeed = -0.8f; // spawn on a sphere, fly inward
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
            var shape = converge.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;
            shape.radiusThickness = 0f;
            VfxKit.FadeOut(converge);
            VfxKit.Stretch(converge, 0.15f, 1f);
            converge.Play();

            var aura = VfxKit.NewSystem("Aura", VfxKit.Soft, root);
            var am = aura.main;
            am.loop = true;
            am.simulationSpace = ParticleSystemSimulationSpace.Local;
            am.startLifetime = 0.25f;
            am.startSize = 0.15f;
            var ae = aura.emission;
            ae.rateOverTime = 0f;
            VfxKit.FadeOut(aura);
            aura.Play();

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root, false);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 1.2f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;

            return new HandFx { Root = root, Converge = converge, Aura = aura, Light = l };
        }

        private void LateUpdate()
        {
            if (engine == null) return;
            for (int i = 0; i < 2; i++)
            {
                var ch = engine.Get((HandSide)i);
                var f = fx[i];
                bool active = ch.Features.Tracked && ch.Pose != null &&
                              (ch.State == HandGestureState.Charging || ch.State == HandGestureState.Charged);

                var shownHand = engine.Hub != null ? engine.Hub.GetDisplay((HandSide)i) : ch.Features.Sample;
                Vector3 palmNormal = shownHand.Tracked ? shownHand.PalmNormal : ch.Features.Sample.PalmNormal;
                if (TryAnchor((HandSide)i, out Vector3 anchorPos, out Vector3 anchorNormal, out Quaternion anchorRot))
                {
                    f.Root.SetPositionAndRotation(anchorPos, anchorRot);
                    palmNormal = anchorNormal;
                }
                else if (shownHand.Tracked) f.Root.position = shownHand.PalmPosition + shownHand.PalmNormal * 0.03f;
                else f.Root.position = ch.Features.PalmPosWorld + ch.Features.Sample.PalmNormal * 0.03f;

                UpdateCircle(f, active, ch, f.Root.position + palmNormal * 0.12f, palmNormal, i);

                var em = f.Converge.emission;
                var ae = f.Aura.emission;
                if (!active)
                {
                    em.rateOverTime = 0f;
                    ae.rateOverTime = 0f;
                    f.Light.intensity = Mathf.MoveTowards(f.Light.intensity, 0f, Time.unscaledDeltaTime * 10f);
                    continue;
                }

                var el = Element(ch.Side);
                Color glow = el != null ? VfxKit.Ldr(el.glow) : Color.white;
                Color core = el != null ? VfxKit.Ldr(el.core) : Color.white;
                var main = f.Converge.main;
                main.startColor = new ParticleSystem.MinMaxGradient(core, glow);
                var am = f.Aura.main;
                am.startColor = glow;

                float p = ch.ChargeProgress;
                bool charged = ch.State == HandGestureState.Charged;
                em.rateOverTime = charged ? 90f : Mathf.Lerp(15f, 70f, p);
                // Realistic: a few short dim motes drawn in, not bright streaks, and a light that does not
                // bleach the hand it sits on. Checked here because the look is only known after Awake.
                bool real = VfxArt.Realistic;
                if (real)
                {
                    em.rateOverTime = charged ? 30f : Mathf.Lerp(8f, 26f, p);
                    var renderer = f.Converge.GetComponent<ParticleSystemRenderer>();
                    renderer.sharedMaterial = VfxArt.EmberMat;
                    VfxKit.Stretch(f.Converge, 0.04f, 1f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
                    main.startColor = new ParticleSystem.MinMaxGradient(glow * 0.5f, glow * 0.3f);
                    am.startColor = new Color(glow.r, glow.g, glow.b, 0.2f);
                }
                ae.rateOverTime = charged ? 30f : 10f * p;
                if (real) ae.rateOverTime = charged ? 10f : 4f * p;
                am.startSize = charged ? 0.16f + 0.03f * Mathf.Sin(Time.unscaledTime * 14f) : 0.06f + 0.08f * p;
                f.Light.color = VfxKit.Warm(glow);
                f.Light.intensity = charged ? 1.8f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f) : 1.2f * p;
                // A point light a few centimetres off the palm burns it white (inverse square), so the
                // realistic one is held further out and much weaker.
                f.Light.transform.position = f.Root.position + (real ? palmNormal * 0.14f : Vector3.zero);
                if (real) f.Light.intensity *= 0.018f;
            }
        }

        /// <summary>Hand-sized glyph circle floating in front of the palm; more layers appear as charge builds.</summary>
        private void UpdateCircle(HandFx f, bool active, HandChannel ch, Vector3 pos, Vector3 normal, int side)
        {
            if (!active)
            {
                if (f.Circle != null) { f.Circle.Dismiss(0.3f); f.Circle = null; }
                if (f.Hum != null) { f.Hum.Stop(0.3f); f.Hum = null; }
                return;
            }
            if (normal.sqrMagnitude < 0.0001f) return;
            var el = Element(ch.Side);
            Color glow = el != null ? el.glow : Color.white;
            Color accent = el != null ? el.core : Color.white;
            var rot = Quaternion.LookRotation(normal);
            float charge = ch.State == HandGestureState.Charged ? 1f : ch.ChargeProgress;
            if (f.Circle == null)
            {
                f.Circle = MagicCircle.SpawnCharge(pos, rot, 0.095f, glow, accent);
                ProceduralAudio.Play(SfxKind.RuneWhisper, pos, 0.4f, 1f);
            }
            f.Circle.SetColors(glow, accent);
            f.Circle.SetPose(pos, rot);
            f.Circle.SetCharge(charge);
            float hold = HoldProgress(ch);
            f.Circle.SetHold(hold);
            if (f.Hum == null || !f.Hum.IsPlaying) f.Hum = ProceduralAudio.StartLoop(SfxKind.CircleHum, f.Circle.transform, 0.2f, 0.9f, el);
            if (f.Hum != null)
            {
                f.Hum.SetVolume(Mathf.Lerp(0.15f, 0.6f, charge) + 0.25f * hold);
                f.Hum.SetPitch(Mathf.Lerp(0.85f, 1.2f, charge) + 0.25f * hold);
            }
        }

        /// <summary>Ignore this much stillness before the hold ring shows, so a pause before a swing does not flash it.</summary>
        private const float HoldShowDelay = 0.15f;

        /// <summary>0..1 progress of the armed seal's one-hand Hold move; reaches 1 exactly when the engine fires it.</summary>
        private static float HoldProgress(HandChannel ch)
        {
            if (ch.State != HandGestureState.Charged || ch.Pose == null) return 0f;
            float need = 0f;
            foreach (var a in ch.Pose.abilities)
                if (a != null && !a.twoHanded && a.trigger == TriggerKind.Hold) { need = a.holdTime; break; }
            if (need <= HoldShowDelay) return 0f;
            return Mathf.Clamp01((ch.HoldTime - HoldShowDelay) / (need - HoldShowDelay));
        }

        private void OnCharged(HandSide side, HandPoseDef pose)
        {
            var ch = engine.Get(side);
            Vector3 pos = TryAnchor(side, out Vector3 anchorPos, out _, out _) ? anchorPos : ch.Features.PalmPosWorld;
            ProceduralAudio.Play(SfxKind.Ready, pos, 0.35f, side == HandSide.Left ? 0.9f : 1f, Element(side));
        }

        private HandLoadout loadout;

        private ElementDef Element(HandSide side)
        {
            if (loadout == null) loadout = FindAnyObjectByType<HandLoadout>();
            return loadout != null ? loadout.Get(side) : null;
        }

        private void OnReleased(GestureEvent e)
        {
            // Light drops instantly so the release reads as "energy left the hand".
            for (int i = 0; i < 2; i++)
            {
                fx[i].Light.intensity = 0f;
                if (fx[i].Hum != null) { fx[i].Hum.Stop(0.15f); fx[i].Hum = null; }
                if (fx[i].Circle != null) { fx[i].Circle.Release(); fx[i].Circle.Dismiss(0.25f); fx[i].Circle = null; }
            }
        }

        private void OnFizzled(HandSide side)
        {
            var ch = engine.Get(side);
            Vector3 pos = ch.Features.PalmPosWorld;
            if (TryAnchor(side, out Vector3 anchorPos, out _, out _)) pos = anchorPos;
            VfxKit.Burst(pos, Quaternion.identity, new BurstSpec
            {
                Count = 12, ColorA = new Color(0.6f, 0.6f, 0.6f, 0.6f), ColorB = new Color(0.3f, 0.3f, 0.3f, 0.3f),
                Speed = new Vector2(0.2f, 0.6f), Size = new Vector2(0.03f, 0.06f), Life = new Vector2(0.3f, 0.6f),
                Gravity = -0.05f, Radius = 0.05f, Material = VfxKit.Soft
            });
        }
    }
}
