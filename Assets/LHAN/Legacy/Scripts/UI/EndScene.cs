using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// End scene: victory or defeat summary with run stats and Play Again / Quit.
    /// IMGUI styled with SproutUI.
    /// </summary>
    public class EndScene : MonoBehaviour
    {
        private void OnGUI()
        {
            float S(float v) => SproutUI.S(v);
            float w = Screen.width, h = Screen.height;

            SproutUI.Fill(new Rect(0f, 0f, w, h), SproutUI.Dim);

            var mgr = SceneFlowManager.Instance;
            bool win = mgr != null && mgr.victory;
            string title = win ? "VICTORY" : "DEFEAT";
            Color titleColor = win ? SproutUI.ButterText : SproutUI.CoralText;
            string subtitle = mgr != null ? mgr.endSubtitle : "";

            float pad = S(24f);
            float cardW = Mathf.Min(w - pad * 2f, S(720f));
            float titleH = S(70f), subH = S(24f), chipsH = S(100f), btnH = S(81f), hintH = S(24f), creditH = S(24f);
            float cardH = pad + titleH + S(6f) + subH + S(16f) + chipsH + S(18f) + btnH + S(10f) + hintH + creditH + pad;
            var card = new Rect(Mathf.Round((w - cardW) * 0.5f), Mathf.Round((h - cardH) * 0.5f), cardW, cardH);
            SproutUI.Panel(card, true);

            float x = card.x + pad, cw = card.width - pad * 2f;
            float y = card.y + pad;
            SproutUI.Label(new Rect(x, y, cw, titleH), title, 3, TextAnchor.MiddleCenter, titleColor);
            y += titleH + S(6f);
            SproutUI.Label(new Rect(x, y, cw, subH), subtitle, 1, TextAnchor.MiddleCenter, SproutUI.Ink);
            y += subH + S(16f);

            int kills = mgr != null ? mgr.kills : 0;
            int coins = mgr != null ? mgr.coins : 0;
            int spells = mgr != null ? mgr.spellsCast : 0;
            float elapsed = mgr != null ? mgr.elapsed : 0f;
            int floor = mgr != null ? mgr.floor : 1;
            int totalFloors = mgr != null ? mgr.totalFloors : 3;

            DrawStatChips(new Rect(x, y, cw, chipsH), new[]
            {
                ("TIME", elapsed.ToString("0") + "S", SproutUI.Sky),
                ("FLOOR", floor + "/" + totalFloors, SproutUI.Mint),
                ("KILLS", kills.ToString(), SproutUI.Coral),
                ("COINS", coins.ToString(), SproutUI.Butter),
                ("SPELLS", spells.ToString(), SproutUI.Mint)
            });
            y += chipsH + S(18f);

            float btnW = S(270f), btnH2 = S(81f);
            var playAgain = new Rect(Mathf.Round((w - btnW) * 0.5f), Mathf.Round(y), btnW, btnH2);
            if (SproutUI.PlayButton(playAgain, "PLAY AGAIN", true)) GotoStart();
            y += btnH2 + S(10f);
            SproutUI.Label(new Rect(x, y, cw, hintH), "OR PRESS  R", 1, TextAnchor.MiddleCenter, SproutUI.Muted);
            y += hintH;
            if (SproutUI.Button(new Rect(x + (cw - S(300f)) * 0.5f, y, S(300f), S(34f)), "QUIT", false)) Quit();
            y += S(34f) + S(8f);
            SproutUI.Label(new Rect(x, y, cw, creditH), "UI: SPROUT LANDS UI PACK BY CUP NOOBLE (NON-COMMERCIAL)", 1, TextAnchor.MiddleCenter, SproutUI.Muted);

            if (Input.GetKeyDown(KeyCode.R)) GotoStart();
            if (Input.GetKeyDown(KeyCode.Escape)) Quit();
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

        private static void GotoStart()
        {
            SceneManager.LoadScene("Assets/LHAN/Scenes/Start.unity");
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
