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
        public void RecordedGrindingAssetLoadsAndIsCached()
        {
            AudioClip first = AudioLibrary.LoadClip(AudioLibrary.LabGrind);
            AudioClip second = AudioLibrary.LoadClip(AudioLibrary.LabGrind);

            Assert.IsNotNull(first);
            Assert.AreSame(first, second);
            Assert.Greater(first.samples, 0);
        }

        [Test]
        public void RecordedPhysicalSoundAssetsAreRegistered()
        {
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabMix));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabStir));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabGrind));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabPour));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabFizz));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabSizzle));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabGasRelease));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabBoilingLoop));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabSimmerLoop));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabFireLoop));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabGrind));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabHeatOn));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabHeatOff));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabRecordedPour));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabRecordedFizz));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabRecordedGas));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabRecordedStir));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.LabRecordedSizzle));
            Assert.IsNotNull(AudioLibrary.LoadClip(AudioLibrary.ReactionExplosion));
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
