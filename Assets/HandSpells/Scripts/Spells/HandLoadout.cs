using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Which element each hand carries. One element per hand at a time.
    /// For now chosen with the mouse (on-screen panel) or set before the scene starts;
    /// an in-game selection gesture can drive <see cref="Set"/> later.
    /// </summary>
    public class HandLoadout : MonoBehaviour
    {
        [Tooltip("Elements offered in the picker (base elements, not fusions).")]
        public List<ElementDef> options = new List<ElementDef>();
        [SerializeField] private ElementDef left;
        [SerializeField] private ElementDef right;
        public bool showPicker = true;

        public event Action<HandSide, ElementDef> Changed;

        public ElementDef Get(HandSide side) => side == HandSide.Left ? left : right;

        public void Set(HandSide side, ElementDef element)
        {
            if (side == HandSide.Left) left = element; else right = element;
            Changed?.Invoke(side, element);
        }

        public ElementDef Find(string name) => options.Find(e => e != null && e.displayName == name);

        private void Awake()
        {
            if (left == null && options.Count > 0) left = options[0];
            if (right == null && options.Count > 0) right = options[0];
        }

        private GUIStyle label;
        private HandTrackingHub hub;

        private void OnGUI()
        {
            if (!showPicker || options.Count == 0) return;
            if (label == null) label = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 13 };

            if (hub == null) hub = FindAnyObjectByType<HandTrackingHub>();
            bool rightOnly = hub != null && hub.RightHandOnly;
            int rows = rightOnly ? 1 : 2;
            const float w = 430f, rowH = 26f;
            var area = new Rect(10f, Screen.height - rows * rowH - 34f, w, rows * rowH + 24f);
            GUILayout.BeginArea(area, GUI.skin.box);
            if (!rightOnly) Row(HandSide.Left);
            Row(HandSide.Right);
            GUILayout.EndArea();
        }

        private void Row(HandSide side)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>{side}</b>", label, GUILayout.Width(42f));
            var current = Get(side);
            foreach (var e in options)
            {
                if (e == null) continue;
                var prev = GUI.backgroundColor;
                GUI.backgroundColor = e == current ? VfxKit.Ldr(e.glow) : Color.gray;
                if (GUILayout.Button(e.displayName, GUILayout.Height(22f))) Set(side, e);
                GUI.backgroundColor = prev;
            }
            GUILayout.EndHorizontal();
        }
    }
}
