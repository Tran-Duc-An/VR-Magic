using System;
using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Core
{
    [Serializable]
    public sealed class SaveData
    {
        public float BestVictorySeconds;
        public int Wins;
        public int Runs;
        public float MusicVolume = 0.5f;
        public float SfxVolume = 0.8f;
        public int DominantHand = 2;
        public string ProfileName;
        public string CalibrationJson;

        public const string KeyHero = "LHAN.Hero.v1";
        public const string KeySkill = "LHAN.Skill.v1";
        public const string KeyBest = "LHAN.Best.v1";
        public const string KeyWins = "LHAN.Wins.v1";
        public const string KeyRuns = "LHAN.Runs.v1";
        public const string KeyMusic = "LHAN.Vol.Music";
        public const string KeySfx = "LHAN.Vol.Sfx";
        public const string KeyDominantHand = "LHAN.DominantHand";
        public const string KeyProfile = "LHAN.Profile";
        public const string KeyCalibration = "LHAN.Calib.v2";

        public static SaveData Load()
        {
            var data = new SaveData();
            data.BestVictorySeconds = PlayerPrefs.GetFloat(KeyBest, 0f);
            data.Wins = PlayerPrefs.GetInt(KeyWins, 0);
            data.Runs = PlayerPrefs.GetInt(KeyRuns, 0);
            data.MusicVolume = PlayerPrefs.GetFloat(KeyMusic, 0.5f);
            data.SfxVolume = PlayerPrefs.GetFloat(KeySfx, 0.8f);
            data.DominantHand = PlayerPrefs.GetInt(KeyDominantHand, 2);
            data.ProfileName = PlayerPrefs.GetString(KeyProfile, string.Empty);
            data.CalibrationJson = PlayerPrefs.GetString(KeyCalibration, string.Empty);
            return data;
        }

        public void Save()
        {
            PlayerPrefs.SetFloat(KeyBest, BestVictorySeconds);
            PlayerPrefs.SetInt(KeyWins, Wins);
            PlayerPrefs.SetInt(KeyRuns, Runs);
            PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
            PlayerPrefs.SetFloat(KeySfx, SfxVolume);
            PlayerPrefs.SetInt(KeyDominantHand, DominantHand);
            PlayerPrefs.SetString(KeyProfile, ProfileName ?? string.Empty);
            PlayerPrefs.SetString(KeyCalibration, CalibrationJson ?? string.Empty);
            PlayerPrefs.Save();
        }
    }
}
