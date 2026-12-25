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
            public ParticleSystem[] Matter;
            public int MatterKind = -1;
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
                    StopMatter(f);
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
                if (Matter(f, el, charged ? 1f : p))
                {
                    em.rateOverTime = 0f;
                    ae.rateOverTime = 0f;
                }
                if (el != null && VfxArt.Volt(ElementEnv.Of(el)))
                {
                    // Lightning gathers as hair-thin arcs between the fingers: no motes, no aura, no wash.
                    em.rateOverTime = 0f;
                    ae.rateOverTime = 0f;
                    FingerArcs((HandSide)i, glow, charged ? 1f : p, f);
                }
            }
        }

        private static void StopMatter(HandFx f)
        {
            if (f.Matter == null) return;
            foreach (var ps in f.Matter)
            {
                if (ps == null) continue;
                var em = ps.emission;
                em.rateOverTime = 0f;
            }
        }

        /// <summary>
        /// Realistic Light, Water, Earth and Wind: small dim matter of the element drawn to the hand,
        /// in systems of their own, in place of the motes and the glow. False for any other element.
        /// </summary>
        private bool Matter(HandFx f, ElementDef el, float charge)
        {
            var env = el != null ? ElementEnv.Of(el) : EnvFlags.None;
            int kind = VfxArt.Holy(env) ? 0 : VfxArt.Aqua(env) ? 1 : VfxArt.Terra(env) ? 2 : VfxArt.Gale(env) ? 3 : -1;
            if (kind != f.MatterKind)
            {
                if (f.Matter != null)
                    foreach (var ps in f.Matter)
                        if (ps != null) Destroy(ps.gameObject);
                f.Matter = null;
                f.MatterKind = kind;
                if (kind >= 0) f.Matter = BuildMatter(f.Root, el, kind);
            }
            if (kind < 0) return false;
            float[] rate = kind == 0 ? new[] { 46f, 0f } : kind == 1 ? new[] { 26f, 7f } : kind == 2 ? new[] { 30f, 8f } : new[] { 34f, 0f };
            for (int i = 0; i < f.Matter.Length; i++)
            {
                var em = f.Matter[i].emission;
                em.rateOverTime = rate[i] * Mathf.Lerp(0.3f, 1f, charge);
            }
            // Only light itself lights the hand, faintly and steadily.
            f.Light.intensity = kind == 0 ? 0.03f * charge : 0f;
            return true;
        }

        private static ParticleSystem[] BuildMatter(Transform root, ElementDef el, int kind)
        {
            ParticleSystem Inward(Material mat, float speed, float life, float radius, float sizeMin, float sizeMax, Color a, Color b)
            {
                var ps = VfxKit.NewSystem("Matter", mat, root);
                var main = ps.main;
                main.loop = true;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life * 1.2f);
                main.startSpeed = -speed; // spawn on a sphere, fly inward
                main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
                main.startColor = new ParticleSystem.MinMaxGradient(a, b);
                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = radius;
                shape.radiusThickness = 0.3f;
                var em = ps.emission;
                em.rateOverTime = 0f;
                VfxKit.FadeOut(ps);
                ps.Play();
                return ps;
            }

            switch (kind)
            {
                case 0: // golden grains
                    VfxArt.TintHoly(el);
                    return new[] { Inward(VfxArt.HolyGrainMat, 0.45f, 0.38f, 0.17f, 0.005f, 0.011f,
                        new Color(1f, 0.68f, 0.28f, 0.75f), new Color(1f, 0.8f, 0.45f, 0.55f)) };
                case 1: // droplets and mist
                    var drops = Inward(VfxArt.WaterDropMat, 0.4f, 0.4f, 0.16f, 0.006f, 0.013f, VfxArt.Wet(0.2f), VfxArt.Wet(0.55f));
                    VfxArt.AsWater(drops);
                    var mist = Inward(VfxArt.SmokeMat, 0.2f, 0.55f, 0.11f, 0.06f, 0.11f,
                        new Color(0.75f, 0.8f, 0.85f, 0.3f), new Color(0.65f, 0.72f, 0.8f, 0.18f));
                    return new[] { drops, mist };
                case 2: // dust and grit
                    var grit = VfxArt.GritEmitter(root, 0f, new Vector2(0.34f, 0.5f), Vector2.zero, new Vector2(0.008f, 0.018f), 0.15f, 0f);
                    var gm = grit.main;
                    gm.simulationSpace = ParticleSystemSimulationSpace.Local;
                    gm.startSpeed = -0.35f;
                    var dust = Inward(VfxArt.EarthDustMat, 0.18f, 0.55f, 0.11f, 0.055f, 0.1f,
                        new Color(0.5f, 0.42f, 0.33f, 0.38f), new Color(0.4f, 0.34f, 0.28f, 0.22f));
                    return new[] { grit, dust };
                default: // faint streaks of moving air
                    var air = Inward(VfxKit.Soft, 0.55f, 0.32f, 0.19f, 0.01f, 0.018f,
                        new Color(0.85f, 0.88f, 0.9f, 0.75f), new Color(0.7f, 0.75f, 0.8f, 0.45f));
                    var swirl = air.velocityOverLifetime;
                    swirl.enabled = true;
                    swirl.space = ParticleSystemSimulationSpace.Local;
                    swirl.orbitalX = 0f;
                    swirl.orbitalY = 3.5f;
                    swirl.orbitalZ = 2f;
                    VfxKit.Stretch(air, 0.12f, 2.5f);
                    return new[] { air };
            }
        }

        private HandVisualizer hands;
        private readonly Vector3[] tips = new Vector3[5];
        private float nextArc;

        private void FingerArcs(HandSide side, Color color, float charge, HandFx f)
        {
            if (Time.time >= nextArc)
            {
                nextArc = Time.time + Mathf.Lerp(0.16f, 0.05f, charge) * Random.Range(0.6f, 1.4f);
                if (hands == null) hands = FindAnyObjectByType<HandVisualizer>();
                bool shown = hands != null && !(side == HandSide.Right && rightHandAnchor != null) && hands.TryFingertips(side, tips);
                var spec = BoltSpec.Default(color);
                spec.Width = 0.0026f;
                spec.Branches = 1;
                spec.Strikes = Random.Range(1, 3);
                spec.Afterglow = 0.16f;
                spec.FadeIn = 0.04f;
                spec.Roughness = 0.3f;
                spec.Alpha = Mathf.Lerp(0.5f, 0.9f, charge);
                Vector3 a, b;
                if (shown)
                {
                    int i = Random.Range(0, 5);
                    a = tips[i];
                    b = tips[(i + (Random.value < 0.75f ? 1 : 2)) % 5];
                }
                else
                {
                    a = f.Root.position + Random.onUnitSphere * 0.05f;
                    b = f.Root.position + Random.onUnitSphere * 0.07f;
                }
                LightningBolt.Fire(a, b, spec);
            }
            f.Light.intensity = 0.02f * charge; // steady: the arcs flicker in shape, the light does not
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
