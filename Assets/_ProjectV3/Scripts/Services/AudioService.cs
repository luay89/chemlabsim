// ChemLabSim v3 — Audio Service
// Centralized runtime playback for reaction, laboratory and UI sound effects.

using System.Collections.Generic;
using UnityEngine;

namespace ChemLabSimV3.Services
{
    public class AudioService : IService
    {
        private const int InitialPoolSize = 8;
        private readonly List<AudioSource> sources = new List<AudioSource>();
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
            if (audioRoot != null)
            {
                if (UnityEngine.Application.isPlaying) Object.Destroy(audioRoot);
                else Object.DestroyImmediate(audioRoot);
            }
            sources.Clear();
            audioRoot = null;
            initialized = false;
        }

        public void PlaySFX(string soundId, float volume = 1f) => Play(soundId, volume, sfxVolume);
        public void PlayUI(string uiSoundId) => Play(uiSoundId, 1f, uiVolume);

        public void StopAll()
        {
            for (int i = 0; i < sources.Count; i++)
                if (sources[i] != null) sources[i].Stop();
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
                if (sources[i] != null && !sources[i].isPlaying) return sources[i];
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
