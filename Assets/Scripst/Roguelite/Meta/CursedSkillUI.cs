using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Giao diện chọn Kỹ Năng Bị Động Nguyền Rủa (Cursed Passive Skill Picker) khi mở Rương Nguyền Rủa:
/// - Hiển thị 3 thẻ ngẫu nhiên kèm icon pixel-art (agent-sprite-forge), cấp độ và mô tả rõ ràng.
/// - Chọn bằng Click chuột hoặc phím [1] [2] [3], tự khôi phục Time.timeScale = 1f an toàn.
/// - Hiển thị thêm dải icon kỹ năng đang sở hữu ở góc trên phải màn hình.
/// </summary>
public class CursedSkillUI : MonoBehaviour
{
    private static CursedSkillUI instance;

    public static bool IsOpen => instance != null && instance.panelRoot != null && instance.panelRoot.activeSelf;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    private GameObject panelRoot;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI subText;
    private readonly List<CursedSkillId> currentChoices = new List<CursedSkillId>(3);

    private class CardView
    {
        public GameObject Root;
        public Image BorderImg;
        public Image HeaderBg;
        public Image IconImg;
        public TextMeshProUGUI TitleTxt;
        public TextMeshProUGUI LevelTxt;
        public TextMeshProUGUI DescTxt;
        public Button Btn;
    }

    private readonly CardView[] cards = new CardView[3];
    private Transform hudStripRoot;

    public static CursedSkillUI Get()
    {
        if (instance == null)
        {
            var go = new GameObject("CursedSkillUI");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CursedSkillUI>();
            instance.BuildUI();
            CursedPassiveSystem.OnSkillsChanged += instance.RefreshActiveHud;
        }
        return instance;
    }

    public static void ShowSkillChoice(string title = "CURSED CHEST - CHOOSE A PASSIVE SKILL!")
    {
        Get().Open(title);
    }

    private void OnDestroy()
    {
        CursedPassiveSystem.OnSkillsChanged -= RefreshActiveHud;
    }

    private void BuildUI()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 510;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        // Dải icon kỹ năng bị động đang kích hoạt (góc trên bên phải)
        var hudObj = new GameObject("ActiveCursedSkillsHUD");
        hudObj.transform.SetParent(transform, false);
        var hudRt = hudObj.AddComponent<RectTransform>();
        hudRt.anchorMin = new Vector2(1f, 1f);
        hudRt.anchorMax = new Vector2(1f, 1f);
        hudRt.pivot = new Vector2(1f, 1f);
        hudRt.anchoredPosition = new Vector2(-18f, -16f);
        hudRt.sizeDelta = new Vector2(340f, 64f);
        var hlg = hudObj.AddComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleRight;
        hlg.spacing = 10f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hudStripRoot = hudObj.transform;

        // Màn hình chọn 3 thẻ kỹ năng
        panelRoot = new GameObject("PanelRoot");
        panelRoot.transform.SetParent(transform, false);
        var bg = panelRoot.AddComponent<Image>();
        bg.color = new Color(0.05f, 0.02f, 0.09f, 0.90f);
        StretchFill(bg.rectTransform);

        titleText = CreateFittedText(panelRoot.transform, "CURSED CHEST - CHOOSE A PASSIVE SKILL!", 26, 38, new Color(1f, 0.34f, 0.62f), TextAlignmentOptions.Center);
        SetCenterBox(titleText.rectTransform, new Vector2(0, 250), new Vector2(1040, 52));

        subText = CreateFittedText(panelRoot.transform, "Gain a permanent passive power for this run - Click or Press [1] [2] [3]", 16, 22, new Color(0.86f, 0.78f, 0.96f), TextAlignmentOptions.Center);
        SetCenterBox(subText.rectTransform, new Vector2(0, 206), new Vector2(1040, 32));

        float[] xs = { -334f, 0f, 334f };
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            cards[i] = CreateSkillCard(panelRoot.transform, new Vector2(xs[i], -28f), (i + 1).ToString(), () => PickIndex(idx));
        }

        panelRoot.SetActive(false);
        RefreshActiveHud();
    }

    private CardView CreateSkillCard(Transform parent, Vector2 pos, string keyLabel, UnityEngine.Events.UnityAction onClick)
    {
        var view = new CardView();

        var root = new GameObject("SkillCard_" + keyLabel);
        root.transform.SetParent(parent, false);
        var rt = root.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(312, 386);
        rt.anchoredPosition = pos;
        view.Root = root;

        view.BorderImg = root.AddComponent<Image>();
        view.BorderImg.color = new Color(0.85f, 0.25f, 0.55f);

        view.Btn = root.AddComponent<Button>();
        view.Btn.targetGraphic = view.BorderImg;
        view.Btn.onClick.AddListener(onClick);

        var inner = new GameObject("Inner");
        inner.transform.SetParent(root.transform, false);
        var innerImg = inner.AddComponent<Image>();
        HorrorUITheme.ApplyPanel(innerImg, wide: false);
        innerImg.raycastTarget = false;
        var irt = innerImg.rectTransform;
        irt.anchorMin = Vector2.zero;
        irt.anchorMax = Vector2.one;
        irt.offsetMin = new Vector2(4, 4);
        irt.offsetMax = new Vector2(-4, -4);
        inner.AddComponent<RectMask2D>();

        // 1. Header bar
        var header = new GameObject("Header");
        header.transform.SetParent(inner.transform, false);
        view.HeaderBg = header.AddComponent<Image>();
        view.HeaderBg.color = new Color(0.2f, 0.1f, 0.28f, 0.95f);
        view.HeaderBg.raycastTarget = false;
        var hrt = view.HeaderBg.rectTransform;
        hrt.anchorMin = new Vector2(0, 1);
        hrt.anchorMax = new Vector2(1, 1);
        hrt.pivot = new Vector2(0.5f, 1);
        hrt.anchoredPosition = Vector2.zero;
        hrt.sizeDelta = new Vector2(0, 58);

        var badge = new GameObject("KeyBadge");
        badge.transform.SetParent(header.transform, false);
        var badgeImg = badge.AddComponent<Image>();
        badgeImg.color = new Color(0.05f, 0.04f, 0.09f, 0.92f);
        badgeImg.raycastTarget = false;
        var brt = badgeImg.rectTransform;
        brt.anchorMin = new Vector2(0, 0.5f);
        brt.anchorMax = new Vector2(0, 0.5f);
        brt.pivot = new Vector2(0, 0.5f);
        brt.anchoredPosition = new Vector2(12, 0);
        brt.sizeDelta = new Vector2(34, 34);

        var keyTxt = CreateFittedText(badge.transform, keyLabel, 18, 24, Color.white, TextAlignmentOptions.Center);
        StretchFill(keyTxt.rectTransform);

        view.TitleTxt = CreateFittedText(header.transform, "SKILL NAME", 18, 26, Color.white, TextAlignmentOptions.MidlineLeft);
        var trt = view.TitleTxt.rectTransform;
        trt.anchorMin = new Vector2(0, 0);
        trt.anchorMax = new Vector2(1, 1);
        trt.offsetMin = new Vector2(54, 4);
        trt.offsetMax = new Vector2(-10, -4);

        // 2. Pixel-art Icon showcase frame
        var iconFrame = new GameObject("IconFrame");
        iconFrame.transform.SetParent(inner.transform, false);
        var iconFrameImg = iconFrame.AddComponent<Image>();
        HorrorUITheme.ApplySquareSlot(iconFrameImg);
        iconFrameImg.raycastTarget = false;
        var ifrt = iconFrameImg.rectTransform;
        ifrt.anchorMin = new Vector2(0.5f, 1f);
        ifrt.anchorMax = new Vector2(0.5f, 1f);
        ifrt.pivot = new Vector2(0.5f, 1f);
        ifrt.anchoredPosition = new Vector2(0, -68);
        ifrt.sizeDelta = new Vector2(106, 106);

        var iconObj = new GameObject("Icon");
        iconObj.transform.SetParent(iconFrame.transform, false);
        view.IconImg = iconObj.AddComponent<Image>();
        view.IconImg.preserveAspect = true;
        view.IconImg.raycastTarget = false;
        var icrt = view.IconImg.rectTransform;
        icrt.anchorMin = Vector2.zero;
        icrt.anchorMax = Vector2.one;
        icrt.offsetMin = new Vector2(8, 8);
        icrt.offsetMax = new Vector2(-8, -8);

        // 3. Level strip
        view.LevelTxt = CreateFittedText(inner.transform, "NEW - LV 1", 16, 22, new Color(1f, 0.86f, 0.35f), TextAlignmentOptions.Center);
        var lrt = view.LevelTxt.rectTransform;
        lrt.anchorMin = new Vector2(0, 1);
        lrt.anchorMax = new Vector2(1, 1);
        lrt.pivot = new Vector2(0.5f, 1);
        lrt.anchoredPosition = new Vector2(0, -182);
        lrt.sizeDelta = new Vector2(-20, 32);

        // 4. Description box
        view.DescTxt = CreateFittedText(inner.transform, "", 15, 20, new Color(0.92f, 0.94f, 0.98f), TextAlignmentOptions.TopLeft);
        var drt = view.DescTxt.rectTransform;
        drt.anchorMin = new Vector2(0, 0);
        drt.anchorMax = new Vector2(1, 1);
        drt.offsetMin = new Vector2(16, 14);
        drt.offsetMax = new Vector2(-16, -218);

        return view;
    }

    private void Open(string title)
    {
        bool vi = GameLocalization.IsVietnamese;
        if (titleText != null)
            titleText.text = vi ? "RƯƠNG BỊ NGUYỀN - CHỌN KỸ NĂNG BỊ ĐỘNG!" : title;
        if (subText != null)
            subText.text = vi
                ? "Nhận sức mạnh bị động vĩnh viễn cho lượt chơi - Click hoặc Bấm [1] [2] [3]"
                : "Gain a permanent passive power for this run - Click or Press [1] [2] [3]";

        // Chọn ngẫu nhiên 3 kỹ năng từ danh mục (ưu tiên các kỹ năng chưa đạt Max Level)
        var pool = new List<CursedSkillId>();
        foreach (var item in CursedPassiveSystem.Catalog)
        {
            if (CursedPassiveSystem.GetLevel(item.Id) < CursedPassiveSystem.MaxLevel)
                pool.Add(item.Id);
        }
        if (pool.Count < 3)
        {
            foreach (var item in CursedPassiveSystem.Catalog)
                if (!pool.Contains(item.Id)) pool.Add(item.Id);
        }

        // Fisher-Yates shuffle
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }

        currentChoices.Clear();
        for (int i = 0; i < 3 && i < pool.Count; i++)
        {
            var id = pool[i];
            currentChoices.Add(id);
            PopulateCard(cards[i], CursedPassiveSystem.GetInfo(id));
        }

        HitStop.Cancel();
        panelRoot.SetActive(true);
        Time.timeScale = 0f;
    }

    private void PopulateCard(CardView card, CursedSkillInfo info)
    {
        bool vi = GameLocalization.IsVietnamese;
        int curLv = CursedPassiveSystem.GetLevel(info.Id);
        int nextLv = Mathf.Min(curLv + 1, CursedPassiveSystem.MaxLevel);

        card.BorderImg.color = info.AccentColor;
        card.HeaderBg.color = new Color(info.AccentColor.r * 0.32f, info.AccentColor.g * 0.32f, info.AccentColor.b * 0.32f, 0.96f);
        card.TitleTxt.text = CursedPassiveSystem.GetLocalizedName(info.Id);
        card.IconImg.sprite = Resources.Load<Sprite>(info.IconPath);

        string tag = CursedPassiveSystem.GetLocalizedTag(info.Id);
        if (curLv == 0)
            card.LevelTxt.text = vi
                ? $"<color=#4ADE80><b>* MỚI - CẤP 1</b></color>  <color=#CBD5E1>({tag})</color>"
                : $"<color=#4ADE80><b>* NEW - LV 1</b></color>  <color=#CBD5E1>({tag})</color>";
        else if (curLv < CursedPassiveSystem.MaxLevel)
            card.LevelTxt.text = vi
                ? $"<color=#FACC15><b>+ NÂNG CẤP {curLv} -> {nextLv}</b></color>"
                : $"<color=#FACC15><b>+ UPGRADE LV.{curLv} -> LV.{nextLv}</b></color>";
        else
            card.LevelTxt.text = vi
                ? $"<color=#F472B6><b>* TỐI ĐA (CẤP {curLv})</b></color>"
                : $"<color=#F472B6><b>* MAXED (LV.{curLv})</b></color>";

        string desc = CursedPassiveSystem.GetLocalizedDescription(info.Id);
        string hint = CursedPassiveSystem.GetLocalizedUpgradeHint(info.Id);
        string upLbl = vi ? "NÂNG CẤP:" : "Upgrade:";
        card.DescTxt.text = $"{desc}\n\n<color=#FDE68A><b>{upLbl}</b> {hint}</color>";
    }

    private void Update()
    {
        if (!IsOpen) return;
        if (Input.GetKeyDown(KeyCode.Alpha1)) PickIndex(0);
        else if (Input.GetKeyDown(KeyCode.Alpha2)) PickIndex(1);
        else if (Input.GetKeyDown(KeyCode.Alpha3)) PickIndex(2);
    }

    private void PickIndex(int idx)
    {
        if (!IsOpen || idx < 0 || idx >= currentChoices.Count) return;
        var chosen = currentChoices[idx];

        panelRoot.SetActive(false);
        HitStop.Cancel();
        Time.timeScale = 1f;

        CursedPassiveSystem.GrantOrUpgrade(chosen);
    }

    private void RefreshActiveHud()
    {
        if (hudStripRoot == null) return;
        for (int i = hudStripRoot.childCount - 1; i >= 0; i--)
            Destroy(hudStripRoot.GetChild(i).gameObject);

        foreach (var kv in CursedPassiveSystem.ActiveSkills)
        {
            if (kv.Value <= 0) continue;
            var info = CursedPassiveSystem.GetInfo(kv.Key);

            var slot = new GameObject("ActiveSkill_" + kv.Key);
            slot.transform.SetParent(hudStripRoot, false);
            var srt = slot.AddComponent<RectTransform>();
            srt.sizeDelta = new Vector2(54f, 54f);
            var border = slot.AddComponent<Image>();
            border.color = info.AccentColor;

            var inner = new GameObject("Inner");
            inner.transform.SetParent(slot.transform, false);
            var innerImg = inner.AddComponent<Image>();
            innerImg.color = new Color(0.06f, 0.05f, 0.11f, 0.92f);
            var irt = innerImg.rectTransform;
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(2, 2);
            irt.offsetMax = new Vector2(-2, -2);

            var ico = new GameObject("Icon");
            ico.transform.SetParent(inner.transform, false);
            var icoImg = ico.AddComponent<Image>();
            icoImg.sprite = Resources.Load<Sprite>(info.IconPath);
            icoImg.preserveAspect = true;
            var icrt = icoImg.rectTransform;
            icrt.anchorMin = Vector2.zero;
            icrt.anchorMax = Vector2.one;
            icrt.offsetMin = new Vector2(4, 4);
            icrt.offsetMax = new Vector2(-4, -4);

            var lvTxt = CreateFittedText(slot.transform, $"Lv{kv.Value}", 10, 12, Color.white, TextAlignmentOptions.BottomRight);
            var lrt = lvTxt.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(2, 2);
            lrt.offsetMax = new Vector2(-3, -2);
        }
    }

    private static TextMeshProUGUI CreateFittedText(Transform parent, string content, float minSize, float maxSize, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        GameFontManager.Apply(tmp);
        tmp.text = content;
        tmp.color = color;
        tmp.alignment = align;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = minSize;
        tmp.fontSizeMax = maxSize;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void StretchFill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void SetCenterBox(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
}
