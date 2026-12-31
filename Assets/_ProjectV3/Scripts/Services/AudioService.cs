// ChemLabSim v3 — centralized one-shot and state-driven loop audio.
// Loops are keyed by physical state (boiling, simmering, burning), not by UI button presses.

using System.Collections.Generic;
using UnityEngine;

namespace ChemLabSimV3.Services
{
    public class AudioService : IService
    {
        private const int InitialPoolSize = 8;
        private readonly List<AudioSource> sources = new List<AudioSource>();
        private readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>();
        private GameObject audioRoot;
        private float masterVolume = 1f;
        private float sfxVolume = 1f;
        private float uiVolume = 1f;
        private bool initialized;

        public void Initialize()
        {
            if (initialized) return;
            audioRoot = new GameObject("ChemLabSim_AudioService");
            if (UnityEngine.Application.isPlaying) Object.DontDestroyOnLoad(audioRoot);
            for (int i = 0; i < InitialPoolSize; i++) CreateSource();
            initialized = true;
            Debug.Log("[AudioService] Initialized with " + sources.Count + " playback sources.");
        }

        public void Dispose()
        {
            StopAll();
            if (audioRoot != null)
            {
                if (UnityEngine.Application.isPlaying) Object.Destroy(audioRoot);
                else Object.DestroyImmediate(audioRoot);
            }
            sources.Clear();
            loops.Clear();
            audioRoot = null;
            initialized = false;
        }

        public void PlaySFX(string soundId, float volume = 1f) => Play(soundId, volume, sfxVolume);
        public void PlayUI(string uiSoundId) => Play(uiSoundId, 1f, uiVolume);

        /// <summary>Starts or updates a loop while its physical state remains active.</summary>
        public void PlayLoop(string soundId, float volume = 1f)
        {
            if (string.IsNullOrEmpty(soundId)) return;
            if (!initialized) Initialize();
            AudioClip clip = AudioLibrary.LoadClip(soundId);
            if (clip == null) return;

            if (!loops.TryGetValue(soundId, out AudioSource source) || source == null)
            {
                source = CreateSource();
                source.loop = true;
                source.clip = clip;
                loops[soundId] = source;
            }
            else if (source.clip != clip)
            {
                source.Stop();
                source.clip = clip;
            }

            source.volume = Mathf.Clamp01(volume) * sfxVolume * masterVolume;
            if (!source.isPlaying) source.Play();
        }

        /// <summary>Stops a state loop when the corresponding physical state ends.</summary>
        public void StopLoop(string soundId)
        {
            if (string.IsNullOrEmpty(soundId) || !loops.TryGetValue(soundId, out AudioSource source)) return;
            if (source != null)
            {
                source.Stop();
                source.loop = false;
                source.clip = null;
            }
            loops.Remove(soundId);
        }

        public void StopAll()
        {
            for (int i = 0; i < sources.Count; i++)
            {
                if (sources[i] == null) continue;
                sources[i].Stop();
                sources[i].loop = false;
                sources[i].clip = null;
            }
            loops.Clear();
        }

        public void SetMasterVolume(float value) => masterVolume = Mathf.Clamp01(value);
        public void SetSFXVolume(float value) => sfxVolume = Mathf.Clamp01(value);
        public void SetUIVolume(float value) => uiVolume = Mathf.Clamp01(value);
        public float MasterVolume => masterVolume;
        public float SFXVolume => sfxVolume;
        public float UIVolume => uiVolume;

        private void Play(string soundId, float requestedVolume, float categoryVolume)
        {
            if (!initialized) Initialize();
            AudioClip clip = AudioLibrary.LoadClip(soundId);
            if (clip == null)
            {
                Debug.LogWarning("[AudioService] Audio clip not found for ID: " + soundId);
                return;
            }
            AudioSource source = GetAvailableSource();
            source.PlayOneShot(clip, Mathf.Clamp01(requestedVolume) * categoryVolume * masterVolume);
        }

        private AudioSource GetAvailableSource()
        {
            for (int i = 0; i < sources.Count; i++)
            {
                AudioSource candidate = sources[i];
                if (candidate == null || candidate.isPlaying || candidate.loop) continue;
                return candidate;
            }
            return CreateSource();
        }

        private AudioSource CreateSource()
        {
            if (audioRoot == null)
            {
                audioRoot = new GameObject("ChemLabSim_AudioService");
                if (UnityEngine.Application.isPlaying) Object.DontDestroyOnLoad(audioRoot);
            }
            AudioSource source = audioRoot.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            sources.Add(source);
            return source;
        }
    }
}
