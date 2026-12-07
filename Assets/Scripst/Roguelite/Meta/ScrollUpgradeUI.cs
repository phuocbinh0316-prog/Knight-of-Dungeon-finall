using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum ScrollStatType
{
    Brutality, // Đỏ: +25% Melee & Crit Damage
    Tactics,   // Tím: -18% Skill/Dash Cooldown, +25% Skill Damage
    Survival   // Xanh lá: +2 Max HP, +1 Flask Charge & Hồi máu
}

/// <summary>
/// Giao diện chọn Cuộn Sức Mạnh (Power Scroll) chuẩn phong cách thẻ Dead Cells gọn gàng:
/// - 3 dải ngang rõ ràng (Header + Badge | Stat Strip | Mô tả căn trái gọn trong khung + RectMask2D).
/// - Hủy HitStop & luôn khôi phục Time.timeScale = 1f khi đóng (không bao giờ bị lag/slow-mo sau khi chọn!).
/// </summary>
public class ScrollUpgradeUI : MonoBehaviour
{
    private static ScrollUpgradeUI instance;

    public static int BrutalityLevel { get; private set; }
    public static int TacticsLevel { get; private set; }
    public static int SurvivalLevel { get; private set; }

    public static float BrutalityDamageMultiplier => 1f + BrutalityLevel * 0.25f;
    public static float TacticsSkillDamageMultiplier => 1f + TacticsLevel * 0.25f;
    public static float TacticsCooldownMultiplier => Mathf.Pow(0.82f, TacticsLevel);
    public static float SurvivalBonusHealth => SurvivalLevel * 2f;

    public static bool IsOpen => instance != null && instance.panelRoot != null && instance.panelRoot.activeSelf;

    public static event Action OnStatsChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void InitStaticOnPlay()
    {
        instance = null;
        BrutalityLevel = 0;
        TacticsLevel = 0;
        SurvivalLevel = 0;
        OnStatsChanged = null;
    }

    private GameObject panelRoot;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI subText;
    private TextMeshProUGUI brutalityTitleTxt, tacticsTitleTxt, survivalTitleTxt;
    private TextMeshProUGUI brutalityStatTxt, tacticsStatTxt, survivalStatTxt;
    private TextMeshProUGUI brutalityDescTxt, tacticsDescTxt, survivalDescTxt;
    private TextMeshProUGUI brutalityFootTxt, tacticsFootTxt, survivalFootTxt;

    public static void ResetRunStats()
    {
        BrutalityLevel = 0;
        TacticsLevel = 0;
        SurvivalLevel = 0;
        OnStatsChanged?.Invoke();
    }

    public static void RestoreRunStats(int brutality, int tactics, int survival)
    {
        BrutalityLevel = Mathf.Max(0, brutality);
        TacticsLevel = Mathf.Max(0, tactics);
        SurvivalLevel = Mathf.Max(0, survival);
        OnStatsChanged?.Invoke();
    }

    public static ScrollUpgradeUI Get()
    {
        if (instance == null)
        {
            var go = new GameObject("ScrollUpgradeUI");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ScrollUpgradeUI>();
            instance.BuildUI();
        }
        return instance;
    }

    public static void ShowScrollChoice(string title = "POWER SCROLL FOUND!")
    {
        Get().Open(title);
    }

    private void BuildUI()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        panelRoot = new GameObject("PanelRoot");
        panelRoot.transform.SetParent(transform, false);
        var bg = panelRoot.AddComponent<Image>();
        bg.color = new Color(0.04f, 0.04f, 0.09f, 0.88f);
        StretchFill(bg.rectTransform);

        titleText = CreateFittedText(panelRoot.transform, "POWER SCROLL FOUND!", 28, 42, new Color(1f, 0.88f, 0.3f), TextAlignmentOptions.Center);
        SetCenterBox(titleText.rectTransform, new Vector2(0, 242), new Vector2(980, 54));

        subText = CreateFittedText(panelRoot.transform, "Choose 1 Power Path - Click or Press [1] [2] [3]", 16, 22, new Color(0.78f, 0.82f, 0.92f), TextAlignmentOptions.Center);
        SetCenterBox(subText.rectTransform, new Vector2(0, 198), new Vector2(980, 32));

        // 3 Upgrade cards matching Fire Knight (pixel-art badges + dimmed pixel watermark backgrounds!)
        CreateDeadCellsCard(panelRoot.transform, new Vector2(-312, -24),
            new Color(0.88f, 0.22f, 0.28f), "1", "BRUTALITY", "CursedSkills/fire_orb",
            out brutalityTitleTxt, out brutalityStatTxt, out brutalityDescTxt, out brutalityFootTxt,
            () => Pick(ScrollStatType.Brutality));

        CreateDeadCellsCard(panelRoot.transform, new Vector2(0, -24),
            new Color(0.62f, 0.32f, 0.95f), "2", "TACTICS", "CursedSkills/storm_cloud",
            out tacticsTitleTxt, out tacticsStatTxt, out tacticsDescTxt, out tacticsFootTxt,
            () => Pick(ScrollStatType.Tactics));

        CreateDeadCellsCard(panelRoot.transform, new Vector2(312, -24),
            new Color(0.22f, 0.78f, 0.45f), "3", "SURVIVAL", "SkillIcons/skill_flask",
            out survivalTitleTxt, out survivalStatTxt, out survivalDescTxt, out survivalFootTxt,
            () => Pick(ScrollStatType.Survival));

        panelRoot.SetActive(false);
    }

    private void CreateDeadCellsCard(Transform parent, Vector2 pos, Color accent, string keyTag, string title, string watermarkResPath,
        out TextMeshProUGUI titleTxt, out TextMeshProUGUI statTxt, out TextMeshProUGUI descTxt, out TextMeshProUGUI footTxt, Action onClick)
    {
        const float cardW = 290f;
        const float cardH = 346f; // 58 Header + 72 Stat + 162 Body + 2 Divider + 52 Footer = 346px

        var card = new GameObject("ScrollCard_" + title);
        card.transform.SetParent(parent, false);
        var cardImg = card.AddComponent<Image>();
        HorrorUITheme.ApplyPanel(cardImg, wide: false, tint: Color.Lerp(Color.white, accent, 0.14f));
        SetCenterBox(cardImg.rectTransform, pos, new Vector2(cardW, cardH));

        // Viền mỏng sắc nét + Mask đảm bảo 100% chữ không bao giờ tràn ra ngoài thẻ!
        var outline = card.AddComponent<Outline>();
        outline.effectColor = accent;
        outline.effectDistance = new Vector2(2f, -2f);
        card.AddComponent<RectMask2D>();

        var btn = card.AddComponent<Button>();
        var cb = btn.colors;
        cb.highlightedColor = new Color(1.18f, 1.18f, 1.24f, 1f);
        cb.pressedColor = new Color(0.88f, 0.88f, 0.92f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick());

        // --- DẢI 1: HEADER (58px trên cùng) ---
        var headerBand = CreateBand(card.transform, "HeaderBand", 0f, 58f, new Color(0.08f, 0.08f, 0.12f, 0.96f));
        // Ô vuông pixel HorrorUI cho số phím [1] [2] [3] (chuẩn pixel art thay vì ô phẳng!)
        var iconBox = new GameObject("KeyBadge");
        iconBox.transform.SetParent(headerBand.transform, false);
        var iconImg = iconBox.AddComponent<Image>();
        HorrorUITheme.ApplySquareSlot(iconImg, tint: Color.Lerp(Color.white, accent, 0.45f));
        var ir = iconImg.rectTransform;
        ir.anchorMin = new Vector2(0, 0.5f);
        ir.anchorMax = new Vector2(0, 0.5f);
        ir.pivot = new Vector2(0, 0.5f);
        ir.anchoredPosition = new Vector2(10, 0);
        ir.sizeDelta = new Vector2(40, 40);

        var keyTxt = CreateFittedText(iconBox.transform, keyTag, 18, 24, Color.white, TextAlignmentOptions.Center);
        StretchFill(keyTxt.rectTransform, 2, 2, 2, 2);

        titleTxt = CreateFittedText(headerBand.transform, title, 18, 26, Color.Lerp(accent, Color.white, 0.35f), TextAlignmentOptions.Left);
        titleTxt.textWrappingMode = TextWrappingModes.NoWrap;
        StretchFill(titleTxt.rectTransform, 58, 10, 6, 6);

        // --- DẢI 2: STAT STRIP (72px màu nhấn) ---
        var statBand = CreateBand(card.transform, "StatBand", 58f, 72f, new Color(accent.r * 0.32f, accent.g * 0.28f, accent.b * 0.38f, 0.92f));
        statTxt = CreateFittedText(statBand.transform, "", 14f, 19.5f, Color.white, TextAlignmentOptions.Left);
        StretchFill(statTxt.rectTransform, 14, 14, 6, 6);

        // --- DẢI 3: MÔ TẢ CHI TIẾT (162px nền tối sâu + hình nền mờ pixel art chống trống trải!) ---
        var bodyBand = CreateBand(card.transform, "BodyBand", 130f, 162f, new Color(0.05f, 0.05f, 0.09f, 0.95f));

        // Hình nền mờ pixel art ở góc dưới phải của phần mô tả
        var wmSprite = Resources.Load<Sprite>(watermarkResPath);
        if (wmSprite != null)
        {
            var wmGo = new GameObject("PixelWatermark");
            wmGo.transform.SetParent(bodyBand.transform, false);
            var wmImg = wmGo.AddComponent<Image>();
            wmImg.sprite = wmSprite;
            wmImg.preserveAspect = true;
            wmImg.raycastTarget = false;
            wmImg.color = new Color(accent.r * 0.7f + 0.3f, accent.g * 0.7f + 0.3f, accent.b * 0.7f + 0.3f, 0.16f);
            var wmRt = wmImg.rectTransform;
            wmRt.anchorMin = new Vector2(1f, 0f);
            wmRt.anchorMax = new Vector2(1f, 0f);
            wmRt.pivot = new Vector2(1f, 0f);
            wmRt.anchoredPosition = new Vector2(-12f, 8f);
            wmRt.sizeDelta = new Vector2(118f, 118f);
        }

        descTxt = CreateFittedText(bodyBand.transform, "", 14f, 19f, new Color(0.92f, 0.94f, 0.98f), TextAlignmentOptions.TopLeft);
        StretchFill(descTxt.rectTransform, 14, 14, 10, 8);

        // Đường kẻ ngang mảnh ở đáy phần mô tả
        CreateBand(card.transform, "Divider", 292f, 2f, new Color(accent.r, accent.g, accent.b, 0.55f));

        // --- DẢI 4: FOOTER NÚT CHỌN (52px đáy, 294..346px nằm trọn trong cardH=346) ---
        var footerBand = CreateBand(card.transform, "FooterBand", 294f, 52f, new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.28f, 1f));
        HorrorUITheme.ApplyButton(footerBand.GetComponent<Image>(), primaryRed: true, tint: Color.Lerp(Color.white, accent, 0.25f));
        footTxt = CreateFittedText(footerBand.transform, $"PRESS [{keyTag}] TO SELECT", 13f, 18f, Color.Lerp(accent, Color.white, 0.45f), TextAlignmentOptions.Center);
        footTxt.textWrappingMode = TextWrappingModes.NoWrap;
        StretchFill(footTxt.rectTransform, 10, 10, 6, 6);
    }

    private static GameObject CreateBand(Transform parent, string name, float topOffset, float height, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        var r = img.rectTransform;
        r.anchorMin = new Vector2(0, 1);
        r.anchorMax = new Vector2(1, 1);
        r.pivot = new Vector2(0.5f, 1);
        r.anchoredPosition = new Vector2(0, -topOffset);
        r.sizeDelta = new Vector2(0, height);
        return go;
    }

    private static TextMeshProUGUI CreateFittedText(Transform parent, string content, float minSize, float maxSize, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject("Txt");
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        GameFontManager.Apply(tmp);
        tmp.text = content;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = minSize;
        tmp.fontSizeMax = maxSize;
        tmp.lineSpacing = 4f;
        return tmp;
    }

    private static void StretchFill(RectTransform r, float left = 0, float right = 0, float top = 0, float bottom = 0)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(left, bottom);
        r.offsetMax = new Vector2(-right, -top);
    }

    private static void SetCenterBox(RectTransform r, Vector2 pos, Vector2 size)
    {
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private void Open(string title)
    {
        if (panelRoot.activeSelf) return;

        // QUAN TRỌNG: Hủy mọi HitStop (0.05f) đang chạy trước khi pause để không bị kẹt slow-mo sau khi chọn!
        HitStop.Cancel();
        Time.timeScale = 0f;

        bool vi = GameLocalization.IsVietnamese;
        if (titleText != null)
            titleText.text = vi ? "CUỘN SỨC MẠNH!" : title;
        if (subText != null)
            subText.text = vi ? "Chọn 1 Nhánh Sức Mạnh - Click hoặc Bấm [1] [2] [3]" : "Choose 1 Power Path - Click or Press [1] [2] [3]";

        if (brutalityTitleTxt != null) brutalityTitleTxt.text = vi ? "CUỒNG BẠO" : "BRUTALITY";
        if (tacticsTitleTxt != null) tacticsTitleTxt.text = vi ? "CHIẾN THUẬT" : "TACTICS";
        if (survivalTitleTxt != null) survivalTitleTxt.text = vi ? "SINH TỒN" : "SURVIVAL";

        if (brutalityStatTxt != null)
            brutalityStatTxt.text = vi
                ? $"Cấp {BrutalityLevel} -> {BrutalityLevel + 1}\n+25% Sát Thương Cận Chiến (x{BrutalityDamageMultiplier + 0.25f:0.00})"
                : $"Lv {BrutalityLevel} -> {BrutalityLevel + 1}\n+25% Melee Damage (Total: x{BrutalityDamageMultiplier + 0.25f:0.00})";
        if (tacticsStatTxt != null)
            tacticsStatTxt.text = vi
                ? $"Cấp {TacticsLevel} -> {TacticsLevel + 1}\n-18% Hồi Lướt & +25% Sát Thương Bị Động"
                : $"Lv {TacticsLevel} -> {TacticsLevel + 1}\n-18% Dash CD & +25% Cursed Skill DMG";
        if (survivalStatTxt != null)
            survivalStatTxt.text = vi
                ? $"Cấp {SurvivalLevel} -> {SurvivalLevel + 1}\n+10 Máu Tối Đa, +1 Bình [R] & Hồi 100%"
                : $"Lv {SurvivalLevel} -> {SurvivalLevel + 1}\n+10 Max HP, +1 Flask [R] & 100% Heal";

        if (brutalityDescTxt != null)
            brutalityDescTxt.text = vi
                ? "- Tăng sát thương chém [J], nặng [K], chiêu lửa [L] & đòn trên không.\n- Tăng sát thương Chí Mạng & Đánh Lén Sau Lưng."
                : "- Boosts slashes [J], heavy [K], special [L] & Air Attacks.\n- Increases Critical Hit & Backstab damage.";
        if (tacticsDescTxt != null)
            tacticsDescTxt.text = vi
                ? "- Giảm thời gian hồi Lướt [LeftShift] giúp cơ động hơn.\n- Tăng +25% sát thương mọi Kỹ Năng Bị Động Rương Bị Nguyền."
                : "- Reduces Dash [LeftShift] cooldown for higher mobility.\n- Increases all Cursed Chest Passive Skill damage by +25%.";
        if (survivalDescTxt != null)
            survivalDescTxt.text = vi
                ? "- Tăng +10 Máu Tối Đa và nạp thêm +1 Bình Máu [R].\n- Hồi ngay 100% Máu khi chọn."
                : "- Grants +10 Max HP and restores +1 Flask [R] charge.\n- Immediately heals 100% of your HP on selection.";

        if (brutalityFootTxt != null) brutalityFootTxt.text = vi ? "BẤM [1] HOẶC CLICK CHỌN" : "PRESS [1] OR CLICK";
        if (tacticsFootTxt != null) tacticsFootTxt.text = vi ? "BẤM [2] HOẶC CLICK CHỌN" : "PRESS [2] OR CLICK";
        if (survivalFootTxt != null) survivalFootTxt.text = vi ? "BẤM [3] HOẶC CLICK CHỌN" : "PRESS [3] OR CLICK";

        panelRoot.SetActive(true);
    }

    private void Update()
    {
        if (panelRoot == null || !panelRoot.activeSelf) return;

        if (Input.GetKeyDown(KeyCode.Alpha1)) Pick(ScrollStatType.Brutality);
        else if (Input.GetKeyDown(KeyCode.Alpha2)) Pick(ScrollStatType.Tactics);
        else if (Input.GetKeyDown(KeyCode.Alpha3)) Pick(ScrollStatType.Survival);
    }

    private void Pick(ScrollStatType stat)
    {
        var player = FindAnyObjectByType<Player>();
        Color col = Color.white;
        string label = "";

        switch (stat)
        {
            case ScrollStatType.Brutality:
                BrutalityLevel++;
                col = new Color(1f, 0.3f, 0.3f);
                label = "BRUTALITY +1!";
                break;
            case ScrollStatType.Tactics:
                TacticsLevel++;
                col = new Color(0.75f, 0.45f, 1f);
                label = "TACTICS +1!";
                break;
            case ScrollStatType.Survival:
                SurvivalLevel++;
                col = new Color(0.3f, 1f, 0.5f);
                label = "SURVIVAL +1!";
                if (player != null)
                {
                    player.IncreaseMaxHealth(10f, fullHeal: true);
                    var flask = player.GetComponent<RallyAndFlask>();
                    if (flask != null) flask.AddFlaskCharge(1, increaseMax: true);
                }
                break;
        }

        panelRoot.SetActive(false);

        // Luôn khôi phục tốc độ game chuẩn 1.0f ngay lập tức — triệt tiêu hoàn toàn lỗi lag/chậm nhiều giây!
        HitStop.Cancel();
        Time.timeScale = 1f;

        if (player != null)
        {
            DamagePopup.SpawnText(player.transform.position + Vector3.up * 1.1f, label, col, 7.2f);
            CombatVFX.SpawnShockwave(player.transform.position, col, 0.3f, 2.8f, 0.35f);
        }
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Win();

        KillStreakManager.Get().RegisterScrollCollected();
        OnStatsChanged?.Invoke();
    }
}
