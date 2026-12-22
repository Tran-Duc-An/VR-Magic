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

        public void SetOffer(WeaponDef item, int cost) { weapon = item; ClearOtherOffers(); price = Mathf.Max(0, cost); sold = false; RefreshLabel(); RefreshItemVisual(item != null ? item.pickupPrefab : null); }
        public void SetOffer(SpellDef item, int cost) { spell = item; ClearOtherOffers(); price = Mathf.Max(0, cost); sold = false; RefreshLabel(); RefreshItemVisual(null); }
        public void SetOffer(ConsumableDef item, int cost) { potion = item; ClearOtherOffers(); price = Mathf.Max(0, cost); sold = false; RefreshLabel(); RefreshItemVisual(item != null ? item.pickupPrefab : null); }
        public void SetOffer(BoonDef item, int cost) { boon = item; ClearOtherOffers(); price = Mathf.Max(0, cost); sold = false; RefreshLabel(); RefreshItemVisual(null); }

        /// <summary>§2.17: shows the offered item model on the pedestal (gold orb marker for spells and boons).</summary>
        private void RefreshItemVisual(GameObject prefab)
        {
            Transform anchor = transform.Find("Visual/ItemAnchor");
            if (anchor == null) anchor = transform.Find("ItemAnchor");
            Transform parent = anchor != null ? anchor : transform;
            Vector3 localPos = anchor != null ? Vector3.zero : new Vector3(0f, 1.7f, 0f);
            GameObject item = parent.Find("Item") != null ? parent.Find("Item").gameObject : null;
            if (item != null)
            {
                if (Application.isPlaying) Destroy(item);
                else DestroyImmediate(item);
            }
            if (prefab != null)
            {
                item = Instantiate(prefab, parent, false);
                item.name = "Item";
                item.transform.localPosition = localPos;
                item.transform.localRotation = Quaternion.identity;
                item.transform.localScale = Vector3.one * 2.2f;
            }
            else
            {
                item = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                item.name = "Item";
                Collider orbCollider = item.GetComponent<Collider>();
                if (orbCollider != null)
                {
                    if (Application.isPlaying) Destroy(orbCollider);
                    else DestroyImmediate(orbCollider);
                }
                item.transform.SetParent(parent, false);
                item.transform.localPosition = localPos;
                item.transform.localScale = Vector3.one * 0.35f;
                item.GetComponent<Renderer>().sharedMaterial.color = new Color(1f, 0.85f, 0.3f);
            }
            item.SetActive(!sold);
        }

        public bool Buy(Inventory inventory)
        {
            int adjustedPrice = inventory != null ? inventory.AdjustShopPrice(price) : price;
            if (sold || inventory == null || price < 0) return false;
            if (!inventory.SpendGold(adjustedPrice))
            {
                LHAN.UI.Toasts.Show(LHAN.UI.Strings.ShopBroke);
                return false;
            }
            if (weapon != null) inventory.Equip(weapon);
            else if (spell != null) inventory.SetSpell(spell);
            else if (potion != null) inventory.AddPotion(potion);
            else if (boon != null) inventory.ApplyBoon(boon);
            else { inventory.AddGold(adjustedPrice); return false; }
            sold = true;
            Transform item = transform.Find("Visual/ItemAnchor/Item");
            if (item == null) item = transform.Find("ItemAnchor/Item");
            if (item != null) item.gameObject.SetActive(false);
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
