using UnityEngine;
using UnityEngine.UI;

public class SettingMenuController : MonoBehaviour
{
    [Header("Sliders (Canvas UI)")]
    public Slider musicSlider;
    public Slider sfxSlider;

    [Header("Toggles")]
    public Toggle leaderboardToggle;

    private const string MUSIC_VOLUME_KEY = "MusicVolume";
    private const string SFX_VOLUME_KEY = "SFXVolume";
    private const string LEADERBOARD_ENABLED_KEY = "ShowLeaderboard";

    void Start()
    {
        // Đọc volume từ PlayerPrefs
        float musicVol = PlayerPrefs.GetFloat(MUSIC_VOLUME_KEY, 1f);
        float sfxVol = PlayerPrefs.GetFloat(SFX_VOLUME_KEY, 1f);
        bool leaderboardEnabled = PlayerPrefs.GetInt(LEADERBOARD_ENABLED_KEY, 1) == 1;

        if (musicSlider != null)
        {
            musicSlider.value = musicVol;
            musicSlider.onValueChanged.AddListener(OnMusicSliderChanged);
        }
        if (sfxSlider != null)
        {
            sfxSlider.value = sfxVol;
            sfxSlider.onValueChanged.AddListener(OnSFXSliderChanged);
        }

        if (leaderboardToggle != null)
        {
            leaderboardToggle.SetIsOnWithoutNotify(leaderboardEnabled);
            leaderboardToggle.onValueChanged.AddListener(OnLeaderboardToggleChanged);
        }

        // Áp dụng giá trị cho SoundManager
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.SetMusicVolume(musicVol);
            SoundManager.Instance.SetSFXVolume(sfxVol);
        }
    }

    void OnDestroy()
    {
        if (musicSlider != null)
            musicSlider.onValueChanged.RemoveListener(OnMusicSliderChanged);
        if (sfxSlider != null)
            sfxSlider.onValueChanged.RemoveListener(OnSFXSliderChanged);
        if (leaderboardToggle != null)
            leaderboardToggle.onValueChanged.RemoveListener(OnLeaderboardToggleChanged);
    }

    private void OnMusicSliderChanged(float value)
    {
        PlayerPrefs.SetFloat(MUSIC_VOLUME_KEY, value);
        PlayerPrefs.Save();
        if (SoundManager.Instance != null)
            SoundManager.Instance.SetMusicVolume(value);
    }

    private void OnSFXSliderChanged(float value)
    {
        PlayerPrefs.SetFloat(SFX_VOLUME_KEY, value);
        PlayerPrefs.Save();
        if (SoundManager.Instance != null)
            SoundManager.Instance.SetSFXVolume(value);
    }

    private void OnLeaderboardToggleChanged(bool enabled)
    {
        PlayerPrefs.SetInt(LEADERBOARD_ENABLED_KEY, enabled ? 1 : 0);
        PlayerPrefs.Save();

        if (NetworkLeaderboardManager.Instance != null)
        {
            NetworkLeaderboardManager.Instance.ToggleLeaderboardVisible(enabled);
        }
    }
}
