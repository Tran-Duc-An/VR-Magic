using UnityEngine;
using UnityEngine.SceneManagement;

namespace LHAN.Core
{
    public enum SceneId { Title, Hub, Dungeon, War_BachDang, War_NhuNguyet, War_ChiLang, War_ThangLong }

    /// <summary>GDD §5.1: marks a content scene and holds its inactive root until Boot is ready.</summary>
    [DefaultExecutionOrder(-900)]
    public sealed class SceneContext : MonoBehaviour
    {
        public SceneId id;
        public GameObject content;

        private void Awake()
        {
            // Pressing Play in a content scene: bring in Boot, which then adopts this scene.
            if (SceneFlow.Instance == null && !SceneFlow.BootLoaded)
                SceneManager.LoadScene(SceneFlow.BootScene, LoadSceneMode.Additive);
        }

        public void Activate()
        {
            if (content != null) content.SetActive(true);
            Daylight.Show(Daylight.For(id));
        }
    }
}
