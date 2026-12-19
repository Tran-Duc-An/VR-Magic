using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Turns a recognized ability + the hands' elements into a concrete spell:
    ///   one hand            → technique × that hand's element
    ///   two hands, same     → amplified (tier 2)
    ///   two hands, different→ fusion element (FusionTable), else primary + accent
    /// </summary>
    [CreateAssetMenu(menuName = "Hand Spells/Spell Book", fileName = "SpellBook")]
    public class SpellBook : ScriptableObject
    {
        [Tooltip("Two-hand moves. One-hand moves live on each seal (HandPoseDef.abilities).")]
        public List<AbilityDef> twoHandAbilities = new List<AbilityDef>();
        public FusionTable fusions;
        public List<ReactionDef> reactions = new List<ReactionDef>();
        public float twoHandPower = 1.6f;
        public float twoHandScale = 1.4f;

        public bool TryResolve(in GestureEvent e, ElementDef primaryElement, ElementDef secondaryElement, out SpellSpec spec)
        {
            spec = default;
            if (e.Ability == null || e.Ability.technique == null || primaryElement == null) return false;

            bool two = e.HandCount == 2;
            ElementDef element = primaryElement;
            ElementDef accent = null;
            int tier = 1;
            if (two && secondaryElement != null)
            {
                if (secondaryElement == primaryElement) tier = 2;
                else
                {
                    var fused = fusions != null ? fusions.Resolve(primaryElement, secondaryElement) : null;
                    if (fused != null) element = fused;
                    else accent = secondaryElement;
                }
            }

            var tech = e.Ability.technique;
            spec = new SpellSpec
            {
                Technique = tech,
                Ability = e.Ability,
                Element = element,
                Accent = accent,
                Tier = tier,
                Traits = ElementTraits.From(element, tier),
                Power = e.Strength * (two ? twoHandPower : 1f) * (tier == 2 ? 1.2f : 1f),
                Scale = two ? twoHandScale : 1f,
                HandCount = e.HandCount,
                PrimarySide = e.PrimarySide,
                Origin = e.OriginWorld,
                Direction = e.DirectionWorld,
                Gesture = e,
            };

            string el = accent != null ? $"{element.displayName}+{accent.displayName}" : element.displayName;
            spec.DisplayName = $"{el} {tech.displayName}{(tier == 2 ? " II" : "")}";
            return true;
        }
    }

    /// <summary>Everything an effect needs to play one spell.</summary>
    public struct SpellSpec
    {
        public string DisplayName;
        public TechniqueDef Technique;
        public AbilityDef Ability;
        public ElementDef Element;  // resolved: hand element, or the fusion result
        public ElementDef Accent;   // only when two different elements have no fusion entry
        public int Tier;            // 2 = both hands share the element
        public ElementTraits Traits;
        public float Power;         // ~0.5 .. 5
        public float Scale;
        public int HandCount;
        public HandSide PrimarySide;
        public Vector3 Origin;
        public Vector3 Direction;
        /// <summary>What the player is aiming at (aim-assisted gaze). Set by the caster.</summary>
        public Vector3 AimPoint;
        public GestureEvent Gesture;

        public Color Glow => Accent != null ? Color.Lerp(Element.glow, Accent.glow, 0.35f) : Element.glow;
        public Color AccentGlow => Accent != null ? Accent.glow : Element.accent;
    }
}
