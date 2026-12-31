using UnityEngine;
using ChemLabSimV3.Infrastructure.Logging;
using ChemLabSimV3.Services;

namespace ChemLabSimV3.Infrastructure.Audio
{
    /// <summary>Runtime audio adapter used by the production composition root.</summary>
    public class UnityAudioService
    {
        private readonly UnityLogger _logger;
        private GameObject _audioRoot;
        private AudioSource _source;

        public UnityAudioService(UnityLogger logger)
        {
            _logger = logger;
        }

        public void PlayClip(string clipName)
        {
            if (string.IsNullOrWhiteSpace(clipName))
            {
                _logger?.LogWarning("[AudioService] Ignored empty audio clip ID.");
                return;
            }

            AudioClip clip = AudioLibrary.LoadClip(clipName);
            if (clip == null)
            {
                _logger?.LogWarning("[AudioService] Audio clip not found: " + clipName);
                return;
            }

            EnsureAudioSource();
            _source.PlayOneShot(clip);
            _logger?.Log("[AudioService] Playing: " + clipName);
        }

        public void StopAll()
        {
            if (_source != null) _source.Stop();
            _logger?.Log("[AudioService] Stop all");
        }

        private void EnsureAudioSource()
        {
            if (_source != null) return;

            _audioRoot = new GameObject("ChemLabSim_ProductionAudio");
            Object.DontDestroyOnLoad(_audioRoot);
            _source = _audioRoot.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = false;
            _source.spatialBlend = 0f;
        }
    }
}
