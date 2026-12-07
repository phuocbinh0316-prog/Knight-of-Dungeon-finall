using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Two-step Horror-themed Play Flow on MainMenu:
/// Step 1: Select Difficulty (EASY MODE / HARD MODE) showing saved slot counts.
/// Step 2: Opens LOAD DATA panel for the chosen Difficulty showing:
///         - "+ NEW GAME" button at the top
///         - Up to 10 Checkpoint Save Data slots (newest first) with Map, Checkpoint badge,
///           Gold, HP, Timestamp, LOAD button, and Delete (X) button.
/// </summary>
public class DifficultySelectUI : MonoBehaviour
{
    private static DifficultySelectUI instance;
    private GameObject rootCanvas;
    private DifficultyMode selectedMode = DifficultyMode.Easy;
    private bool showingLoadData;

    public static void Show()
    {
        if (instance == null)
        {
            var go = new GameObject("DifficultySelectUI");
            instance = go.AddComponent<DifficultySelectUI>();
        }
        instance.showingLoadData = false;
        instance.RebuildUI();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (rootCanvas != null) Destroy(rootCanvas);
    }

    private void Update()
    {
        if (rootCanvas != null && rootCanvas.activeSelf && Input.GetKeyDown(KeyCode.Escape))
        {
            if (showingLoadData)
            {
                showingLoadData = false;
                RebuildUI();
            }
            else
            {
                Close();
            }
        }
    }

    public void Close()
    {
        if (rootCanvas != null) rootCanvas.SetActive(false);
    }

    private void RebuildUI()
    {
        if (rootCanvas != null) Destroy(rootCanvas);

        bool vi = GameLocalization.IsVietnamese;

        rootCanvas = new GameObject("DifficultySelectCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = rootCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 580;

        var scaler = rootCanvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;

        // Dimmed backdrop
        var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        backdrop.transform.SetParent(rootCanvas.transform, false);
        var brt = backdrop.GetComponent<RectTransform>();
        brt.anchorMin = Vector2.zero;
        brt.anchorMax = Vector2.one;
        brt.offsetMin = Vector2.zero;
        brt.offsetMax = Vector2.zero;
        backdrop.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.05f, 0.80f);
        backdrop.GetComponent<Button>().onClick.AddListener(Close);

        if (!showingLoadData)
            BuildDifficultyChoicePanel(vi);
        else
            BuildLoadDataPanel(vi, selectedMode);
    }

    // ==================== STEP 1: CHOOSE DIFFICULTY (EASY / HARD) ====================

    private void BuildDifficultyChoicePanel(bool vi)
    {
        const float panelW = 820f;
        const float panelH = 440f;
        var panel = CreateMainPanel(panelW, panelH);

        CreateTMP(panel.transform, "Title",
            vi ? "CHỌN CHẾ ĐỘ CHƠI" : "SELECT DIFFICULTY",
            vi ? 46f : 30f, new Color(1f, 0.86f, 0.32f),
            new Vector2(0f, panelH * 0.5f - 58f), new Vector2(700f, 54f), TextAlignmentOptions.Center);

        int easySaves = RunSaveManager.GetSlotCount(DifficultyMode.Easy);
        int hardSaves = RunSaveManager.GetSlotCount(DifficultyMode.Hard);

        string easySaveTag = vi
            ? $"\n<color=#86E8FF>Dữ liệu đã lưu: {easySaves}/{RunSaveManager.MaxSlotsPerMode}</color>"
            : $"\n<color=#86E8FF>Saved Data: {easySaves}/{RunSaveManager.MaxSlotsPerMode}</color>";
        string hardSaveTag = vi
            ? $"\n<color=#FFD940>Dữ liệu đã lưu: {hardSaves}/{RunSaveManager.MaxSlotsPerMode}</color>"
            : $"\n<color=#FFD940>Saved Data: {hardSaves}/{RunSaveManager.MaxSlotsPerMode}</color>";

        CreateActionCard(
            panel.transform, "BtnEasyMode",
            new Vector2(-186f, -34f), new Vector2(348f, 268f),
            primaryRed: false,
            borderColor: new Color(0.38f, 0.86f, 0.62f, 0.95f),
            title: vi ? "CHẾ ĐỘ DỄ" : "EASY MODE",
            desc: (vi
                ? "<color=#7CFFBA><b>(MẶC ĐỊNH)</b></color>\n• Quái & Boss cân bằng chuẩn.\n• Tốc độ tấn công vừa phải.\n• Phù hợp trải nghiệm cốt truyện."
                : "<color=#7CFFBA><b>(STANDARD)</b></color>\n• Balanced enemies & bosses.\n• Standard attack speed.\n• Great for story & exploration.") + easySaveTag,
            titleSize: vi ? 36f : 22f,
            descSize: vi ? 23f : 14f,
            titleColor: new Color(0.55f, 1f, 0.72f),
            onClick: () =>
            {
                selectedMode = DifficultyMode.Easy;
                showingLoadData = true;
                RebuildUI();
            });

        CreateActionCard(
            panel.transform, "BtnHardMode",
            new Vector2(186f, -34f), new Vector2(348f, 268f),
            primaryRed: true,
            borderColor: new Color(1f, 0.35f, 0.25f, 0.95f),
            title: vi ? "CHẾ ĐỘ KHÓ" : "HARD MODE",
            desc: (vi
                ? "<color=#FF9966><b>(ÁC MỘNG)</b></color>\n• Quái ra đông hơn nhiều!\n• Đánh nhanh hơn (+35% HP & DMG).\n• Thưởng <color=#FFD940>+30% Vàng & Cells</color>."
                : "<color=#FF9966><b>(NIGHTMARE)</b></color>\n• Extra reinforcement enemies!\n• Faster attacks (+35% HP & DMG).\n• Bonus <color=#FFD940>+30% Gold & Cells</color>.") + hardSaveTag,
            titleSize: vi ? 36f : 22f,
            descSize: vi ? 23f : 14f,
            titleColor: new Color(1f, 0.48f, 0.35f),
            onClick: () =>
            {
                selectedMode = DifficultyMode.Hard;
                showingLoadData = true;
                RebuildUI();
            });
    }

    // ==================== STEP 2: LOAD DATA LIST (MAX 10 SAVES PER MODE) ====================

    private void BuildLoadDataPanel(bool vi, DifficultyMode mode)
    {
        const float panelW = 900f;
        const float panelH = 600f;
        var panel = CreateMainPanel(panelW, panelH);

        string diffName = GameDifficulty.GetLocalizedName(mode, vi);
        Color diffColor = mode == DifficultyMode.Hard ? new Color(1f, 0.45f, 0.32f) : new Color(0.55f, 1f, 0.72f);

        // Back button (top-left)
        var backGo = new GameObject("BtnBack", typeof(RectTransform), typeof(Image), typeof(Button));
        backGo.transform.SetParent(panel.transform, false);
        var bkr = backGo.GetComponent<RectTransform>();
        bkr.anchorMin = bkr.anchorMax = new Vector2(0f, 1f);
        bkr.anchoredPosition = new Vector2(86f, -42f);
        bkr.sizeDelta = new Vector2(130f, 42f);
        HorrorUITheme.ApplyButton(backGo.GetComponent<Image>(), primaryRed: false);
        backGo.GetComponent<Button>().onClick.AddListener(() =>
        {
            showingLoadData = false;
            RebuildUI();
        });
        CreateTMP(backGo.transform, "Lbl", vi ? "< QUAY LẠI" : "< BACK", vi ? 24f : 15f, Color.white,
            Vector2.zero, new Vector2(120f, 36f), TextAlignmentOptions.Center);

        // Header
        CreateTMP(panel.transform, "Title",
            vi ? $"LOAD DATA — CHẾ ĐỘ {diffName}" : $"LOAD DATA — {diffName} MODE",
            vi ? 42f : 26f, diffColor,
            new Vector2(0f, panelH * 0.5f - 44f), new Vector2(620f, 48f), TextAlignmentOptions.Center);

        // Top "+ NEW GAME" button
        var newGameGo = new GameObject("BtnNewGame", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
        newGameGo.transform.SetParent(panel.transform, false);
        var nrt = newGameGo.GetComponent<RectTransform>();
        nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 1f);
        nrt.anchoredPosition = new Vector2(0f, -110f);
        nrt.sizeDelta = new Vector2(790f, 58f);
        HorrorUITheme.ApplyButton(newGameGo.GetComponent<Image>(), primaryRed: true);
        var nOut = newGameGo.GetComponent<Outline>();
        nOut.effectColor = new Color(1f, 0.85f, 0.30f, 1f);
        nOut.effectDistance = new Vector2(2f, -2f);
        newGameGo.GetComponent<Button>().onClick.AddListener(() => StartNewGame(mode));
        CreateTMP(newGameGo.transform, "Lbl",
            vi ? $"+ CHƠI MỚI TỪ ĐẦU ({diffName})" : $"+ NEW GAME ({diffName})",
            vi ? 32f : 20f, new Color(1f, 0.94f, 0.52f),
            Vector2.zero, new Vector2(760f, 46f), TextAlignmentOptions.Center);

        // Scrollable LOAD DATA list container (up to 10 saved Checkpoint slots)
        List<RunSaveManager.SavedRunData> slots = RunSaveManager.GetSlotsForDifficulty(mode);

        var scrollGo = new GameObject("SlotsScrollView", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        scrollGo.transform.SetParent(panel.transform, false);
        var svrt = scrollGo.GetComponent<RectTransform>();
        svrt.anchorMin = svrt.anchorMax = new Vector2(0.5f, 0.5f);
        svrt.anchoredPosition = new Vector2(0f, -54f);
        svrt.sizeDelta = new Vector2(800f, 405f);
        scrollGo.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.09f, 0.86f);

        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(scrollGo.transform, false);
        var crt = contentGo.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(0f, 1f);
        crt.anchorMax = new Vector2(1f, 1f);
        crt.pivot = new Vector2(0.5f, 1f);
        crt.anchoredPosition = Vector2.zero;

        const float rowH = 66f;
        const float rowGap = 8f;
        float contentH = Mathf.Max(405f, slots.Count * (rowH + rowGap) + 16f);
        crt.sizeDelta = new Vector2(0f, contentH);

        var scrollRect = scrollGo.GetComponent<ScrollRect>();
        scrollRect.content = crt;
        scrollRect.viewport = svrt;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.scrollSensitivity = 28f;

        if (slots.Count == 0)
        {
            var hintTmp = CreateTMP(contentGo.transform, "EmptyHint",
                vi
                    ? "Chưa có dữ liệu SAVE GAME nào cho chế độ này.\nTrong lúc chơi, bấm [ESC] -> [LƯU GAME] để lưu tại Checkpoint mới nhất!"
                    : "No saved data for this difficulty yet.\nWhile playing, press [ESC] -> [SAVE GAME] to save at your latest Checkpoint!",
                vi ? 23f : 14.5f, new Color(0.82f, 0.85f, 0.92f),
                Vector2.zero, new Vector2(730f, 160f), TextAlignmentOptions.Center);
            hintTmp.lineSpacing = 8f;
        }
        else
        {
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                float y = -10f - i * (rowH + rowGap) - rowH * 0.5f;
                BuildSaveSlotRow(contentGo.transform, slot, i, y, 774f, rowH, vi);
            }
        }
    }

    private void BuildSaveSlotRow(Transform parent, RunSaveManager.SavedRunData slot, int index, float y, float w, float h, bool vi)
    {
        bool isLatest = (index == 0);
        var rowGo = new GameObject("SaveSlot_" + index, typeof(RectTransform), typeof(Image), typeof(Outline));
        rowGo.transform.SetParent(parent, false);
        var rrt = rowGo.GetComponent<RectTransform>();
        rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 1f);
        rrt.anchoredPosition = new Vector2(0f, y);
        rrt.sizeDelta = new Vector2(w, h);
        HorrorUITheme.ApplyButton(rowGo.GetComponent<Image>(), primaryRed: false,
            tint: isLatest ? new Color(0.95f, 0.90f, 0.78f, 1f) : new Color(0.78f, 0.80f, 0.86f, 0.95f));
        var outl = rowGo.GetComponent<Outline>();
        outl.effectColor = isLatest ? new Color(1f, 0.82f, 0.28f, 0.95f) : new Color(0.35f, 0.36f, 0.44f, 0.7f);
        outl.effectDistance = new Vector2(2f, -2f);

        string mapLabel = FormatMapName(slot.sceneName, vi);
        string tag = isLatest ? (vi ? "<color=#FFD940>[MỚI NHẤT]</color> " : "<color=#FFD940>[LATEST]</color> ") : "";
        string cpTag = slot.savedAtCheckpoint
            ? (vi ? "<color=#7CFFBA>Checkpoint</color>" : "<color=#7CFFBA>Checkpoint</color>")
            : (vi ? "<color=#A8B8D8>Trong màn</color>" : "<color=#A8B8D8>Mid-map</color>");

        string line1 = $"{tag}#{index + 1}  {mapLabel}  —  {cpTag}";
        string line2 = vi
            ? $"Vàng: <color=#FFD940>{slot.gold}G</color>   HP: <color=#FF7878>{Mathf.CeilToInt(slot.currentHp)}</color>   Cuộn: B{slot.brutalityLv}/T{slot.tacticsLv}/S{slot.survivalLv}   Lúc: {slot.savedAt}"
            : $"Gold: <color=#FFD940>{slot.gold}G</color>   HP: <color=#FF7878>{Mathf.CeilToInt(slot.currentHp)}</color>   Scrolls: B{slot.brutalityLv}/T{slot.tacticsLv}/S{slot.survivalLv}   At: {slot.savedAt}";

        var l1 = CreateTMP(rowGo.transform, "Line1", line1, vi ? 23f : 14f, Color.white,
            new Vector2(-95f, 14f), new Vector2(540f, 28f), TextAlignmentOptions.MidlineLeft);
        l1.enableAutoSizing = true;
        l1.fontSizeMin = vi ? 16f : 11f;
        l1.fontSizeMax = vi ? 23f : 14f;
        l1.textWrappingMode = TextWrappingModes.NoWrap;

        var l2 = CreateTMP(rowGo.transform, "Line2", line2, vi ? 18.5f : 11.5f, new Color(0.86f, 0.88f, 0.94f),
            new Vector2(-95f, -15f), new Vector2(540f, 26f), TextAlignmentOptions.MidlineLeft);
        l2.enableAutoSizing = true;
        l2.fontSizeMin = vi ? 14f : 9.5f;
        l2.fontSizeMax = vi ? 18.5f : 11.5f;
        l2.textWrappingMode = TextWrappingModes.NoWrap;

        // LOAD button
        var loadGo = new GameObject("BtnLoad", typeof(RectTransform), typeof(Image), typeof(Button));
        loadGo.transform.SetParent(rowGo.transform, false);
        var lrt = loadGo.GetComponent<RectTransform>();
        lrt.anchorMin = lrt.anchorMax = new Vector2(1f, 0.5f);
        lrt.anchoredPosition = new Vector2(-112f, 0f);
        lrt.sizeDelta = new Vector2(110f, 44f);
        HorrorUITheme.ApplyButton(loadGo.GetComponent<Image>(), primaryRed: true);
        loadGo.GetComponent<Button>().onClick.AddListener(() =>
        {
            Close();
            RunSaveManager.LoadSlot(slot);
        });
        CreateTMP(loadGo.transform, "Lbl", vi ? "TẢI" : "LOAD", vi ? 26f : 16f, Color.white,
            Vector2.zero, new Vector2(100f, 38f), TextAlignmentOptions.Center);

        // Delete slot X button
        var delGo = new GameObject("BtnDelete", typeof(RectTransform), typeof(Image), typeof(Button));
        delGo.transform.SetParent(rowGo.transform, false);
        var drt = delGo.GetComponent<RectTransform>();
        drt.anchorMin = drt.anchorMax = new Vector2(1f, 0.5f);
        drt.anchoredPosition = new Vector2(-30f, 0f);
        drt.sizeDelta = new Vector2(38f, 38f);
        HorrorUITheme.ApplyButton(delGo.GetComponent<Image>(), primaryRed: false, tint: new Color(0.55f, 0.22f, 0.24f, 1f));
        string capturedId = slot.slotId;
        delGo.GetComponent<Button>().onClick.AddListener(() =>
        {
            RunSaveManager.DeleteSlot(capturedId);
            RebuildUI();
        });
        CreateTMP(delGo.transform, "Lbl", "X", 22f, Color.white, Vector2.zero, new Vector2(34f, 34f), TextAlignmentOptions.Center);
    }

    private GameObject CreateMainPanel(float w, float h)
    {
        var panel = new GameObject("DifficultyPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(rootCanvas.transform, false);
        var prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
        prt.anchoredPosition = Vector2.zero;
        prt.sizeDelta = new Vector2(w, h);
        HorrorUITheme.ApplyPanel(panel.GetComponent<Image>(), wide: true);

        // Close X Button (top-right, crimson + white X)
        var closeGo = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        closeGo.transform.SetParent(panel.transform, false);
        var crt = closeGo.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(1f, 1f);
        crt.anchoredPosition = new Vector2(-38f, -38f);
        crt.sizeDelta = new Vector2(44f, 44f);
        HorrorUITheme.ApplyButton(closeGo.GetComponent<Image>(), primaryRed: true, tint: new Color(1f, 0.36f, 0.36f, 1f));
        closeGo.GetComponent<Button>().onClick.AddListener(Close);
        CreateTMP(closeGo.transform, "XLabel", "X", 26f, Color.white, Vector2.zero, new Vector2(38f, 38f), TextAlignmentOptions.Center);
        return panel;
    }

    private void StartNewGame(DifficultyMode mode)
    {
        Close();
        GameDifficulty.SetMode(mode);
        RunSaveManager.ClearSave();
        KillStreakManager.Get().ResetStats();
        MutationSystem.ResetRun();
        CurseSystem.ResetCurse();
        CheckpointManager.Clear();
        RunManager.Get().ResetRun();
        StoryIntroCutscene.PlayThenLoad("map 1");
    }

    private static string FormatMapName(string sceneName, bool vi)
    {
        string norm = (sceneName ?? "").ToLowerInvariant().Replace(" ", "");
        if (norm == "map2") return vi ? "MAP 2: RỪNG ÂM U" : "MAP 2: GLOOMWOOD";
        if (norm == "map3") return vi ? "MAP 3: HOANG TÀN" : "MAP 3: WASTELAND";
        return vi ? "MAP 1: NÚI TUYẾT" : "MAP 1: FROSTLAND";
    }

    private static GameObject CreateActionCard(Transform parent, string name, Vector2 pos, Vector2 size,
        bool primaryRed, Color borderColor, string title, string desc, float titleSize, float descSize,
        Color titleColor, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        HorrorUITheme.ApplyButton(go.GetComponent<Image>(), primaryRed: primaryRed,
            tint: primaryRed ? new Color(0.95f, 0.78f, 0.78f, 1f) : new Color(0.88f, 0.90f, 0.96f, 1f));

        var outl = go.GetComponent<Outline>();
        outl.effectColor = borderColor;
        outl.effectDistance = new Vector2(3f, -3f);

        go.GetComponent<Button>().onClick.AddListener(onClick);

        CreateTMP(go.transform, "CardTitle", title, titleSize, titleColor,
            new Vector2(0f, size.y * 0.5f - 36f),
            new Vector2(size.x - 28f, 44f), TextAlignmentOptions.Center);

        var descTmp = CreateTMP(go.transform, "CardDesc", desc, descSize, new Color(0.94f, 0.94f, 0.96f, 1f),
            new Vector2(0f, -22f),
            new Vector2(size.x - 32f, size.y - 80f), TextAlignmentOptions.TopLeft);
        descTmp.lineSpacing = 4f;

        return go;
    }

    private static TextMeshProUGUI CreateTMP(Transform parent, string name, string text, float size, Color color,
        Vector2 pos, Vector2 dims, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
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
}
