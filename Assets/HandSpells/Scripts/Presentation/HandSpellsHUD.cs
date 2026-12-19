using System.Text;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Debug overlay: per-hand tracking/seal/charge, live motion candidates, last gesture and spell.</summary>
    public class HandSpellsHUD : MonoBehaviour
    {
        [SerializeField] private GestureEngine engine;
        [SerializeField] private SpellCaster caster;
        public bool show = true;

        private readonly StringBuilder sb = new StringBuilder();
        private GUIStyle box, banner;

        private void Awake()
        {
            if (engine == null) engine = FindAnyObjectByType<GestureEngine>();
            if (caster == null) caster = FindAnyObjectByType<SpellCaster>();
        }

        private void OnGUI()
        {
            if (!show || engine == null) return;
            if (box == null)
            {
                box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, richText = true, fontSize = 13, wordWrap = true };
                banner = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, richText = true, fontSize = 30, fontStyle = FontStyle.Bold };
            }

            sb.Clear();
            sb.AppendLine("<b>HAND SPELLS — test</b>");
            bool rightOnly = engine.Hub != null && engine.Hub.RightHandOnly;
            if (!rightOnly) Hand(HandSide.Left);
            Hand(HandSide.Right);

            if (!rightOnly)
            {
                var rel = engine.CurrentRelation;
                sb.AppendLine($"Two-hand: dist {engine.Both.Distance:0.00} m, facing {engine.Both.PalmsFacing:0.00}" +
                              (rel != null ? $", <b>{rel.displayName}</b>" : ""));
                Moveset(HandSide.Left);
            }
            Moveset(HandSide.Right);

            sb.AppendLine("\n<b>Candidates</b>");
            if (engine.DebugCandidates.Count == 0) sb.AppendLine("  (charge a seal first)");
            foreach (var c in engine.DebugCandidates)
                sb.AppendLine($"  {c.Label,-22} {Bar(c.Score, 10)} {c.Score:0.00}");

            if (engine.LastEvent.HasValue) sb.AppendLine($"\n<b>Last gesture</b>\n  {engine.LastEvent.Value}");
            if (caster != null && !string.IsNullOrEmpty(caster.LastMessage)) sb.AppendLine($"<b>Last spell</b>\n  {caster.LastMessage}");

            GUI.Box(new Rect(10, 10, 430, 420), sb.ToString(), box);

            // Center banner with the spell name, fades out.
            if (caster != null && caster.LastSpell.HasValue)
            {
                float age = Time.unscaledTime - caster.LastSpellTime;
                if (age < 1.6f)
                {
                    var spell = caster.LastSpell.Value;
                    Color c = VfxKit.Ldr(spell.Glow);
                    c.a = Mathf.Clamp01(1.6f - age);
                    var prev = GUI.color;
                    GUI.color = c;
                    float scale = 1f + 0.25f * Mathf.Exp(-age * 10f);
                    var m = GUI.matrix;
                    var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.2f);
                    GUIUtility.ScaleAroundPivot(Vector2.one * scale, center);
                    GUI.Label(new Rect(center.x - 300, center.y - 30, 600, 60), spell.DisplayName.ToUpperInvariant(), banner);
                    GUI.matrix = m;
                    GUI.color = prev;
                }
            }
        }

        private void Hand(HandSide side)
        {
            var ch = engine.Get(side);
            var f = ch.Features;
            string tracked = !f.Tracked ? "<color=#f66>LOST</color>"
                : f.Sample.Predicted ? $"<color=#fc6>{f.Sample.SourceName} PRED</color>"
                : $"<color=#8f8>{f.Sample.SourceName}</color>";
            string best = ch.BestPose != null ? $"{ch.BestPose.displayName} {ch.BestScore:0.00}" : "-";
            var loadout = caster != null ? caster.Loadout : null;
            var el = loadout != null ? loadout.Get(side) : null;
            string elName = el != null ? $"<color=#{ColorUtility.ToHtmlStringRGB(VfxKit.Ldr(el.glow))}>{el.displayName}</color>" : "-";
            string state = ch.State.ToString();
            if (ch.Pose != null && ch.State != HandGestureState.Idle) state += $" [{ch.Pose.displayName}]";
            sb.AppendLine($"<b>{side}</b> [{elName}] {tracked}  best: {best}");
            sb.AppendLine($"   {state} {Bar(ch.ChargeProgress, 10)}  speed {f.Speed:0.0} m/s");
        }

        /// <summary>Hints for what the armed seal can do next.</summary>
        private void Moveset(HandSide side)
        {
            var ch = engine.Get(side);
            if (ch.Pose == null || !ch.IsArming) return;
            sb.Append($"  {side} {ch.Pose.displayName}: ");
            for (int i = 0; i < ch.Pose.abilities.Count; i++)
            {
                var a = ch.Pose.abilities[i];
                if (a == null) continue;
                if (i > 0) sb.Append(" · ");
                sb.Append($"{a.hint}→{a.displayName}");
            }
            sb.AppendLine();
        }

        private static string Bar(float v, int n)
        {
            int k = Mathf.Clamp(Mathf.RoundToInt(v * n), 0, n);
            return "[" + new string('|', k) + new string('.', n - k) + "]";
        }
    }
}
