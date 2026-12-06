using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<AudioManager>();
            }
            return _instance;
        }
        private set => _instance = value;
    }
    private static AudioManager _instance;

    [Header("Audio Sources")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource sfxSource;

    [Header("Audio Clips")]
    public AudioClip backgroundMusic;
    public AudioClip bossMusic;
    public AudioClip jump;
    public AudioClip run;
    public AudioClip die;
    public AudioClip hit;
    public AudioClip atack;
    public AudioClip win;
    public AudioClip takecoin;

    [Header("Master Volumes")]
    [Range(0f, 1f)] public float masterMusicVolume = 1f;
    [Range(0f, 1f)] public float masterSfxVolume = 1f;

    [Header("SFX Volumes (per sound)")]
    [Range(0f, 1f)] public float jumpVol = 1f;
    [Range(0f, 1f)] public float runVol = 0.6f;
    [Range(0f, 1f)] public float dieVol = 1f;
    [Range(0f, 1f)] public float hitVol = 0.8f;
    [Range(0f, 1f)] public float attackVol = 0.9f;
    [Range(0f, 1f)] public float winVol = 1f;
    [Range(0f, 1f)] public float coinVol = 0.7f;

    private Coroutine musicTransitionCoroutine;
    private bool isBossMusicActive;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoEnsureAudioManager()
    {
        if (Instance == null)
        {
            var go = new GameObject("AudioManager");
            _instance = go.AddComponent<AudioManager>();
        }
        else
        {
            _instance.EnsureGameBgmPlaying();
        }
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);

        // Ensure AudioSources exist even when spawned directly in Map 1/2/3
        if (musicSource == null)
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
        }
        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f;
        }

        // Load global looping BGM & Boss BGM from Resources/Audio/
        var loadedBgm = Resources.Load<AudioClip>("Audio/game_bgm");
        if (loadedBgm != null) backgroundMusic = loadedBgm;
        var loadedBossBgm = Resources.Load<AudioClip>("Audio/boss_bgm");
        if (loadedBossBgm != null) bossMusic = loadedBossBgm;

        // Load saved volumes (default 50% = 0.5f matching the Setting slider middle position)
        masterMusicVolume = PlayerPrefs.GetFloat(SettingsPanel.KEY_MUSIC, SettingsPanel.DefaultVolume);
        masterSfxVolume = PlayerPrefs.GetFloat(SettingsPanel.KEY_SFX, SettingsPanel.DefaultVolume);

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (_instance == this)
            SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (musicTransitionCoroutine != null)
        {
            StopCoroutine(musicTransitionCoroutine);
            musicTransitionCoroutine = null;
        }
        isBossMusicActive = false;
        EnsureGameBgmPlaying();
    }

    private void Start()
    {
        EnsureGameBgmPlaying();
    }

    /// <summary>
    /// Smoothly fades out & stops the normal game BGM, then starts the looping Boss BGM.
    /// Safe to call multiple times (e.g., Phase 1 -> Phase 2) without restarting the track.
    /// </summary>
    public void StartBossMusic(float fadeOutGameDur = 0.85f, float fadeInBossDur = 0.65f)
    {
        if (musicSource == null) return;
        if (bossMusic == null) bossMusic = Resources.Load<AudioClip>("Audio/boss_bgm");
        if (bossMusic == null) return;
        if (isBossMusicActive && musicSource.clip == bossMusic && musicSource.isPlaying) return;

        isBossMusicActive = true;
        if (musicTransitionCoroutine != null) StopCoroutine(musicTransitionCoroutine);
        musicTransitionCoroutine = StartCoroutine(TransitionToBossMusicRoutine(fadeOutGameDur, fadeInBossDur));
    }

    /// <summary>
    /// Smoothly fades out and stops the Boss BGM completely when the Boss is defeated.
    /// </summary>
    public void StopBossMusicFadeOut(float fadeOutDur = 1.8f)
    {
        if (musicSource == null || !isBossMusicActive) return;
        isBossMusicActive = false;
        if (musicTransitionCoroutine != null) StopCoroutine(musicTransitionCoroutine);
        musicTransitionCoroutine = StartCoroutine(FadeOutAndStopRoutine(fadeOutDur));
    }

    private IEnumerator TransitionToBossMusicRoutine(float fadeOutDur, float fadeInDur)
    {
        // 1. Fade out and stop normal game BGM
        if (musicSource.isPlaying && musicSource.volume > 0.001f)
        {
            float startVol = musicSource.volume;
            float t = 0f;
            while (t < fadeOutDur)
            {
                t += Time.unscaledDeltaTime;
                musicSource.volume = Mathf.Lerp(startVol, 0f, Mathf.Clamp01(t / fadeOutDur));
                yield return null;
            }
        }
        musicSource.Stop();
        musicSource.volume = 0f;

        // 2. Start Boss BGM looping & fade in smoothly
        musicSource.clip = bossMusic;
        musicSource.loop = true;
        musicSource.Play();

        float tIn = 0f;
        while (tIn < fadeInDur)
        {
            tIn += Time.unscaledDeltaTime;
            musicSource.volume = Mathf.Lerp(0f, masterMusicVolume, Mathf.Clamp01(tIn / fadeInDur));
            yield return null;
        }
        musicSource.volume = masterMusicVolume;
        musicTransitionCoroutine = null;
    }

    private IEnumerator FadeOutAndStopRoutine(float fadeOutDur)
    {
        float startVol = musicSource.volume;
        float t = 0f;
        while (t < fadeOutDur)
        {
            t += Time.unscaledDeltaTime;
            musicSource.volume = Mathf.Lerp(startVol, 0f, Mathf.Clamp01(t / fadeOutDur));
            yield return null;
        }
        musicSource.volume = 0f;
        musicSource.Stop();
        musicTransitionCoroutine = null;
    }

    public void EnsureGameBgmPlaying()
    {
        if (backgroundMusic == null)
            backgroundMusic = Resources.Load<AudioClip>("Audio/game_bgm");
        if (backgroundMusic == null || musicSource == null) return;

        musicSource.loop = true;
        musicSource.volume = masterMusicVolume;

        if (musicSource.clip != backgroundMusic)
        {
            musicSource.clip = backgroundMusic;
            musicSource.Play();
        }
        else if (!musicSource.isPlaying)
        {
            musicSource.Play();
        }
    }

    public void PlayMusic(AudioClip clip)
    {
        if (clip == null || musicSource == null) return;

        musicSource.volume = masterMusicVolume;
        if (musicSource.clip == clip && musicSource.isPlaying)
        {
            musicSource.loop = true;
            return;
        }
        musicSource.clip = clip;
        musicSource.loop = true;
        musicSource.Play();
    }

    public void PlaySFX(AudioClip clip, float volume = 1f)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, volume * masterSfxVolume);
    }

    // Gọi nhanh theo tên
    public void SFX_Jump() => PlaySFX(jump, jumpVol);
    public void SFX_Run() => PlaySFX(run, runVol);
    public void SFX_Die() => PlaySFX(die, dieVol);
    public void SFX_Hit() => PlaySFX(hit, hitVol);
    public void SFX_Attack() => PlaySFX(atack, attackVol);
    public void SFX_Win() => PlaySFX(win, winVol);
    public void SFX_TakeCoin() => PlaySFX(takecoin, coinVol);


    public void SetMusicVolume(float v)
    {
        masterMusicVolume = Mathf.Clamp01(v);
        if (musicSource != null) musicSource.volume = masterMusicVolume;
    }

    public void SetSfxVolume(float v)
    {
        masterSfxVolume = Mathf.Clamp01(v);
        // với SFX dùng PlayOneShot nên không set trực tiếp lên sfxSource.volume,
        // mà masterSfxVolume sẽ nhân vào mỗi lần PlaySFX.
    }

    public void MuteAll(bool muted)
    {
        if (muted)
        {
            if (musicSource) musicSource.volume = 0f;
        }
        else
        {
            if (musicSource) musicSource.volume = masterMusicVolume;
        }
    }

}
