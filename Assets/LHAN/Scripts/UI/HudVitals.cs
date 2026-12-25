using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>Crest plus worn bars: green health over yellow stamina, and armour pips above.</summary>
    public sealed class HudVitals : MonoBehaviour
    {
        private sealed class Bar
        {
            public Image fill, lag;
            private float shown = 1f, holdUntil;

            public void Set(float value)
            {
                UiFactory.SetFill(fill, value);
                if (value >= shown) shown = value;
                else if (Time.unscaledTime > holdUntil && lag != null && lag.fillAmount <= shown + 0.001f && shown - value > 0.001f)
                    shown = Mathf.MoveTowards(shown, value, Time.unscaledDeltaTime * 0.6f);
                UiFactory.SetFill(lag, shown);
            }

            /// <summary>Keep the lost part visible for a moment after a hit.</summary>
            public void Hold() => holdUntil = Time.unscaledTime + 0.35f;
        }

        private TMP_Text hpText, armorText;
        private Image crest;
        private readonly Bar hp = new Bar(), stamina = new Bar();
        private readonly Image[] pips = new Image[8];
        private int lastHp = -1, lastMaxHp = -1, lastArmor = -1, lastMaxArmor = -1;

        private void Awake()
        {
            hpText = FindText("HPText");
            armorText = FindText("ArmorText");
            crest = FindImage("Crest");
            Bind(hp, "HP");
            Bind(stamina, "Stamina");
            for (int i = 0; i < pips.Length; i++) pips[i] = FindImage("ArmorPips/Pip" + i);
        }

        private void Bind(Bar bar, string child)
        {
            bar.fill = FindImage(child + "Fill");
            bar.lag = FindImage(child + "Lag");
        }

        public void SetCrest(string heroId)
        {
            if (crest != null) crest.sprite = UiTheme.Sprite(UiTheme.CrestFor(heroId));
        }

        public void SetValues(int hpValue, int maxHp, int armor, int maxArmor, float staminaFraction = 1f)
        {
            maxHp = Mathf.Max(1, maxHp);
            if (hpText != null && (hpValue != lastHp || maxHp != lastMaxHp)) hpText.SetText(Strings.HpFormat, hpValue, maxHp);
            if (armor != lastArmor || maxArmor != lastMaxArmor)
            {
                int shown = Mathf.Max(armor, maxArmor);
                for (int i = 0; i < pips.Length; i++)
                {
                    if (pips[i] == null) continue;
                    pips[i].gameObject.SetActive(i < shown);
                    pips[i].color = i < armor ? UiTheme.Armor : new Color(0.25f, 0.25f, 0.28f, 0.8f);
                }
                // More armour than pips: say the number.
                if (armorText != null) armorText.text = shown > pips.Length ? armor + " / " + maxArmor : string.Empty;
            }
            lastHp = hpValue; lastMaxHp = maxHp; lastArmor = armor; lastMaxArmor = maxArmor;
            hp.Set(Mathf.Clamp01(hpValue / (float)maxHp));
            stamina.Set(Mathf.Clamp01(staminaFraction));
        }

        public void FlashDamage() => hp.Hold();

        private TMP_Text FindText(string child) => transform.Find(child)?.GetComponent<TMP_Text>();
        private Image FindImage(string child) => transform.Find(child)?.GetComponent<Image>();
    }
}
