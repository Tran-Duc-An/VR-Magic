using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Point light that pops and decays, then removes itself.</summary>
    public class FlashLight : MonoBehaviour
    {
        private Light lightSource;
        private float peak, duration, t;

        public static FlashLight Spawn(Vector3 position, Color color, float intensity, float range, float duration)
        {
            var go = new GameObject("Flash");
            go.transform.position = position;
            var f = go.AddComponent<FlashLight>();
            f.lightSource = go.AddComponent<Light>();
            f.lightSource.type = LightType.Point;
            f.lightSource.color = VfxKit.Warm(VfxKit.Ldr(color));
            f.lightSource.range = range;
            f.lightSource.intensity = intensity;
            f.lightSource.shadows = LightShadows.None;
            f.peak = intensity;
            f.duration = Mathf.Max(0.02f, duration);
            return f;
        }

        private void Update()
        {
            t += Time.deltaTime;
            float u = t / duration;
            // Hard snap, quick decay, slight flicker (fire/electric light is never steady).
            float flicker = 0.88f + 0.24f * Mathf.PerlinNoise(t * 38f, peak);
            lightSource.intensity = peak * Mathf.Pow(Mathf.Clamp01(1f - u), 3f) * flicker;
            if (u >= 1f) Destroy(gameObject);
        }
    }

    /// <summary>
    /// Textured quad that scales and fades: shockwave rings, scorch marks.
    /// Quad primitive faces -Z, so rotation = LookRotation(-normal) makes it face along normal.
    /// </summary>
    public class FadingQuad : MonoBehaviour
    {
        private Material material;
        private Color color;
        private float startSize, endSize, duration, t;
        private bool easeOut;

        public static FadingQuad Spawn(Vector3 position, Vector3 normal, Material source, Color color,
            float startSize, float endSize, float duration, bool easeOut = true)
        {
            if (VfxArt.Realistic && source == VfxKit.RingMat)
            {
                // No glowing ring sweeping outward: kick up dust instead (returns null). Telegraphs stay, faint.
                if (endSize > startSize)
                {
                    VfxArt.DustRing(position, normal, endSize * 0.5f);
                    return null;
                }
                color.a *= 0.3f;
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "FadingQuad";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-normal));
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            var q = go.AddComponent<FadingQuad>();
            q.material = VfxKit.Instance(source, color);
            r.sharedMaterial = q.material;
            q.color = color;
            q.startSize = startSize;
            q.endSize = endSize;
            q.duration = Mathf.Max(0.02f, duration);
            q.easeOut = easeOut;
            q.Apply(0f);
            return q;
        }

        private void Update()
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / duration);
            Apply(u);
            if (u >= 1f) Destroy(gameObject);
        }

        private void Apply(float u)
        {
            float e = easeOut ? 1f - Mathf.Pow(1f - u, 3f) : u;
            transform.localScale = Vector3.one * Mathf.Lerp(startSize, endSize, e);
            var c = color;
            c.a = color.a * Mathf.Pow(1f - u, 1.5f);
            material.SetColor("_BaseColor", c);
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }

    /// <summary>World-space floating text that rises and fades (damage numbers).</summary>
    public class FloatingText : MonoBehaviour
    {
        private TextMesh text;
        private Color color;
        private float t;
        private const float Life = 0.9f;

        public static void Spawn(Vector3 position, string value, Color color, float size = 1f)
        {
            var go = new GameObject("FloatingText");
            go.transform.position = position;
            var ft = go.AddComponent<FloatingText>();
            ft.text = go.AddComponent<TextMesh>();
            ft.text.text = value;
            ft.text.anchor = TextAnchor.MiddleCenter;
            ft.text.alignment = TextAlignment.Center;
            ft.text.characterSize = 0.06f * size;
            ft.text.fontSize = 64;
            ft.text.fontStyle = FontStyle.Bold;
            ft.color = color;
            ft.text.color = color;
        }

        private void Update()
        {
            t += Time.deltaTime;
            float u = t / Life;
            transform.position += Vector3.up * (1.2f * (1f - u) * Time.deltaTime);
            var cam = Camera.main;
            if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
            var c = color;
            c.a = 1f - u * u;
            text.color = c;
            transform.localScale = Vector3.one * (u < 0.1f ? Mathf.Lerp(1.6f, 1f, u / 0.1f) : 1f);
            if (u >= 1f) Destroy(gameObject);
        }
    }
}

namespace CyclingToWalking.HandSpells
{
    /// <summary>Jagged electric line between two points that flickers and fades (chains, reactions).</summary>
    public class LightningArc : MonoBehaviour
    {
        private LineRenderer line;
        private Vector3 a, b;
        private float duration, t, retick;

        public static void Spawn(Vector3 from, Vector3 to, Color color, float duration)
        {
            if (VfxArt.Realistic)
            {
                VfxArt.Zap(from, to, color, duration);
                return;
            }
            var go = new GameObject("LightningArc");
            var arc = go.AddComponent<LightningArc>();
            arc.a = from;
            arc.b = to;
            arc.duration = Mathf.Max(0.05f, duration);
            var lr = arc.line = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = VfxKit.BeamMat;
            lr.positionCount = 10;
            lr.useWorldSpace = true;
            lr.alignment = LineAlignment.View;
            lr.widthMultiplier = 0.09f;
            lr.startColor = color;
            lr.endColor = color * 0.8f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            // White-hot core inside the colored glow.
            var coreGo = new GameObject("Core");
            coreGo.transform.SetParent(go.transform, false);
            var core = arc.core = coreGo.AddComponent<LineRenderer>();
            core.sharedMaterial = VfxKit.BeamMat;
            core.positionCount = lr.positionCount;
            core.useWorldSpace = true;
            core.alignment = LineAlignment.View;
            core.widthMultiplier = 0.025f;
            core.startColor = core.endColor = Color.white;
            core.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            core.receiveShadows = false;
            arc.Rebuild();
            FlashLight.Spawn(to, color, 5f, 4f, duration * 0.8f);
        }

        private LineRenderer core;

        private void Rebuild()
        {
            float len = Vector3.Distance(a, b);
            for (int i = 0; i < line.positionCount; i++)
            {
                float u = i / (float)(line.positionCount - 1);
                Vector3 p = Vector3.Lerp(a, b, u);
                if (i > 0 && i < line.positionCount - 1) p += Random.insideUnitSphere * (0.08f * len * Mathf.Sin(u * Mathf.PI));
                line.SetPosition(i, p);
                if (core != null) core.SetPosition(i, p);
            }
        }

        private void Update()
        {
            t += Time.deltaTime;
            retick += Time.deltaTime;
            if (retick > 0.03f) { retick = 0f; Rebuild(); }
            float k = Mathf.Clamp01(1f - t / duration);
            line.widthMultiplier = 0.09f * k;
            if (core != null) core.widthMultiplier = 0.025f * k;
            if (t >= duration) Destroy(gameObject);
        }
    }

    /// <summary>
    /// Lasting damaging ground area (lava, mud, storm zone). Uses the same hit pipeline as spells,
    /// so its statuses trigger reactions too.
    /// </summary>
    public class GroundZone : MonoBehaviour
    {
        private float radius, duration, dps, t, tick;
        private ElementDef element;
        private ElementTraits traits;
        private LayerMask mask;
        private Material discMat;
        private Transform disc;
        private Color color;
        private static readonly Collider[] Overlap = new Collider[64];

        public static GroundZone Spawn(Vector3 point, float radius, float duration, float dps, SpellSpec spec, LayerMask mask)
        {
            var go = new GameObject("GroundZone");
            go.transform.position = point + Vector3.up * 0.03f;
            var z = go.AddComponent<GroundZone>();
            z.radius = radius;
            z.duration = duration;
            z.dps = dps;
            z.element = spec.Element;
            z.traits = spec.Traits;
            z.traits.Chain = 0; // zones tick, they do not chain
            z.mask = mask;
            z.color = VfxKit.Ldr(spec.Glow);

            // Realistic water / ice: a churning pool or a freezing patch, no glowing disc.
            var env = ElementEnv.Of(spec.Element);
            if (VfxArt.Holy(env | (spec.Accent != null ? ElementEnv.Of(spec.Accent) : EnvFlags.None)))
            {
                VfxArt.HolyField(go.transform, radius, duration);
                ProceduralAudio.StartLoop(SfxKind.Burning, go.transform, 0.7f, 1f, spec.Element);
                return z;
            }
            if (VfxArt.Aqua(env) || VfxArt.Frost(env))
            {
                if (VfxArt.Aqua(env)) VfxArt.WaterPool(go.transform, radius, duration);
                else VfxArt.FrostField(go.transform, radius, duration);
                ProceduralAudio.StartLoop(SfxKind.Burning, go.transform, 0.7f, 1f, spec.Element);
                return z;
            }

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(go.transform, false);
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = Vector3.one * radius * 2.2f;
            // Irregular pooled glow (not a round disc).
            z.discMat = VfxArt.Mark(VfxArt.SplatTex, true);
            z.discMat.SetColor("_BaseColor", VfxKit.Ldr(spec.Glow, 0.35f));
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = z.discMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            z.disc = q.transform;

            var em = VfxKit.Emitter(go.transform, VfxKit.Hot, 40f * radius, new Vector2(0.5f, 1f), new Vector2(0.3f, 1.2f),
                new Vector2(0.04f, 0.1f), VfxKit.Ldr(spec.Element.core), z.color, false, radius);
            var shape = em.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var main = em.main;
            main.gravityModifier = -0.1f * spec.Element.upwardDrift;
            ProceduralAudio.StartLoop(SfxKind.Burning, go.transform, 0.7f, 1f, spec.Element); // fades out with the zone
            return z;
        }

        private void Update()
        {
            t += Time.deltaTime;
            float fade = Mathf.Clamp01((duration - t) / 0.5f) * Mathf.Clamp01(t / 0.2f);
            if (discMat != null)
            {
                discMat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 0.3f * fade * (0.8f + 0.2f * Mathf.PerlinNoise(t * 5f, 3f))));
                disc.localRotation = Quaternion.Euler(90f, t * 4f, 0f);
            }

            tick += Time.deltaTime;
            if (tick >= 0.5f && t < duration)
            {
                tick = 0f;
                WorldFx.Touch(transform.position, radius, element, 1f, 0.9f);
                int n = Physics.OverlapSphereNonAlloc(transform.position, radius, Overlap, mask, QueryTriggerInteraction.Ignore);
                var seen = new System.Collections.Generic.HashSet<IDamageable>();
                for (int i = 0; i < n; i++)
                {
                    var d = Overlap[i].GetComponentInParent<IDamageable>();
                    if (d == null || !seen.Add(d)) continue;
                    SpellHits.Apply(d, dps * 0.5f, Vector3.zero, element, traits);
                }
            }
            if (t >= duration)
            {
                VfxKit.StopEmitting(transform);
                if (t >= duration + 1f) Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (discMat != null) Destroy(discMat);
        }
    }
}
