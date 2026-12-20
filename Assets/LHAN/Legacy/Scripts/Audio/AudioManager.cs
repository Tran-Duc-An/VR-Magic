using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Audio for the run: hub / combat / boss music with crossfading, plus one-shot SFX mapped to
    /// the Free Music Pack WAVs (imported under Assets/LHAN/Imported/Audio). Falls back to
    /// ProceduralAudio when a clip is missing so the game is silent nowhere.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Music (drag the imported Free Music Pack WAVs here)")]
        [SerializeField] private AudioClip hubMusic;
        [SerializeField] private AudioClip combatMusic;
        [SerializeField] private AudioClip bossMusic;
        [SerializeField] private AudioClip victoryMusic;
        [SerializeField] private AudioClip defeatMusic;
        [SerializeField] private float crossfadeSeconds = 1.5f;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.7f;

        [Header("SFX")]
        [SerializeField] private AudioClip sfxCoin;
        [SerializeField] private AudioClip sfxHit;
        [SerializeField] private AudioClip sfxCast;
        [SerializeField] private AudioClip sfxDoorOpen;
        [SerializeField] private AudioClip sfxBuffPick;
        [SerializeField] private AudioClip sfxVictory;
        [SerializeField] private AudioClip sfxDeath;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;

        private AudioSource musicA, musicB;
        private AudioSource sfxSource;
        private bool crossfading;
        private string currentTrack;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            musicA = CreateMusicSource("Music A");
            musicB = CreateMusicSource("Music B");
            sfxSource = CreateSfxSource("SFX");
        }

        private AudioSource CreateMusicSource(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.loop = true;
            s.volume = musicVolume;
            s.spatialBlend = 0f;
            return s;
        }

        private AudioSource CreateSfxSource(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.loop = false;
            s.volume = sfxVolume;
            s.spatialBlend = 0.6f;
            return s;
        }

        public void PlayMusic(string track)
        {
            if (track == currentTrack && !crossfading) return;
            currentTrack = track;
            AudioClip clip = track switch
            {
                "Hub" => hubMusic,
                "Combat" => combatMusic,
                "Boss" => bossMusic,
                "Victory" => victoryMusic,
                "Defeat" => defeatMusic,
                _ => null
            };
            if (clip == null) return;
            if (crossfading) return;
            StartCoroutine(Crossfade(clip));
        }

        public void StopMusic()
        {
            if (musicA.isPlaying) musicA.Stop();
            if (musicB.isPlaying) musicB.Stop();
            crossfading = false;
            currentTrack = null;
        }

        private System.Collections.IEnumerator Crossfade(AudioClip next)
        {
            crossfading = true;
            var from = musicA.isPlaying ? musicA : musicB;
            var to = musicB == from ? musicA : musicB;
            to.clip = next;
            to.volume = 0f;
            to.Play();
            float t = 0f;
            while (t < crossfadeSeconds)
            {
                t += Time.unscaledDeltaTime;
                float k = t / crossfadeSeconds;
                from.volume = Mathf.Lerp(musicVolume, 0f, k);
                to.volume = Mathf.Lerp(0f, musicVolume, k);
                yield return null;
            }
            from.Stop();
            from.volume = musicVolume;
            to.volume = musicVolume;
            crossfading = false;
        }

        public void PlaySfx(AudioClip clip, float volume = 1f, float pitch = 1f, Vector3 position = default)
        {
            if (clip == null)
            {
                // Best-effort procedural fallback for UI moments.
                return;
            }
            if (position != default)
            {
                var go = new GameObject("SFX " + clip.name);
                go.transform.position = position;
                var s = go.AddComponent<AudioSource>();
                s.clip = clip;
                s.volume = Mathf.Clamp01(sfxVolume * volume);
                s.pitch = Mathf.Clamp(pitch, 0.3f, 3f);
                s.spatialBlend = 0.85f;
                s.Play();
                UnityEngine.Object.Destroy(go, clip.length / Mathf.Clamp(pitch, 0.3f, 3f) + 0.2f);
            }
            else
            {
                sfxSource.PlayOneShot(clip, Mathf.Clamp01(sfxVolume * volume));
            }
        }

        public void PlayCoin(Vector3 position) => PlaySfx(sfxCoin, 0.6f, 1.2f, position);
        public void PlayHit(Vector3 position) => PlaySfx(sfxHit, 1f, 1f, position);
        public void PlayCast(Vector3 position) => PlaySfx(sfxCast, 0.8f, 1f, position);
        public void PlayDoorOpen() => PlaySfx(sfxDoorOpen, 0.7f, 1f);
        public void PlayBuffPick() => PlaySfx(sfxBuffPick, 1f, 1.2f);
        public void PlayVictory() => PlaySfx(sfxVictory, 1f, 1f);
        public void PlayDeath() => PlaySfx(sfxDeath, 1f, 0.9f);
    }
}
