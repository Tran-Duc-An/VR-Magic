using System;
using LHAN.Audio;
using LHAN.Combat;
using UnityEngine;

namespace LHAN.Dungeon.Interactables
{
    public sealed class ShopPedestal : MonoBehaviour, IInteractable
    {
        [SerializeField, Min(0)] private int price;
        [SerializeField] private WeaponDef weapon;
        [SerializeField] private SpellDef spell;
        [SerializeField] private ConsumableDef potion;
        [SerializeField] private BoonDef boon;
        private bool sold;
        private TMPro.TextMeshProUGUI itemLabel;

        public void SetLabel(TMPro.TextMeshProUGUI label)
        {
            itemLabel = label;
            RefreshLabel();
        }

        private void RefreshLabel()
        {
            if (itemLabel == null) return;
            if (sold) { itemLabel.text = "Sold"; return; }
            string itemName = weapon != null ? weapon.displayName : spell != null ? spell.displayName
                : potion != null ? potion.displayName : boon != null ? boon.displayName : string.Empty;
            itemLabel.text = string.IsNullOrEmpty(itemName) ? string.Empty : itemName + "\n" + price + "g";
        }

        public bool Sold => sold;
        public int Price => price;
        public bool CanInteract => !sold;
        public string Prompt
        {
            get
            {
                string itemName = weapon != null ? weapon.displayName : spell != null ? spell.displayName
                    : potion != null ? potion.displayName : boon != null ? boon.displayName : string.Empty;
                return string.Format(LHAN.UI.Strings.ShopPrompt, itemName, price);
            }
        }
        void IInteractable.Interact(Inventory inventory) => Buy(inventory);
        public event Action Purchased;

        public void SetOffer(WeaponDef item, int cost) { weapon = item; ClearOtherOffers(); price = Mathf.Max(0, cost); sold = false; RefreshLabel(); }
        public void SetOffer(SpellDef item, int cost) { spell = item; ClearOtherOffers(); price = Mathf.Max(0, cost); sold = false; RefreshLabel(); }
        public void SetOffer(ConsumableDef item, int cost) { potion = item; ClearOtherOffers(); price = Mathf.Max(0, cost); sold = false; RefreshLabel(); }
        public void SetOffer(BoonDef item, int cost) { boon = item; ClearOtherOffers(); price = Mathf.Max(0, cost); sold = false; RefreshLabel(); }

        public bool Buy(Inventory inventory)
        {
            int adjustedPrice = inventory != null ? inventory.AdjustShopPrice(price) : price;
            if (sold || inventory == null || price < 0 || !inventory.SpendGold(adjustedPrice)) return false;
            if (weapon != null) inventory.Equip(weapon);
            else if (spell != null) inventory.SetSpell(spell);
            else if (potion != null) inventory.AddPotion(potion);
            else if (boon != null) inventory.ApplyBoon(boon);
            else { inventory.AddGold(adjustedPrice); return false; }
            sold = true;
            RefreshLabel();
            Purchased?.Invoke();
            AudioManager.Instance?.Play(SfxId.Coin, transform.position);
            return true;
        }

        private void ClearOtherOffers()
        {
            weapon = null;
            spell = null;
            potion = null;
            boon = null;
        }
    }
}
