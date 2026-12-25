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
        private const float FadeSeconds = 0.25f, CardSeconds = 1.1f;

        public CanvasGroup fader;

        public static SceneFlow Instance { get; private set; }
        public static bool BootLoaded => SceneManager.GetSceneByName(BootScene).IsValid();
        public static bool Busy => Instance != null && Instance.IsLoading;

        public SceneContext Context { get; private set; }
        public bool IsLoading { get; private set; }
        private LHAN.UI.LoadingCard card;

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private IEnumerator Start()
        {
            IsLoading = true;
            if (fader != null) card = LHAN.UI.LoadingCard.Create(fader.transform);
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
            // The title and the hub are the same courtyard, so going between them is only a fade.
            var war = id.IsWar() ? LHAN.Campaign.CampaignDef.Load()?.Find(id) : null;
            if (war != null) card?.Set(war.title, war.sides);
            else if (id == SceneId.Dungeon) card?.Set(LHAN.UI.Strings.LoadDungeon, LHAN.UI.Strings.LoadDungeonLine);
            else card?.Set(null, null);
            StartCoroutine(LoadRoutine(id, onReady, war != null || id == SceneId.Dungeon));
            return true;
        }

        /// <summary>Changes the world behind a closed curtain, without a scene load: the next floor, or the same run again.</summary>
        public static void Curtain(Action change, string title, string line = null)
        {
            if (Instance == null) { change(); return; }
            if (Instance.IsLoading) return;
            Instance.card?.Set(title, line);
            Instance.StartCoroutine(Instance.CurtainRoutine(change));
        }

        private IEnumerator CurtainRoutine(Action change)
        {
            IsLoading = true;
            yield return Fade(0f, 1f);
            float until = Time.unscaledTime + CardSeconds;
            card?.Progress(0.4f);
            yield return null;
            change();
            card?.Progress(1f);
            while (Time.unscaledTime < until) yield return null;
            yield return Fade(1f, 0f);
            IsLoading = false;
        }

        private IEnumerator LoadRoutine(SceneId id, Action onReady, bool withCard)
        {
            IsLoading = true;
            yield return Fade(fader != null ? fader.alpha : 0f, 1f);
            float until = Time.unscaledTime + (withCard ? CardSeconds : 0f);
            if (Context != null)
            {
                var old = Context.gameObject.scene;
                Context = null;
                yield return SceneManager.UnloadSceneAsync(old);
                yield return Resources.UnloadUnusedAssets();
            }
            card?.Progress(0.2f);
            var loading = SceneManager.LoadSceneAsync(id.ToString(), LoadSceneMode.Additive);
            while (!loading.isDone) { card?.Progress(0.2f + loading.progress * 0.6f); yield return null; }
            var scene = SceneManager.GetSceneByName(id.ToString());
            SceneManager.SetActiveScene(scene);
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent(out SceneContext context)) Context = context;
            Time.timeScale = 1f;
            Context?.Activate();
            onReady?.Invoke();
            card?.Progress(1f);
            while (Time.unscaledTime < until) yield return null;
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
