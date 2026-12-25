using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace LHAN.Core
{
    /// <summary>Sun, sky and haze for one place (GDD §3.9).</summary>
    [Serializable]
    public struct DayLook
    {
        public string id;
        public Material sky;
        public Color sun, above, side, below, haze;
        public float sunPower, sunHeight, sunTurn, hazeFrom, hazeTo;
    }

    /// <summary>
    /// The one place that says how bright the game is. While <see cref="everywhere"/> is on, every scene is a sunny day, so
    /// nothing hides in the dark during development. Turn it off and the dark floors and the campaign's own moods come back.
    /// </summary>
    [CreateAssetMenu(menuName = "LHAN/Daylight")]
    public sealed class DaylightDef : ScriptableObject
    {
        public bool everywhere = true;
        public VolumeProfile grade;
        public DayLook[] looks = new DayLook[0];
    }
}
