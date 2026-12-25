using LHAN.Core;
using LHAN.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>
    /// One reminder of the controls at a time, at the moment you need it. It goes away when you have done the thing, and then
    /// never comes back unless Settings turns the tips on again.
    /// </summary>
    public sealed class ControlTips : MonoBehaviour
    {
        private const string Key = "LHAN.Hints.v1";
        private const int Move = 0, Strike = 1, Block = 2, Skill = 3, All = 15;
        private const float LongestSeconds = 25f;
        private static readonly string[] Words = { Strings.TipMove, Strings.TipStrike, Strings.TipBlock, Strings.TipSkill };
        private TMP_Text line;
        private RectTransform plate;
        private CanvasGroup group;
        private PlayerController player;
        private int tip = -1;
        private float walked, shownFor;
        private Vector3 last;

        /// <summary>Off means every tip counts as learnt.</summary>
        public static bool On
        {
            get => (PlayerPrefs.GetInt(Key, 0) & All) != All;
            set => PlayerPrefs.SetInt(Key, value ? 0 : All);
        }

        public static ControlTips Create(Transform hud)
        {
            var image = UiFactory.Image(hud, "ControlTips", new Vector2(900f, 56f), Vector2.zero, null, new Color(0.03f, 0.03f, 0.04f, 0.72f), true);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            image.rectTransform.anchoredPosition = new Vector2(0f, 190f);
            return image.gameObject.AddComponent<ControlTips>();
        }

        private void Awake()
        {
            plate = (RectTransform)transform;
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            line = UiFactory.Text(transform, "Line", string.Empty, new Vector2(1200f, 44f), Vector2.zero, 25, UiTheme.Ink, TextAlignmentOptions.Center, true);
            line.richText = true;
        }

        private void Update()
        {
            var run = RunManager.Instance;
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            int wanted = run == null || player == null || HowToPlay.Running || SceneFlow.Busy ? -1 : Wanted(run.State);
            if (wanted != tip && group.alpha <= 0f)
            {
                tip = wanted;
                shownFor = walked = 0f;
                if (tip >= 0)
                {
                    line.text = Words[tip];
                    plate.sizeDelta = new Vector2(line.GetPreferredValues(Words[tip]).x + 72f, 56f);
                }
            }
            bool show = tip >= 0 && wanted == tip;
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            if (player != null)
            {
                walked += Mathf.Min(0.5f, Vector3.Distance(last, player.transform.position)); // a teleport is not walking
                last = player.transform.position;
            }
            if (!show) return;
            shownFor += Time.unscaledDeltaTime;
            if (shownFor > LongestSeconds || shownFor > 3f && Done()) Learn(tip);
        }

        private static int Wanted(RunState state)
        {
            int known = PlayerPrefs.GetInt(Key, 0);
            bool Unknown(int which) => (known & 1 << which) == 0;
            if (state == RunState.Hub || state == RunState.FloorPlay) return Unknown(Move) ? Move : -1;
            if (state != RunState.RoomCombat) return -1;
            return Unknown(Strike) ? Strike : Unknown(Block) ? Block : Unknown(Skill) ? Skill : -1;
        }

        private bool Done()
        {
            if (tip == Move) return walked > 6f;
            if (tip == Strike) return RunManager.Instance.Context.Stats.kills > 0;
            if (tip == Block) return player.Defense != null && player.Defense.Blocking || player.State == PlayerState.Dodging;
            return shownFor > 9f;
        }

        private static void Learn(int which)
        {
            if (RunManager.Instance != null && RunManager.Instance.Practice) return;
            PlayerPrefs.SetInt(Key, PlayerPrefs.GetInt(Key, 0) | 1 << which);
        }
    }
}
