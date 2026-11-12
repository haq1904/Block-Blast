using UnityEngine;
using UnityEngine.Audio;

public enum AudioChannels
{
    MasterVolume,
    SoundFXVolume,
    BGMusicVolume
}

public class SoundAudioMixerManager : MonoBehaviour, IAudioMixerService
{
    private const string MasterVolumeParam = "masterVolume";
    private const string BgmVolumeParam = "bgmVolume";
    private const string SoundFxVolumeParam = "soundFXVolume";
    private const float MinDb = -80f;
    private const float MasterMaxDb = 0f;
    public const float SubChannelMaxDb = -6f;
    public const float DefaultSubChannelDb = -8f;

    [SerializeField] private AudioMixer audioMixer;

    private void Awake()
    {
        ServiceLocator.Register<IAudioMixerService>(this);
        DontDestroyOnLoad(gameObject);
        InitializeChannelDefaults();
    }

    private void Start()
    {
        InitializeChannelDefaults();
    }

    private void OnDestroy()
    {
        ServiceLocator.Unregister<IAudioMixerService>();
    }

    private void InitializeChannelDefaults()
    {
        if (audioMixer == null)
        {
            return;
        }

        if (!audioMixer.GetFloat(BgmVolumeParam, out float currentBgm) || currentBgm > SubChannelMaxDb)
        {
            audioMixer.SetFloat(BgmVolumeParam, DefaultSubChannelDb);
        }

        if (!audioMixer.GetFloat(SoundFxVolumeParam, out float currentSfx) || currentSfx > SubChannelMaxDb)
        {
            audioMixer.SetFloat(SoundFxVolumeParam, DefaultSubChannelDb);
        }
    }

    public static float GetChannelMaxDb(AudioChannels channel)
    {
        switch (channel)
        {
            case AudioChannels.BGMusicVolume:
            case AudioChannels.SoundFXVolume:
                return SubChannelMaxDb;
            case AudioChannels.MasterVolume:
            default:
                return MasterMaxDb;
        }
    }

    public static float NormalizedVolumeToDb(AudioChannels channel, float normalizedVolume)
    {
        float clamped = Mathf.Clamp01(normalizedVolume);
        if (clamped <= 0.0001f)
        {
            return MinDb;
        }

        float maxDb = GetChannelMaxDb(channel);
        return Mathf.Max(MinDb, maxDb + Mathf.Log10(clamped) * 20f);
    }

    public static float DbToNormalizedVolume(AudioChannels channel, float dbValue)
    {
        if (dbValue <= MinDb)
        {
            return 0f;
        }

        float maxDb = GetChannelMaxDb(channel);
        return Mathf.Clamp01(Mathf.Pow(10f, (dbValue - maxDb) / 20f));
    }

    public void SetChannelVolume(AudioChannels channel, float normalizedVolume)
    {
        if (audioMixer == null)
        {
            return;
        }

        string paramName = GetParameterName(channel);
        if (string.IsNullOrEmpty(paramName))
        {
            return;
        }

        float dbValue = NormalizedVolumeToDb(channel, normalizedVolume);
        audioMixer.SetFloat(paramName, dbValue);
    }

    public float GetChannelVolume(AudioChannels channel)
    {
        if (audioMixer == null)
        {
            return channel == AudioChannels.MasterVolume ? 1f : DbToNormalizedVolume(channel, DefaultSubChannelDb);
        }

        string paramName = GetParameterName(channel);
        if (string.IsNullOrEmpty(paramName) || !audioMixer.GetFloat(paramName, out float dbValue))
        {
            return channel == AudioChannels.MasterVolume ? 1f : DbToNormalizedVolume(channel, DefaultSubChannelDb);
        }

        if ((channel == AudioChannels.BGMusicVolume || channel == AudioChannels.SoundFXVolume) && dbValue > SubChannelMaxDb)
        {
            dbValue = DefaultSubChannelDb;
            audioMixer.SetFloat(paramName, dbValue);
        }

        return DbToNormalizedVolume(channel, dbValue);
    }

    private static string GetParameterName(AudioChannels channel)
    {
        switch (channel)
        {
            case AudioChannels.MasterVolume:
                return MasterVolumeParam;
            case AudioChannels.BGMusicVolume:
                return BgmVolumeParam;
            case AudioChannels.SoundFXVolume:
                return SoundFxVolumeParam;
            default:
                return null;
        }
    }
}
