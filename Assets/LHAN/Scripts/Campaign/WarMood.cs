using System;
using UnityEngine;

namespace LHAN.Campaign
{
    /// <summary>Light and mist for one part of a battle. The day moves on as the player does.</summary>
    [Serializable]
    public struct WarMood
    {
        public Color mist, sun, sky, side, ground;
        public float mistDensity, sunPower, sunHeight, sunTurn;

        public static WarMood Mix(in WarMood a, in WarMood b, float t) => new WarMood
        {
            mist = Color.Lerp(a.mist, b.mist, t), sun = Color.Lerp(a.sun, b.sun, t), sky = Color.Lerp(a.sky, b.sky, t),
            side = Color.Lerp(a.side, b.side, t), ground = Color.Lerp(a.ground, b.ground, t),
            mistDensity = Mathf.Lerp(a.mistDensity, b.mistDensity, t), sunPower = Mathf.Lerp(a.sunPower, b.sunPower, t),
            sunHeight = Mathf.Lerp(a.sunHeight, b.sunHeight, t), sunTurn = Mathf.LerpAngle(a.sunTurn, b.sunTurn, t)
        };

        public void Show(Light light, Camera camera)
        {
            RenderSettings.fogColor = mist;
            RenderSettings.fogDensity = mistDensity;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = side;
            RenderSettings.ambientGroundColor = ground;
            if (light != null)
            {
                light.color = sun;
                light.intensity = sunPower;
                light.transform.rotation = Quaternion.Euler(sunHeight, sunTurn, 0f);
            }
            if (camera != null) camera.backgroundColor = mist;
        }
    }
}
