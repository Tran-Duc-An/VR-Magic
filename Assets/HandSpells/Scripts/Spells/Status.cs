using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Active statuses on one target.</summary>
    public class StatusSet
    {
        public struct Entry
        {
            public float Until;
            public float Magnitude;
            public ElementDef Source;
        }

        private readonly Dictionary<StatusKind, Entry> active = new Dictionary<StatusKind, Entry>();
        private readonly List<StatusKind> scratch = new List<StatusKind>();

        public bool Has(StatusKind k) => active.TryGetValue(k, out var e) && e.Until > Time.time;
        public IEnumerable<KeyValuePair<StatusKind, Entry>> All => active;
        public int Count => active.Count;

        public void Add(StatusKind k, float duration, float magnitude, ElementDef source)
        {
            float until = Time.time + duration;
            if (active.TryGetValue(k, out var e))
            {
                e.Until = Mathf.Max(e.Until, until);
                e.Magnitude = Mathf.Max(e.Magnitude, magnitude);
                e.Source = source;
                active[k] = e;
            }
            else active[k] = new Entry { Until = until, Magnitude = magnitude, Source = source };
        }

        public void Remove(StatusKind k) => active.Remove(k);
        public void Clear() { active.Clear(); reactionReady.Clear(); }

        private readonly Dictionary<ReactionDef, float> reactionReady = new Dictionary<ReactionDef, float>();

        /// <summary>True if <paramref name="r"/> is off cooldown on this target; if so, starts its cooldown.</summary>
        public bool TryUseReaction(ReactionDef r)
        {
            if (reactionReady.TryGetValue(r, out float t) && Time.time < t) return false;
            reactionReady[r] = Time.time + r.cooldown;
            return true;
        }

        /// <summary>Drops expired statuses.</summary>
        public void Prune()
        {
            scratch.Clear();
            foreach (var kv in active) if (kv.Value.Until <= Time.time) scratch.Add(kv.Key);
            foreach (var k in scratch) active.Remove(k);
        }

        public static Color ColorOf(StatusKind k)
        {
            switch (k)
            {
                case StatusKind.Burn: return new Color(1f, 0.45f, 0.1f);
                case StatusKind.Wet: return new Color(0.2f, 0.5f, 1f);
                case StatusKind.Shock: return new Color(0.7f, 0.6f, 1f);
                case StatusKind.Stun: return new Color(1f, 0.9f, 0.3f);
                case StatusKind.Slow: return new Color(0.5f, 0.6f, 0.8f);
                case StatusKind.Blind: return new Color(1f, 1f, 0.9f);
                case StatusKind.Freeze: return new Color(0.6f, 0.95f, 1f);
                case StatusKind.Root: return new Color(0.55f, 0.4f, 0.25f);
                case StatusKind.Gust: return new Color(0.6f, 1f, 0.8f);
                default: return Color.white;
            }
        }
    }

    /// <summary>
    /// Shared hit pipeline: damage + push + element/technique statuses + reactions.
    /// Used by spell effects and by lasting ground zones, so every source behaves the same.
    /// </summary>
    public static class SpellHits
    {
        /// <summary>Reactions are data (ReactionDef); the caster registers the book's list here.</summary>
        public static readonly List<ReactionDef> Reactions = new List<ReactionDef>();

        /// <summary>A reaction fired (name, position). Hook haptics / UI / analytics here.</summary>
        public static event System.Action<ReactionDef, Vector3> Reacted;

        private static readonly Collider[] Overlap = new Collider[64];
        private static int depth;

        public static void Apply(IDamageable d, float amount, Vector3 push, ElementDef element, in ElementTraits traits,
            StatusApply[] extra = null)
        {
            if (d == null) return;
            d.TakeHit(new SpellHit { Amount = amount, Point = d.Center, Push = push, Element = element });
            if (traits.Statuses != null)
                foreach (var s in traits.Statuses) AddStatus(d, s, traits.StatusDurationMul, element);
            if (extra != null)
                foreach (var s in extra) AddStatus(d, s, 1f, element);
        }

        public static void AddStatus(IDamageable d, StatusApply s, float durationMul, ElementDef source)
        {
            if (d.Statuses == null) return;
            TryReact(d, s.kind, source);
            d.Statuses.Add(s.kind, s.duration * durationMul, s.magnitude, source);
        }

        private static void TryReact(IDamageable target, StatusKind incoming, ElementDef source)
        {
            if (depth > 1) return; // reactions may spread statuses, but never cascade forever
            foreach (var r in Reactions)
            {
                if (r == null || r.incoming != incoming || !target.Statuses.Has(r.present)) continue;
                if (!target.Statuses.TryUseReaction(r)) continue;

                depth++;
                if (r.consumePresent) target.Statuses.Remove(r.present);
                Vector3 c = target.Center;
                Reacted?.Invoke(r, c);
                Color col = VfxKit.Ldr(r.color);
                if (VfxArt.ShowDamageNumbers) FloatingText.Spawn(c + Vector3.up * 0.9f, r.displayName, col, 1.4f);
                if (source != null && VfxArt.Volt(ElementEnv.Of(source))) LightningLights.Pulse(c, 5f, 5f + r.areaRadius);
                else FlashLight.Spawn(c, r.color, 5f, 5f + r.areaRadius, 0.3f);
                FadingQuad.Spawn(c, Vector3.up, VfxKit.RingMat, col, 0.3f, Mathf.Max(1.5f, r.areaRadius * 2f), 0.4f);
                VfxKit.Burst(c, Quaternion.identity, new BurstSpec
                {
                    Count = 45, ColorA = Color.white, ColorB = col, Speed = new Vector2(2f, 7f),
                    Size = new Vector2(0.03f, 0.08f), Life = new Vector2(0.2f, 0.6f), Radius = 0.3f,
                    Stretched = true, Drag = 2f, Material = VfxKit.Hot
                });
                ProceduralAudio.Play(SfxKind.Zap, c, 0.8f, 0.8f);

                var none = default(ElementTraits);
                none.Statuses = System.Array.Empty<StatusApply>();
                Apply(target, r.bonusDamage, Vector3.up * 2f, source, none);

                if (r.areaRadius > 0f)
                {
                    int n = Physics.OverlapSphereNonAlloc(c, r.areaRadius, Overlap, ~0, QueryTriggerInteraction.Ignore);
                    var seen = new HashSet<IDamageable> { target };
                    for (int i = 0; i < n; i++)
                    {
                        var o = Overlap[i].GetComponentInParent<IDamageable>();
                        if (o == null || !seen.Add(o)) continue;
                        Apply(o, r.bonusDamage * 0.6f, (o.Center - c).normalized * 3f, source, none);
                        if (r.applyStatus) AddStatus(o, r.status, 1f, source);
                        LightningArc.Spawn(c, o.Center, col, 0.2f);
                    }
                }
                if (r.applyStatus) target.Statuses.Add(r.status.kind, r.status.duration, r.status.magnitude, source);
                depth--;
            }
        }
    }
}
