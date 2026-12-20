using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// In-game HUD for LHAN in Sprout Lands pixel UI style: cream 9-slice dialogue panels, pixel font
    /// (Resources/SproutUI), pixel chips, wood controls strip. Colours mean one thing each: mint = ready /
    /// tracked, butter = primary / coins, coral = HP / danger, sky = spells / info, peach = warning / not ready.
    /// Drawn in IMGUI with one integer pixel scale from the view height (SproutUI). Panels sit top-left
    /// (player) and top-right (inputs); they stack instead of overlapping on narrow windows. Title and
    /// end screens are separate greeting cards with the pack's big Play button.
    /// </summary>
    public class CrankKnightHUD : MonoBehaviour
    {
        public bool show = true;
        [SerializeField] private CrankKnightGame game;
        [SerializeField] private CrankFeedClient crank;
        [SerializeField] private HandTrackingHub hub;
        [SerializeField] private SpellCaster caster;
        [SerializeField] private UdpFaceTracker face;
        [SerializeField] private CrankFaceController faceController;

        // Layout constants (720p reference, scaled at draw time by SproutUI.S)
        private const float LeftW = 372f, RightW = 448f, Pad = 14f, Gap = 10f;

        private void Awake()
        {
            if (game == null) game = FindAnyObjectByType<CrankKnightGame>();
            if (crank == null) crank = FindAnyObjectByType<CrankFeedClient>();
            if (hub == null) hub = FindAnyObjectByType<HandTrackingHub>();
            if (caster == null) caster = FindAnyObjectByType<SpellCaster>();
            if (face == null) face = FindAnyObjectByType<UdpFaceTracker>();
            if (faceController == null) faceController = FindAnyObjectByType<CrankFaceController>();
        }

        private void OnDestroy() => SproutUI.Reset();

        // ---------- Helpers ----------

        private static float Badge(float x, float y, string text, Color fill, Color textColor)
        {
            Vector2 m = SproutUI.Measure(text, 1);
            float w = Mathf.Ceil(m.x) + SproutUI.S(16f);
            float h = SproutUI.S(28f);
            var r = new Rect(Mathf.Round(x), Mathf.Round(y), w, h);
            SproutUI.Chip(r, fill, false);
            SproutUI.Label(r, text, 1, TextAnchor.MiddleCenter, textColor);
            return w;
        }

        private void Divider(float x, float y, float w)
        {
            SproutUI.Fill(new Rect(Mathf.Round(x), Mathf.Round(y), w, SproutUI.S(2f)), new Color(0.23f, 0.16f, 0.16f, 0.25f));
        }

        private void DrawCard(Rect r, string title, string tag, Color tagFill, float pad, float headerH)
        {
            SproutUI.Panel(r, false);
            float S(float v) => SproutUI.S(v);
            SproutUI.Label(new Rect(r.x + pad, r.y + pad - S(2f), r.width - pad * 2f, headerH), title, 2, TextAnchor.MiddleLeft, SproutUI.Ink);
            if (!string.IsNullOrEmpty(tag))
            {
                Vector2 m = SproutUI.Measure(tag, 1);
                float tw = Mathf.Ceil(m.x) + S(18f);
                float th = S(28f);
                var tr = new Rect(r.x + r.width - pad - tw, r.y + pad + (headerH - th) * 0.5f, tw, th);
                SproutUI.Chip(tr, tagFill, false);
                SproutUI.Label(tr, tag, 1, TextAnchor.MiddleCenter, SproutUI.Ink);
            }
        }

        // ---------- Main ----------

        private void OnGUI()
        {
            if (!show || game == null) return;
            float w = Screen.width, h = Screen.height;
            float S(float v) => SproutUI.S(v);

            if (game.State == CrankGameState.Title)
            {
                DrawTitleScreen(w, h);
                return;
            }

            float margin = S(14f);
            float pad = S(Pad), gap = S(Gap);

            // ---------- Top-left: player card ----------
            float headerH = S(46f);
            float hpRowH = S(46f), chipH = S(82f), speedH = S(68f), roomH = S(30f), elemLabelH = S(24f), elemChipsH = S(56f), hintH = S(24f);
            float leftW = S(LeftW), rightW = S(RightW);
            float innerW = leftW - pad * 2f;
            float leftH = pad + headerH + hpRowH + gap + chipH + gap + speedH + gap + roomH + gap + elemLabelH + elemChipsH + gap + hintH + pad;

            var left = new Rect(margin, margin, leftW, leftH);
            string runTag = game.State == CrankGameState.Playing
                ? "F" + game.Floor + "/" + game.TotalFloors
                : (game.State == CrankGameState.Victory ? "WIN" : "OVER");
            Color tagColor = game.State == CrankGameState.Playing ? SproutUI.Butter : (game.State == CrankGameState.Victory ? SproutUI.Mint : SproutUI.Coral);
            DrawCard(left, "LHAN", runTag, tagColor, pad, headerH);

            float cx = left.x + pad;
            float cy = left.y + pad + headerH;
            var player = game.Player;

            // HP row.
            if (player != null)
            {
                float frac = Mathf.Clamp01(player.Health / Mathf.Max(1f, player.MaxHealth));
                float hpLabelW = S(34f), hpNumW = S(90f);
                SproutUI.Label(new Rect(cx, cy, hpLabelW, hpRowH), "HP", 1, TextAnchor.MiddleLeft, SproutUI.Ink);
                var barRect = new Rect(cx + hpLabelW, cy + S(10f), innerW - hpLabelW - hpNumW - S(8f), S(26f));
                SproutUI.Bar(barRect, frac, SproutUI.Coral);
                SproutUI.Label(new Rect(cx + innerW - hpNumW, cy - S(2f), hpNumW, hpRowH), Mathf.CeilToInt(player.Health).ToString(), 2, TextAnchor.MiddleRight, SproutUI.Ink);
            }
            cy += hpRowH + gap;

            // Stat chips: coins / kills / spells.
            DrawStatChips(new Rect(cx, cy, innerW, chipH), new[]
            {
                ("COINS", game.Coins.ToString(), SproutUI.Butter),
                ("KILLS", game.Kills.ToString(), SproutUI.Coral),
                ("SPELLS", game.SpellsCast.ToString(), SproutUI.Sky)
            });
            cy += chipH + gap;

            // Speed row.
            if (player != null)
            {
                SproutUI.Label(new Rect(cx, cy, S(120f), S(24f)), "SPEED", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
                string speedText = Mathf.Abs(player.Speed).ToString("0.0");
                float valueY = cy + S(20f);
                SproutUI.Label(new Rect(cx, valueY, S(160f), S(46f)), speedText, 2, TextAnchor.MiddleLeft, SproutUI.Ink);
                float speedTextW = SproutUI.Measure(speedText, 2).x;
                SproutUI.Label(new Rect(cx + speedTextW + S(8f), cy + S(40f), S(60f), S(24f)), "M/S", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
                if (player.Backpedaling)
                    Badge(cx + innerW - (SproutUI.Measure("BACK", 1).x + S(16f)), cy + S(18f), "BACK", SproutUI.Peach, SproutUI.Ink);
            }
            cy += speedH + gap;

            // Room row.
            var room = game.CurrentRoom;
            if (!string.IsNullOrEmpty(room.name))
            {
                SproutUI.Label(new Rect(cx, cy, innerW - S(120f), roomH), room.name.ToUpperInvariant(), 1, TextAnchor.MiddleLeft, SproutUI.Ink);
                string badgeText = room.enemiesLeft > 0 ? room.enemiesLeft + " LEFT" : "CLEAR";
                Color badgeColor = room.enemiesLeft > 0 ? SproutUI.Peach : SproutUI.Mint;
                float bw = SproutUI.Measure(badgeText, 1).x + S(18f);
                float pillY = cy + (roomH - S(28f)) * 0.5f;
                Badge(cx + innerW - bw, pillY, badgeText, badgeColor, SproutUI.Ink);
            }
            cy += roomH + gap;

            // Element row: name + clickable chips.
            ElementDef current = game.loadout != null ? game.loadout.Get(HandSide.Right) : null;
            string elemName = current != null ? current.displayName.ToUpperInvariant() : "-";
            SproutUI.Label(new Rect(cx, cy, innerW, elemLabelH), "ELEMENT  " + elemName, 1, TextAnchor.MiddleLeft, SproutUI.Muted);
            cy += elemLabelH;
            DrawElementChips(new Rect(cx, cy, innerW, elemChipsH), current);
            cy += elemChipsH + gap;

            SproutUI.Label(new Rect(cx, cy, innerW, hintH), "CLICK A CHIP OR PRESS 1-6", 1, TextAnchor.MiddleCenter, SproutUI.Muted);

            // ---------- Top-right: inputs card ----------
            float badgeH = S(28f), rpmH = S(58f), barH = S(24f), infoH = S(24f), sepH = S(2f), g = S(6f), dg = S(10f);
            float rightH = pad + headerH
                           + badgeH + g + rpmH + g + barH + g + infoH + dg + sepH + dg
                           + badgeH + g + infoH + dg + sepH + dg
                           + badgeH + g + infoH + pad;
            float rightX = w - margin - rightW;
            if (rightX < left.x + leftW + S(12f)) rightX = left.x; // narrow window: stack under the left card
            float rightY = rightX == left.x ? left.y + leftH + S(12f) : margin;
            var right = new Rect(rightX, rightY, rightW, rightH);
            bool crankOn = crank != null && crank.Connected;
            DrawCard(right, "INPUTS", "LIVE", SproutUI.Sky, pad, headerH);

            float rx = right.x + pad;
            float ry = right.y + pad + headerH;
            float rInner = rightW - pad * 2f;

            // Crank block.
            if (crankOn)
            {
                float bw = Badge(rx, ry, "CRANKLINK LIVE", SproutUI.Mint, SproutUI.Ink);
                SproutUI.Label(new Rect(rx + bw + S(8f), ry, rInner - bw - S(8f), badgeH), string.IsNullOrEmpty(crank.Device) ? "BOARD" : crank.Device.ToUpperInvariant(), 1, TextAnchor.MiddleLeft, SproutUI.Muted);
            }
            else
            {
                float bw = Badge(rx, ry, "CRANKLINK OFFLINE", SproutUI.Peach, SproutUI.Ink);
                SproutUI.Label(new Rect(rx + bw + S(8f), ry, rInner - bw - S(8f), badgeH), "OPEN CRANKLINK", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
            }
            ry += badgeH + g;

            float rpm = crankOn ? crank.Cadence : 0f;
            bool backwards = crankOn && crank.Rpm < 0f;
            string rpmText = rpm.ToString("0.0");
            SproutUI.Label(new Rect(rx, ry, S(180f), rpmH), rpmText, 2, TextAnchor.MiddleLeft, SproutUI.Ink);
            float rpmTextW = SproutUI.Measure(rpmText, 2).x;
            SproutUI.Label(new Rect(rx + rpmTextW + S(10f), ry + S(24f), S(60f), S(24f)), "RPM", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
            if (backwards)
            {
                float bw = SproutUI.Measure("BACKWARD", 1).x + S(18f);
                Badge(rx + rInner - bw, ry + S(14f), "BACKWARD", SproutUI.Peach, SproutUI.Ink);
            }
            ry += rpmH + g;

            SproutUI.Bar(new Rect(rx, ry + S(2f), rInner, barH), rpm / 120f, backwards ? SproutUI.Peach : SproutUI.Mint);
            ry += barH + g;

            SproutUI.Label(new Rect(rx, ry, rInner, infoH),
                crankOn ? "REVS " + crank.Revs + "  PHASE " + crank.Phase.ToString("0") + "°" : "PEDAL = MOVE  ·  A/D = TURN", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
            ry += infoH + dg;
            Divider(rx, ry, rInner);
            ry += sepH + dg;

            // Right hand block.
            bool handOn = hub != null && hub.Get(HandSide.Right).Tracked;
            if (handOn)
            {
                float bw = Badge(rx, ry, "RIGHT HAND TRACKED", SproutUI.Mint, SproutUI.Ink);
                var cands = game.Engine != null ? game.Engine.DebugCandidates : null;
                string seal = cands != null && cands.Count > 0 ? "SEAL " + cands[0].Label.ToUpperInvariant() + " " + cands[0].Score.ToString("0.00") : "SHOW A SEAL";
                SproutUI.Label(new Rect(rx + bw + S(8f), ry, rInner - bw - S(8f), badgeH), seal, 1, TextAnchor.MiddleLeft, SproutUI.Muted);
            }
            else
            {
                float bw = Badge(rx, ry, "NO RIGHT HAND", SproutUI.Butter, SproutUI.Ink);
                SproutUI.Label(new Rect(rx + bw + S(8f), ry, rInner - bw - S(8f), badgeH), "SHOW IT TO CAMERA", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
            }
            ry += badgeH + g;
            SproutUI.Label(new Rect(rx, ry, rInner, infoH), "SEAL 0.25 S THEN SWING · HOLD · CIRCLE", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
            ry += infoH + dg;
            Divider(rx, ry, rInner);
            ry += sepH + dg;

            // Face / look block.
            if (face != null && face.Tracked)
            {
                float bw = Badge(rx, ry, "LOOK TRACKED", SproutUI.Mint, SproutUI.Ink);
                SproutUI.Label(new Rect(rx + bw + S(8f), ry, rInner - bw - S(8f), badgeH),
                    "YAW " + face.Yaw.ToString("+0;-0;0") + "°  PITCH " + face.Pitch.ToString("+0;-0;0") + "°", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
                ry += badgeH + g;
                float lx = faceController != null ? faceController.LookX : 0f;
                float ly = faceController != null ? faceController.LookY : 0f;
                SproutUI.Label(new Rect(rx, ry, rInner, infoH),
                    "LOOK X " + lx.ToString("+0.00;-0.00;0.00") + "  Y " + ly.ToString("+0.00;-0.00;0.00") + "  EYES " + face.EyeOpen.ToString("0.00"), 1, TextAnchor.MiddleLeft, SproutUI.Muted);
                ry += infoH;
            }
            else
            {
                bool connected = face != null && face.Connected;
                float bw = Badge(rx, ry, connected ? "NO FACE IN VIEW" : "FACE OFFLINE", connected ? SproutUI.Butter : SproutUI.Peach, SproutUI.Ink);
                SproutUI.Label(new Rect(rx + bw + S(8f), ry, rInner - bw - S(8f), badgeH), "LOOK TO STEER", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
                ry += badgeH + g;
                SproutUI.Label(new Rect(rx, ry, rInner, infoH), "LOOK TURNS · UP/DN TILTS · BLINK DASHES", 1, TextAnchor.MiddleLeft, SproutUI.Muted);
                ry += infoH;
            }

            // ---------- Bottom: wood controls strip (3 short lines so it fits narrow windows) ----------
            string[] controlLines =
            {
                "PEDAL = MOVE · LOOK L/R = TURN + AIM · LOOK UP/DN = CAMERA",
                "A/D = TURN · BLINK = DASH · MOUTH = SHOUT · 1-6 = ELEMENT",
                "V = VIEW · HOLD SEAL + SWING = CAST · R = RESTART"
            };
            float lineH = S(24f), stripPad = S(10f);
            float maxLineW = 0f;
            foreach (string line in controlLines) maxLineW = Mathf.Max(maxLineW, SproutUI.Measure(line, 1).x);
            float stripW = Mathf.Min(w - margin * 2f, Mathf.Round(maxLineW + S(40f)));
            float stripH = lineH * controlLines.Length + stripPad * 2f;
            var strip = new Rect(Mathf.Round((w - stripW) * 0.5f), h - margin - stripH, stripW, stripH);
            SproutUI.WoodStrip(strip);
            for (int i = 0; i < controlLines.Length; i++)
                SproutUI.Label(new Rect(strip.x, strip.y + stripPad + i * lineH, strip.width, lineH), controlLines[i], 1, TextAnchor.MiddleCenter, SproutUI.Cream);

            if (game.State == CrankGameState.Playing)
            {
                // ---------- Spell name flash ----------
                if (caster != null && caster.LastSpell.HasValue)
                {
                    float age = Time.unscaledTime - caster.LastSpellTime;
                    if (age < 1.6f)
                    {
                        var spell = caster.LastSpell.Value;
                        Color glow = VfxKit.Ldr(spell.Glow);
                        glow.a = 1f;
                        Color c = Color.Lerp(glow, Color.white, 0.35f);
                        c.a = Mathf.Clamp01(1.6f - age);
                        string name = spell.DisplayName.ToUpperInvariant();
                        var shadow = new Color(0.16f, 0.10f, 0.12f, c.a);
                        float y = S(72f);
                        SproutUI.LabelShadow(new Rect(0f, y, w, S(70f)), name, 3, c, shadow, 3f);
                    }
                }

                // ---------- Event banner: wood-tinted dialog with a butter/event tint ----------
                if (!string.IsNullOrEmpty(game.BannerText) && Time.unscaledTime < game.BannerUntil)
                {
                    string text = game.BannerText.ToUpperInvariant();
                    float textW = SproutUI.Measure(text, 2).x;
                    float bwid = Mathf.Min(w - margin * 2f, Mathf.Round(textW + S(72f)));
                    float bh = S(74f);
                    var br = new Rect(Mathf.Round((w - bwid) * 0.5f), Mathf.Round(h * 0.20f), bwid, bh);
                    Color tint = Color.Lerp(game.BannerColor, SproutUI.Cream, 0.62f);
                    SproutUI.SmallPanel(br, tint);
                    SproutUI.Label(br, text, 2, TextAnchor.MiddleCenter, SproutUI.Ink);
                }
            }
            else
            {
                DrawEndScreen(w, h);
            }
        }

        private void DrawStatChips(Rect r, (string label, string value, Color fill)[] items)
        {
            float S(float v) => SproutUI.S(v);
            float gap = S(8f);
            int n = items.Length;
            float cw = Mathf.Floor((r.width - gap * (n - 1)) / n);
            for (int i = 0; i < n; i++)
            {
                var cr = new Rect(r.x + i * (cw + gap), r.y, cw, r.height);
                SproutUI.Chip(cr, items[i].fill, false);
                SproutUI.Label(new Rect(cr.x, cr.y + S(6f), cr.width, S(24f)), items[i].label, 1, TextAnchor.MiddleCenter, SproutUI.Muted);
                SproutUI.Label(new Rect(cr.x, cr.y + S(28f), cr.width, S(46f)), items[i].value, 2, TextAnchor.MiddleCenter, SproutUI.Ink);
            }
        }

        private void DrawElementChips(Rect r, ElementDef current)
        {
            var opts = game.loadout != null ? game.loadout.options : null;
            if (opts == null || opts.Count == 0) return;
            float S(float v) => SproutUI.S(v);
            int n = Mathf.Min(6, opts.Count);
            float cg = S(6f);
            float cw = Mathf.Floor((r.width - cg * (n - 1)) / n);
            for (int i = 0; i < n; i++)
            {
                ElementDef e = opts[i];
                bool sel = e == current;
                float lift = S(3f);
                var cr = new Rect(r.x + i * (cw + cg), sel ? r.y : r.y + lift, cw, sel ? r.height : r.height - lift);
                Color glow = VfxKit.Ldr(e != null ? e.glow : Color.white);
                glow.a = 1f;
                SproutUI.Chip(cr, glow, sel);
                SproutUI.Label(cr, (i + 1).ToString(), 1, TextAnchor.MiddleCenter, SproutUI.Ink);
                if (GUI.Button(cr, GUIContent.none, GUIStyle.none) && game.loadout != null && e != null)
                    game.loadout.Set(HandSide.Right, e);
            }
        }

        // ---------- Title screen ----------

        private void DrawTitleScreen(float w, float h)
        {
            float S(float v) => SproutUI.S(v);
            SproutUI.Fill(new Rect(0f, 0f, w, h), SproutUI.Dim);
            float margin = S(16f);
            float pad = S(24f);
            float cardW = Mathf.Min(w - margin * 2f, S(760f));
            float titleH = S(94f), subH = S(30f), tagH = S(24f), playH = S(81f), hintH = S(24f), creditH = S(24f);
            float cardH = pad + titleH + S(4f) + subH + S(10f) + tagH + S(22f) + playH + S(12f) + hintH + S(12f) + creditH + pad;
            var card = new Rect(Mathf.Round((w - cardW) * 0.5f), Mathf.Round((h - cardH) * 0.5f), cardW, cardH);
            SproutUI.Panel(card, true);

            float x = card.x + pad, cw = card.width - pad * 2f;
            float y = card.y + pad;
            SproutUI.LabelShadow(new Rect(x, y, cw, titleH), "LHAN", 4, SproutUI.Ink, new Color(0.85f, 0.72f, 0.55f, 1f), 4f);
            y += titleH + S(4f);
            SproutUI.Label(new Rect(x, y, cw, subH), "A ROGUELIKE DUNGEON RUN", 1, TextAnchor.MiddleCenter, SproutUI.Muted);
            y += subH + S(10f);
            SproutUI.Label(new Rect(x, y, cw, tagH), "SEAL × ELEMENT × MOTION — DESCEND 3 FLOORS", 1, TextAnchor.MiddleCenter, SproutUI.Ink);
            y += tagH + S(22f);

            float btnW = S(270f), btnH = S(81f);
            var play = new Rect(Mathf.Round((w - btnW) * 0.5f), Mathf.Round(y), btnW, btnH);
            if (SproutUI.PlayButton(play)) game.StartRun();
            y += btnH + S(12f);
            SproutUI.Label(new Rect(x, y, cw, hintH), "PRESS ENTER OR CLICK PLAY", 1, TextAnchor.MiddleCenter, SproutUI.Muted);
            y += hintH + S(12f);
            SproutUI.Label(new Rect(x, y, cw, creditH), "UI: SPROUT LANDS UI PACK BY CUP NOOBLE (NON-COMMERCIAL)", 1, TextAnchor.MiddleCenter, SproutUI.Muted);
        }

        // ---------- End screen ----------

        private void DrawEndScreen(float w, float h)
        {
            float S(float v) => SproutUI.S(v);
            SproutUI.Fill(new Rect(0f, 0f, w, h), SproutUI.Dim);
            bool win = game.State == CrankGameState.Victory;
            float margin = S(16f);
            float pad = S(22f);
            float titleH = S(70f), subH = S(24f), chipsH = S(82f), playH = S(81f), hintH = S(24f);
            float cardW = Mathf.Min(w - margin * 2f, S(720f));
            float cardH = pad + titleH + S(6f) + subH + S(16f) + chipsH + S(18f) + playH + S(10f) + hintH + pad;
            var card = new Rect(Mathf.Round((w - cardW) * 0.5f), Mathf.Round((h - cardH) * 0.5f), cardW, cardH);
            SproutUI.Panel(card, true);

            float x = card.x + pad, cw = card.width - pad * 2f;
            float y = card.y + pad;
            string title = win ? "VICTORY" : "YOU FELL";
            Color titleColor = win ? SproutUI.ButterText : SproutUI.CoralText;
            SproutUI.Label(new Rect(x, y, cw, titleH), title, 3, TextAnchor.MiddleCenter, titleColor);
            y += titleH + S(6f);
            SproutUI.Label(new Rect(x, y, cw, subH),
                win ? "ALL " + game.TotalFloors + " FLOORS CLEARED." : "THE DUNGEON CLAIMS ANOTHER KNIGHT. FLOOR " + game.Floor + ".",
                1, TextAnchor.MiddleCenter, SproutUI.Ink);
            y += subH + S(16f);

            DrawStatChips(new Rect(x, y, cw, chipsH), new[]
            {
                ("TIME", game.Elapsed.ToString("0") + "S", SproutUI.Sky),
                ("KILLS", game.Kills.ToString(), SproutUI.Coral),
                ("COINS", game.Coins.ToString(), SproutUI.Butter),
                ("SPELLS", game.SpellsCast.ToString(), SproutUI.Mint)
            });
            y += chipsH + S(18f);

            float btnW = S(270f), btnH = S(81f);
            var btn = new Rect(Mathf.Round((w - btnW) * 0.5f), Mathf.Round(y), btnW, btnH);
            // Blank big play cell with the label; reuses the pack button states.
            if (SproutUI.PlayButton(btn, "PLAY AGAIN", true)) game.RestartRun();
            y += btnH + S(10f);
            SproutUI.Label(new Rect(x, y, cw, hintH), "OR PRESS  R", 1, TextAnchor.MiddleCenter, SproutUI.Muted);
        }
    }
}
