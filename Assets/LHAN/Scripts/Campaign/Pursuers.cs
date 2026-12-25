using LHAN.Combat;
using LHAN.Core;
using LHAN.Player;
using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Chi Lang: the enemy takes the bait. They run after the player on the ride and never catch up.</summary>
    public sealed class Pursuers : MonoBehaviour
    {
        [SerializeField] private float gap = 13f, fromX, toX, speed = 4.4f;
        [SerializeField] private FighterAnimator[] men = new FighterAnimator[0];
        private PlayerController player;
        private Vector3[] offset;
        private bool glanced, gone;

        private void Awake()
        {
            offset = System.Array.ConvertAll(men, m => m.transform.position - transform.position);
            var war = FindFirstObjectByType<WarDirector>();
            foreach (var man in men)
            {
                if (war != null) ArmyDress.Apply(man.gameObject, war.def.armyColor, war.def.armyHat);
                man.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (player == null && (player = FindFirstObjectByType<PlayerController>()) == null) return;
            float x = player.transform.position.x;
            gone |= x > toX + 12f; // they must not blink when the player walks back and forth in the marsh
            bool ride = !gone && x > fromX;
            // One look back, so the player sees who is coming.
            if (!glanced && ride && x > fromX + 17f && RunManager.Instance != null && RunManager.Instance.State == RunState.FloorPlay)
            {
                glanced = true;
                FindFirstObjectByType<ThirdPersonCameraRig>()?.Glance(new Vector3(x - gap, 1.4f, 0f), 1.9f);
            }
            for (int i = 0; i < men.Length; i++)
            {
                var man = men[i];
                if (man.gameObject.activeSelf != ride) man.gameObject.SetActive(ride);
                if (!ride) continue;
                float want = Mathf.Min(x - gap + offset[i].x, toX - 3f + offset[i].x), at = man.transform.position.x;
                float next = Mathf.MoveTowards(at, Mathf.Max(at, want), speed * Time.deltaTime);
                man.transform.position = new Vector3(next, transform.position.y, transform.position.z + offset[i].z);
                man.SetMove(Vector3.forward * ((next - at) / Mathf.Max(0.0001f, Time.deltaTime)));
            }
        }
    }
}
