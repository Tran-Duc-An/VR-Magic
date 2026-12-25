using LHAN.Combat;
using LHAN.Core;
using LHAN.Dungeon.Interactables;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>§6.6 Hub overlay: title, status and the card of the hero standing nearby.</summary>
    public sealed class HubScreen : MonoBehaviour
    {
        private TMP_Text bestRun, wins, heroName, tagline, stats, gear, skills, prompt;
        private readonly Image[] bars = new Image[3];
        private GameObject card;
        private LHAN.Player.PlayerController player;

        private void Awake()
        {
            bestRun = transform.Find("BestRun")?.GetComponent<TMP_Text>();
            wins = transform.Find("Wins")?.GetComponent<TMP_Text>();
            // Runs start at the portal, and the title has its own screen.
            foreach (Transform child in transform)
                if (child != (bestRun != null ? bestRun.transform : null) && child != (wins != null ? wins.transform : null))
                    child.gameObject.SetActive(false);
            Build();
        }

        private void LateUpdate()
        {
            var keyboard = UiInputGate.Keyboard;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !SceneFlow.Busy && RunManager.Instance != null && RunManager.Instance.State == RunState.Hub)
                RunManager.Instance.ReturnToTitle();
        }

        private void Build()
        {
            var title = UiFactory.Text(transform, "HeroSelectTitle", Strings.HeroSelectTitle, new Vector2(900f, 80f),
                new Vector2(0f, 460f), UiTheme.TitleSize, UiTheme.Gold, TextAlignmentOptions.Center, true);
            title.outlineWidth = 0.2f;
            var panel = UiFactory.Image(transform, "HeroCard", new Vector2(480f, 580f), new Vector2(-688f, 0f),
                "panel_stone_ornate", UiTheme.Panel, true, true);
            UiFactory.Text(transform, "MainMenu", Strings.HubMainMenu, new Vector2(400f, 36f), new Vector2(0f, 400f), 22, UiTheme.Muted, TextAlignmentOptions.Center, true);
            card = panel.gameObject;
            // Pinned to the left edge so narrow windows do not clip it.
            var rect = panel.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(276f, 0f);
            var root = card.transform;
            heroName = Line(root, "Name", 214f, 36);
            tagline = Line(root, "Tagline", 172f, 22);
            tagline.textWrappingMode = TextWrappingModes.Normal;
            stats = Line(root, "Stats", 85f, 24);
            var colors = new[] { UiTheme.Hp, UiTheme.Armor, UiTheme.Energy };
            for (int i = 0; i < bars.Length; i++)
                bars[i] = UiFactory.Image(root, "Bar" + i, new Vector2(170f, 14f), new Vector2(150f, 117f - i * 32f),
                    null, colors[i], true);
            gear = Line(root, "Gear", -45f, 22);
            skills = Line(root, "Skills", -160f, 24);
            prompt = UiFactory.Text(root, "Prompt", string.Empty, new Vector2(360f, 40f), new Vector2(0f, -222f),
                22, UiTheme.Ember, TextAlignmentOptions.Center, true);
            // Bars grow from their left edge.
            foreach (var bar in bars)
            {
                bar.rectTransform.pivot = new Vector2(0f, 0.5f);
                bar.rectTransform.anchoredPosition -= new Vector2(150f, 0f);
            }
            card.SetActive(false);
        }

        private static TMP_Text Line(Transform parent, string name, float y, int size)
            => UiFactory.Text(parent, name, string.Empty, new Vector2(340f, 110f), new Vector2(0f, y), size,
                UiTheme.Ink, TextAlignmentOptions.Center, true);

        private void Update()
        {
            if (player == null) player = FindFirstObjectByType<LHAN.Player.PlayerController>();
            HeroDef near = null;
            float range = 2f;
            if (player != null)
                foreach (var npc in FindObjectsByType<Npc>(FindObjectsSortMode.None))
                {
                    if (npc.Hero == null) continue;
                    float distance = Vector3.Distance(player.transform.position, npc.transform.position);
                    if (distance <= range) { range = distance; near = npc.Hero; }
                }
            if (card.activeSelf != (near != null)) card.SetActive(near != null);
            if (near != null) Show(near);
        }

        private void Show(HeroDef hero)
        {
            heroName.text = hero.displayName;
            tagline.text = hero.tagline;
            stats.text = $"HP {hero.maxHp}\nArmor {hero.maxArmor}\nEnergy {hero.maxEnergy}";
            stats.alignment = TextAlignmentOptions.Left;
            SetBar(0, hero.maxHp / 8f);
            SetBar(1, hero.maxArmor / 4f);
            SetBar(2, hero.maxEnergy / 240f);
            gear.text = $"{Name(hero.activeWeapon)}\n{Name(hero.secondaryWeapon)}\n{(hero.spell != null ? hero.spell.displayName : string.Empty)}";
            skills.text = hero.skills.Length > 1 ? $"{hero.skills[0].displayName}\n{hero.skills[1].displayName}" : string.Empty;
            prompt.text = string.Format(Strings.HeroPrompt, hero.displayName);
        }

        private static string Name(WeaponDef weapon) => weapon != null ? weapon.displayName : string.Empty;

        private void SetBar(int index, float fill)
            => bars[index].rectTransform.sizeDelta = new Vector2(170f * Mathf.Clamp01(fill), 14f);

        public void Refresh()
        {
            float best = PlayerPrefs.GetFloat(SaveData.KeyBest, 0f);
            if (bestRun != null) bestRun.text = string.Format(Strings.HubBestRun, best > 0f ? FormatTime(best) : "--:--");
            if (wins != null) wins.text = string.Format(Strings.HubWins, PlayerPrefs.GetInt(SaveData.KeyWins, 0));
        }

        private static string FormatTime(float seconds)
            => $"{Mathf.FloorToInt(seconds / 60f):0}:{Mathf.FloorToInt(seconds % 60f):00}";
    }
}
