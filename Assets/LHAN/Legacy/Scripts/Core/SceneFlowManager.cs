using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Persists run data across scenes (Start -> AbilitySelect -> Game -> End).
    /// DontDestroyOnLoad so it survives scene loads. Only one instance exists.
    /// </summary>
    public class SceneFlowManager : MonoBehaviour
    {
        public static SceneFlowManager Instance { get; private set; }

        [Header("Run state")]
        public int floor = 1;
        public int totalFloors = 3;
        public int coins;
        public int kills;
        public int spellsCast;
        public float elapsed;

        [Header("Player loadout")]
        public string selectedElementName;
        public List<string> activeBuffs = new List<string>();

        [Header("End state")]
        public bool victory;
        public string endTitle;
        public string endSubtitle;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(this);
        }

        public void NewRun()
        {
            floor = 1;
            coins = 0;
            kills = 0;
            spellsCast = 0;
            elapsed = 0f;
            activeBuffs.Clear();
            victory = false;
        }

        public void SetEnd(bool vic, string title, string subtitle)
        {
            victory = vic;
            endTitle = title;
            endSubtitle = subtitle;
        }

        public void ResetEnd()
        {
            victory = false;
            endTitle = "";
            endSubtitle = "";
        }
    }
}
