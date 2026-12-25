using LHAN.Campaign;
using LHAN.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>The campaign map: four battles in order, and where they were fought (docs/CAMPAIGN_MODE.md §3.3).</summary>
    public sealed class CampaignMapScreen : MenuList
    {
        // Longitude and latitude, drawn by hand. A sketch, not a survey.
        private static readonly Vector2[] Land =
        {
            new Vector2(103.6f, 22.7f), new Vector2(103.97f, 22.5f), new Vector2(104.35f, 22.8f), new Vector2(104.8f, 22.95f), new Vector2(105.35f, 23.35f),
            new Vector2(105.9f, 22.95f), new Vector2(106.7f, 22.9f), new Vector2(106.6f, 22.35f), new Vector2(107f, 21.95f), new Vector2(107.6f, 21.6f),
            new Vector2(108.05f, 21.5f), new Vector2(107.4f, 21.25f), new Vector2(107.05f, 20.95f), new Vector2(106.75f, 20.65f), new Vector2(106.55f, 20.25f),
            new Vector2(106.1f, 19.95f), new Vector2(105.85f, 19.4f), new Vector2(103.6f, 19.4f)
        };
        private static readonly Vector2[] RedRiver =
        {
            new Vector2(103.97f, 22.5f), new Vector2(104.9f, 21.7f), new Vector2(105.4f, 21.3f), new Vector2(105.8f, 21.08f), new Vector2(106f, 20.8f), new Vector2(106.55f, 20.25f)
        };
        private static readonly Vector2[] CauRiver =
        {
            new Vector2(105.85f, 22f), new Vector2(105.85f, 21.5f), new Vector2(105.98f, 21.22f), new Vector2(106.3f, 21.1f), new Vector2(106.65f, 20.95f), new Vector2(106.85f, 20.75f)
        };
        private const float Scale = 205f;
        private static readonly Vector2 Middle = new Vector2(106.2f, 21.35f);

        private readonly Image[] pins = new Image[4];
        private readonly TMP_Text[] states = new TMP_Text[4];
        private TMP_Text detail;
        private CampaignDef campaign;
        private CampaignSave save;
        private int BackRow => campaign.wars.Length;

        private static Vector2 At(Vector2 place) => (place - Middle) * Scale;

        private void Awake()
        {
            campaign = CampaignDef.Load();
            save = CampaignSave.Load();
            if (campaign == null) { Debug.LogError("[LHAN] No campaign data at Resources/" + CampaignDef.ResourcePath, this); return; }
            var shade = UiFactory.Image(transform, "Shade", Vector2.zero, Vector2.zero, null, new Color(0.03f, 0.03f, 0.05f, 0.84f));
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            UiFactory.Text(transform, "Title", Strings.CampaignTitle, new Vector2(700f, 90f), new Vector2(-500f, 420f), UiTheme.TitleSize, UiTheme.Gold, TextAlignmentOptions.Center, true);
            DrawMap();
            var rows = new Button[campaign.wars.Length + 1];
            for (int i = 0; i < campaign.wars.Length; i++)
            {
                var war = campaign.wars[i];
                rows[i] = UiFactory.Button(transform, "War" + i, (i + 1) + ".  " + war.title, new Vector2(640f, 118f), new Vector2(-500f, 290f - i * 132f), 32);
                ((RectTransform)rows[i].transform.Find("Label")).anchoredPosition = new Vector2(0f, 16f);
                states[i] = UiFactory.Text(rows[i].transform, "State", string.Empty, new Vector2(580f, 30f), new Vector2(0f, -22f), 21, UiTheme.Ink, TextAlignmentOptions.Center, true);
            }
            rows[BackRow] = UiFactory.Button(transform, "Back", Strings.WarBack, new Vector2(300f, 80f), new Vector2(-500f, -262f), 28);
            SetRows(rows);
            detail = UiFactory.Wrapped(UiFactory.Text(transform, "Detail", string.Empty, new Vector2(820f, 150f), new Vector2(400f, -345f), 25, UiTheme.Ink, TextAlignmentOptions.Top, true));
            UiFactory.Text(transform, "Hint", Strings.CampaignHint, new Vector2(1500f, 34f), new Vector2(0f, -490f), 22, UiTheme.Muted, TextAlignmentOptions.Center, true);
        }

        private void DrawMap()
        {
            var frame = UiFactory.Image(transform, "Map", new Vector2(820f, 640f), new Vector2(400f, 110f), null, new Color(0.13f, 0.20f, 0.24f), true);
            frame.gameObject.AddComponent<RectMask2D>();
            Shape(frame.transform, "Land", Land, 0f, new Color(0.64f, 0.56f, 0.40f));
            Shape(frame.transform, "RedRiver", RedRiver, 7f, new Color(0.55f, 0.28f, 0.18f));
            Shape(frame.transform, "CauRiver", CauRiver, 6f, new Color(0.22f, 0.38f, 0.46f));
            RiverName(frame.transform, "Red River", new Vector2(104.62f, 21.78f), -38f, new Color(0.45f, 0.16f, 0.08f));
            RiverName(frame.transform, "Cau River", new Vector2(106.02f, 21.75f), 90f, new Color(0.12f, 0.26f, 0.36f));
            for (int i = 0; i < campaign.wars.Length && i < pins.Length; i++)
            {
                Vector2 at = At(campaign.wars[i].place);
                pins[i] = UiFactory.Image(frame.transform, "Pin" + i, new Vector2(34f, 34f), at, "disc", UiTheme.Muted, true);
                UiFactory.Text(pins[i].transform, "Number", (i + 1).ToString(), new Vector2(34f, 34f), Vector2.zero, 22, UiTheme.InkDark, TextAlignmentOptions.Center, true);
                // The two battles near Thang Long are close together, so their names stand on the left.
                bool left = campaign.wars[i].place.x < 106.2f;
                string name = campaign.wars[i].title.Split(',')[0];
                float wide = 26f + name.Length * 13.5f;
                var plate = UiFactory.Image(frame.transform, "Plate" + i, new Vector2(wide, 36f), at + new Vector2((wide * 0.5f + 24f) * (left ? -1f : 1f), 0f), null, new Color(0.06f, 0.06f, 0.08f, 0.88f), true);
                UiFactory.Text(plate.transform, "Name", name, new Vector2(wide - 8f, 34f), Vector2.zero, 23, UiTheme.Ink, TextAlignmentOptions.Center, true);
            }
            UiFactory.Text(frame.transform, "Note", Strings.CampaignMapNote, new Vector2(500f, 28f), new Vector2(150f, -298f), 18, UiTheme.Muted, TextAlignmentOptions.Right, true);
        }

        private static void RiverName(Transform map, string name, Vector2 place, float turn, Color color)
            => UiFactory.Text(map, name, name, new Vector2(200f, 28f), At(place), 19, color, TextAlignmentOptions.Center, true).rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);

        private static void Shape(Transform parent, string name, Vector2[] places, float width, Color color)
            => UiFactory.Rect(parent, name, new Vector2(10f, 10f), Vector2.zero, true).gameObject.AddComponent<MapShape>().Set(System.Array.ConvertAll(places, At), width, color);

        protected override int FirstRow
        {
            get
            {
                if (campaign == null) return 0;
                save = CampaignSave.Load();
                for (int i = 0; i < campaign.wars.Length; i++)
                {
                    var entry = save.Of(campaign.wars[i].scene);
                    states[i].text = !save.Open(campaign, i) ? Strings.WarLocked : entry != null && entry.wins > 0
                        ? $"{Strings.WarWon}   {Mathf.FloorToInt(entry.best) / 60}:{Mathf.FloorToInt(entry.best) % 60:00}" : campaign.wars[i].sides;
                }
                // The first battle that is not won yet.
                for (int i = 0; i < campaign.wars.Length; i++) if (!save.Won(campaign.wars[i].scene)) return i;
                return 0;
            }
        }

        protected override void Chosen(int row)
        {
            for (int i = 0; i < campaign.wars.Length; i++)
            {
                pins[i].color = i == row ? UiTheme.Gold : save.Won(campaign.wars[i].scene) ? new Color(0.45f, 0.75f, 0.45f) : UiTheme.Muted;
                pins[i].transform.localScale = Vector3.one * (i == row ? 1.35f : 1f);
            }
            detail.text = row == BackRow ? string.Empty : save.Open(campaign, row) ? campaign.wars[row].briefing : Locked(row);
        }

        private string Locked(int row) => string.Format(Strings.WarLockedLine, campaign.wars[row - 1].title.Split(',')[0]);

        protected override void Activate(int row)
        {
            if (row == BackRow) Back();
            else if (save.Open(campaign, row)) RunManager.Instance?.OpenBriefing(campaign.wars[row]);
            else Toasts.Show(Locked(row));
        }

        protected override void Back() => RunManager.Instance?.ShowTitle();
    }
}
