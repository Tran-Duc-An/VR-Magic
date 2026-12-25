using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace LHAN.Core
{
    /// <summary>Puts a <see cref="DaylightDef"/> look on the active scene.</summary>
    public static class Daylight
    {
        public const string ResourcePath = "LHAN/Daylight", Courtyard = "courtyard", Battle = "battle";
        private static DaylightDef def;

        public static DaylightDef Def => def != null ? def : def = Resources.Load<DaylightDef>(ResourcePath);
        public static bool Everywhere => Def != null && Def.everywhere;
        public static string Floor(int index) => "floor_" + Mathf.Clamp(index, 1, 3);
        public static string For(SceneId scene) => scene == SceneId.Title || scene == SceneId.Hub ? Courtyard : scene == SceneId.Dungeon ? Floor(1) : Battle;

        /// <summary>Lights the active scene. Does nothing when daylight is switched off.</summary>
        public static bool Show(string id)
        {
            if (!Everywhere) return false;
            int at = Array.FindIndex(Def.looks, l => l.id == id);
            if (at < 0) { Debug.LogError("[LHAN] No daylight look called " + id); return false; }
            var look = Def.looks[at];
            RenderSettings.skybox = look.sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.above;
            RenderSettings.ambientEquatorColor = look.side;
            RenderSettings.ambientGroundColor = look.below;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = look.haze;
            RenderSettings.fogStartDistance = look.hazeFrom;
            RenderSettings.fogEndDistance = look.hazeTo;
            foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (light.type != LightType.Directional) continue;
                light.color = look.sun;
                light.intensity = look.sunPower;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.75f;
                light.transform.rotation = Quaternion.Euler(look.sunHeight, look.sunTurn, 0f);
                RenderSettings.sun = light;
            }
            foreach (var camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (camera.CompareTag("MainCamera")) camera.clearFlags = CameraClearFlags.Skybox;
            if (Def.grade != null)
                foreach (var volume in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (volume.isGlobal) volume.sharedProfile = Def.grade;
            return true;
        }
    }
}
