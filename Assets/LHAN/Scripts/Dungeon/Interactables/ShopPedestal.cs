using System;
using LHAN.Audio;
using LHAN.Combat;
using UnityEngine;

namespace LHAN.Dungeon.Interactables
{
    public sealed class ShopPedestal : MonoBehaviour
    {
        [SerializeField, Min(0)] private int price;
        [SerializeField] private WeaponDef weapon;
        [SerializeField] private SpellDef spell;
        [SerializeField] private ConsumableDef potion;
        [SerializeField] private BoonDef boon;
        private bool sold;

        public bool Sold => sold;
        public int Price => price;
        public event Action Purchased;

        public void SetOffer(WeaponDef item, int cost) { weapon = item; ClearOtherOffers(); price = Mathf.Max(0, cost); sold = false; }
        public void SetOffer(SpellDef item, int cost) { spell = item; ClearOtherOffers(); price = Mathf.Max(0, cost); sold = false; }
        public void SetOffer(ConsumableDef item, int cost) { potion = item; ClearOtherOffers(); price = Mathf.Max(0, cost); sold = false; }
        public void SetOffer(BoonDef item, int cost) { boon = item; ClearOtherOffers(); price = Mathf.Max(0, cost); sold = false; }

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
