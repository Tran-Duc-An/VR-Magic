using UnityEngine;
using UnityEngine.InputSystem;

namespace LHAN.Core
{
    /// <summary>
    /// The mouse turns the player, as in PUBG. While you play, the pointer is caught and hidden; Option (left Alt), a menu, a
    /// pause or a window that needs clicks sets it free, and a click in the game catches it again. GameMenuBar runs it.
    /// </summary>
    public static class MouseLook
    {
        private const string SpeedKey = "LHAN.MouseSpeed.v1";
        public const float DegreesPerCount = 0.1f, LowestPitch = -14f, HighestPitch = 22f, MostPerFrame = 60f;

        private static Vector2 scripted;
        private static int settle;
        private static float turnedAt = -10f;

        /// <summary>The player asked for the pointer.</summary>
        public static bool Free { get; private set; }
        /// <summary>Mouse movement turns the player now.</summary>
        public static bool Captured { get; private set; }
        /// <summary>Degrees the camera looks further down (+) or up (-).</summary>
        public static float Pitch { get; private set; }
        public static bool TurnedLately => Time.unscaledTime - turnedAt < 0.25f;

        public static float Speed
        {
            get => PlayerPrefs.GetFloat(SpeedKey, 1f);
            set => PlayerPrefs.SetFloat(SpeedKey, value);
        }

        public static void Release() => Free = true;
        public static void Catch() => Free = false;

        /// <param name="playing">The hub or a floor, where the player can walk.</param>
        /// <param name="blocked">A menu or alert is open, or the game plays itself.</param>
        public static void Tick(bool playing, bool blocked)
        {
            if (!playing) Free = false; // after a pause the mouse turns again
            bool now = playing && !blocked && !Free;
            if (now && !Captured) settle = 2; // catching the pointer moves it, and that is not a turn
            Captured = now;
            var wanted = now && Application.isFocused ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState != wanted) Cursor.lockState = wanted;
            bool visible = wanted == CursorLockMode.None;
            if (Cursor.visible != visible) Cursor.visible = visible;
        }

        public static Vector2 Degrees(Vector2 counts, float speed)
            => Vector2.ClampMagnitude(counts * (DegreesPerCount * speed), MostPerFrame);

        /// <summary>A turn made by How to Play instead of the mouse.</summary>
        public static void Script(float degrees) => scripted.x += degrees;

        /// <summary>Degrees to turn right this frame. Call once per frame; the up and down part goes to <see cref="Pitch"/>.</summary>
        public static float TakeTurn()
        {
            var turn = scripted;
            scripted = Vector2.zero;
            if (Captured && Mouse.current != null)
            {
                if (settle > 0) settle--;
                else turn += Degrees(Mouse.current.delta.ReadValue(), Speed);
            }
            Pitch = Mathf.Clamp(Pitch - turn.y, LowestPitch, HighestPitch);
            if (turn.sqrMagnitude > 0.0001f) turnedAt = Time.unscaledTime;
            return turn.x;
        }

        public static void Level() => Pitch = 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            Free = Captured = false;
            Pitch = 0f;
            scripted = Vector2.zero;
            settle = 0;
            turnedAt = -10f;
        }
    }
}
