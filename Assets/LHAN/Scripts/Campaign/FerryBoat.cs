using LHAN.Player;
using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Nhu Nguyet: a boat that carries the player over the river as fast as they pedal.</summary>
    public sealed class FerryBoat : MonoBehaviour
    {
        public float fromX, toX;
        private PlayerController player;
        private float height;

        private void Awake() => height = transform.position.y;

        private void LateUpdate()
        {
            if (player == null && (player = FindFirstObjectByType<PlayerController>()) == null) return;
            Vector3 at = player.transform.position;
            bool aboard = at.x > fromX - 2f && at.x < toX + 2f;
            float x = Mathf.Clamp(at.x, fromX, toX), z = aboard ? at.z : 0f;
            float bob = aboard ? 0f : Mathf.Sin(Time.time * 1.3f) * 0.05f;
            transform.position = new Vector3(Mathf.MoveTowards(transform.position.x, x, Time.deltaTime * 14f), height + bob, Mathf.MoveTowards(transform.position.z, z, Time.deltaTime * 4f));
        }
    }
}
