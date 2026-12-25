using System.Collections;
using System.Collections.Generic;
using LHAN.Combat;
using UnityEngine;
using UnityEngine.Audio;

namespace LHAN.Audio
{
    public sealed class AudioManager : MonoBehaviour
    {
        private const string MusicResourcesPrefix = "LHAN/Music/";
        private const float PauseAttenuation = 0.31622776f;
        private const float StingDuckAttenuation = 0.25118864f;

        public static AudioManager Instance { get; private set; }

        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.5f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.8f;
        [SerializeField] private AudioMixer mixer;
        private AudioMixerGroup musicGroup, sfxGroup, uiGroup;
        private AudioMixerSnapshot defaultSnapshot, pausedSnapshot, duckSnapshot;

        private AudioSource musicA;
        private AudioSource musicB;
        private AudioSource stingSource;
        private AudioSource loopSfxSource;
        private AudioSource[] sfxSources;
        private AudioSource[] uiSources;
        private AudioLowPassFilter musicFilterA;
        private AudioLowPassFilter musicFilterB;
        private ProcSfx procSfx;
        private MusicDirector musicDirector;
        private readonly HashSet<string> missingMusicWarnings = new HashSet<string>();
        private string currentMusic;
        private AudioSource activeMusic;
        private SfxId? currentLoopSfx;
        private Coroutine transition;
        private Coroutine victorySequence;
        private Coroutine stingRestore;
        private Coroutine filterTransition;
        private int uiSourceIndex;
        private bool paused;

        public MusicDirector Music => musicDirector;
        public string CurrentMusic => currentMusic;
        public int CurrentMusicTimeSamples => activeMusic != null ? activeMusic.timeSamples : 0;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            musicVolume = PlayerPrefs.GetFloat("LHAN.Vol.Music", musicVolume);
            sfxVolume = PlayerPrefs.GetFloat("LHAN.Vol.Sfx", sfxVolume);

            musicA = CreateSource("Music A", false);
            musicB = CreateSource("Music B", false);
            musicA.ignoreListenerPause = true;
            musicB.ignoreListenerPause = true;
            musicFilterA = musicA.gameObject.AddComponent<AudioLowPassFilter>();
            musicFilterB = musicB.gameObject.AddComponent<AudioLowPassFilter>();
            musicFilterA.cutoffFrequency = 22000f;
            musicFilterB.cutoffFrequency = 22000f;

            stingSource = CreateSource("Music Sting", false);
            stingSource.ignoreListenerPause = true;
            stingSource.loop = false;

            sfxSources = new AudioSource[24];
            for (int i = 0; i < sfxSources.Length; i++)
                sfxSources[i] = CreateSource("SFX " + i, true);
            loopSfxSource = sfxSources[sfxSources.Length - 1];
            loopSfxSource.gameObject.name = "SFX Loop";
            uiSources = new AudioSource[4];
            for (int i = 0; i < uiSources.Length; i++)
                uiSources[i] = CreateSource("UI " + i, false);

            SetupMixer();
            procSfx = gameObject.AddComponent<ProcSfx>();
            musicDirector = new MusicDirector(this);
        }

        private float PauseFactor => paused && (mixer == null || pausedSnapshot == null) ? PauseAttenuation : 1f;

        private void SetupMixer()
        {
            if (mixer == null) return;
            musicGroup = FindGroup("Music");
            sfxGroup = FindGroup("Sfx");
            uiGroup = FindGroup("Ui");
            if (musicGroup != null)
            {
                musicA.outputAudioMixerGroup = musicGroup;
                musicB.outputAudioMixerGroup = musicGroup;
                stingSource.outputAudioMixerGroup = musicGroup;
            }
            if (sfxGroup != null)
                foreach (var source in sfxSources) source.outputAudioMixerGroup = sfxGroup;
            if (uiGroup != null)
                foreach (var source in uiSources) source.outputAudioMixerGroup = uiGroup;
            defaultSnapshot = FindSnapshot("Default");
            pausedSnapshot = FindSnapshot("Paused");
            duckSnapshot = FindSnapshot("Duck");
        }

        private AudioMixerGroup FindGroup(string groupName)
        {
            if (mixer == null) return null;
            var groups = mixer.FindMatchingGroups(groupName);
            return groups.Length > 0 ? groups[0] : null;
        }

        private AudioMixerSnapshot FindSnapshot(string snapshotName)
        {
            try { return mixer != null ? mixer.FindSnapshot(snapshotName) : null; }
            catch (System.Exception) { return null; }
        }

        private AudioSource CreateSource(string sourceName, bool spatial)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = !spatial;
            source.spatialBlend = spatial ? 0.8f : 0f;
            if (spatial)
            {
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 2f;
                source.maxDistance = 30f;
            }
            return source;
        }

        public void HandleMusicEvent(MusicEvent musicEvent, int floorIndex = 1, string bossTrackKey = null)
            => musicDirector?.Handle(musicEvent, floorIndex, bossTrackKey);

        /// <summary>
        /// The one switch for ALL sound, music and effects (GDD §5.10, FR-AUD-03). Off until the owner starts the
        /// sound stage. Callers keep sending their events, so turning it on needs no other change.
        /// </summary>
        public static bool SoundEnabled;

        /// <summary>How many times any source was started; lets tests prove silence without an audio device.</summary>
        public int StartedCount { get; private set; }

        internal AudioClip LoadMusic(string key)
        {
            if (!SoundEnabled) return null;
            if (string.IsNullOrEmpty(key)) return null;
            var clip = Resources.Load<AudioClip>(MusicResourcesPrefix + key);
            if (clip == null && missingMusicWarnings.Add(key))
                Debug.LogWarning("[LHAN] Music asset missing at Resources/" + MusicResourcesPrefix + key
                    + "; continuing silently.", this);
            return clip;
        }

        internal void PlayTrack(string key, float fadeOutSeconds, float fadeInSeconds, int startTimeSamples = 0)
        {
            if (victorySequence != null)
            {
                StopCoroutine(victorySequence);
                victorySequence = null;
            }
            if (stingRestore != null)
            {
                StopCoroutine(stingRestore);
                stingRestore = null;
            }

            var clip = LoadMusic(key);
            if (clip == null)
            {
                currentMusic = null;
                if (!Application.isPlaying)
                {
                    if (activeMusic != null) activeMusic.Stop();
                    return;
                }
                FadeOutCurrent(fadeOutSeconds);
                return;
            }

            if (activeMusic != null && currentMusic == key)
            {
                if (!activeMusic.isPlaying) activeMusic.Play();
                return;
            }

            var next = activeMusic == musicA ? musicB : musicA;
            var previous = activeMusic;
            next.Stop();
            next.clip = clip;
            next.loop = true;
            next.timeSamples = Mathf.Clamp(startTimeSamples, 0, Mathf.Max(0, clip.samples - 1));
            next.volume = 0f;
            StartedCount++;
            next.Play();
            currentMusic = key;
            activeMusic = next;
            StartTransition(previous, next, fadeOutSeconds, fadeInSeconds,
                musicVolume * PauseFactor);
        }

        internal IEnumerator PlayVictorySequence()
        {
            var sting = LoadMusic("Sting_Victory");
            if (sting == null)
            {
                victorySequence = null;
                PlayTrack("Music_Victory", 0f, 1f);
                yield break;
            }

            if (transition != null) StopCoroutine(transition);
            transition = FadeOutCurrent(0f);
            stingSource.Stop();
            stingSource.clip = sting;
            stingSource.volume = 1f;
            StartedCount++;
            stingSource.Play();
            yield return new WaitForSecondsRealtime(sting.length);
            stingSource.clip = null;
            victorySequence = null;
            PlayTrack("Music_Victory", 0f, 1f);
        }

        internal void StartVictorySequence()
        {
            if (victorySequence != null) StopCoroutine(victorySequence);
            victorySequence = StartCoroutine(PlayVictorySequence());
        }

        internal void SetPaused(bool shouldPause)
        {
            if (paused == shouldPause) return;
            paused = shouldPause;
            float cutoff = paused ? 800f : 22000f;
            if (filterTransition != null) StopCoroutine(filterTransition);
            filterTransition = StartCoroutine(FadeMusicFilter(cutoff, 0.3f));
            if (mixer != null && pausedSnapshot != null && defaultSnapshot != null)
            {
                // §5.10: pause uses the mixer snapshot Paused (music −10 dB, lowpass 800 Hz).
                (paused ? pausedSnapshot : defaultSnapshot).TransitionTo(0.3f);
                return;
            }
            float targetVolume = musicVolume * (paused ? PauseAttenuation : 1f);
            if (activeMusic != null)
                StartTransition(null, activeMusic, 0.3f, 0.3f, targetVolume);
        }

        private IEnumerator FadeMusicFilter(float targetCutoff, float seconds)
        {
            float startA = musicFilterA.cutoffFrequency;
            float startB = musicFilterB.cutoffFrequency;
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);
                musicFilterA.cutoffFrequency = Mathf.Lerp(startA, targetCutoff, t);
                musicFilterB.cutoffFrequency = Mathf.Lerp(startB, targetCutoff, t);
                yield return null;
            }
            musicFilterA.cutoffFrequency = targetCutoff;
            musicFilterB.cutoffFrequency = targetCutoff;
            filterTransition = null;
        }

        internal void PlaySting(string key)
        {
            var clip = LoadMusic(key);
            if (clip == null) return;
            if (mixer != null && duckSnapshot != null) duckSnapshot.TransitionTo(0.1f);
            else if (activeMusic != null)
                StartTransition(null, activeMusic, 0.2f, 0.2f, musicVolume * StingDuckAttenuation);
            stingSource.Stop();
            stingSource.clip = clip;
            stingSource.volume = 1f;
            StartedCount++;
            stingSource.Play();
            if (stingRestore != null) StopCoroutine(stingRestore);
            stingRestore = StartCoroutine(RestoreAfterSting(clip.length));
        }

        private IEnumerator RestoreAfterSting(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (mixer != null && defaultSnapshot != null)
            {
                if (!paused) defaultSnapshot.TransitionTo(0.2f);
            }
            else if (activeMusic != null && !paused)
                StartTransition(null, activeMusic, 0.2f, 0.2f, musicVolume);
            stingRestore = null;
        }

        private void StartTransition(AudioSource from, AudioSource to, float fadeOut, float fadeIn, float targetVolume)
        {
            if (transition != null) StopCoroutine(transition);
            transition = StartCoroutine(Crossfade(from, to, fadeOut, fadeIn, targetVolume));
        }

        private IEnumerator Crossfade(AudioSource from, AudioSource to, float fadeOutSeconds, float fadeInSeconds,
            float targetVolume)
        {
            float fromVolume = from != null ? from.volume : 0f;
            float toVolume = to != null ? to.volume : 0f;
            float elapsed = 0f;
            float duration = Mathf.Max(fadeOutSeconds, fadeInSeconds);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float outT = fadeOutSeconds <= 0f ? 1f : Mathf.Clamp01(elapsed / fadeOutSeconds);
                float inT = fadeInSeconds <= 0f ? 1f : Mathf.Clamp01(elapsed / fadeInSeconds);
                if (from != null && from.isPlaying)
                    from.volume = Mathf.Lerp(fromVolume, 0f, outT);
                if (to != null && to.isPlaying)
                    to.volume = Mathf.Lerp(toVolume, targetVolume, inT);
                yield return null;
            }

            if (from != null)
            {
                from.Stop();
                from.volume = 0f;
            }
            if (to != null && to.isPlaying) to.volume = targetVolume;
            transition = null;
        }

        private Coroutine FadeOutCurrent(float seconds)
        {
            if (transition != null) StopCoroutine(transition);
            return StartCoroutine(Crossfade(activeMusic, null, seconds, 0f, 0f));
        }

        public void Play(SfxId id, Vector3 position = default)
        {
            if (!SoundEnabled) return;
            var clip = procSfx != null ? procSfx.Get(id) : null;
            if (clip == null) return;
            AudioSource source = null;
            for (int i = 0; i < sfxSources.Length - 1; i++)
            {
                var candidate = sfxSources[i];
                if (!candidate.isPlaying) { source = candidate; break; }
            }
            source ??= sfxSources[0];
            source.transform.position = position == default ? transform.position : position;
            source.volume = sfxVolume;
            float pitchVariation = ProcSfx.GetPitchVariation(id);
            source.pitch = UnityEngine.Random.Range(1f - pitchVariation, 1f + pitchVariation);
            StartedCount++;
            source.PlayOneShot(clip);
        }

        public void PlayUi(AudioClip clip, float volume = 1f)
        {
            if (!SoundEnabled || clip == null) return;
            var source = uiSources[uiSourceIndex++ % uiSources.Length];
            StartedCount++;
            source.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        public void PlayLoop(SfxId id, Vector3 position = default)
        {
            if (!SoundEnabled || procSfx == null || loopSfxSource == null) return;
            if (currentLoopSfx == id && loopSfxSource.isPlaying) return;
            var recipe = ProcSfx.GetRecipe(id);
            loopSfxSource.Stop();
            loopSfxSource.clip = procSfx.Get(id);
            loopSfxSource.loop = recipe.Loop;
            loopSfxSource.transform.position = position == default ? transform.position : position;
            loopSfxSource.volume = sfxVolume;
            loopSfxSource.pitch = 1f;
            currentLoopSfx = id;
            StartedCount++;
            loopSfxSource.Play();
        }

        public void StopLoop(SfxId id)
        {
            if (currentLoopSfx != id || loopSfxSource == null) return;
            loopSfxSource.Stop();
            loopSfxSource.clip = null;
            currentLoopSfx = null;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
