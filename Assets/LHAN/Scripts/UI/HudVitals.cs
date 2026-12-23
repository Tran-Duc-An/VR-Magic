using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    public sealed class HudVitals : MonoBehaviour
    {
        private TMP_Text hpText;
        private TMP_Text armorText;
        private TMP_Text energyText;
        private TMP_Text hearts;
        private Image hpFill;
        private Image armorFill;
        private Image energyFill;
        private int lastHp = -1;
        private int lastMaxHp = -1;
        private int lastArmor = -1;
        private int lastMaxArmor = -1;
        private int lastEnergy = -1;
        private int lastMaxEnergy = -1;

        private void Awake()
        {
            hpText = FindText("HPText");
            armorText = FindText("ArmorText");
            energyText = FindText("EnergyText");
            hearts = FindText("Hearts");
            hpFill = FindImage("HPBar/HPFill");
            armorFill = FindImage("ArmorBar/ArmorFill");
            energyFill = FindImage("EnergyBar/EnergyFill");
        }

        public void SetValues(int hp, int maxHp, int armor, int maxArmor, int energy, int maxEnergy)
        {
            hp = Mathf.Clamp(hp, 0, Mathf.Max(1, maxHp));
            armor = Mathf.Clamp(armor, 0, Mathf.Max(1, maxArmor));
            energy = Mathf.Clamp(energy, 0, Mathf.Max(1, maxEnergy));
            if (hp != lastHp || maxHp != lastMaxHp)
            {
                if (hpText != null) hpText.SetText(Strings.HpFormat, hp, maxHp);
                if (hearts != null) hearts.text = new string('♥', hp) +
                    "<color=#FFFFFF33>" + new string('♥', Mathf.Max(0, maxHp - hp)) + "</color>";
                lastHp = hp;
                lastMaxHp = maxHp;
            }
            if (armor != lastArmor || maxArmor != lastMaxArmor)
            {
                if (armorText != null) armorText.SetText(Strings.ArmorFormat, armor, maxArmor);
                lastArmor = armor;
                lastMaxArmor = maxArmor;
            }
            if (energy != lastEnergy || maxEnergy != lastMaxEnergy)
            {
                if (energyText != null) energyText.SetText(Strings.EnergyFormat, energy, maxEnergy);
                lastEnergy = energy;
                lastMaxEnergy = maxEnergy;
            }
            UiFactory.SetFill(hpFill, hp / (float)Mathf.Max(1, maxHp));
            UiFactory.SetFill(armorFill, armor / (float)Mathf.Max(1, maxArmor));
            UiFactory.SetFill(energyFill, energy / (float)Mathf.Max(1, maxEnergy));
        }

        public void FlashDamage()
        {
            if (hearts != null) hearts.color = UiTheme.Hp;
            CancelInvoke(nameof(ResetHeartColor));
            Invoke(nameof(ResetHeartColor), 0.2f);
        }

        private void ResetHeartColor()
        {
            if (hearts != null) hearts.color = UiTheme.Hp;
        }

        private TMP_Text FindText(string child) => transform.Find(child)?.GetComponent<TMP_Text>();
        private Image FindImage(string child) => transform.Find(child)?.GetComponent<Image>();
    }
}
