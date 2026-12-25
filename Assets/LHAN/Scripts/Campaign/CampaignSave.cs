using System;
using System.Collections.Generic;
using LHAN.Combat;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Which battles are won. Kept between sessions.</summary>
    [Serializable]
    public sealed class CampaignSave
    {
        public const string Key = "LHAN.Campaign.v1", KeyLastMode = "LHAN.LastMode.v1";

        [Serializable]
        public sealed class Entry
        {
            public string war;
            public int wins;
            public float best;
        }

        public List<Entry> entries = new List<Entry>();

        public static CampaignSave Load()
        {
            try { return JsonUtility.FromJson<CampaignSave>(PlayerPrefs.GetString(Key, "{}")) ?? new CampaignSave(); }
            catch (ArgumentException) { return new CampaignSave(); }
        }

        public void Store()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public Entry Of(SceneId war) => entries.Find(e => e.war == war.ToString());
        public bool Won(SceneId war) => Of(war) != null && Of(war).wins > 0;

        public void AddWin(SceneId war, float seconds)
        {
            var entry = Of(war);
            if (entry == null) entries.Add(entry = new Entry { war = war.ToString() });
            entry.wins++;
            if (entry.best <= 0f || seconds < entry.best) entry.best = seconds;
        }

        /// <summary>The first battle is open; winning a battle opens the next one.</summary>
        public bool Open(CampaignDef campaign, int index)
            => index == 0 || index > 0 && index < campaign.wars.Length && (Won(campaign.wars[index - 1].scene) || Won(campaign.wars[index].scene));
    }

    /// <summary>Where the player stands inside the current battle. Memory only: closing the game forgets it.</summary>
    public sealed class WarProgress
    {
        /// <summary>Areas already cleared, 0 to 3.</summary>
        public int Checkpoint;
        public BoonDef[] Boons = new BoonDef[0];
        public int Potions = 2;
        public int DefeatsHere, Defeats, Kills;
        public float Seconds;
    }
}
