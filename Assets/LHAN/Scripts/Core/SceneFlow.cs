using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LHAN.Core
{
    /// <summary>GDD §5.1: the only code that loads or unloads a scene.</summary>
    public sealed class SceneFlow : MonoBehaviour
    {
        public const string BootScene = "Boot";
        public const int EditorSeed = 12345;
        private const float FadeSeconds = 0.2f;

        public CanvasGroup fader;

        public static SceneFlow Instance { get; private set; }
        public static bool BootLoaded => SceneManager.GetSceneByName(BootScene).IsValid();
        public static bool Busy => Instance != null && Instance.IsLoading;

        public SceneContext Context { get; private set; }
        public bool IsLoading { get; private set; }

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private IEnumerator Start()
        {
            IsLoading = true;
            SetFade(1f);
            yield return null; // every Boot service has run Start
            var adopted = FindFirstObjectByType<SceneContext>(FindObjectsInactive.Include);
            if (adopted == null)
            {
                IsLoading = false;
                Load(SceneId.Title, () => RunManager.Instance?.ShowTitle());
                yield break;
            }
            Context = adopted;
            SceneManager.SetActiveScene(adopted.gameObject.scene);
            adopted.Activate();
            RunManager.Instance?.AdoptScene(adopted.id);
            yield return Fade(1f, 0f);
            IsLoading = false;
        }

        /// <summary>Returns false if a load is already running.</summary>
        public bool Load(SceneId id, Action onReady)
        {
            if (IsLoading) return false;
            StartCoroutine(LoadRoutine(id, onReady));
            return true;
        }

        private IEnumerator LoadRoutine(SceneId id, Action onReady)
        {
            IsLoading = true;
            yield return Fade(fader != null ? fader.alpha : 0f, 1f);
            if (Context != null)
            {
                var old = Context.gameObject.scene;
                Context = null;
                yield return SceneManager.UnloadSceneAsync(old);
                yield return Resources.UnloadUnusedAssets();
            }
            yield return SceneManager.LoadSceneAsync(id.ToString(), LoadSceneMode.Additive);
            var scene = SceneManager.GetSceneByName(id.ToString());
            SceneManager.SetActiveScene(scene);
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent(out SceneContext context)) Context = context;
            Time.timeScale = 1f;
            Context?.Activate();
            onReady?.Invoke();
            yield return Fade(1f, 0f);
            IsLoading = false;
        }

        private IEnumerator Fade(float from, float to)
        {
            for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
            {
                SetFade(Mathf.Lerp(from, to, t / FadeSeconds));
                yield return null;
            }
            SetFade(to);
        }

        private void SetFade(float alpha)
        {
            if (fader == null) return;
            fader.alpha = alpha;
            fader.blocksRaycasts = alpha > 0f;
        }
    }
}
