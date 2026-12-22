using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// LHAN HUD + run-end screens drawn in IMGUI, styled with the Sprout Lands pixel palette and
    /// the modded Big Sur skill (compact controls, sentence case, one accent, status colours, no
    /// emoji). One scale factor from Screen.height keeps it crisp on any window size.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class LHANUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CrankKnightPlayer player;
        [SerializeField] private LHANGameManager game;
        [SerializeField] private SpellCaster caster;
        [SerializeField] private TrackingInputHub tracking;
        [SerializeField] private AudioManager audioMgr;

        private const int FontMul = 1;
        private bool showPause;
        private BuffDef[] buffPicks;
        private int selectedBuffIndex = 0;

        private void OnEnable()
        {
            if (game != null)
            {
                game.ShowBuffSelect += OnBuffSelect;
                game.ShowBannerEvent += OnBanner;
            }
        }

        private void OnDisable()
        {
            if (game != null)
            {
                game.ShowBuffSelect -= OnBuffSelect;
                game.ShowBannerEvent -= OnBanner;
            }
        }

        private void OnBuffSelect(BuffDef[] picks)
        {
            buffPicks = picks;
            selectedBuffIndex = 0;
            audioMgr?.PlayBuffPick();
        }

        private string bannerText;
        private Color bannerColor;
        private float bannerUntil;
        private void OnBanner(string text, Color color, float seconds)
        {
            bannerText = text;
            bannerColor = color;
            bannerUntil = Time.unscaledTime + seconds;
        }

        private void OnGUI()
        {
            if (player == null || game == null) return;
            float s = SproutUI.Scale;
            DrawBanner(s);
            switch (game.State)
            {
                case RunState.Hub: DrawHub(s); break;
                case RunState.Playing: DrawHud(s); break;
                case RunState.BuffSelect: DrawHud(s); DrawBuffSelect(s); break;
                case RunState.Victory: DrawHud(s); DrawRunEnd(s, "VICTORY", game.VictoryQuip(), true); break;
                case RunState.Defeat: DrawHud(s); DrawRunEnd(s, "DEFEAT", game.DeathQuip(), false); break;
            }
            if (showPause && game.State == RunState.Playing) DrawPause(s);
        }

        #region Shared drawing

        private void DrawBanner(float s)
        {
            if (string.IsNullOrEmpty(bannerText)) return;
            if (Time.unscaledTime > bannerUntil) { bannerText = ""; return; }
            float w = 520f * s, h = 34f * s;
            var r = new Rect((Screen.width - w) * 0.5f, 14f * s, w, h);
            SproutUI.Panel(r, false);
            SproutUI.Label(r, bannerText, FontMul, TextAnchor.MiddleCenter, bannerColor, false);
        }

        #endregion

        #region HUD

        private void DrawHud(float s)
        {
            float y = 12f * s;
            float x = 12f * s;
            float colW = 200f * s;
            float rowH = 20f * s;

            DrawStatRow(s, x, y, colW, rowH, "HEALTH", player.Health / player.MaxHealth, SproutUI.Coral, player.Health, player.MaxHealth);
            y += rowH + 6f * s;
            float cad = tracking != null ? tracking.CrankCadence : 0f;
            DrawStatRow(s, x, y, colW, rowH, "CRANK", Mathf.Clamp01(cad / 90f), new Color(0x0A / 255f, 0x84 / 255f, 0xFF / 255f), cad, 90f);
            y += rowH + 8f * s;

            DrawCadence(s, Screen.width - 260f * s, 12f * s, 220f * s);
            DrawLabelRow(s, Screen.width - 200f * s - 10f * s, 12f * s, 200f * s, rowH, "COINS", game.Coins.ToString(), SproutUI.Butter);

            DrawMinimap(s, 12f * s, Screen.height - 160f * s - 12f * s, 150f * s);
        }

        private void DrawStatRow(float s, float x, float y, float w, float h, string label, float frac, Color fill, float value, float max)
        {
            var bar = new Rect(x + 80f * s, y, w - 80f * s - 10f * s, h);
            SproutUI.Label(new Rect(x, y, 75f * s, h), label, FontMul, TextAnchor.MiddleLeft, SproutUI.Muted);
            SproutUI.Bar(bar, frac, fill);
            SproutUI.Label(new Rect(bar.xMax + 4f * s, y, 45f * s, h), Mathf.RoundToInt(value) + "/" + Mathf.RoundToInt(max), FontMul, TextAnchor.MiddleLeft, SproutUI.Ink);
        }

        private void DrawLabelRow(float s, float x, float y, float w, float h, string label, string value, Color color)
        {
            SproutUI.Label(new Rect(x, y, 75f * s, h), label, FontMul, TextAnchor.MiddleLeft, SproutUI.Muted);
            SproutUI.Label(new Rect(x + 80f * s, y, w - 80f * s, h), value, FontMul, TextAnchor.MiddleLeft, color);
        }

        private void DrawCadence(float s, float x, float y, float w)
        {
            float cad = tracking != null ? tracking.CrankCadence : 0f;
            float h = 50f * s;
            var r = new Rect(x, y, w, h);
            SproutUI.Panel(r, false);
            SproutUI.Label(new Rect(x + 8f * s, y + 4f * s, w - 16f * s, 16f * s), "CRANK CADENCE", FontMul, TextAnchor.MiddleLeft, SproutUI.Muted);
            float frac = Mathf.Clamp01(cad / 100f);
            var bar = new Rect(x + 8f * s, y + 20f * s, w - 16f * s, 10f * s);
            SproutUI.Bar(bar, frac, new Color(0x0A / 255f, 0x84 / 255f, 0xFF / 255f));
            SproutUI.Label(new Rect(x + 8f * s, y + 32f * s, w - 16f * s, 14f * s), Mathf.RoundToInt(cad) + " rpm", FontMul, TextAnchor.MiddleLeft, SproutUI.Ink);
        }

        #endregion

        #region Minimap

        private void DrawMinimap(float s, float x, float y, float size)
        {
            var r = new Rect(x, y, size, size);
            SproutUI.Panel(r, false);
            SproutUI.Label(new Rect(x + 6f * s, y + 4f * s, size - 12f * s, 14f * s), "FLOOR", FontMul, TextAnchor.MiddleLeft, SproutUI.Muted);
            float scale = size / (DungeonGraphGenerator.RoomSize * 3f);
            var builder = FindObjectOfType<DungeonBuilder>();
            if (builder != null)
            {
                foreach (var rc in builder.Rooms)
                {
                    if (rc == null || rc.Node == null) continue;
                    var n = rc.Node;
                    Color c;
                    switch (n.type)
                    {
                        case RoomType.Spawn: c = SproutUI.Mint; break;
                        case RoomType.Boss: c = SproutUI.Coral; break;
                        case RoomType.Chest:
                        case RoomType.Shop: c = SproutUI.Butter; break;
                        case RoomType.Special: c = SproutUI.Sky; break;
                        case RoomType.Combat:
                        case RoomType.Champion: c = SproutUI.Ink; break;
                        default: c = SproutUI.Muted; break;
                    }
                    if (!n.connected) c *= 0.4f;
                    float px = x + size * 0.5f + n.cell.x * DungeonGraphGenerator.RoomSize * scale;
                    float py = y + size * 0.5f - n.cell.y * DungeonGraphGenerator.RoomSize * scale;
                    float sz = 7f * s;
                    SproutUI.Fill(new Rect(px - sz * 0.5f, py - sz * 0.5f, sz, sz), c);
                }
                if (player != null)
                {
                    float px = x + size * 0.5f + player.transform.position.x * scale;
                    float py = y + size * 0.5f - player.transform.position.z * scale;
                    SproutUI.Fill(new Rect(px - 4f * s, py - 4f * s, 8f * s, 8f * s), SproutUI.Coral);
                }
            }
        }

        #endregion

        #region Hub

        private void DrawHub(float s)
        {
            float w = 420f * s, h = 300f * s;
            var panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            SproutUI.Panel(panel, false);
            SproutUI.Label(new Rect(panel.x + 20f * s, panel.y + 18f * s, w - 40f * s, 30f * s), "CRANK KNIGHT", 3, TextAnchor.MiddleCenter, SproutUIAccent.AccentBlue());
            SproutUI.Label(new Rect(panel.x + 20f * s, panel.y + 52f * s, w - 40f * s, 20f * s), game.HubQuip(), FontMul, TextAnchor.MiddleCenter, SproutUI.Muted);
            float by = panel.y + 110f * s;
            if (SproutUI.PlayButton(new Rect(panel.x + 20f * s, by, w - 40f * s, 44f * s), "START RUN", true))
            {
                game.StartRun();
                audioMgr?.PlayMusic("Combat");
            }
            if (SproutUI.Button(new Rect(panel.x + 20f * s, by + 56f * s, (w - 40f * s - 8f * s) * 0.5f, 30f * s), "Quit", false))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        #endregion

        #region Buff select

        private void DrawBuffSelect(float s)
        {
            float w = 560f * s, h = 260f * s;
            var panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f - 40f * s, w, h);
            SproutUI.Panel(panel, true);
            SproutUI.Label(new Rect(panel.x + 20f * s, panel.y + 14f * s, w - 40f * s, 26f * s), "PICK A BOON", 3, TextAnchor.MiddleCenter, SproutUIAccent.AccentBlue());

            if (buffPicks == null || buffPicks.Length == 0) return;
            float cw = (w - 60f * s) / buffPicks.Length;
            for (int i = 0; i < buffPicks.Length; i++)
            {
                var b = buffPicks[i];
                bool selected = i == selectedBuffIndex;
                float bx = panel.x + 30f * s + i * cw;
                var br = new Rect(bx, panel.y + 60f * s, cw - 10f * s, 150f * s);
                SproutUI.Chip(br, selected ? SproutUIAccent.AccentBlue() : SproutUI.Wood, selected);
                SproutUI.Label(new Rect(br.x + 6f * s, br.y + 8f * s, br.width - 12f * s, 22f * s), b.displayName, 2, TextAnchor.MiddleLeft, SproutUI.Ink);
                SproutUI.Label(new Rect(br.x + 6f * s, br.y + 30f * s, br.width - 12f * s, 70f * s), b.flavor, FontMul, TextAnchor.MiddleLeft, SproutUI.Muted);
                if (br.Contains(Event.current.mousePosition) && Event.current.type == EventType.MouseDown && Event.current.button == 0)
                {
                    SelectBuff(i);
                }
            }
            SproutUI.Label(new Rect(panel.x + 20f * s, panel.y + 220f * s, w - 40f * s, 20f * s), "Click a boon to take it and descend.", FontMul, TextAnchor.MiddleCenter, SproutUI.Muted);
        }

        private void SelectBuff(int i)
        {
            if (buffPicks == null || i < 0 || i >= buffPicks.Length) return;
            selectedBuffIndex = i;
            game.ApplyBuff(buffPicks[i]);
        }

        #endregion

        #region Pause / Run end

        private void DrawPause(float s)
        {
            float w = 340f * s, h = 180f * s;
            var panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            SproutUI.Panel(panel, false);
            SproutUI.Label(new Rect(panel.x + 20f * s, panel.y + 18f * s, w - 40f * s, 26f * s), "PAUSED", 3, TextAnchor.MiddleCenter, SproutUIAccent.AccentBlue());
            float by = panel.y + 70f * s;
            if (SproutUI.Button(new Rect(panel.x + 20f * s, by, w - 40f * s, 36f * s), "Resume", false)) showPause = false;
            if (SproutUI.Button(new Rect(panel.x + 20f * s, by + 44f * s, w - 40f * s, 36f * s), "Restart Run", false))
            {
                showPause = false;
                game.RestartRun();
            }
            if (Input.GetKeyDown(KeyCode.Escape)) showPause = false;
        }

        private void DrawRunEnd(float s, string title, string quip, bool victory)
        {
            float w = 460f * s, h = 280f * s;
            var panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            Color titleColor = victory ? SproutUI.Mint : SproutUI.Coral;
            SproutUI.Panel(panel, false);
            SproutUI.Label(new Rect(panel.x + 20f * s, panel.y + 18f * s, w - 40f * s, 34f * s), title, 3, TextAnchor.MiddleCenter, titleColor);
            SproutUI.Label(new Rect(panel.x + 20f * s, panel.y + 56f * s, w - 40f * s, 22f * s), quip, FontMul, TextAnchor.MiddleCenter, SproutUI.Muted);
            SproutUI.Label(new Rect(panel.x + 20f * s, panel.y + 84f * s, w - 40f * s, 20f * s), "Kills " + game.Kills + "  Coins " + game.Coins + "  Floor " + game.Floor + "/" + game.TotalFloors, FontMul, TextAnchor.MiddleCenter, SproutUI.Ink);
            float by = panel.y + 130f * s;
            if (SproutUI.PlayButton(new Rect(panel.x + 20f * s, by, w - 40f * s, 44f * s), victory ? "RUN AGAIN" : "RESTART", true))
            {
                game.RestartRun();
            }
        }

        #endregion

        private void Update()
        {
            if (game != null && game.State == RunState.Playing && Input.GetKeyDown(KeyCode.Escape)) showPause = !showPause;
        }
    }

    /// <summary>Small accent color so the UI doesn't hard-code a brand blue.</summary>
    public static class SproutUIAccent
    {
        public static Color AccentBlue() => new Color(0f, 0x7A / 255f, 0xFF / 255f);
    }
}
