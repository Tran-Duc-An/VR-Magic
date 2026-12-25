using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>Keeps a shield upright in front of the left forearm; hands turn too much for a flat board.</summary>
    [DefaultExecutionOrder(300)]
    public sealed class ShieldMount : MonoBehaviour
    {
        public Transform hand;
        public Transform body;
        public Vector3 offset = new Vector3(-0.02f, 0.02f, 0.10f);

        private void LateUpdate() => Place();

        public void Place()
        {
            if (hand == null || body == null) return;
            transform.position = hand.position + body.rotation * offset;
            transform.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(body.forward - body.right * 0.35f, Vector3.up), 0.8f);
        }
    }
}
