using UnityEditor;

namespace LHAN.EditorTools
{
    /// <summary>
    /// The build commands are greyed out during Play. Rebuilding then saved the running player into its prefab, with the old
    /// hero's model still under the new one.
    /// </summary>
    public static class BuildGuard
    {
        private static bool Stopped => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("LHAN/Build/Rebuild Prefabs", true)] private static bool Prefabs() => Stopped;
        [MenuItem("LHAN/Build/Rebuild Heroes", true)] private static bool Heroes() => Stopped;
        [MenuItem("LHAN/Build/Import Characters", true)] private static bool Characters() => Stopped;
        [MenuItem("LHAN/Build/Rebuild Data Assets", true)] private static bool Data() => Stopped;
        [MenuItem("LHAN/Build/Build All Scenes", true)] private static bool Scenes() => Stopped;
        [MenuItem("LHAN/Build/Rebuild Data + Scenes", true)] private static bool Everything() => Stopped;
    }
}
