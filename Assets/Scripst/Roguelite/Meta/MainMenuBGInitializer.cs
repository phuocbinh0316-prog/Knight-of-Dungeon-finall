using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Runtime initializer for the MainMenu background:
/// 1) Displays knight_of_dungeon_bg.png immediately on frame 0 (zero black flash).
/// 2) Plays the seamless looping pixel-art animated video (Assets/StreamingAssets/MainMenu/menu_bg_loop.mp4)
///    directly behind the Menu buttons & title via VideoPlayer + RawImage.
/// </summary>
public static class MainMenuBGInitializer
{
    private static Sprite cachedBg;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        ApplyIfMainMenu(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyIfMainMenu(scene);
    }

    private static void ApplyIfMainMenu(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        string lower = scene.name.ToLowerInvariant().Replace(" ", "");
        if (lower != "mainmenu") return;

        var menuGo = GameObject.Find("Menu");
        if (menuGo == null) return;

        // 1. Instant static fallback sprite on frame 0
        Sprite bgSprite = LoadBgSprite();
        if (bgSprite != null)
        {
            var img = menuGo.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = bgSprite;
                img.color = Color.white;
                img.preserveAspect = false;
            }
        }

        // 2. Attach seamless looping animated pixel-art background video (Play Mode only)
        if (Application.isPlaying)
        {
            var anim = menuGo.GetComponent<MainMenuAnimatedBG>();
            if (anim == null) anim = menuGo.AddComponent<MainMenuAnimatedBG>();
            anim.StartLoopVideo();
        }
    }

    private static Sprite LoadBgSprite()
    {
        if (cachedBg != null) return cachedBg;

        cachedBg = Resources.Load<Sprite>("MainMenuBG/knight_of_dungeon_bg");
        if (cachedBg != null) return cachedBg;

        var tex = Resources.Load<Texture2D>("MainMenuBG/knight_of_dungeon_bg");
        if (tex != null)
        {
            cachedBg = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
        return cachedBg;
    }
}

/// <summary>
/// Plays Assets/StreamingAssets/MainMenu/menu_bg_loop.mp4 seamlessly in a loop
/// on a full-stretch RawImage behind all MainMenu UI elements.
/// </summary>
public class MainMenuAnimatedBG : MonoBehaviour
{
    private VideoPlayer vp;
    private RawImage rawImg;
    private RenderTexture rt;
    private AudioSource ravenSource;
    private AudioClip ravenClip;
    private float nextRavenCawTime;
    private bool started;

    public void StartLoopVideo()
    {
        if (started) return;
        string path = Path.Combine(Application.streamingAssetsPath, "MainMenu", "menu_bg_loop.mp4");
        if (!File.Exists(path)) return;

        started = true;

        var existing = transform.Find("AnimatedMenuBG");
        GameObject vidGo = existing != null
            ? existing.gameObject
            : new GameObject("AnimatedMenuBG", typeof(RectTransform), typeof(RawImage), typeof(VideoPlayer));
        if (existing == null) vidGo.transform.SetParent(transform, false);
        vidGo.transform.SetSiblingIndex(0); // Strictly behind Title, Buttons, and Panels

        var vrt = vidGo.GetComponent<RectTransform>();
        if (vrt == null) vrt = vidGo.AddComponent<RectTransform>();
        vrt.anchorMin = Vector2.zero;
        vrt.anchorMax = Vector2.one;
        vrt.offsetMin = Vector2.zero;
        vrt.offsetMax = Vector2.zero;
        vrt.localScale = Vector3.one;

        rawImg = vidGo.GetComponent<RawImage>();
        if (rawImg == null) rawImg = vidGo.AddComponent<RawImage>();
        rawImg.raycastTarget = false;
        rawImg.color = new Color(1f, 1f, 1f, 0f); // Hidden until first frame is ready

        rt = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
        rt.filterMode = FilterMode.Point; // Keep crisp pixel-art look
        rt.Create();
        rawImg.texture = rt;

        vp = vidGo.GetComponent<VideoPlayer>();
        if (vp == null) vp = vidGo.AddComponent<VideoPlayer>();
        vp.playOnAwake = false;
        vp.isLooping = true;
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.targetTexture = rt;
        vp.audioOutputMode = VideoAudioOutputMode.None;
        vp.skipOnDrop = true;
        vp.source = VideoSource.Url;
        vp.url = path;
        vp.prepareCompleted += OnVideoPrepared;
        vp.Prepare();

        // Ambient raven caw SFX synced to the black raven flock flying across the moon
        ravenClip = Resources.Load<AudioClip>("Audio/raven_caw");
        if (ravenClip != null)
        {
            ravenSource = gameObject.GetComponent<AudioSource>();
            if (ravenSource == null) ravenSource = gameObject.AddComponent<AudioSource>();
            ravenSource.playOnAwake = false;
            ravenSource.loop = false;
            ravenSource.spatialBlend = 0f;
            ravenSource.ignoreListenerPause = true;
            nextRavenCawTime = Time.unscaledTime + 0.9f;
        }
    }

    private void Update()
    {
        if (!started || ravenClip == null || ravenSource == null) return;

        // Mute & stop raven caw completely while Story Intro / Transition Cutscene is playing
        if (StoryIntroCutscene.IsPlaying)
        {
            if (ravenSource.isPlaying) ravenSource.Stop();
            return;
        }

        if (Time.unscaledTime >= nextRavenCawTime)
        {
            nextRavenCawTime = Time.unscaledTime + 6.0f; // Matches the 6s raven flock pass across the moon
            float sfxMaster = AudioManager.Instance != null ? AudioManager.Instance.masterSfxVolume : 0.5f;
            if (sfxMaster > 0.01f)
            {
                float vol = Mathf.Clamp01(sfxMaster * 0.30f);
                ravenSource.PlayOneShot(ravenClip, vol);
            }
        }
    }

    private void OnVideoPrepared(VideoPlayer source)
    {
        if (this == null || source == null) return;
        source.Play();
        if (rawImg != null) rawImg.color = Color.white;
    }

    private void OnDestroy()
    {
        if (vp != null)
        {
            vp.prepareCompleted -= OnVideoPrepared;
            vp.Stop();
        }
        if (rt != null)
        {
            rt.Release();
            Destroy(rt);
            rt = null;
        }
    }
}
