using UnityEngine;
using UnityEngine.UI;

public class SettingsPanel : MonoBehaviour
{
    [Header("UI refs")]
    public Slider musicSlider;   // RowMusic/Slider
    public Slider sfxSlider;     // RowSFX/Slider

    public const string KEY_MUSIC = "Knight_MusicVol";
    public const string KEY_SFX = "Knight_SfxVol";
    public const float DefaultVolume = 0.5f;

    void OnEnable()
    {
        // Auto-find sliders if references were cleared
        if (musicSlider == null)
        {
            var r = transform.Find("RowMusic");
            if (r != null) musicSlider = r.GetComponentInChildren<Slider>(true);
        }
        if (sfxSlider == null)
        {
            var r = transform.Find("RowSFX");
            if (r != null) sfxSlider = r.GetComponentInChildren<Slider>(true);
        }

        // Sync UI sliders silently (default 0.5 = 50% middle) WITHOUT touching or mutating currently playing audio!
        float music = PlayerPrefs.GetFloat(KEY_MUSIC, DefaultVolume);
        float sfx = PlayerPrefs.GetFloat(KEY_SFX, DefaultVolume);

        if (musicSlider != null) musicSlider.SetValueWithoutNotify(music);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(sfx);

        Hook(true);
    }

    void OnDisable()
    {
        Hook(false);
        PlayerPrefs.Save();
    }

    void Hook(bool add)
    {
        if (add)
        {
            if (musicSlider != null)
            {
                musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
                musicSlider.onValueChanged.AddListener(OnMusicChanged);
            }
            if (sfxSlider != null)
            {
                sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
                sfxSlider.onValueChanged.AddListener(OnSfxChanged);
            }
        }
        else
        {
            if (musicSlider != null) musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
            if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
        }
    }

    // Only apply volume when the player actually drags the slider
    void OnMusicChanged(float v)
    {
        PlayerPrefs.SetFloat(KEY_MUSIC, v);
        if (AudioManager.Instance != null) AudioManager.Instance.SetMusicVolume(v);
    }

    void OnSfxChanged(float v)
    {
        PlayerPrefs.SetFloat(KEY_SFX, v);
        if (AudioManager.Instance != null) AudioManager.Instance.SetSfxVolume(v);
    }
}
