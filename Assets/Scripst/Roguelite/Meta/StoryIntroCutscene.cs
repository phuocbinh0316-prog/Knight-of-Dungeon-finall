using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Live in-engine animated Story Intro Cutscene played right after clicking PLAY in MainMenu
/// before loading Map 1. Uses ONLY current game assets:
/// - Fire Knight (idle, run, sp_atk)
/// - Current key art & Frostland parallax layers
/// - Current enemies & bosses (Skeleton, Goblin, Mushroom, Flying Eye, Minotaur Warlord)
/// Supports [SPACE / Click] to advance and [ESC / SKIP] to jump straight into Map 1.
/// </summary>
public class StoryIntroCutscene : MonoBehaviour
{
    private static StoryIntroCutscene activeInstance;

    private string targetSceneName = "map 1";
    private bool skipRequested;
    private bool advanceRequested;
    private bool finishing;
    private AsyncOperation preloadOp;
    private VideoPlayer videoPlayer;
    private RenderTexture videoRT;
    private AudioSource videoAudioSource;
    private readonly List<AudioSource> pausedMenuAudio = new List<AudioSource>();

    private CanvasGroup rootGroup;
    private RectTransform stageRoot;
    private Image fadeOverlay;
    private GameObject topLetterbox;
    private GameObject bottomLetterbox;
    private GameObject skipBtnGo;
    private TextMeshProUGUI chapterTxt;
    private TextMeshProUGUI subtitleTxt;
    private TextMeshProUGUI hintTxt;

    // Animated UI sprite actors
    private readonly List<AnimatedActor> actors = new List<AnimatedActor>();
    private readonly List<DriftingParticle> particles = new List<DriftingParticle>();

    private class AnimatedActor
    {
        public Image Img;
        public Sprite[] Frames;
        public float Fps;
        public float Timer;
        public int Index;
        public bool Loop;
        public Vector2 Velocity;
    }

    private class DriftingParticle
    {
        public RectTransform Rt;
        public Vector2 Velocity;
        public float BoundsW;
        public float BoundsH;
    }

    private string videoBaseName = "intro";

    public static bool IsPlaying => activeInstance != null;

    public static void PlayThenLoad(string sceneName)
    {
        PlayTransition("intro", sceneName);
    }

    public static void PlayTransition(string clipBaseName, string sceneName)
    {
        if (activeInstance != null) return;
        Time.timeScale = 1f;
        var go = new GameObject("StoryIntroCutscene");
        activeInstance = go.AddComponent<StoryIntroCutscene>();
        activeInstance.videoBaseName = string.IsNullOrEmpty(clipBaseName) ? "intro" : clipBaseName;
        activeInstance.targetSceneName = string.IsNullOrEmpty(sceneName) ? "map 1" : sceneName;
        activeInstance.BuildAndStart();
    }

    private void OnDestroy()
    {
        if (activeInstance == this) activeInstance = null;
        CleanupVideoResources();
        ResumePausedMenuAudio();
    }

    private void CleanupVideoResources()
    {
        if (videoPlayer != null)
        {
            videoPlayer.Stop();
            videoPlayer.targetTexture = null;
        }
        if (videoRT != null)
        {
            videoRT.Release();
            Destroy(videoRT);
            videoRT = null;
        }
    }

    private void PauseExistingMenuAudio()
    {
        pausedMenuAudio.Clear();
        var sources = FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var src in sources)
        {
            if (src != null && src.isPlaying && src != videoAudioSource)
            {
                src.Pause();
                pausedMenuAudio.Add(src);
            }
        }
    }

    private void ResumePausedMenuAudio()
    {
        foreach (var src in pausedMenuAudio)
        {
            if (src != null) src.UnPause();
        }
        pausedMenuAudio.Clear();
    }

    private void BuildAndStart()
    {
        DontDestroyOnLoad(gameObject);

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 950;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        rootGroup = gameObject.AddComponent<CanvasGroup>();
        rootGroup.alpha = 1f;

        // Solid pitch-black backdrop
        var bgGo = new GameObject("BlackBackdrop");
        bgGo.transform.SetParent(transform, false);
        var bgImg = bgGo.AddComponent<Image>();
        bgImg.color = Color.black;
        Stretch(bgImg.rectTransform);

        // Animated stage container (clamped inside cinematic frame)
        var stageGo = new GameObject("CinematicStage");
        stageGo.transform.SetParent(transform, false);
        stageRoot = stageGo.AddComponent<RectTransform>();
        Stretch(stageRoot);
        stageGo.AddComponent<RectMask2D>();

        // 21:9 Cinema letterbox bars (top & bottom)
        topLetterbox = CreateLetterboxBar(transform, isTop: true, height: 74f);
        bottomLetterbox = CreateLetterboxBar(transform, isTop: false, height: 128f);

        // Chapter header in top letterbox bar
        chapterTxt = CreateTMP(transform, "ChapterHeader", "", 18f, new Color(1f, 0.84f, 0.35f),
            new Vector2(0f, 323f), new Vector2(960f, 40f), TextAlignmentOptions.Center);

        // Subtitle narration box in bottom letterbox bar
        subtitleTxt = CreateTMP(transform, "Subtitle", "", 17.5f, new Color(0.95f, 0.94f, 0.92f),
            new Vector2(0f, -292f), new Vector2(1140f, 88f), TextAlignmentOptions.Center);
        subtitleTxt.lineSpacing = 5f;

        // Horror UI SKIP button bottom-right (ONLY way to skip the cutscene)
        bool vi = GameLocalization.IsVietnamese;
        skipBtnGo = new GameObject("SkipButton");
        skipBtnGo.transform.SetParent(transform, false);
        var skipRt = skipBtnGo.AddComponent<RectTransform>();
        skipRt.anchorMin = skipRt.anchorMax = new Vector2(0.5f, 0.5f);
        skipRt.anchoredPosition = new Vector2(535f, -340f);
        skipRt.sizeDelta = new Vector2(165f, 36f);
        var skipImg = skipBtnGo.AddComponent<Image>();
        HorrorUITheme.ApplyButton(skipImg, primaryRed: true);
        var skipBtn = skipBtnGo.AddComponent<Button>();
        skipBtn.onClick.AddListener(() => skipRequested = true);
        CreateTMP(skipBtnGo.transform, "SkipLabel", vi ? "BỎ QUA >>" : "SKIP >>", 15f, Color.white,
            Vector2.zero, new Vector2(150f, 30f), TextAlignmentOptions.Center);

        // Fade overlay above stage, below letterbox/skip
        var fadeGo = new GameObject("StageFadeOverlay");
        fadeGo.transform.SetParent(stageRoot, false);
        fadeOverlay = fadeGo.AddComponent<Image>();
        fadeOverlay.color = Color.black;
        fadeOverlay.raycastTarget = false;
        Stretch(fadeOverlay.rectTransform);

        StartCoroutine(RunStorySequence());
    }

    private void Update()
    {
        if (finishing) return;

        // Only clicking the SKIP >> button skips the story (no accidental screen-click / key skips)
        float dt = Time.unscaledDeltaTime;

        // Step sprite actors
        for (int i = 0; i < actors.Count; i++)
        {
            var a = actors[i];
            if (a.Img == null || a.Frames == null || a.Frames.Length == 0) continue;

            if (a.Velocity.sqrMagnitude > 0.0001f)
                a.Img.rectTransform.anchoredPosition += a.Velocity * dt;

            a.Timer += dt;
            float dur = 1f / Mathf.Max(1f, a.Fps);
            while (a.Timer >= dur)
            {
                a.Timer -= dur;
                a.Index++;
                if (a.Index >= a.Frames.Length)
                    a.Index = a.Loop ? 0 : a.Frames.Length - 1;
                a.Img.sprite = a.Frames[a.Index];
            }
        }

        // Step drifting embers / snowflakes
        for (int i = 0; i < particles.Count; i++)
        {
            var p = particles[i];
            if (p.Rt == null) continue;
            Vector2 pos = p.Rt.anchoredPosition + p.Velocity * dt;
            if (pos.x < -p.BoundsW) pos.x = p.BoundsW;
            if (pos.x > p.BoundsW) pos.x = -p.BoundsW;
            if (pos.y < -p.BoundsH) pos.y = p.BoundsH;
            if (pos.y > p.BoundsH) pos.y = -p.BoundsH;
            p.Rt.anchoredPosition = pos;
        }
    }

    private IEnumerator RunStorySequence()
    {
        // Play language-matched MP4 video ({videoBaseName}.mp4 for VI, {videoBaseName}_en.mp4 for EN)
        bool vi = GameLocalization.IsVietnamese;
        string preferredFile = vi ? $"{videoBaseName}.mp4" : $"{videoBaseName}_en.mp4";
        string mp4Path = Path.Combine(Application.streamingAssetsPath, "StoryIntro", preferredFile);
        if (!File.Exists(mp4Path))
            mp4Path = Path.Combine(Application.streamingAssetsPath, "StoryIntro", $"{videoBaseName}.mp4");

        if (File.Exists(mp4Path))
        {
            yield return PlayRenderedVideoRoutine(mp4Path);
            yield return FinishAndLoadRoutine();
            yield break;
        }

        // ==================== ACT 1: THE LAST SURVIVING KNIGHT ====================
        yield return PlayAct1_FallenKingdom(vi);
        if (skipRequested) { StartCoroutine(FinishAndLoadRoutine()); yield break; }

        // ==================== ACT 2: ENDLESS NIGHT & MONSTERS OF FEAR ====================
        yield return PlayAct2_MonstersOfFear(vi);
        if (skipRequested) { StartCoroutine(FinishAndLoadRoutine()); yield break; }

        // Preload target scene in background while Acts 3 & 4 play -> near-instant transition!
        BeginPreload();

        // ==================== ACT 3: THE CURSED FLAME BLADE ====================
        yield return PlayAct3_CursedBlade(vi);
        if (skipRequested) { StartCoroutine(FinishAndLoadRoutine()); yield break; }

        // ==================== ACT 4: JOURNEY BEGINS (CHAPTER I - FROSTLAND) ====================
        yield return PlayAct4_JourneyBegins(vi);

        yield return FinishAndLoadRoutine();
    }

    private IEnumerator PlayRenderedVideoRoutine(string mp4Path)
    {
        // Hide live-stage letterbox bars & text since the 1080p Remotion video already has cinema bars & Vietnamese subtitles
        if (topLetterbox != null) topLetterbox.SetActive(false);
        if (bottomLetterbox != null) bottomLetterbox.SetActive(false);
        if (chapterTxt != null) chapterTxt.gameObject.SetActive(false);
        if (subtitleTxt != null) subtitleTxt.gameObject.SetActive(false);
        if (fadeOverlay != null) fadeOverlay.color = new Color(0f, 0f, 0f, 0f);

        videoRT = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32);
        videoRT.Create();

        var rawGo = new GameObject("RemotionVideoDisplay");
        rawGo.transform.SetParent(stageRoot, false);
        var rawImg = rawGo.AddComponent<RawImage>();
        rawImg.texture = videoRT;
        rawImg.color = Color.white;
        rawImg.raycastTarget = false;
        Stretch(rawImg.rectTransform);
        var aspect = rawGo.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspect.aspectRatio = 16f / 9f;

        if (skipBtnGo != null) skipBtnGo.transform.SetAsLastSibling();

        videoAudioSource = gameObject.AddComponent<AudioSource>();
        videoAudioSource.playOnAwake = false;
        videoAudioSource.volume = PlayerPrefs.GetFloat("Knight_MusicVol", 0.5f) > 0.01f
            ? Mathf.Clamp01(PlayerPrefs.GetFloat("Knight_MusicVol", 0.5f) * 1.4f)
            : 0.7f;

        PauseExistingMenuAudio();

        videoPlayer = gameObject.AddComponent<VideoPlayer>();
        videoPlayer.playOnAwake = false;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.targetTexture = videoRT;
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = new System.Uri(mp4Path).AbsoluteUri;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        videoPlayer.EnableAudioTrack(0, true);
        videoPlayer.SetTargetAudioSource(0, videoAudioSource);
        videoPlayer.isLooping = false;

        bool ended = false;
        bool errored = false;
        videoPlayer.loopPointReached += _ => ended = true;
        videoPlayer.errorReceived += (_, _) => errored = true;

        videoPlayer.Prepare();
        float prepWait = 0f;
        while (!videoPlayer.isPrepared && !errored && !skipRequested && prepWait < 5f)
        {
            prepWait += Time.unscaledDeltaTime;
            yield return null;
        }

        if (errored || !videoPlayer.isPrepared || skipRequested)
        {
            CleanupVideoResources();
            yield break;
        }

        videoPlayer.Play();
        bool preloadStarted = false;
        float elapsed = 0f;

        float preloadDelay = videoBaseName == "intro" ? 10f : 2.0f;
        while (!ended && !errored && !skipRequested)
        {
            elapsed += Time.unscaledDeltaTime;
            // Preload target scene cleanly in background for instant transition
            if (!preloadStarted && elapsed >= preloadDelay)
            {
                preloadStarted = true;
                BeginPreload();
            }
            yield return null;
        }

        CleanupVideoResources();
    }

    private void BeginPreload()
    {
        if (preloadOp != null) return;
        preloadOp = SceneManager.LoadSceneAsync(targetSceneName);
        if (preloadOp != null) preloadOp.allowSceneActivation = false;
    }

    private IEnumerator PlayAct1_FallenKingdom(bool vi)
    {
        ClearStage();
        chapterTxt.text = vi ? "CHUONG MO DAU  -  VUONG QUOC SUP DO" : "PROLOGUE  -  THE FALLEN KINGDOM";

        // Pan & zoom across our Fire Knight dark-fantasy key art
        var bgImg = CreateStageImage("Act1_BG", LoadSingleSprite("MainMenuBG/knight_of_dungeon_bg", point: false),
            new Vector2(0f, 15f), new Vector2(1380f, 776f), new Color(0.88f, 0.86f, 0.94f, 1f));

        SpawnEmbers(28, new Color(1f, 0.48f, 0.16f, 0.85f), new Vector2(32f, 45f));

        string text = vi
            ? "Hiep si - chien binh cuoi cung con song sot\nkhi ca vuong quoc chim vao hon loan."
            : "The Knight - the last surviving warrior\nwhen the entire kingdom fell into chaos.";

        yield return FadeStage(1f, 0f, 0.7f);
        yield return RunTimedNarration(text, 5.2f, t =>
        {
            if (bgImg != null)
            {
                float s = Mathf.Lerp(1.0f, 1.12f, t);
                bgImg.rectTransform.localScale = new Vector3(s, s, 1f);
                bgImg.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-28f, 24f, t), 15f);
            }
        });
        yield return FadeStage(0f, 1f, 0.55f);
    }

    private IEnumerator PlayAct2_MonstersOfFear(bool vi)
    {
        ClearStage();
        chapterTxt.text = vi ? "MAN DEM VINH HANG  -  QUAI VAT TU NOI SO" : "ETERNAL NIGHT  -  CREATURES OF FEAR";

        // Map 2 Gloomwood forest parallax backdrop (matching the Map 2 monsters & Minotaur Boss!)
        CreateStageImage("Act2_Sky", LoadSingleSprite("Map2GloomwoodBG/Sky", point: false),
            new Vector2(0f, 15f), new Vector2(1380f, 760f), new Color(0.45f, 0.44f, 0.52f, 1f));
        var hills = CreateStageImage("Act2_Hills", LoadSingleSprite("Map2GloomwoodBG/Hills", point: false),
            new Vector2(0f, -15f), new Vector2(1420f, 700f), new Color(0.52f, 0.50f, 0.56f, 1f));
        var treesBg = CreateStageImage("Act2_TreesBG", LoadSingleSprite("Map2GloomwoodBG/TreesBackground", point: false),
            new Vector2(0f, -5f), new Vector2(1440f, 700f), new Color(0.58f, 0.56f, 0.62f, 1f));
        var treesMid = CreateStageImage("Act2_TreesMid", LoadSingleSprite("Map2GloomwoodBG/TreesMidground", point: false),
            new Vector2(0f, -5f), new Vector2(1460f, 700f), new Color(0.68f, 0.66f, 0.70f, 1f));
        var ground = CreateStageImage("Act2_Ground", LoadSingleSprite("Map2GloomwoodBG/Ground", point: false),
            new Vector2(0f, -20f), new Vector2(1480f, 700f), new Color(0.66f, 0.64f, 0.68f, 1f));

        // Current Map 2 & Boss monsters ONLY (zero old assets!)
        var minoFrames = LoadSeq("Map2Boss/atk1", 16);
        if (minoFrames.Length > 0)
            AddActor("MinotaurSilhouette", minoFrames, 9f, true, new Vector2(280f, 18f), new Vector2(560f, 312f),
                new Color(0.95f, 0.78f, 0.78f, 0.98f), Vector2.zero, flipX: false);

        var skelFrames = LoadSeq("Map2Monsters/Skeleton/walk", 4);
        if (skelFrames.Length > 0)
            AddActor("SkeletonMarch", skelFrames, 7.5f, true, new Vector2(-390f, -88f), new Vector2(270f, 270f),
                Color.white, new Vector2(18f, 0f), flipX: false);

        var gobFrames = LoadSeq("Map2Monsters/Goblin/walk", 8);
        if (gobFrames.Length > 0)
            AddActor("GoblinMarch", gobFrames, 10f, true, new Vector2(-170f, -95f), new Vector2(250f, 250f),
                Color.white, new Vector2(26f, 0f), flipX: false);

        var mushFrames = LoadSeq("Map2Monsters/Mushroom/walk", 8);
        if (mushFrames.Length > 0)
            AddActor("MushroomMarch", mushFrames, 9f, true, new Vector2(40f, -92f), new Vector2(250f, 250f),
                Color.white, new Vector2(-16f, 0f), flipX: true);

        var flyFrames = LoadSeq("Map2Monsters/FlyingEye/flight", 8);
        if (flyFrames.Length > 0)
        {
            AddActor("FlyingEye1", flyFrames, 11f, true, new Vector2(-240f, 130f), new Vector2(220f, 220f),
                Color.white, new Vector2(45f, -6f), flipX: false);
            AddActor("FlyingEye2", flyFrames, 11f, true, new Vector2(360f, 155f), new Vector2(210f, 210f),
                Color.white, new Vector2(-52f, -8f), flipX: true);
        }

        // Foreground tree silhouettes lightly framing the dark forest
        var treesFg = CreateStageImage("Act2_TreesFG", LoadSingleSprite("Map2GloomwoodBG/TreesForeground", point: false),
            new Vector2(0f, -10f), new Vector2(1500f, 700f), new Color(0.42f, 0.40f, 0.44f, 0.55f));

        SpawnEmbers(30, new Color(0.85f, 0.25f, 0.45f, 0.75f), new Vector2(-55f, -45f));

        string text = vi
            ? "Trong the gioi bao phu boi man dem vinh hang, nhung sinh vat quai di\nsinh ra tu noi so va tuyet vong huy diet rung ram, ham nguc va tan tich."
            : "In a world shrouded by eternal night, monstrous creatures born of fear\nand despair emerged to destroy the forests, dungeons, and ruins.";

        yield return FadeStage(1f, 0f, 0.55f);
        yield return RunTimedNarration(text, 6.0f, t =>
        {
            if (hills != null) hills.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(14f, -14f, t), -15f);
            if (treesBg != null) treesBg.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(24f, -24f, t), -5f);
            if (treesMid != null) treesMid.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(38f, -38f, t), -5f);
            if (ground != null) ground.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(48f, -48f, t), -20f);
            if (treesFg != null) treesFg.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(62f, -62f, t), -10f);
        });
        yield return FadeStage(0f, 1f, 0.45f);
    }

    private IEnumerator PlayAct3_CursedBlade(bool vi)
    {
        ClearStage();
        chapterTxt.text = vi ? "THANH KIEM BI NGUYEN" : "THE CURSED FLAME BLADE";

        // Dramatic crimson-lit arena backdrop
        CreateStageImage("Act3_Sky", LoadSingleSprite("FrostlandBG/sky", point: false),
            new Vector2(0f, 20f), new Vector2(1340f, 750f), new Color(0.24f, 0.11f, 0.14f, 1f));
        CreateStageImage("Act3_Ground", LoadSingleSprite("FrostlandBG/foreground_1", point: false),
            new Vector2(0f, -185f), new Vector2(1420f, 300f), new Color(0.26f, 0.16f, 0.18f, 1f));

        // Center-stage Fire Knight igniting his cursed greatsword (sp_atk_0..17!)
        var spFrames = LoadSeq("FireKnight/sp_atk", 18);
        if (spFrames.Length > 0)
            AddActor("FireKnightSpecial", spFrames, 4.2f, false, new Vector2(0f, 45f), new Vector2(720f, 360f),
                Color.white, Vector2.zero, flipX: false);

        SpawnEmbers(38, new Color(1f, 0.55f, 0.14f, 0.92f), new Vector2(28f, 75f));

        string text = vi
            ? "Mang theo thanh kiem bi nguyen, Hiep si buoc vao cuoc hanh trinh\nsinh ton, kham pha va chien dau qua tung vung dat day bi an."
            : "Bearing the cursed blade, the Knight ventures forth to fight,\nsurvive, and explore every forsaken realm in a rich dark world.";

        yield return FadeStage(1f, 0f, 0.6f);
        bool sfxPlayed = false;
        yield return RunTimedNarration(text, 5.6f, t =>
        {
            if (!sfxPlayed && t >= 0.48f)
            {
                sfxPlayed = true;
                if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
            }
        });
        yield return FadeStage(0f, 1f, 0.55f);
    }

    private IEnumerator PlayAct4_JourneyBegins(bool vi)
    {
        ClearStage();
        chapterTxt.text = "";

        // Bright snowy Frostland horizon as Fire Knight runs into Map 1
        CreateStageImage("Act4_Sky", LoadSingleSprite("FrostlandBG/sky", point: false),
            new Vector2(0f, 20f), new Vector2(1340f, 750f), new Color(0.85f, 0.92f, 1f, 1f));
        var mtn = CreateStageImage("Act4_Mtn", LoadSingleSprite("FrostlandBG/mountains", point: false),
            new Vector2(0f, -65f), new Vector2(1420f, 380f), Color.white);
        var fg = CreateStageImage("Act4_FG", LoadSingleSprite("FrostlandBG/foreground_1", point: false),
            new Vector2(0f, -170f), new Vector2(1420f, 310f), Color.white);

        var runFrames = LoadSeq("FireKnight/run", 8);
        if (runFrames.Length > 0)
            AddActor("FireKnightRun", runFrames, 11f, true, new Vector2(-340f, 20f), new Vector2(560f, 280f),
                Color.white, new Vector2(190f, 0f), flipX: false);

        SpawnEmbers(35, new Color(0.92f, 0.96f, 1f, 0.85f), new Vector2(-110f, -90f));

        // Title stamp in upper center
        var titleGo = CreateTMP(stageRoot, "IntroTitle", "KNIGHT OF DUNGEON", 54f, new Color(1f, 0.86f, 0.32f),
            new Vector2(0f, 120f), new Vector2(1000f, 80f), TextAlignmentOptions.Center);
        var subTitle = CreateTMP(stageRoot, "IntroChapter",
            vi ? "MAN 1  -  VUNG DAT BANG GIA FROSTLAND" : "CHAPTER I  -  FROSTLAND CITADEL",
            22f, new Color(0.84f, 0.94f, 1f),
            new Vector2(0f, 58f), new Vector2(900f, 40f), TextAlignmentOptions.Center);
        if (fadeOverlay != null) fadeOverlay.transform.SetAsLastSibling();

        subtitleTxt.text = vi ? "HANH TRINH BAT DAU..." : "THE JOURNEY BEGINS...";

        yield return FadeStage(1f, 0f, 0.55f);
        yield return RunTimedNarration(subtitleTxt.text, 3.2f, t =>
        {
            if (mtn != null) mtn.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(25f, -35f, t), -65f);
            if (fg != null) fg.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(60f, -90f, t), -170f);
            float s = Mathf.Lerp(0.94f, 1.04f, t);
            if (titleGo != null) titleGo.rectTransform.localScale = new Vector3(s, s, 1f);
            if (subTitle != null) subTitle.alpha = Mathf.Clamp01(t * 2.5f);
        });
        yield return FadeStage(0f, 1f, 0.35f);
    }

    private IEnumerator RunTimedNarration(string fullText, float duration, System.Action<float> onProgress)
    {
        advanceRequested = false;
        float elapsed = 0f;
        float typeDur = Mathf.Min(duration * 0.55f, fullText.Length * 0.028f);

        while (elapsed < duration)
        {
            if (skipRequested) yield break;
            if (advanceRequested)
            {
                advanceRequested = false;
                if (elapsed < typeDur)
                {
                    // First tap finishes typewriter text immediately
                    elapsed = typeDur;
                    if (subtitleTxt != null) subtitleTxt.text = fullText;
                }
                else
                {
                    // Second tap advances immediately to next scene
                    yield break;
                }
            }

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            if (subtitleTxt != null)
            {
                int chars = typeDur > 0.01f
                    ? Mathf.Clamp(Mathf.RoundToInt((elapsed / typeDur) * fullText.Length), 0, fullText.Length)
                    : fullText.Length;
                subtitleTxt.text = fullText.Substring(0, chars);
            }

            onProgress?.Invoke(t);
            yield return null;
        }
    }

    private IEnumerator FadeStage(float from, float to, float duration)
    {
        if (fadeOverlay == null) yield break;
        fadeOverlay.transform.SetAsLastSibling();
        float e = 0f;
        while (e < duration)
        {
            if (skipRequested) { fadeOverlay.color = new Color(0f, 0f, 0f, to); yield break; }
            e += Time.unscaledDeltaTime;
            float a = Mathf.Lerp(from, to, Mathf.Clamp01(e / duration));
            fadeOverlay.color = new Color(0f, 0f, 0f, a);
            yield return null;
        }
        fadeOverlay.color = new Color(0f, 0f, 0f, to);
    }

    private IEnumerator FinishAndLoadRoutine()
    {
        if (finishing) yield break;
        finishing = true;

        // Hide letterbox chrome & text so only a clean black fade remains during scene switch
        if (chapterTxt != null) chapterTxt.gameObject.SetActive(false);
        if (subtitleTxt != null) subtitleTxt.gameObject.SetActive(false);
        if (hintTxt != null) hintTxt.gameObject.SetActive(false);
        if (skipBtnGo != null) skipBtnGo.SetActive(false);
        if (topLetterbox != null) topLetterbox.SetActive(false);
        if (bottomLetterbox != null) bottomLetterbox.SetActive(false);

        // Quick 0.15s fade to black if user hit SKIP mid-scene
        if (fadeOverlay != null && fadeOverlay.color.a < 0.99f)
        {
            fadeOverlay.transform.SetAsLastSibling();
            float startA = fadeOverlay.color.a;
            float e = 0f;
            while (e < 0.15f)
            {
                e += Time.unscaledDeltaTime;
                fadeOverlay.color = new Color(0f, 0f, 0f, Mathf.Lerp(startA, 1f, Mathf.Clamp01(e / 0.15f)));
                yield return null;
            }
            fadeOverlay.color = Color.black;
        }

        ClearStage();
        Time.timeScale = 1f;

        // Activate preloaded scene immediately (or load directly without SceneTransition double-fade)
        if (preloadOp != null)
        {
            preloadOp.allowSceneActivation = true;
            while (!preloadOp.isDone) yield return null;
        }
        else
        {
            var op = SceneManager.LoadSceneAsync(targetSceneName);
            while (op != null && !op.isDone) yield return null;
        }

        // Wait 1 frame for the new scene's camera & UI to initialize, then fade smoothly into map 1
        yield return null;

        if (rootGroup != null)
        {
            rootGroup.blocksRaycasts = false;
            float e = 0f;
            const float fadeOutDur = 0.25f;
            while (e < fadeOutDur)
            {
                e += Time.unscaledDeltaTime;
                rootGroup.alpha = Mathf.Lerp(1f, 0f, Mathf.Clamp01(e / fadeOutDur));
                yield return null;
            }
        }

        Destroy(gameObject);
    }

    private void ClearStage()
    {
        actors.Clear();
        particles.Clear();
        if (stageRoot == null) return;
        for (int i = stageRoot.childCount - 1; i >= 0; i--)
        {
            var child = stageRoot.GetChild(i).gameObject;
            if (fadeOverlay != null && child == fadeOverlay.gameObject) continue;
            Destroy(child);
        }
        if (fadeOverlay != null) fadeOverlay.transform.SetAsLastSibling();
    }

    private Image CreateStageImage(string name, Sprite sp, Vector2 pos, Vector2 size, Color tint)
    {
        var go = new GameObject(name);
        go.transform.SetParent(stageRoot, false);
        var img = go.AddComponent<Image>();
        img.sprite = sp;
        img.color = tint;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        if (fadeOverlay != null) fadeOverlay.transform.SetAsLastSibling();
        return img;
    }

    private void AddActor(string name, Sprite[] frames, float fps, bool loop, Vector2 pos, Vector2 size, Color tint, Vector2 vel, bool flipX)
    {
        var img = CreateStageImage(name, frames[0], pos, size, tint);
        img.preserveAspect = true;
        if (flipX) img.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        actors.Add(new AnimatedActor
        {
            Img = img,
            Frames = frames,
            Fps = fps,
            Loop = loop,
            Velocity = vel
        });
    }

    private void SpawnEmbers(int count, Color col, Vector2 baseVel)
    {
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Ember_" + i);
            go.transform.SetParent(stageRoot, false);
            var img = go.AddComponent<Image>();
            img.color = new Color(col.r, col.g, col.b, col.a * Random.Range(0.45f, 1f));
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            float sz = Random.Range(3f, 7f);
            rt.sizeDelta = new Vector2(sz, sz);
            rt.anchoredPosition = new Vector2(Random.Range(-650f, 650f), Random.Range(-280f, 280f));
            particles.Add(new DriftingParticle
            {
                Rt = rt,
                Velocity = baseVel * Random.Range(0.6f, 1.45f) + new Vector2(Random.Range(-18f, 18f), Random.Range(-14f, 14f)),
                BoundsW = 670f,
                BoundsH = 310f
            });
        }
        if (fadeOverlay != null) fadeOverlay.transform.SetAsLastSibling();
    }

    private static Sprite LoadSingleSprite(string resPath, bool point)
    {
        var sp = Resources.Load<Sprite>(resPath);
        if (sp != null) return sp;
        var tex = Resources.Load<Texture2D>(resPath);
        if (tex == null) return null;
        tex.filterMode = point ? FilterMode.Point : FilterMode.Bilinear;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite[] LoadSeq(string prefix, int count)
    {
        var list = new List<Sprite>(count);
        for (int i = 0; i < count; i++)
        {
            string path = $"{prefix}_{i}";
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex == null)
            {
                var sp = Resources.Load<Sprite>(path);
                if (sp != null) { list.Add(sp); continue; }
                break;
            }
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            list.Add(Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f));
        }
        return list.ToArray();
    }

    private static GameObject CreateLetterboxBar(Transform parent, bool isTop, float height)
    {
        var go = new GameObject(isTop ? "TopLetterbox" : "BottomLetterbox");
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = new Color(0.02f, 0.02f, 0.04f, 0.96f);
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = isTop ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
        rt.anchorMax = isTop ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, isTop ? 1f : 0f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, height);
        return go;
    }

    private static TextMeshProUGUI CreateTMP(Transform parent, string name, string text, float size, Color color, Vector2 pos, Vector2 dims, TextAlignmentOptions align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        GameFontManager.Apply(tmp);
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        var rt = tmp.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = dims;
        return tmp;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
