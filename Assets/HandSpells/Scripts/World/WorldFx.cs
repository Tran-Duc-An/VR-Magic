using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// How spells leave the world changed: marks on the ground (scorch, cracks, wet, frost,
    /// sigils), rubble, puddles, and reactions of scene objects (<see cref="IEnvReactive"/>).
    /// Effects call <see cref="Impact"/> on their big moments and <see cref="Touch"/> while they
    /// linger. Everything is driven by <see cref="ElementEnv.Of"/>, never by element names.
    /// </summary>
    public static class WorldFx
    {
        private static readonly Collider[] Overlap = new Collider[96];
        private static readonly RaycastHit[] Rays = new RaycastHit[16];
        private static readonly HashSet<IEnvReactive> Seen = new HashSet<IEnvReactive>();
        private static readonly Dictionary<long, float> TouchCooldown = new Dictionary<long, float>();

        /// <summary>A spell's impact. <paramref name="radius"/> is the damage radius.</summary>
        public static void Impact(Vector3 point, float radius, ElementDef element, float power)
        {
            var flags = ElementEnv.Of(element);
            if (flags == EnvFlags.None) return;
            var hit = new EnvHit { Point = point, Radius = radius, Flags = flags, Power = power, Element = element, Strong = true };
            if (FindGround(point, 2.5f, out var ground, out var normal)) Stamp(ground, normal, hit);
            ReactAround(hit);
        }

        /// <summary>
        /// A light, repeated touch (beam end, zone, vortex). Throttled per spot, so calling it
        /// every frame is fine.
        /// </summary>
        public static void Touch(Vector3 point, float radius, ElementDef element, float power, float interval = 0.35f)
        {
            var flags = ElementEnv.Of(element);
            if (flags == EnvFlags.None) return;
            long key = ((long)Mathf.RoundToInt(point.x) << 40) ^ ((long)Mathf.RoundToInt(point.z) << 20) ^ (element != null ? element.GetInstanceID() : 0);
            if (TouchCooldown.TryGetValue(key, out float next) && Time.time < next) return;
            TouchCooldown[key] = Time.time + interval;
            if (TouchCooldown.Count > 512) TouchCooldown.Clear();

            var hit = new EnvHit { Point = point, Radius = radius, Flags = flags, Power = power * 0.5f, Element = element, Strong = false };
            if (Random.value < 0.35f && FindGround(point, 2f, out var ground, out var normal))
            {
                var small = hit;
                small.Radius = radius * 0.6f;
                Stamp(ground, normal, small);
            }
            ReactAround(hit);
        }

        private static void ReactAround(in EnvHit hit)
        {
            float reach = Mathf.Max(1.5f, hit.Radius * 1.6f + (hit.Has(EnvFlags.Gust) ? 2f : 0f));
            int n = Physics.OverlapSphereNonAlloc(hit.Point, reach, Overlap, Physics.AllLayers, QueryTriggerInteraction.Collide);
            Seen.Clear();
            for (int i = 0; i < n; i++)
            {
                var r = Overlap[i].GetComponentInParent<IEnvReactive>();
                if (r == null || !Seen.Add(r)) continue;
                r.React(hit);
            }
        }

        /// <summary>Ground under a point, ignoring targets, props and spell bodies.</summary>
        public static bool FindGround(Vector3 near, float maxDrop, out Vector3 point, out Vector3 normal)
        {
            int n = Physics.RaycastNonAlloc(near + Vector3.up * 0.6f, Vector3.down, Rays, maxDrop + 0.6f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            point = near;
            normal = Vector3.up;
            for (int i = 0; i < n; i++)
            {
                var c = Rays[i].collider;
                if (c.attachedRigidbody != null) continue;
                if (c.GetComponentInParent<IDamageable>() != null || c.GetComponentInParent<IEnvReactive>() != null) continue;
                if (c.GetComponentInParent<SpellEffect>() != null) continue;
                if (Rays[i].normal.y < 0.6f) continue;
                if (Rays[i].distance < best) { best = Rays[i].distance; point = Rays[i].point; normal = Rays[i].normal; }
            }
            return best < float.MaxValue;
        }

        private static void Stamp(Vector3 ground, Vector3 normal, in EnvHit hit)
        {
            float r = Mathf.Clamp(hit.Radius, 0.4f, 6f) * (hit.Strong ? 1f : 0.7f);
            float spin = Random.Range(0f, 360f);

            if (hit.Has(EnvFlags.Heat) && VfxArt.Realistic)
            {
                GroundMark.Spawn(ground, normal, VfxArt.ScorchTex, false, new Color(1f, 1f, 1f, 0.95f), r * 1.6f, spin, 45f);
                if (hit.Strong)
                {
                    // Coals cooling from orange to deep red, with a wisp of smoke.
                    // Green kept low: dim yellow added over black soot reads as olive.
                    GroundMark.Spawn(ground, normal, VfxArt.EmberBedTex, true, new Color(2.6f, 0.52f, 0.06f, 0.9f), r * 1.2f, spin, 12f,
                        fadeFast: true, coolTo: new Color(0.7f, 0.07f, 0.02f, 0.9f));
                    VfxArt.Smolder(ground, Mathf.Min(r, 2.5f) * 0.6f, 5f);
                }
            }
            else if (hit.Has(EnvFlags.Heat))
            {
                GroundMark.Spawn(ground, normal, VfxArt.ScorchTex, false, new Color(1f, 1f, 1f, 0.92f), r * 1.5f, spin, 25f);
                if (hit.Strong)
                    GroundMark.Spawn(ground, normal, VfxArt.ScorchTex, true, VfxKit.Ldr(new Color(1f, 0.35f, 0.05f), 0.8f), r * 1.1f, spin, 3.5f, fadeFast: true);
            }
            if (VfxArt.Volt(hit.Flags)) VfxArt.LichtenbergMark(ground, normal, r, hit.Strong);
            else if (hit.Has(EnvFlags.Shock))
                GroundMark.Spawn(ground, normal, VfxArt.CrackTex, false, new Color(0.25f, 0.25f, 0.35f, 0.75f), r * 1.2f, spin, 18f);
            if (VfxArt.Terra(hit.Flags))
            {
                // Pooled rock comes from the element's own impact: here only the broken ground.
                if (hit.Strong) VfxArt.CrackGround(ground, r * 0.8f);
            }
            else if (hit.Has(EnvFlags.Solid) && hit.Strong)
            {
                GroundMark.Spawn(ground, normal, VfxArt.CrackTex, false, new Color(1f, 1f, 1f, 0.95f), r * 1.7f, spin, 25f);
                Rubble.Spray(ground, normal, Mathf.RoundToInt(Mathf.Clamp(3f + hit.Power * 3f, 3f, 12f)), r);
            }
            if (hit.Has(EnvFlags.Wet))
            {
                GroundMark.Spawn(ground, normal, VfxArt.SplatTex, false, new Color(0.02f, 0.03f, 0.04f, 0.55f), r * 1.6f, spin, 22f, lit: true);
                if (hit.Strong && r >= 1.1f && !Puddle.AnyNear(ground, r)) Puddle.SpawnTemporary(ground, r * 0.8f, 20f, false);
            }
            if (hit.Has(EnvFlags.Cold))
            {
                if (VfxArt.Frost(hit.Flags)) VfxArt.CreepingFrost(ground, r * 0.75f, 20f);
                else GroundMark.Spawn(ground, normal, VfxArt.FrostTex, false, new Color(0.8f, 0.93f, 1f, 0.85f), r * 1.6f, spin, 20f);
                if (hit.Strong && r >= 1.1f && !Puddle.AnyNear(ground, r)) Puddle.SpawnTemporary(ground, r * 0.7f, 20f, true);
            }
            if (VfxArt.Holy(hit.Flags))
            {
                VfxArt.HolyMark(ground, normal, r * 0.7f, hit.Strong ? 0.16f : 0.08f, hit.Strong ? 4f : 2f);
                if (hit.Strong) VfxArt.HolyScript(ground, normal, r * 1.3f, 4f);
            }
            else if (hit.Has(EnvFlags.Radiant))
                GroundMark.Spawn(ground, normal, VfxArt.SigilTex, true, VfxKit.Ldr(hit.Element != null ? hit.Element.glow : Color.white, 0.9f),
                    r * 1.4f, spin, hit.Strong ? 5f : 2f, fadeFast: true, rotate: 25f);
        }
    }

    /// <summary>A decal-like quad lying on the ground. Old marks are recycled first.</summary>
    public class GroundMark : MonoBehaviour
    {
        private const int MaxMarks = 70;
        private static readonly LinkedList<GroundMark> Live = new LinkedList<GroundMark>();
        private static int counter;

        private Material mat;
        private Color color;
        private Color? cooled;
        private float life, t, rotate;
        private bool fadeFast;
        private LinkedListNode<GroundMark> node;

        public static GroundMark Spawn(Vector3 point, Vector3 normal, Texture tex, bool additive, Color color, float size, float spin,
            float life, bool fadeFast = false, bool lit = false, float rotate = 0f, Color? coolTo = null)
        {
            while (Live.Count >= MaxMarks && Live.First != null)
            {
                var old = Live.First.Value;
                Live.RemoveFirst();
                if (old != null) Destroy(old.gameObject);
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "GroundMark";
            Destroy(go.GetComponent<Collider>());
            counter++;
            // Stagger heights a hair so overlapping marks never z-fight.
            go.transform.position = point + normal * (0.012f + 0.0006f * (counter % 24));
            go.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, spin);
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var m = go.AddComponent<GroundMark>();
            if (lit)
            {
                m.mat = new Material(VfxArt.WaterMat);
                m.mat.SetTexture("_BaseMap", tex);
            }
            else m.mat = VfxArt.Mark(tex, additive);
            m.mat.renderQueue += counter % 24;
            r.sharedMaterial = m.mat;
            m.color = color;
            m.cooled = coolTo;
            m.life = life;
            m.fadeFast = fadeFast;
            m.rotate = rotate;
            m.node = Live.AddLast(m);
            m.Apply(0f);
            return m;
        }

        private void Update()
        {
            t += Time.deltaTime;
            if (rotate != 0f) transform.Rotate(0f, 0f, rotate * Time.deltaTime, Space.Self);
            Apply(t);
            if (t >= life) Destroy(gameObject);
        }

        private void Apply(float time)
        {
            float fadeIn = Mathf.Clamp01(time / 0.12f);
            float u = time / life;
            float fadeOut = fadeFast ? Mathf.Pow(1f - Mathf.Clamp01(u), 1.5f) : Mathf.Clamp01((1f - u) / 0.35f);
            var c = cooled.HasValue ? Color.Lerp(color, cooled.Value, u) : color;
            c.a *= fadeIn * fadeOut;
            mat.SetColor("_BaseColor", c);
        }

        private void OnDestroy()
        {
            if (node != null && node.List != null) Live.Remove(node);
            if (mat != null) Destroy(mat);
        }
    }

    /// <summary>
    /// Stones thrown out by solid impacts. Simple ballistic bodies (no colliders, so they never
    /// block spells), bounce on the ground, rest, then sink.
    /// </summary>
    public class Rubble : MonoBehaviour
    {
        private const int MaxPieces = 60;
        private static readonly Queue<Rubble> Live = new Queue<Rubble>();

        private Vector3 velocity, spin;
        private float floorY, t, life, size;
        private bool resting;

        public static void Spray(Vector3 ground, Vector3 normal, int count, float radius)
        {
            for (int i = 0; i < count; i++)
            {
                while (Live.Count >= MaxPieces)
                {
                    var old = Live.Dequeue();
                    if (old != null) Destroy(old.gameObject);
                }
                float size = Random.Range(0.08f, 0.22f) * Mathf.Clamp(radius, 0.6f, 2f);
                var mesh = VfxArt.RockMesh(Random.Range(0, 4));
                var tr = VfxArt.MeshObject("Rubble", null, mesh, VfxArt.RockMat,
                    new Vector3(size, size * Random.Range(0.6f, 1f), size * Random.Range(0.7f, 1.2f)));
                Vector2 disc = Random.insideUnitCircle * radius * 0.4f;
                tr.position = ground + new Vector3(disc.x, size * 0.5f, disc.y);
                tr.rotation = Random.rotation;
                var r = tr.gameObject.AddComponent<Rubble>();
                Vector3 outward = new Vector3(disc.x, 0f, disc.y).normalized;
                r.velocity = (normal * Random.Range(3f, 6.5f) + outward * Random.Range(1.5f, 4f)) * Mathf.Sqrt(Mathf.Clamp(radius, 0.6f, 2f));
                r.spin = Random.insideUnitSphere * 720f;
                r.floorY = ground.y + size * 0.35f;
                r.life = Random.Range(8f, 12f);
                r.size = size;
                Live.Enqueue(r);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            if (!resting)
            {
                velocity += Physics.gravity * dt;
                transform.position += velocity * dt;
                transform.Rotate(spin * dt, Space.World);
                if (transform.position.y <= floorY && velocity.y < 0f)
                {
                    var p = transform.position; p.y = floorY; transform.position = p;
                    velocity = new Vector3(velocity.x * 0.45f, -velocity.y * 0.3f, velocity.z * 0.45f);
                    spin *= 0.5f;
                    if (velocity.magnitude < 0.6f) resting = true;
                }
            }
            if (t > life)
            {
                transform.position += Vector3.down * dt * size * 0.6f;
                if (t > life + 2f) Destroy(gameObject);
            }
        }
    }
}
