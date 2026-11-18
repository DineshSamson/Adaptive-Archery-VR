using UnityEngine;

/// <summary>
/// Saved player settings: music volume, SFX volume and controller vibration.
/// Other scripts read these values (GameSettings.SfxVolume, GameSettings.Vibrate ...).
/// </summary>
public static class GameSettings
{
    const string MusicKey = "Settings.MusicVolume";
    const string SfxKey = "Settings.SfxVolume";
    const string VibrationKey = "Settings.Vibration";

    public static float MusicVolume { get; private set; } = 1f;
    public static float SfxVolume { get; private set; } = 1f;
    public static bool Vibration { get; private set; } = true;

    public static event System.Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Load()
    {
        Changed = null;
        MusicVolume = PlayerPrefs.GetFloat(MusicKey, 1f);
        SfxVolume = PlayerPrefs.GetFloat(SfxKey, 1f);
        Vibration = PlayerPrefs.GetInt(VibrationKey, 1) == 1;
    }

    public static void SetMusicVolume(float value)
    {
        MusicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicKey, MusicVolume);
        Changed?.Invoke();
    }

    public static void SetSfxVolume(float value)
    {
        SfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SfxKey, SfxVolume);
        Changed?.Invoke();
    }

    public static void SetVibration(bool on)
    {
        Vibration = on;
        PlayerPrefs.SetInt(VibrationKey, on ? 1 : 0);
        if (!on)
        {
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
        }
        Changed?.Invoke();
    }

    public static void Save() { PlayerPrefs.Save(); }

    /// <summary>Use this instead of OVRInput.SetControllerVibration so the vibration setting is respected.</summary>
    public static void Vibrate(float frequency, float amplitude, OVRInput.Controller controller)
    {
        if (!Vibration) amplitude = 0f;
        OVRInput.SetControllerVibration(frequency, amplitude, controller);
    }
}