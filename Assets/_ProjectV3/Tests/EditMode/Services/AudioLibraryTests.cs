using NUnit.Framework;
using UnityEngine;
using ChemLabSimV3.Services;

namespace ChemLabSimV3.Tests.EditMode.Services
{
    public class AudioLibraryTests
    {
        [Test]
        public void EveryRegisteredSoundLoadsAClip()
        {
            foreach (string soundId in AudioLibrary.GetAllSoundIds())
                Assert.IsNotNull(AudioLibrary.LoadClip(soundId), "Missing audio clip for " + soundId);
        }

        [Test]
        public void MissingGrindingAssetUsesCachedGeneratedFallback()
        {
            AudioClip first = AudioLibrary.LoadClip(AudioLibrary.LabGrind);
            AudioClip second = AudioLibrary.LoadClip(AudioLibrary.LabGrind);

            Assert.IsNotNull(first);
            Assert.AreSame(first, second);
            Assert.Greater(first.samples, 0);
        }

        [Test]
        public void UnknownSoundIdDoesNotLoadAClip()
        {
            Assert.IsFalse(AudioLibrary.HasSound("unknown_sound_id"));
            Assert.IsNull(AudioLibrary.LoadClip("unknown_sound_id"));
        }

        [Test]
        public void AudioServicePlaysAndStopsRegisteredSoundsWithoutThrowing()
        {
            var service = new AudioService();
            try
            {
                service.Initialize();
                service.PlayUI(AudioLibrary.UiClick);
                service.PlaySFX(AudioLibrary.LabMix);
                service.PlaySFX(AudioLibrary.ReactionSuccess);
                service.StopAll();
            }
            finally
            {
                service.Dispose();
            }
        }
    }
}
