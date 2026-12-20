using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Start scene: title card with Play and Quit. IMGUI styled with SproutUI.
    /// </summary>
    public class StartScene : MonoBehaviour
    {
        private void OnGUI()
        {
            float S(float v) => SproutUI.S(v);
            float w = Screen.width, h = Screen.height;

            // Dim background.
            SproutUI.Fill(new Rect(0f, 0f, w, h), SproutUI.Dim);

            float pad = S(24f);
            float cardW = Mathf.Min(w - pad * 2f, S(720f));
            float titleH = S(94f), subH = S(30f), tagH = S(24f), playH = S(81f), hintH = S(24f), creditH = S(24f);
            float cardH = pad + titleH + S(4f) + subH + S(10f) + tagH + S(22f) + playH + S(12f) + hintH + S(8f) + creditH + pad;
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
            if (SproutUI.PlayButton(play)) GotoAbilitySelect();
            y += btnH + S(12f);
            SproutUI.Label(new Rect(x, y, cw, hintH), "PRESS ENTER OR CLICK PLAY", 1, TextAnchor.MiddleCenter, SproutUI.Muted);
            y += hintH + S(8f);
            if (SproutUI.Button(new Rect(x + (cw - S(300f)) * 0.5f, y, S(300f), S(34f)), "QUIT", false)) Quit();
            y += S(34f) + S(8f);
            SproutUI.Label(new Rect(x, y, cw, creditH), "UI: SPROUT LANDS UI PACK BY CUP NOOBLE (NON-COMMERCIAL)", 1, TextAnchor.MiddleCenter, SproutUI.Muted);

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                GotoAbilitySelect();
        }

        private static void GotoAbilitySelect()
        {
            SceneFlowManager.Instance.NewRun();
            SceneManager.LoadScene("Assets/LHAN/Scenes/AbilitySelect.unity");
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
