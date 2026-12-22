using LHAN.Audio;
using UnityEngine;

namespace LHAN.Combat.Loot
{
    [RequireComponent(typeof(Collider))]
    public sealed class LootPickup : MonoBehaviour
    {
        [SerializeField] private LootKind kind;
        [SerializeField, Min(0)] private int amount = 1;
        [SerializeField] private ConsumableDef consumable;
        [SerializeField] private WeaponDef weapon;
        [SerializeField] private SpellDef spell;
        [SerializeField] private BoonDef boon;
        [SerializeField] private float magnetRadius = 3f;
        [SerializeField] private float magnetSpeed = 12f;
        private Vector3 origin;
        private float bornAt;

        public LootKind Kind => kind;
        public int Amount => amount;

        private void Awake()
        {
            origin = transform.position;
            bornAt = Time.time;
            var collider = GetComponent<Collider>();
            if (collider != null) collider.isTrigger = true;
        }

        public void Set(LootRoll roll)
        {
            kind = roll.Kind;
            amount = roll.Amount;
            consumable = roll.Consumable;
            weapon = roll.Weapon;
            spell = roll.Spell;
            boon = roll.Boon;
            origin = transform.position;
        }

        private void Update()
        {
            float t = Time.time - bornAt;
            transform.position = origin + Vector3.up * (0.1f + Mathf.Sin(t * Mathf.PI * 2f) * 0.1f);
            var inventory = FindFirstObjectByType<Inventory>();
            if (inventory == null) return;
            float radius = magnetRadius * inventory.MagnetMultiplier;
            if (Vector3.Distance(transform.position, inventory.transform.position) > radius) return;
            transform.position = Vector3.MoveTowards(transform.position, inventory.transform.position + Vector3.up,
                magnetSpeed * Time.deltaTime);
        }

        private void OnTriggerEnter(Collider other)
        {
            var inventory = other.GetComponentInParent<Inventory>();
            if (inventory == null) return;
            switch (kind)
            {
                case LootKind.Gold: inventory.AddGold(amount); AudioManager.Instance?.Play(SfxId.Coin, transform.position); break;
                case LootKind.Orb:
                    inventory.RestoreEnergy(8 * Mathf.Max(1, amount));
                    AudioManager.Instance?.Play(SfxId.Orb, transform.position);
                    break;
                case LootKind.HealthOrb:
                    inventory.Vitals?.Heal(Mathf.Max(1, amount));
                    AudioManager.Instance?.Play(SfxId.Heal, transform.position);
                    break;
                case LootKind.Potion:
                    if (consumable != null) inventory.AddPotion(consumable, Mathf.Max(1, amount));
                    else return;
                    break;
                case LootKind.Weapon: if (weapon != null) inventory.Equip(weapon); else return; break;
                case LootKind.Spell: if (spell != null) inventory.SetSpell(spell); else return; break;
                case LootKind.Boon: if (boon != null) inventory.ApplyBoon(boon); else return; break;
                default: return;
            }
            Destroy(gameObject);
        }

        private static GameObject ResolvePrefab(LootRoll roll)
        {
            LHAN.Core.WorldPrefabs library = LHAN.Core.WorldPrefabs.Load();
            switch (roll.Kind)
            {
                case LootKind.Gold: return library != null ? library.coin : null;
                case LootKind.Orb: return library != null ? library.energyOrb : null;
                case LootKind.HealthOrb: return library != null ? library.hpOrb : null;
                case LootKind.Potion: return roll.Consumable != null ? roll.Consumable.pickupPrefab : null;
                case LootKind.Weapon: return roll.Weapon != null ? roll.Weapon.pickupPrefab : null;
                default: return null;
            }
        }

        public static LootPickup Spawn(LootRoll roll, Vector3 position, GameObject prefab = null)
        {
            if (prefab == null) prefab = ResolvePrefab(roll);
            GameObject go = prefab != null ? Instantiate(prefab, position, Quaternion.identity)
                : GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.position = position;
            go.name = "Loot_" + roll.Kind;
            if (prefab == null)
            {
                go.transform.localScale = Vector3.one * 0.24f;
                var collider = go.GetComponent<Collider>();
                if (collider != null) collider.isTrigger = true;
            }
            // The coin and orb models have no collider, and LootPickup requires one.
            if (go.GetComponent<Collider>() == null) go.AddComponent<SphereCollider>().isTrigger = true;
            var pickup = go.GetComponent<LootPickup>();
            if (pickup == null) pickup = go.AddComponent<LootPickup>();
            pickup.Set(roll);
            return pickup;
        }
    }
}
