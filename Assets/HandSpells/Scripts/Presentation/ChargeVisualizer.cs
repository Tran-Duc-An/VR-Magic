using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Anticipation beat: while a seal charges, element-colored energy converges into the palm and
    /// a light grows; when charged, a ring pulse + chime tells the player "ready to throw".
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
                if (TryAnchor((HandSide)i, out Vector3 anchorPos, out _, out Quaternion anchorRot))
                    f.Root.SetPositionAndRotation(anchorPos, anchorRot);
                else if (shownHand.Tracked) f.Root.position = shownHand.PalmPosition + shownHand.PalmNormal * 0.03f;
                else f.Root.position = ch.Features.PalmPosWorld + ch.Features.Sample.PalmNormal * 0.03f;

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
                ae.rateOverTime = charged ? 30f : 10f * p;
                am.startSize = charged ? 0.16f + 0.03f * Mathf.Sin(Time.unscaledTime * 14f) : 0.06f + 0.08f * p;
                f.Light.color = glow;
                f.Light.intensity = charged ? 1.8f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f) : 1.2f * p;
            }
        }

        private void OnCharged(HandSide side, HandPoseDef pose)
        {
            var ch = engine.Get(side);
            var el = Element(side);
            Color glow = el != null ? el.glow : Color.white;
            Vector3 pos = ch.Features.PalmPosWorld;
            Vector3 normal = ch.Features.Sample.PalmNormal;
            if (TryAnchor(side, out Vector3 anchorPos, out Vector3 anchorNormal, out _))
            {
                pos = anchorPos;
                normal = anchorNormal;
            }
            FadingQuad.Spawn(pos, normal, VfxKit.RingMat, VfxKit.Ldr(glow), 0.05f, 0.35f, 0.3f);
            ProceduralAudio.Play(SfxKind.Ready, pos, 0.35f, side == HandSide.Left ? 0.9f : 1f);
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
            for (int i = 0; i < 2; i++) fx[i].Light.intensity = 0f;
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
