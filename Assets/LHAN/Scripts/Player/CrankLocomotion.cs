using UnityEngine;

namespace LHAN.Player
{
    public static class CrankLocomotion
    {
        public static float SpeedAtRpm(float rpm)
        {
            if (rpm < 12f) return 0f;
            if (rpm <= 20f) return Mathf.Lerp(0f, 0.77f, (rpm - 12f) / 8f);
            if (rpm <= 40f) return Mathf.Lerp(0.77f, 1.90f, (rpm - 20f) / 20f);
            if (rpm <= 60f) return Mathf.Lerp(1.90f, 3.06f, (rpm - 40f) / 20f);
            if (rpm <= 75f) return Mathf.Lerp(3.06f, 3.95f, (rpm - 60f) / 15f);
            if (rpm <= 90f) return Mathf.Lerp(3.95f, 4.80f, (rpm - 75f) / 15f);
            if (rpm <= 120f) return 4.8f + 1.7f * (rpm - 90f) / 30f;
            return 6.5f;
        }
    }

    [RequireComponent(typeof(CharacterController))]
    public sealed class SteeringController : MonoBehaviour
    {
        [SerializeField] private float yaw;
        [SerializeField] private float maxTurnRate = 140f;

        public float Yaw => yaw;

        public void AddYawFromRelativeDegrees(float yawRelativeDegrees, float dt)
        {
            float turnRate = PlayerController.SteeringTurnRate(yawRelativeDegrees);
            yaw = Mathf.Repeat(yaw + turnRate * dt, 360f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        public void AddKeyboardTurn(float turn, float dt)
        {
            yaw = Mathf.Repeat(yaw + turn * maxTurnRate * dt, 360f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
