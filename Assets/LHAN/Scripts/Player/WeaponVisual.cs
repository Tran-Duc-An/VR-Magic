using LHAN.Combat;
using UnityEngine;

namespace LHAN.Player
{
    /// <summary>Instantiates WeaponDef.heldPrefab on the knight's hand slots (§2.10, §5.6).</summary>
    public sealed class WeaponVisual : MonoBehaviour
    {
        [SerializeField] private Inventory inventory;
        [SerializeField] private Transform rightHandSlot;
        [SerializeField] private Transform leftHandSlot;
        private GameObject rightInstance;
        private GameObject leftInstance;
        private bool wired;

        private void Awake()
        {
            if (inventory == null) inventory = GetComponent<Inventory>();
        }

        private void OnEnable()
        {
            if (inventory == null) inventory = GetComponent<Inventory>();
            if (inventory != null && !wired)
            {
                inventory.WeaponsChanged += Refresh;
                wired = true;
            }
        }

        public void Bind(Transform right, Transform left)
        {
            rightHandSlot = right;
            leftHandSlot = left;
            Refresh(inventory != null ? inventory.ActiveWeapon : null, inventory != null ? inventory.SecondaryWeapon : null);
        }

        private void Start() => Refresh(inventory != null ? inventory.ActiveWeapon : null,
            inventory != null ? inventory.SecondaryWeapon : null);

        private void OnDisable()
        {
            if (inventory != null && wired)
            {
                inventory.WeaponsChanged -= Refresh;
                wired = false;
            }
        }

        private void Refresh(WeaponDef active, WeaponDef secondary)
        {
            if (rightInstance != null) Destroy(rightInstance);
            if (leftInstance != null) Destroy(leftInstance);
            rightInstance = null;
            leftInstance = null;
            if (active != null)
            {
                Transform mainSlot = active.grip == "L" ? leftHandSlot : rightHandSlot;
                Transform offSlot = active.grip == "L" ? rightHandSlot : leftHandSlot;
                rightInstance = Spawn(active.heldPrefab, mainSlot, active.id);
                if (active.dualWield && offSlot != null)
                    leftInstance = Spawn(active.heldPrefab, offSlot, active.id + "_L");
                if (secondary != null && offSlot != null)
                {
                    if (leftInstance != null) Destroy(leftInstance);
                    leftInstance = Spawn(secondary.heldPrefab, offSlot, secondary.id + "_sec");
                }
            }
            else if (secondary != null && leftHandSlot != null)
            {
                leftInstance = Spawn(secondary.heldPrefab, leftHandSlot, secondary.id);
            }
        }

        private static GameObject Spawn(GameObject prefab, Transform slot, string name)
        {
            if (prefab == null || slot == null) return null;
            GameObject instance = Instantiate(prefab, slot, false);
            instance.name = name;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            return instance;
        }
    }
}
