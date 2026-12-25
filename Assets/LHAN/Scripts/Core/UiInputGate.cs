using UnityEngine;
using UnityEngine.InputSystem;

namespace LHAN.Core
{
    /// <summary>
    /// Keeps one key press or click from doing two things. While a menu or alert is open it owns the keys; while the pointer
    /// works on the menu bar or a window it owns the mouse. Gameplay and screens read their devices through here.
    /// </summary>
    public static class UiInputGate
    {
        private static bool modal, pointer;
        private static int modalFrame = -1;

        /// <summary>Also true on the frame the menu closes, so the closing key does nothing else.</summary>
        public static bool KeysTaken => modal || modalFrame == Time.frameCount;
        public static bool PointerTaken => pointer || KeysTaken;

        public static Keyboard Keyboard => KeysTaken ? null : UnityEngine.InputSystem.Keyboard.current;
        public static Mouse Mouse => PointerTaken ? null : UnityEngine.InputSystem.Mouse.current;

        public static void Set(bool modalOpen, bool pointerOnUi)
        {
            if (modal && !modalOpen) modalFrame = Time.frameCount;
            modal = modalOpen;
            pointer = pointerOnUi;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() { modal = pointer = false; modalFrame = -1; }
    }
}
