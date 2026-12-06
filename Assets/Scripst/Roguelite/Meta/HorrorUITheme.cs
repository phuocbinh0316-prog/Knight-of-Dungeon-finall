using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Unified Horror UI Theme manager powered by ToffeeCraft's "UI User Interface Pack - Horror"
/// (Assets/Resources/HorrorUI/). Automatically reskins Main Menu, About, Setting, Pause Menu,
/// Game Over / Replay, Game Win, and all Roguelite popup panels for a cohesive dark-fantasy look.
/// </summary>
public static class HorrorUITheme
{
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    private static bool hooked;

    public static Sprite PanelMain => LoadSliced("horror_panel_main", new Vector4(10, 10, 10, 14));
    public static Sprite PanelWide => LoadSliced("horror_panel_wide", new Vector4(10, 10, 10, 14));
    public static Sprite ButtonRed => LoadSliced("horror_btn_red", new Vector4(4, 4, 4, 4));
    public static Sprite ButtonDark => LoadSliced("horror_btn_dark", new Vector4(4, 4, 4, 4));
    public static Sprite SquareSlot => LoadSliced("horror_btn_square", new Vector4(3, 3, 3, 3));
    public static Sprite PillRed => LoadSliced("horror_pill_red", new Vector4(6, 4, 6, 4));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cache.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameLocalization.OnLanguageChanged += OnLanguageChanged;
        }
        ApplyToAllScenePanels();
    }

    private static void OnLanguageChanged(GameLanguage _)
    {
        ApplyToAllScenePanels();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyToAllScenePanels();
    }

    private static Sprite LoadSliced(string name, Vector4 border)
    {
        if (cache.TryGetValue(name, out var sp) && sp != null) return sp;

        // Try loading persistent Unity Sprite first (configured with 9-slice border by HorrorUIEditorApplier)
        var direct = Resources.Load<Sprite>("HorrorUI/" + name);
        if (direct != null && direct.border.sqrMagnitude > 0.1f)
        {
            cache[name] = direct;
            return direct;
        }

        Texture2D tex = direct != null ? direct.texture : Resources.Load<Texture2D>("HorrorUI/" + name);
        if (tex == null) return null;

        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        var created = Sprite.Create(
            tex,
            new Rect(0, 0, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            border
        );
        created.name = "HorrorUI_" + name;
        cache[name] = created;
        return created;
    }

    public static void ApplyPanel(Image img, bool wide = false, Color? tint = null)
    {
        if (img == null) return;
        Sprite sp = wide ? PanelWide : PanelMain;
        if (sp == null) return;
        img.sprite = sp;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 0.25f;
        img.color = tint ?? Color.white;
    }

    public static void ApplyButton(Image img, bool primaryRed = true, Color? tint = null)
    {
        if (img == null) return;
        Sprite sp = primaryRed ? ButtonRed : ButtonDark;
        if (sp == null) return;
        img.sprite = sp;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 0.32f;
        img.color = tint ?? Color.white;
    }

    public static void ApplySquareSlot(Image img, Color? tint = null)
    {
        if (img == null) return;
        Sprite sp = SquareSlot;
        if (sp == null) return;
        img.sprite = sp;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 0.35f;
        img.color = tint ?? Color.white;
    }

    /// <summary>
    /// Reskins all scene UI panels & buttons (MainMenu, About, Setting, PausePanel, GameOver/Replay, GameWin)
    /// using the Horror UI Pack sprites. Safe for both Edit Mode and Play Mode.
    /// </summary>
    public static int ApplyToAllScenePanels()
    {
        int touched = 0;

        bool vi = GameLocalization.IsVietnamese;

        // 1. Main Menu primary buttons
        touched += StyleButtonByName("Play", primaryRed: true, fallbackLabel: vi ? "CHƠI NGAY" : "PLAY", forceLabel: true);
        touched += StyleButtonByName("Setting", primaryRed: true, fallbackLabel: vi ? "CÀI ĐẶT" : "SETTING", forceLabel: true);
        touched += StyleButtonByName("About", primaryRed: true, fallbackLabel: vi ? "GIỚI THIỆU" : "ABOUT", forceLabel: true);
        touched += StyleButtonByName("Quit", primaryRed: false, fallbackLabel: vi ? "THOÁT" : "QUIT", forceLabel: true);

        // 2. Main Menu About & Setting Panels (compact centered Horror windows)
        var settingPanel = FindByName("SettingPanel");
        if (settingPanel != null)
        {
            var img = settingPanel.GetComponent<Image>();
            if (img != null) { ApplyPanel(img, wide: false); touched++; }
            ShrinkModalRect(settingPanel.GetComponent<RectTransform>(), new Vector2(860f, 680f));
            PositionCloseButton(settingPanel.transform, "X", new Vector2(385f, 300f));
            var titleT = settingPanel.transform.Find("Text (TMP)");
            if (titleT != null)
            {
                var trt = titleT.GetComponent<RectTransform>();
                if (trt != null) { trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f); trt.anchoredPosition = new Vector2(0f, 265f); }
            }
        }

        var aboutPanel = FindByName("AboutPanel");
        if (aboutPanel != null)
        {
            var img = aboutPanel.GetComponent<Image>();
            if (img != null) { ApplyPanel(img, wide: false); touched++; }
            ShrinkModalRect(aboutPanel.GetComponent<RectTransform>(), new Vector2(860f, 640f));
            PositionCloseButton(aboutPanel.transform, "X (1)", new Vector2(385f, 280f));
            var titleT = aboutPanel.transform.Find("Text (TMP) (1)");
            if (titleT != null)
            {
                var trt = titleT.GetComponent<RectTransform>();
                if (trt != null) { trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f); trt.anchoredPosition = new Vector2(0f, 245f); }
            }
        }
        touched += StyleSquareByName("X");
        touched += StyleSquareByName("X (1)");

        // 3. Pause Menu Panel & Buttons (compact Horror frame wrapping PAUSE header + all 4 buttons cleanly!)
        RectTransform pauseReference = null;
        var pausePanel = FindByName("PausePanel");
        if (pausePanel != null)
        {
            var pImg = pausePanel.GetComponent<Image>();
            if (pImg != null) { ApplyPanel(pImg, wide: false); touched++; }

            touched += StyleChildButton(pausePanel.transform, "Main Menu", primaryRed: true, label: vi ? "MENU CHÍNH" : "MAIN MENU", forceLabel: true);
            touched += StyleChildButton(pausePanel.transform, "Resume", primaryRed: true, label: vi ? "TIẾP TỤC" : "RESUME", forceLabel: true);
            touched += StyleChildButton(pausePanel.transform, "Restart", primaryRed: true, label: vi ? "CHƠI LẠI" : "RESTART", forceLabel: true);
            touched += StyleChildButton(pausePanel.transform, "Quit", primaryRed: false, label: vi ? "THOÁT" : "QUIT", forceLabel: true);

            // Localize PAUSE header text inside PausePanel (non-button TMP)
            foreach (var pt in pausePanel.GetComponentsInChildren<TMP_Text>(true))
            {
                if (pt.GetComponentInParent<Button>(true) != null) continue;
                string up = (pt.text ?? "").ToUpperInvariant();
                if (up.Contains("PAUSE") || up.Contains("TAM DUNG") || up.Contains("TẠM DỪNG"))
                    pt.text = vi ? "TẠM DỪNG" : "PAUSE";
            }

            FitPanelAroundChildren(pausePanel.GetComponent<RectTransform>(), padX: 56f, padY: 48f, minSize: new Vector2(460f, 560f));
            pauseReference = pausePanel.GetComponent<RectTransform>();
        }

        // 4. Game Over / Replay & Game Win Panels (scan all UI panels matching GameOver / GameWin / Replay)
        var allImages = Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allImages.Length; i++)
        {
            var img = allImages[i];
            if (img == null) continue;
            string lower = img.gameObject.name.ToLowerInvariant().Replace(" ", "");

            // Game Over / Game Win container panels
            if (lower == "gameover" || lower == "gameoverui" || lower == "gameoverpanel" ||
                lower == "gamewin" || lower == "gamewinui" || lower == "gamewinpanel" ||
                lower == "winpanel" || lower == "losepanel")
            {
                // Apply Horror panel frame (if it's a panel with a visible image, not a full-screen dim overlay)
                var rt = img.rectTransform;
                bool isFullScreenDim = rt != null && rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one && img.sprite == null && img.color.a < 0.85f;
                if (!isFullScreenDim)
                {
                    // Match the real rendered PausePanel dimensions, not a smaller hard-coded modal.
                    ApplyPanel(img, wide: false);
                    MatchGameEndPanelRect(rt, pauseReference);
                    touched++;
                }

                // Style every button inside GameOver / GameWin
                var childBtns = img.GetComponentsInChildren<Button>(true);
                for (int b = 0; b < childBtns.Length; b++)
                {
                    var bImg = childBtns[b].GetComponent<Image>();
                    if (bImg != null)
                    {
                        string bn = childBtns[b].gameObject.name.ToLowerInvariant();
                        bool isPrimary = bn.Contains("replay") || bn.Contains("continue") || bn.Contains("next") || bn.Contains("resume") || bn.Contains("restart");
                        ApplyButton(bImg, primaryRed: isPrimary);
                        StyleButtonText(childBtns[b].transform, null);
                        touched++;
                    }
                }

                // Layout last: StyleButtonText uses generic menu font limits, while Game Over
                // deliberately matches the larger Pause button/text dimensions.
                if (!isFullScreenDim)
                    LayoutGameEndPanelContents(img.transform, pauseReference);
            }
            // Standalone Replay / Continue / MainMenu buttons
            else if (img.GetComponent<Button>() != null &&
                     (lower == "replay" || lower == "btnreplay" || lower == "replaybtn" ||
                      lower == "continue" || lower == "btnmenu" || lower == "mainmenu"))
            {
                bool isPrimary = lower.Contains("replay") || lower.Contains("continue");
                ApplyButton(img, primaryRed: isPrimary);
                StyleButtonText(img.transform, null);
                touched++;
            }
        }

        return touched;
    }

    /// <summary>
    /// Applies a deterministic Pause-sized layout to one Game Over/Game Win root.
    /// Called again when the panel is moved to its top overlay canvas, so reparenting
    /// can never restore the scene's old stretched anchors or off-centre title.
    /// </summary>
    public static void ApplyGameEndPanel(GameObject panelObject)
    {
        if (panelObject == null) return;
        var panelRect = panelObject.GetComponent<RectTransform>();
        var panelImage = panelObject.GetComponent<Image>();
        RectTransform pauseReference = FindByName("PausePanel")?.GetComponent<RectTransform>();

        if (panelImage != null) ApplyPanel(panelImage, wide: false);
        MatchGameEndPanelRect(panelRect, pauseReference);

        foreach (var button in panelObject.GetComponentsInChildren<Button>(true))
        {
            var image = button.GetComponent<Image>();
            string lower = button.name.ToLowerInvariant();
            bool primary = lower.Contains("replay") || lower.Contains("continue") || lower.Contains("restart");
            if (image != null) ApplyButton(image, primary);
            StyleButtonText(button.transform, null);
        }

        LayoutGameEndPanelContents(panelObject.transform, pauseReference);
        Canvas.ForceUpdateCanvases();
    }

    private static int StylePanelByName(string exactName, bool wide)
    {
        var go = FindByName(exactName);
        if (go == null) return 0;
        var img = go.GetComponent<Image>();
        if (img == null) return 0;
        ApplyPanel(img, wide);
        return 1;
    }

    private static int StyleSquareByName(string exactName)
    {
        var go = FindByName(exactName);
        if (go == null) return 0;
        var img = go.GetComponent<Image>();
        if (img == null) return 0;

        // Close buttons ("X", "X (1)"): crisp red square + unmistakable white "X" label
        bool isCloseBtn = exactName == "X" || exactName.StartsWith("X ");
        if (isCloseBtn)
        {
            ApplyButton(img, primaryRed: true, tint: new Color(0.95f, 0.28f, 0.28f, 1f));
            var existingTmp = go.GetComponentInChildren<TMP_Text>(true);
            if (existingTmp == null)
            {
                var lblGo = new GameObject("CloseXLabel");
                lblGo.transform.SetParent(go.transform, false);
                existingTmp = lblGo.AddComponent<TextMeshProUGUI>();
            }
            GameFontManager.Apply(existingTmp);
            existingTmp.text = "X";
            existingTmp.fontSize = 30f;
            existingTmp.fontStyle = FontStyles.Bold;
            existingTmp.color = Color.white;
            existingTmp.alignment = TextAlignmentOptions.Center;
            existingTmp.raycastTarget = false;
            var lrt = existingTmp.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            return 1;
        }

        ApplySquareSlot(img);
        return 1;
    }

    private static int StyleButtonByName(string exactName, bool primaryRed, string fallbackLabel, bool forceLabel = false)
    {
        var go = FindByName(exactName);
        if (go == null || go.GetComponent<Button>() == null) return 0;
        var img = go.GetComponent<Image>();
        if (img == null) return 0;
        ApplyButton(img, primaryRed);
        StyleButtonText(go.transform, fallbackLabel, forceLabel);
        return 1;
    }

    private static int StyleChildButton(Transform parent, string childName, bool primaryRed, string label, bool forceLabel = false)
    {
        Transform t = parent.Find(childName);
        if (t == null)
        {
            foreach (var tr in parent.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name == childName) { t = tr; break; }
            }
        }
        if (t == null) return 0;

        var img = t.GetComponent<Image>();
        if (img != null) ApplyButton(img, primaryRed);
        StyleButtonText(t, label, forceLabel);
        return 1;
    }

    private static void ShrinkModalRect(RectTransform rt, Vector2 targetSize)
    {
        if (rt == null) return;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = targetSize;
    }

    /// <summary>
    /// Sizes a modal panel cleanly around ALL its active direct children (e.g. Pause ribbon + 4 buttons)
    /// so every child sits comfortably inside the Horror border with zero overflow.
    /// </summary>
    private static void FitPanelAroundChildren(RectTransform panelRt, float padX, float padY, Vector2 minSize)
    {
        if (panelRt == null) return;
        float minX = 0f, maxX = 0f, minY = 0f, maxY = 0f;
        bool hasChild = false;

        for (int i = 0; i < panelRt.childCount; i++)
        {
            var child = panelRt.GetChild(i) as RectTransform;
            if (child == null || !child.gameObject.activeSelf) continue;
            Vector2 pos = child.anchoredPosition;
            Vector2 half = Vector2.Scale(child.rect.size, new Vector2(Mathf.Abs(child.localScale.x), Mathf.Abs(child.localScale.y))) * 0.5f;
            if (!hasChild)
            {
                minX = pos.x - half.x; maxX = pos.x + half.x;
                minY = pos.y - half.y; maxY = pos.y + half.y;
                hasChild = true;
            }
            else
            {
                if (pos.x - half.x < minX) minX = pos.x - half.x;
                if (pos.x + half.x > maxX) maxX = pos.x + half.x;
                if (pos.y - half.y < minY) minY = pos.y - half.y;
                if (pos.y + half.y > maxY) maxY = pos.y + half.y;
            }
        }

        if (!hasChild)
        {
            ShrinkModalRect(panelRt, minSize);
            return;
        }

        float centerOffsetX = (minX + maxX) * 0.5f;
        float centerOffsetY = (minY + maxY) * 0.5f;
        float w = Mathf.Max(minSize.x, (maxX - minX) + padX * 2f);
        float h = Mathf.Max(minSize.y, (maxY - minY) + padY * 2f);

        // Shift children by -centerOffset so the whole group sits perfectly centered inside the panel
        for (int i = 0; i < panelRt.childCount; i++)
        {
            var child = panelRt.GetChild(i) as RectTransform;
            if (child == null) continue;
            child.anchoredPosition -= new Vector2(centerOffsetX, centerOffsetY);
        }

        ShrinkModalRect(panelRt, new Vector2(w, h));
    }

    /// <summary>
    /// Arranges Game Over / Game Win panel with the same rendered scale as PausePanel:
    /// - Reparents title (TMP_Text or legacy UI.Text) directly onto panel so it is ALWAYS centered inside the top of the frame.
    /// - Sizes REPLAY & MAIN MENU buttons and labels to the PausePanel's effective rendered dimensions.
    /// </summary>
    private static void LayoutGameEndPanelContents(Transform panel, RectTransform pauseReference)
    {
        if (panel == null) return;

        var panelRect = panel.GetComponent<RectTransform>();
        Vector2 panelSize = panelRect != null && panelRect.sizeDelta.x > 10f
            ? panelRect.sizeDelta
            : new Vector2(754f, 1098f);

        Vector2 pauseButtonSize = new Vector2(486f, 122f);
        if (pauseReference != null)
        {
            var pauseButton = pauseReference.GetComponentInChildren<Button>(true);
            var pauseButtonRect = pauseButton != null ? pauseButton.GetComponent<RectTransform>() : null;
            if (pauseButtonRect != null)
            {
                pauseButtonSize = Vector2.Scale(
                    pauseButtonRect.sizeDelta,
                    new Vector2(Mathf.Abs(pauseButtonRect.localScale.x), Mathf.Abs(pauseButtonRect.localScale.y)));
            }
        }
        // The Pause scene currently renders its 160x40 buttons at 3.04x. Keep that
        // as a lower bound if a layout pass temporarily reports a zero/smaller rect.
        pauseButtonSize.x = Mathf.Max(486f, pauseButtonSize.x);
        pauseButtonSize.y = Mathf.Max(122f, pauseButtonSize.y);

        // 1. Collect & classify buttons: Primary (REPLAY / CONTINUE -> Red) and Secondary (MAIN MENU -> Gray)
        var btns = new List<Button>(panel.GetComponentsInChildren<Button>(true));
        Button primaryBtn = null;
        Button menuBtn = null;
        foreach (var b in btns)
        {
            string bn = b.gameObject.name.ToLowerInvariant();
            if (bn.Contains("replay") || bn.Contains("continue") || bn.Contains("next") || bn.Contains("restart"))
                primaryBtn = b;
            else if (bn.Contains("menu"))
                menuBtn = b;
        }
        if (primaryBtn == null && btns.Count > 0) primaryBtn = btns[0];
        if (menuBtn == null && btns.Count > 1) menuBtn = btns[1] == primaryBtn ? btns[0] : btns[1];

        float startY = -125f;
        float stepY = Mathf.Max(155f, pauseButtonSize.y + 38f);
        if (primaryBtn != null)
        {
            primaryBtn.transform.SetParent(panel, false);
            var bImg = primaryBtn.GetComponent<Image>();
            if (bImg != null) ApplyButton(bImg, primaryRed: true);
            var brt = primaryBtn.GetComponent<RectTransform>();
            if (brt != null)
            {
                brt.anchorMin = new Vector2(0.5f, 0.5f);
                brt.anchorMax = new Vector2(0.5f, 0.5f);
                brt.pivot = new Vector2(0.5f, 0.5f);
                brt.anchoredPosition = new Vector2(0f, startY);
                brt.sizeDelta = pauseButtonSize;
                brt.localScale = Vector3.one;
            }
        }
        if (menuBtn != null && menuBtn != primaryBtn)
        {
            menuBtn.transform.SetParent(panel, false);
            var bImg = menuBtn.GetComponent<Image>();
            if (bImg != null) ApplyButton(bImg, primaryRed: false);
            var brt = menuBtn.GetComponent<RectTransform>();
            if (brt != null)
            {
                brt.anchorMin = new Vector2(0.5f, 0.5f);
                brt.anchorMax = new Vector2(0.5f, 0.5f);
                brt.pivot = new Vector2(0.5f, 0.5f);
                brt.anchoredPosition = new Vector2(0f, startY - stepY);
                brt.sizeDelta = pauseButtonSize;
                brt.localScale = Vector3.one;
            }
        }

        // 2. Route every TMP_Text cleanly using includeInactive: true + name/text matching
        bool isWinPanel = panel.name.ToLowerInvariant().Contains("win");
        var allTmps = new List<TMP_Text>(panel.GetComponentsInChildren<TMP_Text>(true));
        foreach (var tmp in allTmps)
        {
            if (tmp == null || tmp.gameObject.name == "GameEndStatsText") continue;
            string tn = tmp.gameObject.name.ToLowerInvariant();
            string tx = (tmp.text ?? "").Trim().ToUpperInvariant();
            var parentBtn = tmp.GetComponentInParent<Button>(true);

            bool isReplayLabel = (parentBtn != null && parentBtn == primaryBtn) || tx.Contains("REPLAY") || tx.Contains("CONTINUE") || tx.Contains("CHOI LAI") || tx.Contains("CHƠI LẠI") || tx.Contains("TIEP TUC") || tx.Contains("TIẾP TỤC");
            bool isMenuLabel = (parentBtn != null && parentBtn == menuBtn) || tx.Contains("MAIN") || tx.Contains("MENU");
            bool isTitle = tn.Contains("gameover") || tn.Contains("gamewin") || tx.Contains("GAME OVER") || tx.Contains("YOU WIN") || tx.Contains("VICTORY") || tx.Contains("THAT BAI") || tx.Contains("THẤT BẠI") || tx.Contains("CHIEN THANG") || tx.Contains("CHIẾN THẮNG");

            if (isTitle && !isReplayLabel && !isMenuLabel)
            {
                tmp.transform.SetParent(panel, false);
                bool vi = GameLocalization.IsVietnamese;
                if (tx.Contains("WIN") || tx.Contains("CHIEN THANG") || tx.Contains("CHIẾN THẮNG")) isWinPanel = true;
                GameFontManager.Apply(tmp);
                tmp.margin = Vector4.zero;
                tmp.text = isWinPanel
                    ? (vi ? "CHIẾN THẮNG" : "YOU WIN")
                    : (vi ? "THẤT BẠI" : "GAME OVER");
                tmp.color = isWinPanel ? new Color(1f, 0.86f, 0.28f, 1f) : new Color(0.95f, 0.22f, 0.22f, 1f);
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 42f;
                tmp.fontSizeMax = 78f;
                tmp.alignment = TextAlignmentOptions.Center;
                var trt = tmp.rectTransform;
                if (trt != null)
                {
                    trt.anchorMin = new Vector2(0.5f, 0.5f);
                    trt.anchorMax = new Vector2(0.5f, 0.5f);
                    trt.pivot = new Vector2(0.5f, 0.5f);
                    trt.anchoredPosition = new Vector2(0f, panelSize.y * 0.20f);
                    trt.sizeDelta = new Vector2(panelSize.x - 100f, 120f);
                    trt.localScale = Vector3.one;
                }
            }
            else if (isReplayLabel && primaryBtn != null)
            {
                bool vi = GameLocalization.IsVietnamese;
                string lbl = (tx.Contains("CONTINUE") || tx.Contains("TIEP TUC") || tx.Contains("TIẾP TỤC"))
                    ? (vi ? "TIẾP TỤC" : "CONTINUE")
                    : (vi ? "CHƠI LẠI" : "REPLAY");
                PlaceCenteredButtonLabel(tmp, primaryBtn.transform, lbl);
            }
            else if (isMenuLabel && menuBtn != null)
            {
                bool vi = GameLocalization.IsVietnamese;
                PlaceCenteredButtonLabel(tmp, menuBtn.transform, vi ? "MENU CHÍNH" : "MAIN MENU");
            }
        }

        // 3. Decorate Game Over / Game Win panel (pixel Skull Emblem + crimson divider + compact Run Stats box)
        DecorateGameEndPanel(panel, panelSize, isWinPanel);
    }

    private static void DecorateGameEndPanel(Transform panel, Vector2 panelSize, bool isWin)
    {
        // A. Pixel Horror Skull Emblem at top center
        var skullTr = panel.Find("GameEndSkullEmblem");
        GameObject skullGo = skullTr != null ? skullTr.gameObject : new GameObject("GameEndSkullEmblem");
        if (skullTr == null) skullGo.transform.SetParent(panel, false);
        var skullImg = skullGo.GetComponent<Image>() ?? skullGo.AddComponent<Image>();
        var skullSp = Resources.Load<Sprite>("HorrorUI/horror_skull_emblem");
        if (skullSp != null)
        {
            skullImg.sprite = skullSp;
            skullImg.preserveAspect = true;
            skullImg.color = isWin ? new Color(1f, 0.88f, 0.35f, 1f) : new Color(0.95f, 0.90f, 0.90f, 1f);
            skullImg.raycastTarget = false;
            var srt = skullImg.rectTransform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = new Vector2(0f, panelSize.y * 0.35f);
            srt.sizeDelta = new Vector2(128f, 128f);
            srt.localScale = Vector3.one;
        }
        else
        {
            skullGo.SetActive(false);
        }

        // B. Crimson/Gold pixel divider pill beneath title
        var divTr = panel.Find("GameEndDivider");
        GameObject divGo = divTr != null ? divTr.gameObject : new GameObject("GameEndDivider");
        if (divTr == null) divGo.transform.SetParent(panel, false);
        var divImg = divGo.GetComponent<Image>() ?? divGo.AddComponent<Image>();
        if (PillRed != null)
        {
            divImg.sprite = PillRed;
            divImg.type = Image.Type.Sliced;
            divImg.pixelsPerUnitMultiplier = 0.35f;
        }
        divImg.color = isWin ? new Color(1f, 0.82f, 0.25f, 0.95f) : new Color(0.85f, 0.18f, 0.22f, 0.95f);
        divImg.raycastTarget = false;
        var drt = divImg.rectTransform;
        drt.anchorMin = drt.anchorMax = drt.pivot = new Vector2(0.5f, 0.5f);
        drt.anchoredPosition = new Vector2(0f, panelSize.y * 0.115f);
        drt.sizeDelta = new Vector2(panelSize.x - 180f, 14f);
        drt.localScale = Vector3.one;

        // C. Compact dark inset Run Stats box between title and buttons (eliminates dead empty space!)
        var statsTr = panel.Find("GameEndStatsBox");
        GameObject statsGo = statsTr != null ? statsTr.gameObject : new GameObject("GameEndStatsBox");
        if (statsTr == null) statsGo.transform.SetParent(panel, false);
        var statsImg = statsGo.GetComponent<Image>() ?? statsGo.AddComponent<Image>();
        ApplyButton(statsImg, primaryRed: false, tint: new Color(0.24f, 0.22f, 0.26f, 0.92f));
        statsImg.raycastTarget = false;
        var sbrt = statsImg.rectTransform;
        sbrt.anchorMin = sbrt.anchorMax = sbrt.pivot = new Vector2(0.5f, 0.5f);
        sbrt.anchoredPosition = new Vector2(0f, 36f);
        sbrt.sizeDelta = new Vector2(panelSize.x - 150f, 138f);
        sbrt.localScale = Vector3.one;

        var txtTr = statsGo.transform.Find("GameEndStatsText");
        GameObject txtGo = txtTr != null ? txtTr.gameObject : new GameObject("GameEndStatsText");
        if (txtTr == null) txtGo.transform.SetParent(statsGo.transform, false);
        var stTmp = txtGo.GetComponent<TextMeshProUGUI>() ?? txtGo.AddComponent<TextMeshProUGUI>();
        GameFontManager.Apply(stTmp);
        bool vi = GameLocalization.IsVietnamese;
        var ks = KillStreakManager.Existing;
        var rm = RunManager.Existing;
        int kills = ks != null ? ks.TotalKills : 0;
        int gold = rm != null ? rm.Gold : 0;
        float sec = ks != null ? ks.GetElapsedSeconds() : 0f;
        int mins = Mathf.FloorToInt(sec / 60f);
        int remSec = Mathf.FloorToInt(sec % 60f);
        stTmp.text = vi
            ? $"<color=#FFD940>QUÁI ĐÃ HẠ:</color>  <b>{kills}</b>    <color=#FFD940>VÀNG:</color>  <b>{gold} G</b>\n<color=#86E8FF>THỜI GIAN:</color>  <b>{mins:00}:{remSec:00}</b>"
            : $"<color=#FFD940>KILLS:</color>  <b>{kills}</b>    <color=#FFD940>GOLD:</color>  <b>{gold} G</b>\n<color=#86E8FF>TIME:</color>  <b>{mins:00}:{remSec:00}</b>";
        stTmp.color = new Color(0.95f, 0.94f, 0.92f, 1f);
        stTmp.alignment = TextAlignmentOptions.Center;
        stTmp.enableAutoSizing = true;
        stTmp.fontSizeMin = vi ? 24f : 18f;
        stTmp.fontSizeMax = vi ? 38f : 28f;
        stTmp.lineSpacing = 12f;
        stTmp.raycastTarget = false;
        var trt2 = stTmp.rectTransform;
        trt2.anchorMin = Vector2.zero;
        trt2.anchorMax = Vector2.one;
        trt2.offsetMin = new Vector2(18f, 10f);
        trt2.offsetMax = new Vector2(-18f, -10f);
    }

    private static void PlaceCenteredButtonLabel(TMP_Text tmp, Transform btnParent, string text)
    {
        tmp.transform.SetParent(btnParent, false);
        GameFontManager.Apply(tmp);
        tmp.margin = Vector4.zero;
        tmp.text = text;
        tmp.color = new Color(0.96f, 0.94f, 0.92f, 1f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 24f;
        tmp.fontSizeMax = 46f;

        var lrt = tmp.rectTransform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.pivot = new Vector2(0.5f, 0.5f);
        lrt.offsetMin = new Vector2(14f, 6f);
        lrt.offsetMax = new Vector2(-14f, -6f);
        lrt.localScale = Vector3.one;
    }

    private static void MatchGameEndPanelRect(RectTransform panelRect, RectTransform pauseReference)
    {
        if (panelRect == null) return;
        Vector2 targetSize = pauseReference != null && pauseReference.sizeDelta.x > 10f
            ? pauseReference.sizeDelta
            : new Vector2(754f, 1098f);
        Vector3 targetScale = pauseReference != null
            ? pauseReference.localScale
            : new Vector3(0.58281f, 0.58281f, 0.58281f);

        ShrinkModalRect(panelRect, targetSize);
        panelRect.localScale = targetScale;
        panelRect.localRotation = Quaternion.identity;
    }

    private static void PositionCloseButton(Transform parent, string childName, Vector2 pos)
    {
        var t = parent.Find(childName);
        if (t == null) return;
        var rt = t.GetComponent<RectTransform>();
        if (rt == null) return;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(54f, 54f);
    }

    private static void StyleButtonText(Transform btnTransform, string fillIfEmpty, bool forceLabel = false)
    {
        var tmp = btnTransform.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null)
        {
            GameFontManager.Apply(tmp);
            if (!string.IsNullOrEmpty(fillIfEmpty) && (forceLabel || string.IsNullOrWhiteSpace(tmp.text)))
                tmp.text = fillIfEmpty;
            tmp.color = new Color(0.96f, 0.94f, 0.92f, 1f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 12f;
            tmp.fontSizeMax = 26f;
            return;
        }

        var legacy = btnTransform.GetComponentInChildren<Text>(true);
        if (legacy != null)
        {
            GameFontManager.Apply(legacy);
            if (!string.IsNullOrEmpty(fillIfEmpty) && (forceLabel || string.IsNullOrWhiteSpace(legacy.text)))
                legacy.text = fillIfEmpty;
            legacy.color = new Color(0.96f, 0.94f, 0.92f, 1f);
        }
    }

    private static GameObject FindByName(string exactName)
    {
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == exactName)
                return all[i].gameObject;
        }
        return null;
    }
}
