using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Music volume, SFX volume, vibration on/off and a Close button.
/// Put this script on its OWN always-active object (NOT on the settings panel), so the saved volumes are applied when the game starts.
/// </summary>
public class SettingsMenu : MonoBehaviour
{
    [Header("Controls (inside the settings panel)")]
    public Slider musicSlider;
    public Slider sfxSlider;
    public Toggle vibrationToggle;
    public Button closeButton;
    [Tooltip("Optional: shows the value, for example 80%")]
    public TMP_Text musicValueText;
    public TMP_Text sfxValueText;

    [Header("Audio that these settings control")]
    [Tooltip("Your background music audio source(s)")]
    public AudioSource[] musicSources;
    [Tooltip("Other sound sources in the scene (the tutorial, arrow and bow sounds already follow the SFX setting by themselves)")]
    public AudioSource[] sfxSources;

    public event System.Action Closed;

    float[] musicBase, sfxBase;

    void Awake()
    {
        musicBase = Capture(musicSources);
        sfxBase = Capture(sfxSources);

        if (musicSlider != null)
        {
            musicSlider.minValue = 0f; musicSlider.maxValue = 1f; musicSlider.wholeNumbers = false;
            musicSlider.onValueChanged.AddListener(v => GameSettings.SetMusicVolume(v));
        }
        if (sfxSlider != null)
        {
            sfxSlider.minValue = 0f; sfxSlider.maxValue = 1f; sfxSlider.wholeNumbers = false;
            sfxSlider.onValueChanged.AddListener(v => GameSettings.SetSfxVolume(v));
        }
        if (vibrationToggle != null)
            vibrationToggle.onValueChanged.AddListener(on => GameSettings.SetVibration(on));
        if (closeButton != null)
            closeButton.onClick.AddListener(() => { GameSettings.Save(); Closed?.Invoke(); });
    }

    void OnEnable() { GameSettings.Changed += OnSettingsChanged; }
    void OnDisable() { GameSettings.Changed -= OnSettingsChanged; }

    void Start()
    {
        ApplyAudio();
        Refresh();
    }

    void OnSettingsChanged()
    {
        ApplyAudio();
        UpdateValueTexts();
    }

    /// <summary>Called when the settings menu opens: puts the saved values on the controls.</summary>
    public void Refresh()
    {
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
        if (vibrationToggle != null) vibrationToggle.SetIsOnWithoutNotify(GameSettings.Vibration);
        UpdateValueTexts();
    }

    void UpdateValueTexts()
    {
        if (musicValueText != null) musicValueText.text = Mathf.RoundToInt(GameSettings.MusicVolume * 100f) + "%";
        if (sfxValueText != null) sfxValueText.text = Mathf.RoundToInt(GameSettings.SfxVolume * 100f) + "%";
    }

    void ApplyAudio()
    {
        Apply(musicSources, musicBase, GameSettings.MusicVolume);
        Apply(sfxSources, sfxBase, GameSettings.SfxVolume);
    }

    static float[] Capture(AudioSource[] sources)
    {
        var values = new float[sources != null ? sources.Length : 0];
        for (int i = 0; i < values.Length; i++)
            values[i] = sources[i] != null ? sources[i].volume : 1f;
        return values;
    }

    static void Apply(AudioSource[] sources, float[] baseVolume, float setting)
    {
        if (sources == null) return;
        for (int i = 0; i < sources.Length; i++)
            if (sources[i] != null) sources[i].volume = baseVolume[i] * setting;
    }
}