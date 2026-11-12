using NUnit.Framework;
using UnityEngine;

namespace BlockBlast.Features.GameFlow.Navigation.Test
{
    [TestFixture]
    public class SoundAudioMixerManagerTest
    {
        [Test]
        public void GetChannelMaxDb_ForBgmAndSfx_ReturnsMinus6Db()
        {
            Assert.AreEqual(-6f, SoundAudioMixerManager.GetChannelMaxDb(AudioChannels.BGMusicVolume), 0.001f);
            Assert.AreEqual(-6f, SoundAudioMixerManager.GetChannelMaxDb(AudioChannels.SoundFXVolume), 0.001f);
        }

        [Test]
        public void GetChannelMaxDb_ForMaster_ReturnsZeroDb()
        {
            Assert.AreEqual(0f, SoundAudioMixerManager.GetChannelMaxDb(AudioChannels.MasterVolume), 0.001f);
        }

        [Test]
        public void NormalizedVolumeToDb_WhenMax_ReturnsChannelMaxCeiling()
        {
            float bgmDb = SoundAudioMixerManager.NormalizedVolumeToDb(AudioChannels.BGMusicVolume, 1.0f);
            float sfxDb = SoundAudioMixerManager.NormalizedVolumeToDb(AudioChannels.SoundFXVolume, 1.0f);
            float masterDb = SoundAudioMixerManager.NormalizedVolumeToDb(AudioChannels.MasterVolume, 1.0f);

            Assert.AreEqual(-6f, bgmDb, 0.001f);
            Assert.AreEqual(-6f, sfxDb, 0.001f);
            Assert.AreEqual(0f, masterDb, 0.001f);
        }

        [Test]
        public void NormalizedVolumeToDb_WhenMuteOrNearZero_ReturnsMinus80Db()
        {
            float bgmZero = SoundAudioMixerManager.NormalizedVolumeToDb(AudioChannels.BGMusicVolume, 0.0f);
            float bgmNearZero = SoundAudioMixerManager.NormalizedVolumeToDb(AudioChannels.BGMusicVolume, 0.00005f);

            Assert.AreEqual(-80f, bgmZero, 0.001f);
            Assert.AreEqual(-80f, bgmNearZero, 0.001f);
        }

        [Test]
        public void NormalizedVolumeToDb_WhenDefaultSubChannelVolume_MapsToMinus8Db()
        {
            float defaultNormalized = 0.7943282f;
            float bgmDb = SoundAudioMixerManager.NormalizedVolumeToDb(AudioChannels.BGMusicVolume, defaultNormalized);
            float sfxDb = SoundAudioMixerManager.NormalizedVolumeToDb(AudioChannels.SoundFXVolume, defaultNormalized);

            Assert.AreEqual(-8f, bgmDb, 0.01f);
            Assert.AreEqual(-8f, sfxDb, 0.01f);
        }

        [Test]
        public void DbToNormalizedVolume_WhenMinus8Db_MapsToDefaultSubChannelNormalized()
        {
            float bgmNormalized = SoundAudioMixerManager.DbToNormalizedVolume(AudioChannels.BGMusicVolume, -8f);
            float sfxNormalized = SoundAudioMixerManager.DbToNormalizedVolume(AudioChannels.SoundFXVolume, -8f);

            Assert.AreEqual(0.7943282f, bgmNormalized, 0.001f);
            Assert.AreEqual(0.7943282f, sfxNormalized, 0.001f);
        }

        [Test]
        public void DbToNormalizedVolume_WhenAtOrBelowMinus80Db_ReturnsZero()
        {
            float bgmMute = SoundAudioMixerManager.DbToNormalizedVolume(AudioChannels.BGMusicVolume, -80f);
            float bgmLower = SoundAudioMixerManager.DbToNormalizedVolume(AudioChannels.BGMusicVolume, -100f);

            Assert.AreEqual(0f, bgmMute, 0.001f);
            Assert.AreEqual(0f, bgmLower, 0.001f);
        }

        [TestCase(0.0f)]
        [TestCase(0.1f)]
        [TestCase(0.25f)]
        [TestCase(0.5f)]
        [TestCase(0.7943282f)]
        [TestCase(0.9f)]
        [TestCase(1.0f)]
        public void RoundTripConversion_PreservesNormalizedValue(float inputNormalized)
        {
            float db = SoundAudioMixerManager.NormalizedVolumeToDb(AudioChannels.BGMusicVolume, inputNormalized);
            float restored = SoundAudioMixerManager.DbToNormalizedVolume(AudioChannels.BGMusicVolume, db);

            Assert.AreEqual(inputNormalized, restored, 0.002f);
        }
    }
}
