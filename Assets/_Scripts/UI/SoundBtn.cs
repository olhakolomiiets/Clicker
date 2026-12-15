using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using GoldCards.UI;

public class SoundBtn : MonoBehaviour
{
    [SerializeField]
    private AudioMixer _audioMixer;

    [SerializeField]
    private string _musicGroupName = "Music";

    [SerializeField]
    private AudioMixerSnapshot _defaultAudioMixedSnapshot, _mutedAudioMixerSnapshot;

    [SerializeField]
    private Sprite _soundOffIcon, _soundOnIcon;

    [SerializeField]
    private Image _buttonIconImage;
    [SerializeField]
    private SpriteToggle _spriteToggle;
    private bool _soundToggle = true;
    private bool _isMusicOn;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterMusicRestore()
    {
        SceneManager.sceneLoaded -= RestoreMusicOnSceneLoad;
        SceneManager.sceneLoaded += RestoreMusicOnSceneLoad;
    }

    private static void RestoreMusicOnSceneLoad(Scene scene, LoadSceneMode mode)
    {
        // Settings windows can be inactive when a scene loads.
        foreach (SoundBtn button in FindObjectsByType<SoundBtn>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            button.UpdateMusic();
    }

    private void OnEnable()
    {
        RefreshIcon();
    }

    private void Start()
    {
        UpdateMusic();
    }

    public void ToggleMusic()
    {
        _soundToggle = !_soundToggle;
        _buttonIconImage.sprite = _soundToggle ? _soundOffIcon : _soundOnIcon;
        if (_soundToggle)
            _defaultAudioMixedSnapshot.TransitionTo(0.1f);
        else
            _mutedAudioMixerSnapshot.TransitionTo(0.1f);
    }

    public void SetMusicVolume()
    {
        _isMusicOn = PlayerPrefs.GetInt("music", 0) == 1;
        if (_audioMixer != null)
        {
            float musicVolume;
            if (_isMusicOn)
            {
                musicVolume = -13f;
                PlayerPrefs.SetInt("music", 0);
            }
            else
            {
                musicVolume = -80f;
                PlayerPrefs.SetInt("music", 1);
            }
            _audioMixer.SetFloat(_musicGroupName, musicVolume);
        }
        RefreshIcon();
    }

    private void UpdateMusic()
    {
        RefreshIcon();
        if (_audioMixer != null)
        {
            float musicVolume = _isMusicOn ? -13f : -80f;
            _audioMixer.SetFloat(_musicGroupName, musicVolume);
        }
    }

    private void RefreshIcon()
    {
        _isMusicOn = PlayerPrefs.GetInt("music", 0) != 1;
        if (_buttonIconImage != null)
            _buttonIconImage.sprite = _isMusicOn ? _soundOnIcon : _soundOffIcon;
        if (_spriteToggle != null)
            _spriteToggle.SetIsOnWithoutNotify(_isMusicOn);
    }
}
