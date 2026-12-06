using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Giao diện HUD Chiến Đấu Chuyên Nghiệp kiểu Dead Cells (tự khởi tạo runtime, không làm hỏng UI cũ):
/// - Góc trên bên trái lùi phải gọn gàng để hiển thị rõ đủ thông tin Scroll, Gold, Kill Streak & Mutations.
/// - Góc dưới bên trái nâng cao lên trên để thấy rõ đủ thanh HP + Máu Cam Rally, Flask [H] và 4 ô kỹ năng (Click được hoặc bấm phím!).
/// - Minimap Radar góc trên phải, Thanh máu Boss đáy màn hình, Banner Lời Nguyền & Run Summary.
/// </summary>
public class ProCombatHUD : MonoBehaviour
{
    private static ProCombatHUD instance;
    private static PatrolBoss activeBoss;
    private static Map2MinotaurBoss activeMinotaurBoss;
    private static Map3DemonBoss activeDemonBoss;

    private Player player;
    private DashRoll dash;
    private ParryShield parry;
    private RallyAndFlask rallyFlask;
    private ActiveSkills skills;

    // Horror Vitals HUD (Tách riêng khỏi thanh Skill — giống Ảnh 2: Skull + HP + Stamina + Coin)
    [SerializeField] private Image hpFill;
    [SerializeField] private Image rallyFill;
    [SerializeField] private TextMeshProUGUI hpLabel;
    [SerializeField] private Image staminaFill;
    [SerializeField] private TextMeshProUGUI coinCountTxt;
    private float displayedHpRatio = 1f;
    private float displayedStaminaRatio = 1f;
    private float staminaFlashUntil = 0f;

    // Flask (trên thanh Skill tách biệt)
    [SerializeField] private TextMeshProUGUI flaskLabel;
    [SerializeField] private Image flaskBg;
    [SerializeField] private Button flaskBtn;

    public static void FlashStaminaDepleted()
    {
        if (instance != null) instance.staminaFlashUntil = Time.unscaledTime + 0.32f;
    }

    // 4 Ability Slots
    [SerializeField] private Button dashBtn, parryBtn, bombBtn, waveBtn;
    [SerializeField] private Image dashIconImg, parryIconImg, qIconImg, eIconImg;
    [SerializeField] private Image dashCdMask, parryCdMask, qCdMask, eCdMask;
    [SerializeField] private TextMeshProUGUI dashCdTxt, parryCdTxt, qCdTxt, eCdTxt;
    [SerializeField] private TextMeshProUGUI dashKeyTxt, parryKeyTxt, qKeyTxt, eKeyTxt;

    // Top-left Stats, Gold, Streak & Mutations
    [SerializeField] private TextMeshProUGUI scrollStatsTxt;
    [SerializeField] private TextMeshProUGUI goldTxt;
    [SerializeField] private TextMeshProUGUI streakTxt;
    [SerializeField] private GameObject streakBadge;
    [SerializeField] private TextMeshProUGUI mutationsTxt;

    // Top-center Curse Warning Banner
    [SerializeField] private GameObject curseBanner;
    [SerializeField] private TextMeshProUGUI curseBannerTxt;

    // Bottom-center/right Boss Bar
    [SerializeField] private GameObject bossBarRoot;
    [SerializeField] private TextMeshProUGUI bossNameTxt;
    [SerializeField] private Image bossHpFill;
    [SerializeField] private Image bossTrailFill;
    private float bossTrailAmount = 1f;

    // Run Summary Banner
    [SerializeField] private GameObject summaryBanner;
    [SerializeField] private TextMeshProUGUI summaryTxt;

    public static void EnsureExists(Player targetPlayer)
    {
        activeBoss = null;
        activeMinotaurBoss = null;
        if (instance == null)
        {
            // Tái sử dụng ProCombatHUD đã được đặt sẵn trong Scene (Edit Mode) để không tạo trùng!
            instance = FindAnyObjectByType<ProCombatHUD>();
            if (instance == null)
            {
                var go = new GameObject("ProCombatHUD");
                instance = go.AddComponent<ProCombatHUD>();
            }
        }
        if (instance.hpFill == null)
        {
            instance.BuildHUD();
        }
        // Xóa thanh 5 ô skill cũ nếu còn sót từ bản bake trước đó trong Scene
        var oldDock = instance.transform.Find("BottomLeftSkillDock");
        if (oldDock != null) Destroy(oldDock.gameObject);

        instance.RefreshBossBarSprites();
        instance.RefreshTopLeftBarLayout();
        instance.ConfigureCanvasCamera();
        instance.BindPlayer(targetPlayer);
        instance.BindSkillButtons();
        instance.HideRunSummary();
        if (instance.bossBarRoot != null) instance.bossBarRoot.SetActive(false);
    }

    /// <summary>
    /// Gọi từ Unity Editor để dựng sẵn toàn bộ giao diện HUD vào Scene View ngay ở Edit Mode.
    /// </summary>
    public void BuildHUDForEditor()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }
        BuildHUD();
    }

    private void BindSkillButtons()
    {
        if (dashBtn != null)
        {
            dashBtn.onClick.RemoveAllListeners();
            dashBtn.onClick.AddListener(() => { if (dash != null) dash.TryTriggerDash(); });
        }
        if (parryBtn != null)
        {
            parryBtn.onClick.RemoveAllListeners();
            parryBtn.onClick.AddListener(() => { if (parry != null) parry.TryTriggerParry(); });
        }
        if (bombBtn != null)
        {
            bombBtn.onClick.RemoveAllListeners();
            bombBtn.onClick.AddListener(() => { if (skills != null) skills.TryCastBomb(); });
        }
        if (waveBtn != null)
        {
            waveBtn.onClick.RemoveAllListeners();
            waveBtn.onClick.AddListener(() => { if (skills != null) skills.TryCastWave(); });
        }
        if (flaskBtn != null)
        {
            flaskBtn.onClick.RemoveAllListeners();
            flaskBtn.onClick.AddListener(() => { if (rallyFlask != null) rallyFlask.TryUseFlask(); });
        }
    }

    public static void RegisterActiveBoss(PatrolBoss boss)
    {
        activeBoss = boss;
        if (instance != null && instance.bossBarRoot != null && boss != null)
        {
            instance.bossBarRoot.SetActive(true);
            instance.bossTrailAmount = boss.MaxHealth > 0f ? boss.CurrentHp / boss.MaxHealth : 1f;
        }
        if (boss != null && AudioManager.Instance != null)
            AudioManager.Instance.StartBossMusic();
    }

    public static void UnregisterBoss(PatrolBoss boss)
    {
        if (activeBoss == boss) activeBoss = null;
        if (instance != null && instance.bossBarRoot != null)
        {
            instance.bossBarRoot.SetActive(false);
        }
        if (AudioManager.Instance != null)
            AudioManager.Instance.StopBossMusicFadeOut();
    }

    public static void ShowRunSummary(bool isVictory)
    {
        if (instance == null) return;
        instance.DisplayRunSummary(isVictory);
    }

    private void RefreshBossBarSprites()
    {
        if (bossBarRoot == null) return;
        // Ẩn hoàn toàn khung đen/viền to bên ngoài — chỉ giữ thanh Health Bar sạch sẽ & dày hơn theo chiều dọc!
        var rootImg = bossBarRoot.GetComponent<Image>();
        if (rootImg != null) { rootImg.color = Color.clear; rootImg.enabled = false; }
        var rootOutline = bossBarRoot.GetComponent<Outline>();
        if (rootOutline != null) rootOutline.enabled = false;

        var rootRt = bossBarRoot.GetComponent<RectTransform>();
        if (rootRt != null)
        {
            rootRt.anchoredPosition = new Vector2(-24f, 22f);
            rootRt.sizeDelta = new Vector2(560f, 112f);
        }

        if (bossNameTxt != null)
        {
            var nrt = bossNameTxt.rectTransform;
            nrt.anchorMin = new Vector2(0.5f, 1f);
            nrt.anchorMax = new Vector2(0.5f, 1f);
            nrt.pivot = new Vector2(0.5f, 1f);
            nrt.anchoredPosition = new Vector2(0f, -2f);
            nrt.sizeDelta = new Vector2(540f, 26f);
        }

        var bgSp = Resources.Load<Sprite>("BossHealthBar/boss_bar_bg");
        var fillSp = Resources.Load<Sprite>("BossHealthBar/boss_bar_fill");
        var frameSp = Resources.Load<Sprite>("BossHealthBar/boss_bar_frame");

        var bgTr = bossBarRoot.transform.Find("BossHpBg");
        if (bgTr != null)
        {
            var bgRt = bgTr.GetComponent<RectTransform>();
            if (bgRt != null)
            {
                bgRt.anchorMin = new Vector2(0.5f, 0f);
                bgRt.anchorMax = new Vector2(0.5f, 0f);
                bgRt.pivot = new Vector2(0.5f, 0f);
                bgRt.anchoredPosition = new Vector2(0f, 4f);
                bgRt.sizeDelta = new Vector2(540f, 76f); // Dày hơn rõ rệt về chiều dọc
            }
            var bgImg = bgTr.GetComponent<Image>();
            if (bgImg != null && bgSp != null) { bgImg.sprite = bgSp; bgImg.color = Color.white; }

            var frTr = bgTr.Find("BossFrame");
            if (frTr != null)
            {
                var frRt = frTr.GetComponent<RectTransform>();
                if (frRt != null) { frRt.anchorMin = Vector2.zero; frRt.anchorMax = Vector2.one; frRt.offsetMin = Vector2.zero; frRt.offsetMax = Vector2.zero; }
                var frImg = frTr.GetComponent<Image>();
                if (frImg != null && frameSp != null) { frImg.sprite = frameSp; frImg.color = Color.white; }
            }
            else if (frameSp != null)
            {
                var frGo = new GameObject("BossFrame");
                frGo.transform.SetParent(bgTr, false);
                var frImg = frGo.AddComponent<Image>();
                frImg.sprite = frameSp;
                frImg.color = Color.white;
                frImg.raycastTarget = false;
                var frRt = frImg.rectTransform;
                frRt.anchorMin = Vector2.zero; frRt.anchorMax = Vector2.one; frRt.offsetMin = Vector2.zero; frRt.offsetMax = Vector2.zero;
            }
        }
        if (bossHpFill != null && fillSp != null)
        {
            bossHpFill.sprite = fillSp;
            bossHpFill.color = Color.white;
            var rt = bossHpFill.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
        if (bossTrailFill != null && fillSp != null)
        {
            bossTrailFill.sprite = fillSp;
            var rt = bossTrailFill.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
    }

    private void BindPlayer(Player p)
    {
        player = p;
        if (p == null) return;
        dash = p.GetComponent<DashRoll>();
        parry = p.GetComponent<ParryShield>();
        rallyFlask = p.GetComponent<RallyAndFlask>();
        skills = p.GetComponent<ActiveSkills>();
    }

    private void BuildHUD()
    {
        var canvas = GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        ConfigureCanvasCamera(canvas);
        canvas.sortingOrder = 180;

        var scaler = GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();

        BuildHorrorVitalsHUD();
        // Đã xóa thanh BottomLeftSkillDock theo yêu cầu người dùng
        BuildTopLeftStats();
        BuildBossBar();
        BuildRunSummaryBanner();
    }

    public void ConfigureCanvasCamera(Canvas canvas = null)
    {
        if (canvas == null) canvas = GetComponent<Canvas>();
        if (canvas == null) return;

        // Dùng ScreenSpaceCamera giống Canvas PAUSE gốc của game để kích thước trong Scene View khớp gọn khung Camera!
        var cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        if (cam != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
        }
        else
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        // Kế thừa SortingLayer của Canvas gốc (nếu có) để luôn nổi trên cùng mọi tilemap & background
        var allCanvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        foreach (var other in allCanvases)
        {
            if (other != null && other != canvas && other.sortingLayerID != 0)
            {
                canvas.sortingLayerID = other.sortingLayerID;
                break;
            }
        }
        canvas.sortingOrder = 180;
    }

    /// <summary>
    /// Khung Máu + Stamina + Coin phong cách Horror (tách biệt hoàn toàn khỏi thanh Skill, thiết kế theo Ảnh 2 từ FreeHorrorUi).
    /// </summary>
    private void BuildHorrorVitalsHUD()
    {
        Sprite frameSprite = Resources.Load<Sprite>("HorrorUI/horror_frame_9slice");
        Sprite skullSprite = Resources.Load<Sprite>("HorrorUI/horror_skull");
        Sprite coinSprite  = Resources.Load<Sprite>("HorrorUI/horror_coin");
        Sprite barSprite   = Resources.Load<Sprite>("HorrorUI/horror_bar_fill");

        var root = new GameObject("HorrorVitalsHUD");
        root.transform.SetParent(transform, false);
        var rootRt = root.AddComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0, 1);
        rootRt.anchorMax = new Vector2(0, 1);
        rootRt.pivot = new Vector2(0, 1);
        rootRt.anchoredPosition = new Vector2(20, -18);
        rootRt.sizeDelta = new Vector2(316, 92);

        // 1. Ô chân dung Đầu Lâu mắt đỏ bên trái (88x88)
        var portraitBox = CreateHorrorBox(root.transform, "SkullPortraitBox", new Vector2(0, 0), new Vector2(88, 88), frameSprite);
        var skullGo = new GameObject("SkullIcon");
        skullGo.transform.SetParent(portraitBox.transform, false);
        var skullImg = skullGo.AddComponent<Image>();
        skullImg.sprite = skullSprite;
        skullImg.preserveAspect = true;
        skullImg.raycastTarget = false;
        var srt = skullImg.rectTransform;
        srt.anchorMin = new Vector2(0.5f, 0.5f);
        srt.anchorMax = new Vector2(0.5f, 0.5f);
        srt.anchoredPosition = Vector2.zero;
        srt.sizeDelta = new Vector2(62, 64);

        // 2. Thanh MÁU (HP) — trên cùng bên phải (228x28)
        var hpBox = CreateHorrorBox(root.transform, "HorrorHpBox", new Vector2(84, 0), new Vector2(228, 28), frameSprite);
        rallyFill = CreateHorrorBarImage(hpBox.transform, "RallyFill", barSprite, new Color(0.95f, 0.48f, 0.12f, 0.92f));
        hpFill    = CreateHorrorBarImage(hpBox.transform, "HpFill",    barSprite, new Color(0.68f, 0.06f, 0.08f, 1f));
        hpLabel   = CreateText(hpBox.transform, "40 / 40", 12f, new Color(1f, 0.94f, 0.92f, 0.95f), Vector2.zero, new Vector2(210, 20), TextAlignmentOptions.Center);

        // 3. Thanh STAMINA (dùng để Dash) — ở giữa bên phải (228x26)
        var stamBox = CreateHorrorBox(root.transform, "HorrorStaminaBox", new Vector2(84, -24), new Vector2(228, 26), frameSprite);
        staminaFill = CreateHorrorBarImage(stamBox.transform, "StaminaFill", barSprite, new Color(0.42f, 0.56f, 0.62f, 1f));

        // 4. Ô COIN nhặt được — dưới cùng bên phải, ngắn giật cấp đúng kiểu Ảnh 2 (164x42)
        var coinBox = CreateHorrorBox(root.transform, "HorrorCoinBox", new Vector2(84, -46), new Vector2(164, 42), frameSprite);
        var coinIcoGo = new GameObject("CoinIcon");
        coinIcoGo.transform.SetParent(coinBox.transform, false);
        var coinImg = coinIcoGo.AddComponent<Image>();
        coinImg.sprite = coinSprite;
        coinImg.preserveAspect = true;
        coinImg.raycastTarget = false;
        var crt = coinImg.rectTransform;
        crt.anchorMin = new Vector2(0, 0.5f);
        crt.anchorMax = new Vector2(0, 0.5f);
        crt.pivot = new Vector2(0, 0.5f);
        crt.anchoredPosition = new Vector2(10, 0);
        crt.sizeDelta = new Vector2(20, 24);

        coinCountTxt = CreateText(coinBox.transform, "0", 19f, Color.white, Vector2.zero, new Vector2(118, 30), TextAlignmentOptions.MidlineLeft);
        var txRt = coinCountTxt.rectTransform;
        txRt.anchorMin = new Vector2(0, 0.5f);
        txRt.anchorMax = new Vector2(0, 0.5f);
        txRt.pivot = new Vector2(0, 0.5f);
        txRt.anchoredPosition = new Vector2(36, 0);
        coinCountTxt.fontStyle = FontStyles.Bold;
    }

    private GameObject CreateHorrorBox(Transform parent, string name, Vector2 pos, Vector2 size, Sprite frameSprite)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        if (frameSprite != null)
        {
            img.sprite = frameSprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 0.5f;
            img.color = Color.white;
        }
        else
        {
            img.color = new Color(0.08f, 0.03f, 0.03f, 0.96f);
            AddOutline(go, new Color(0.35f, 0.16f, 0.12f, 1f));
        }
        var rt = img.rectTransform;
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    private Image CreateHorrorBarImage(Transform parent, string name, Sprite barSprite, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = barSprite != null ? barSprite : CombatVFX.GetPixelSprite();
        img.color = color;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)Image.OriginHorizontal.Left;
        img.fillAmount = 1f;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(6, 5);
        rt.offsetMax = new Vector2(-6, -5);
        return img;
    }

    private void BuildBottomLeftCombatBar()
    {
        // Thanh 5 Ô Icon Skill (Noc Collection) tách biệt ở góc dưới bên trái
        Sprite frameSprite = Resources.Load<Sprite>("HorrorUI/horror_frame_9slice");
        var root = CreatePanel(transform, "BottomLeftSkillDock", new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0),
            new Vector2(24, 22), new Vector2(374, 82), new Color(0.07f, 0.03f, 0.04f, 0.90f));
        if (frameSprite != null)
        {
            var rImg = root.GetComponent<Image>();
            rImg.sprite = frameSprite;
            rImg.type = Image.Type.Sliced;
            rImg.pixelsPerUnitMultiplier = 0.5f;
            rImg.color = Color.white;
        }
        else
        {
            AddOutline(root, new Color(0.35f, 0.18f, 0.16f, 0.92f));
        }

        // 4 Ô Kỹ năng có Icon riêng từ Noc Collection: DASH, PARRY, BOMB, WAVE
        dashBtn = CreateSkillSlot(root.transform, new Vector2(10,  9), "SHIFT/K", "DASH",  "SkillIcons/skill_dash",  new Color(0.28f, 0.72f, 0.95f),
            () => { if (dash != null) dash.TryTriggerDash(); }, out dashIconImg, out dashKeyTxt, out dashCdMask, out dashCdTxt);
        parryBtn = CreateSkillSlot(root.transform, new Vector2(82,  9), "L/RMB",   "PARRY", "SkillIcons/skill_parry", new Color(0.35f, 0.95f, 0.38f),
            () => { if (parry != null) parry.TryTriggerParry(); }, out parryIconImg, out parryKeyTxt, out parryCdMask, out parryCdTxt);
        bombBtn = CreateSkillSlot(root.transform, new Vector2(154, 9), "Q / U",   "BOMB",  "SkillIcons/skill_bomb",  new Color(1f, 0.45f, 0.14f),
            () => { if (skills != null) skills.TryCastBomb(); }, out qIconImg, out qKeyTxt, out qCdMask, out qCdTxt);
        waveBtn = CreateSkillSlot(root.transform, new Vector2(226, 9), "E",       "WAVE",  "SkillIcons/skill_wave",  new Color(0.75f, 0.38f, 1f),
            () => { if (skills != null) skills.TryCastWave(); }, out eIconImg, out eKeyTxt, out eCdMask, out eCdTxt);

        // Ô thứ 5: FLASK [H] dùng icon Đàn Hạc Thiên Thần từ Noc Collection + số lượt hồi máu
        var flaskGo = CreatePanel(root.transform, "FlaskBox", new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0),
            new Vector2(298, 9), new Vector2(64, 64), new Color(0.08f, 0.06f, 0.10f, 0.98f));
        AddOutline(flaskGo, new Color(1f, 0.84f, 0.35f, 0.95f));
        flaskBtn = flaskGo.AddComponent<Button>();
        flaskBtn.onClick.AddListener(() => { if (rallyFlask != null) rallyFlask.TryUseFlask(); });

        var flaskIconGo = new GameObject("FlaskIcon");
        flaskIconGo.transform.SetParent(flaskGo.transform, false);
        flaskBg = flaskIconGo.AddComponent<Image>();
        flaskBg.sprite = Resources.Load<Sprite>("SkillIcons/skill_flask");
        flaskBg.preserveAspect = true;
        flaskBg.raycastTarget = false;
        var firt = flaskBg.rectTransform;
        firt.anchorMin = Vector2.zero;
        firt.anchorMax = Vector2.one;
        firt.offsetMin = new Vector2(3, 3);
        firt.offsetMax = new Vector2(-3, -3);

        // Nhãn phím [H] nhỏ ở đáy + số bình (2/2) ở góc trên phải
        var hPill = CreatePanel(flaskGo.transform, "KeyPill", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
            new Vector2(0, 2), new Vector2(58, 15), new Color(0.04f, 0.03f, 0.06f, 0.85f));
        hPill.GetComponent<Image>().raycastTarget = false;
        var hKeyTxt = CreateText(hPill.transform, "[H]", 10f, new Color(1f, 0.94f, 0.65f), Vector2.zero, new Vector2(54, 14), TextAlignmentOptions.Center);
        hKeyTxt.raycastTarget = false;

        var cntBg = CreatePanel(flaskGo.transform, "CountPill", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1),
            new Vector2(-2, -2), new Vector2(28, 16), new Color(0.04f, 0.03f, 0.06f, 0.88f));
        cntBg.GetComponent<Image>().raycastTarget = false;
        flaskLabel = CreateText(cntBg.transform, "2/2", 10.5f, new Color(0.45f, 1f, 0.65f), Vector2.zero, new Vector2(26, 15), TextAlignmentOptions.Center);
        flaskLabel.raycastTarget = false;
    }

    private Button CreateSkillSlot(Transform parent, Vector2 pos, string keyHint, string skillName, string iconPath, Color accent, Action onClick,
        out Image iconImg, out TextMeshProUGUI keyTxt, out Image cdMask, out TextMeshProUGUI cdTxt)
    {
        var slot = CreatePanel(parent, "Slot_" + skillName, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0),
            pos, new Vector2(64, 64), new Color(0.08f, 0.05f, 0.07f, 0.98f));
        AddOutline(slot, accent);

        var btn = slot.AddComponent<Button>();
        btn.onClick.AddListener(() => onClick?.Invoke());

        // Icon chính full khung sắc nét từ Noc Collection (sáng 100% khi sẵn sàng giống [H])
        var iconGo = new GameObject("Icon");
        iconGo.transform.SetParent(slot.transform, false);
        iconImg = iconGo.AddComponent<Image>();
        iconImg.sprite = Resources.Load<Sprite>(iconPath);
        iconImg.color = Color.white;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        var irt = iconImg.rectTransform;
        irt.anchorMin = Vector2.zero;
        irt.anchorMax = Vector2.one;
        irt.offsetMin = new Vector2(3, 3);
        irt.offsetMax = new Vector2(-3, -3);

        // Lớp phủ cooldown (dùng asset PNG thật để lưu được trong Scene/Prefab, tắt khi sẵn sàng!)
        var maskGo = new GameObject("CdMask");
        maskGo.transform.SetParent(slot.transform, false);
        cdMask = maskGo.AddComponent<Image>();
        cdMask.sprite = Resources.Load<Sprite>("HorrorUI/horror_bar_fill") ?? CombatVFX.GetPixelSprite();
        cdMask.raycastTarget = false;
        cdMask.color = new Color(0.02f, 0.02f, 0.05f, 0.56f);
        var mr = cdMask.rectTransform;
        mr.anchorMin = Vector2.zero;
        mr.anchorMax = Vector2.one;
        mr.offsetMin = new Vector2(2, 2);
        mr.offsetMax = new Vector2(-2, -2);
        cdMask.type = Image.Type.Filled;
        cdMask.fillMethod = Image.FillMethod.Vertical;
        cdMask.fillOrigin = (int)Image.OriginVertical.Bottom;
        cdMask.fillAmount = 0f;
        cdMask.enabled = false;

        // Nhãn phím tắt nhỏ gọn ở cạnh đáy để không che hình icon
        var keyPill = CreatePanel(slot.transform, "KeyPill", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
            new Vector2(0, 2), new Vector2(58, 15), new Color(0.04f, 0.03f, 0.06f, 0.85f));
        keyPill.GetComponent<Image>().raycastTarget = false;
        keyTxt = CreateText(keyPill.transform, keyHint, 9.5f, new Color(1f, 0.96f, 0.80f), Vector2.zero, new Vector2(56, 14), TextAlignmentOptions.Center);
        keyTxt.raycastTarget = false;

        cdTxt = CreateText(slot.transform, "", 16, new Color(1f, 0.92f, 0.4f), new Vector2(0, 4), new Vector2(60, 26), TextAlignmentOptions.Center);
        cdTxt.raycastTarget = false;
        return btn;
    }

    private void BuildTopLeftStats()
    {
        // Đặt gọn gàng ngay bên dưới khung Horror HP/Stamina/Coin (y = -114) để không bao giờ chồng chéo
        var box = CreatePanel(transform, "TopLeftStats", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(20, -114), new Vector2(292, 26), new Color(0.08f, 0.04f, 0.05f, 0.84f));
        AddOutline(box, new Color(0.35f, 0.18f, 0.16f, 0.85f));

        scrollStatsTxt = CreateText(box.transform, "<color=#FF4C55>B:0</color>  <color=#C378FF>T:0</color>  <color=#4CE880>S:0</color>",
            12.5f, Color.white, Vector2.zero, new Vector2(276, 22), TextAlignmentOptions.Center);

        streakBadge = CreatePanel(transform, "KillStreakBadge", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(20, -144), new Vector2(292, 24), new Color(0.22f, 0.12f, 0.04f, 0.86f));
        AddOutline(streakBadge, new Color(0.85f, 0.62f, 0.18f, 0.9f));
        streakTxt = CreateText(streakBadge.transform, "STREAK: 0x  (0/5 SCROLL)", 11.5f, new Color(1f, 0.9f, 0.45f), Vector2.zero, new Vector2(278, 20), TextAlignmentOptions.Center);

        var mutBox = CreatePanel(transform, "MutationSlotsBar", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(20, -172), new Vector2(292, 24), new Color(0.11f, 0.05f, 0.16f, 0.84f));
        AddOutline(mutBox, new Color(0.65f, 0.32f, 0.88f, 0.86f));
        mutationsTxt = CreateText(mutBox.transform, "MUTATIONS: (Defeat Elite / Shop [F])", 10.5f, new Color(0.86f, 0.8f, 0.97f), Vector2.zero, new Vector2(278, 20), TextAlignmentOptions.Center);
        mutationsTxt.enableAutoSizing = true;
        mutationsTxt.fontSizeMin = 9f;
        mutationsTxt.fontSizeMax = 11.5f;

        curseBanner = CreatePanel(transform, "CurseWarningBanner", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(20, -200), new Vector2(292, 26), new Color(0.28f, 0.03f, 0.28f, 0.94f));
        AddOutline(curseBanner, new Color(1f, 0.22f, 0.95f, 1f));
        curseBannerTxt = CreateText(curseBanner.transform, "CURSED: 5 KILLS (x2.5 DMG)", 11.5f, new Color(1f, 0.55f, 1f), Vector2.zero, new Vector2(278, 22), TextAlignmentOptions.Center);
        curseBanner.SetActive(false);

        RefreshTopLeftBarLayout();
    }

    private void RefreshTopLeftBarLayout()
    {
        const float barW = 330f;
        const float barH = 28f;
        const float textW = 304f;
        const float textH = 24f;

        ResizeTopLeftBar(scrollStatsTxt, -114f, barW, barH, textW, textH, 16f, 22f);
        ResizeTopLeftBar(streakTxt,      -146f, barW, barH, textW, textH, 14f, 20f);
        ResizeTopLeftBar(mutationsTxt,   -178f, barW, barH, textW, textH, 13f, 19f);
        ResizeTopLeftBar(curseBannerTxt, -210f, barW, barH, textW, textH, 13f, 19f);
    }

    private static void ResizeTopLeftBar(TextMeshProUGUI txt, float yPos, float barW, float barH, float textW, float textH, float minSize, float maxSize)
    {
        if (txt == null) return;
        var parentRt = txt.transform.parent as RectTransform;
        if (parentRt != null)
        {
            parentRt.anchoredPosition = new Vector2(20f, yPos);
            parentRt.sizeDelta = new Vector2(barW, barH);
        }

        GameFontManager.Apply(txt);
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        txt.enableAutoSizing = true;
        txt.fontSizeMin = minSize;
        txt.fontSizeMax = maxSize;
        txt.characterSpacing = 1.6f;
        txt.alignment = TextAlignmentOptions.Center;

        var rt = txt.rectTransform;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(textW, textH);
        // Slightly widen VT323 horizontally for crisp, easy-to-read HUD bars
        rt.localScale = GameLocalization.IsVietnamese ? new Vector3(1.12f, 1.0f, 1.0f) : Vector3.one;
    }

    private void BuildBossBar()
    {
        // Health Bar asset by wolf_viciox: long, anchored to the bottom-right
        // so it remains readable without covering the centre of the arena.
        bossBarRoot = CreatePanel(transform, "BossHealthBar", new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0),
            new Vector2(-24, 22), new Vector2(620, 108), Color.clear);

        bossNameTxt = CreateText(bossBarRoot.transform, "FROST GUARDIAN", 17.5f,
            new Color(0.78f, 0.95f, 1f), new Vector2(0, 40), new Vector2(590, 24), TextAlignmentOptions.Center);

        var barBg = CreateBossBarSprite(bossBarRoot.transform, "BossHpBg", "BossHealthBar/boss_bar_bg", 0);
        bossTrailFill = CreateBossBarSprite(barBg.transform, "BossTrail", "BossHealthBar/boss_bar_fill", 1).GetComponent<Image>();
        bossTrailFill.type = Image.Type.Filled;
        bossTrailFill.fillMethod = Image.FillMethod.Horizontal;
        bossTrailFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        bossTrailFill.color = new Color(1f, 0.92f, 0.72f, 0.78f);

        bossHpFill = CreateBossBarSprite(barBg.transform, "BossHp", "BossHealthBar/boss_bar_fill", 2).GetComponent<Image>();
        bossHpFill.type = Image.Type.Filled;
        bossHpFill.fillMethod = Image.FillMethod.Horizontal;
        bossHpFill.fillOrigin = (int)Image.OriginHorizontal.Left;

        // Empty frame is drawn last so the metallic pixel border never gets clipped by fillAmount.
        CreateBossBarSprite(barBg.transform, "BossFrame", "BossHealthBar/boss_bar_frame", 3);

        RefreshBossBarSprites();
        bossBarRoot.SetActive(false);
    }

    private GameObject CreateBossBarSprite(Transform parent, string name, string resourcePath, int siblingIndex)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.raycastTarget = false;
        image.sprite = Resources.Load<Sprite>(resourcePath) ?? CombatVFX.GetPixelSprite();
        image.color = Color.white;
        image.type = Image.Type.Simple;
        var rect = image.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 4f);
        rect.sizeDelta = new Vector2(590f, 74f);
        go.transform.SetSiblingIndex(siblingIndex);
        return go;
    }

    private void BuildRunSummaryBanner()
    {
        summaryBanner = CreatePanel(transform, "RunSummaryBanner", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(0, -18), new Vector2(660, 96), new Color(0.06f, 0.04f, 0.12f, 0.92f));
        AddOutline(summaryBanner, new Color(1f, 0.82f, 0.25f, 0.95f));

        summaryTxt = CreateText(summaryBanner.transform, "", 15.5f, Color.white, Vector2.zero, new Vector2(630, 84), TextAlignmentOptions.Center);
        summaryBanner.SetActive(false);
    }

    private void DisplayRunSummary(bool isVictory)
    {
        if (summaryBanner == null || summaryTxt == null) return;
        var ks = KillStreakManager.Get();
        float sec = ks.GetElapsedSeconds();
        int mins = Mathf.FloorToInt(sec / 60f);
        int remSec = Mathf.FloorToInt(sec % 60f);

        string header = isVictory ? "<color=#FFD940>VICTORY - RUN SUMMARY</color>" : "<color=#FF4C55>DEFEATED - RUN SUMMARY</color>";
        summaryTxt.text = $"{header}\n" +
                          $"Kills: <b>{ks.TotalKills}</b>  /  Best Streak: <b>{ks.BestStreak}x</b>  /  Parries: <b>{ks.TotalParries}</b>\n" +
                          $"Damage: <b>{Mathf.RoundToInt(ks.TotalDamageDealt)}</b>  /  Scrolls: <b>{ks.ScrollsCollected}</b>  /  Time: <b>{mins:00}:{remSec:00}</b>";
        summaryBanner.SetActive(true);
    }

    private void HideRunSummary()
    {
        if (summaryBanner != null) summaryBanner.SetActive(false);
    }

    private void Update()
    {
        if (player == null)
        {
            var found = FindAnyObjectByType<Player>();
            if (found != null) BindPlayer(found);
            else return;
        }

        UpdateHealthAndFlask();
        UpdateSkillSlots();
        UpdateTopLeftStats();
        UpdateBossBar();
    }

    private void UpdateHealthAndFlask()
    {
        float maxHp = Mathf.Max(0.01f, player.MaxHealth);
        float hpRatio = Mathf.Clamp01(player.CurrentHp / maxHp);
        float rallyRatio = rallyFlask != null ? Mathf.Clamp01((player.CurrentHp + rallyFlask.RallyPool) / maxHp) : hpRatio;

        displayedHpRatio = Mathf.MoveTowards(displayedHpRatio, hpRatio, Time.deltaTime * 2.2f);
        if (hpFill != null) hpFill.fillAmount = displayedHpRatio;
        if (rallyFill != null) rallyFill.fillAmount = rallyRatio;
        if (hpLabel != null) hpLabel.text = $"{Mathf.CeilToInt(player.CurrentHp)} / {Mathf.CeilToInt(maxHp)}";

        // Thanh Stamina mượt mà + nháy cảnh báo khi hết Stamina mà vẫn bấm Dash
        float targetStam = player.StaminaNormalized;
        displayedStaminaRatio = Mathf.MoveTowards(displayedStaminaRatio, targetStam, Time.deltaTime * 3.5f);
        if (staminaFill != null)
        {
            staminaFill.fillAmount = displayedStaminaRatio;
            if (Time.unscaledTime < staminaFlashUntil)
            {
                float flash = Mathf.PingPong(Time.unscaledTime * 18f, 1f);
                staminaFill.color = Color.Lerp(new Color(0.95f, 0.25f, 0.25f, 1f), Color.white, flash);
            }
            else
            {
                staminaFill.color = new Color(0.42f, 0.56f, 0.62f, 1f);
            }
        }

        // Hiển thị số Coin/Vàng nhặt được ngay dưới thanh Stamina (giống Ảnh 2)
        if (coinCountTxt != null)
        {
            coinCountTxt.text = RunManager.Get().Gold.ToString();
        }

        if (rallyFlask != null && flaskLabel != null)
        {
            flaskLabel.text = $"{rallyFlask.FlaskCharges}/{rallyFlask.MaxFlaskCharges}";
            if (flaskBg != null)
            {
                flaskBg.color = rallyFlask.FlaskCharges > 0
                    ? Color.white
                    : new Color(0.35f, 0.35f, 0.38f, 0.75f);
            }
        }
    }

    private void UpdateSkillSlots()
    {
        UpdateSlot(dashIconImg, dashKeyTxt, dashCdMask, dashCdTxt, dash != null ? dash.CooldownNormalized : 1f, dash != null ? dash.CooldownRemaining : 0f);
        UpdateSlot(parryIconImg, parryKeyTxt, parryCdMask, parryCdTxt, parry != null ? parry.CooldownNormalized : 1f, parry != null ? parry.CooldownRemaining : 0f);
        UpdateSlot(qIconImg, qKeyTxt, qCdMask, qCdTxt, skills != null ? skills.GrenadeCooldownNormalized : 1f, skills != null ? skills.GrenadeCooldownRemaining : 0f);
        UpdateSlot(eIconImg, eKeyTxt, eCdMask, eCdTxt, skills != null ? skills.WaveCooldownNormalized : 1f, skills != null ? skills.WaveCooldownRemaining : 0f);
    }

    private void UpdateSlot(Image iconImg, TextMeshProUGUI keyTxt, Image mask, TextMeshProUGUI txt, float readyNorm, float remSec)
    {
        bool onCooldown = remSec > 0.05f;
        if (iconImg != null)
        {
            // Sẵn sàng: sáng rõ 100% như skill [H]; đang cooldown: tối đi 1 chút
            iconImg.color = onCooldown ? new Color(0.50f, 0.50f, 0.56f, 1f) : Color.white;
        }
        if (keyTxt != null)
        {
            keyTxt.color = onCooldown ? new Color(0.55f, 0.55f, 0.62f, 1f) : new Color(1f, 0.96f, 0.80f, 1f);
        }
        if (mask != null)
        {
            mask.enabled = onCooldown;
            mask.fillAmount = onCooldown ? (1f - Mathf.Clamp01(readyNorm)) : 0f;
        }
        if (txt != null)
        {
            txt.text = onCooldown ? $"{remSec:0.0}s" : "";
        }
    }

    private void UpdateTopLeftStats()
    {
        if (scrollStatsTxt != null)
        {
            scrollStatsTxt.text = $"<color=#FF4C55>B:{ScrollUpgradeUI.BrutalityLevel}</color>  " +
                                  $"<color=#C378FF>T:{ScrollUpgradeUI.TacticsLevel}</color>  " +
                                  $"<color=#4CE880>S:{ScrollUpgradeUI.SurvivalLevel}</color>";
        }

        if (goldTxt != null)
        {
            goldTxt.text = $"{RunManager.Get().Gold} G";
        }

        bool vi = GameLocalization.IsVietnamese;

        if (streakTxt != null)
        {
            var ks = KillStreakManager.Get();
            int mod = ks.CurrentStreak % KillStreakManager.ScrollMilestoneInterval;
            streakTxt.text = vi
                ? $"CHUỖI: {ks.CurrentStreak}x  ({mod}/{KillStreakManager.ScrollMilestoneInterval} CUỘN)"
                : $"STREAK: {ks.CurrentStreak}x  ({mod}/{KillStreakManager.ScrollMilestoneInterval} SCROLL)";
            if (streakBadge != null) streakBadge.SetActive(true);
        }

        if (mutationsTxt != null)
        {
            if (MutationSystem.ActiveMutations.Count == 0 && !MutationSystem.HasElementalCoating)
            {
                mutationsTxt.text = vi
                    ? "DI VẬT: (Hạ Elite / Cửa Hàng [F])"
                    : "MUTATIONS: (Defeat Elite / Shop [F])";
            }
            else
            {
                var parts = new List<string>();
                foreach (var m in MutationSystem.ActiveMutations)
                {
                    string hex = ColorUtility.ToHtmlStringRGB(MutationSystem.GetColor(m));
                    string extra = (m == MutationType.ComboFrenzy && MutationSystem.FrenzyStacks > 0) ? $" x{MutationSystem.FrenzyStacks}" : "";
                    parts.Add($"<color=#{hex}>[{MutationSystem.GetShortName(m)}{extra}]</color>");
                }
                if (MutationSystem.HasElementalCoating) parts.Add(vi ? "<color=#FF8833>[KIẾM+]</color>" : "<color=#FF8833>[BLADE+]</color>");
                mutationsTxt.text = string.Join(" ", parts);
            }
        }

        if (curseBanner != null)
        {
            bool cursed = CurseSystem.IsCursed;
            if (curseBanner.activeSelf != cursed) curseBanner.SetActive(cursed);
            if (cursed && curseBannerTxt != null)
            {
                float pulse = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 8f);
                curseBannerTxt.text = vi
                    ? $"BỊ NGUYỀN: CÒN {CurseSystem.CurseKillsRemaining} QUÁI  (x2.5 SÁT THƯƠNG)"
                    : $"CURSED: {CurseSystem.CurseKillsRemaining} KILLS  (x2.5 DMG TAKEN)";
                curseBannerTxt.color = new Color(1f, 0.38f * pulse, 1f, 1f);
            }
        }
    }

    public static void RegisterCustomBoss(Map2MinotaurBoss boss)
    {
        activeMinotaurBoss = boss;
        if (instance != null && instance.bossBarRoot != null)
        {
            instance.bossTrailAmount = 1f;
            instance.bossBarRoot.SetActive(true);
        }
        if (boss != null && AudioManager.Instance != null)
            AudioManager.Instance.StartBossMusic();
    }

    public static void UnregisterCustomBoss(Map2MinotaurBoss boss)
    {
        if (activeMinotaurBoss == boss) activeMinotaurBoss = null;
        if (instance != null && instance.bossBarRoot != null && activeBoss == null && activeMinotaurBoss == null && activeDemonBoss == null)
            instance.bossBarRoot.SetActive(false);
        if (AudioManager.Instance != null)
            AudioManager.Instance.StopBossMusicFadeOut();
    }

    public static void RegisterDemonBoss(Map3DemonBoss boss)
    {
        activeDemonBoss = boss;
        if (instance != null && instance.bossBarRoot != null)
        {
            instance.bossTrailAmount = 1f;
            instance.bossBarRoot.SetActive(true);
        }
        if (boss != null && AudioManager.Instance != null)
            AudioManager.Instance.StartBossMusic();
    }

    public static void UnregisterDemonBoss(Map3DemonBoss boss)
    {
        if (activeDemonBoss == boss) activeDemonBoss = null;
        if (instance != null && instance.bossBarRoot != null && activeBoss == null && activeMinotaurBoss == null && activeDemonBoss == null)
            instance.bossBarRoot.SetActive(false);
        if (AudioManager.Instance != null)
            AudioManager.Instance.StopBossMusicFadeOut();
    }

    private void UpdateBossBar()
    {
        if (bossBarRoot == null) return;

        bool hasPatrolBoss = activeBoss != null && activeBoss.IsAlive;
        bool hasMinoBoss = activeMinotaurBoss != null && activeMinotaurBoss.IsAlive;
        bool hasDemonBoss = activeDemonBoss != null && activeDemonBoss.IsAlive;

        if (!hasPatrolBoss && !hasMinoBoss && !hasDemonBoss)
        {
            if (bossBarRoot.activeSelf) bossBarRoot.SetActive(false);
            return;
        }

        if (!bossBarRoot.activeSelf) bossBarRoot.SetActive(true);

        float ratio;
        string titleText;
        if (hasDemonBoss)
        {
            ratio = activeDemonBoss.MaxHealth > 0f ? Mathf.Clamp01(activeDemonBoss.CurrentHp / activeDemonBoss.MaxHealth) : 0f;
            titleText = activeDemonBoss.IsPhase2
                ? $"{activeDemonBoss.BossTitle} - <color=#FF5522>PHASE II</color>"
                : $"{activeDemonBoss.BossTitle} - <color=#FFB84D>PHASE I</color>";
        }
        else if (hasMinoBoss)
        {
            ratio = activeMinotaurBoss.MaxHealth > 0f ? Mathf.Clamp01(activeMinotaurBoss.CurrentHp / activeMinotaurBoss.MaxHealth) : 0f;
            titleText = activeMinotaurBoss.IsPhase2
                ? $"{activeMinotaurBoss.BossTitle} - <color=#FF6B4A>PHASE II: BLOODRAGE</color>"
                : activeMinotaurBoss.BossTitle;
        }
        else
        {
            ratio = activeBoss.MaxHealth > 0f ? Mathf.Clamp01(activeBoss.CurrentHp / activeBoss.MaxHealth) : 0f;
            titleText = activeBoss.IsPhase2
                ? $"{activeBoss.BossTitle} - <color=#86E8FF>PHASE II: ABSOLUTE ZERO</color>"
                : activeBoss.BossTitle;
        }

        bossTrailAmount = Mathf.Lerp(bossTrailAmount, ratio, Time.deltaTime * 3.5f);

        if (bossHpFill != null)
        {
            bossHpFill.fillAmount = ratio;
            bossHpFill.color = Color.white;
        }
        if (bossTrailFill != null) bossTrailFill.fillAmount = bossTrailAmount;
        if (bossNameTxt != null) bossNameTxt.text = titleText;
    }

    private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        var rect = img.rectTransform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        return go;
    }

    private Image CreateBarImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        img.sprite = Resources.Load<Sprite>("HorrorUI/horror_bar_fill") ?? CombatVFX.GetPixelSprite();
        img.color = color;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)Image.OriginHorizontal.Left;
        img.fillAmount = 1f;
        var r = img.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        return img;
    }

    private TextMeshProUGUI CreateText(Transform parent, string text, float size, Color color, Vector2 pos, Vector2 dims, TextAlignmentOptions align)
    {
        var go = new GameObject("Txt");
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        GameFontManager.Apply(tmp);
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = align;
        var r = tmp.rectTransform;
        r.anchoredPosition = pos;
        r.sizeDelta = dims;
        return tmp;
    }

    private void AddOutline(GameObject go, Color color)
    {
        var o = go.AddComponent<Outline>();
        o.effectColor = color;
        o.effectDistance = new Vector2(1.5f, -1.5f);
    }
}
