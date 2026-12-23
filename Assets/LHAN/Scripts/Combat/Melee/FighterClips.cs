using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>Clip length per animator state, written by HumanAnimatorFactory, so code can fit a clip to a duration.</summary>
    public sealed class FighterClips : ScriptableObject
    {
        public string[] states = new string[0];
        public float[] seconds = new float[0];
        private static FighterClips instance;
        private Dictionary<string, float> map;

        public static FighterClips Instance => instance != null ? instance : instance = Resources.Load<FighterClips>("LHAN/FighterClips");

        public float Length(string state)
        {
            if (map == null || map.Count != states.Length)
            {
                map = new Dictionary<string, float>();
                for (int i = 0; i < states.Length; i++) map[states[i]] = seconds[i];
            }
            return map.TryGetValue(state, out float value) ? value : 0f;
        }
    }
}
