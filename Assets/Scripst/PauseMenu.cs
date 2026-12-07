using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseMenu : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private Button pauseButton;   // nút góc phải (||)
    [SerializeField] private Button resumeButton;  // nút trong panel
    [SerializeField] private Button restartButton; // trong panel
    [SerializeField] private Button mainMenuButton;// trong panel
    [SerializeField] private Button quitButton;    // optional

    private bool isPaused = false;
    private float prevTimeScale = 1f;
    private TextMeshProUGUI saveBtnLabel;
    private float saveFeedbackUntil;

    private void Awake()
    {
        if (pausePanel) pausePanel.SetActive(false);

        // gán sự kiện nếu có kéo tham chiếu
        if (pauseButton) pauseButton.onClick.AddListener(TogglePause);
        if (resumeButton) resumeButton.onClick.AddListener(Resume);
        if (restartButton) restartButton.onClick.AddListener(Restart);
        if (mainMenuButton) mainMenuButton.onClick.AddListener(ToMainMenu);
        if (quitButton) quitButton.onClick.AddListener(QuitGame);
    }

    private void Update()
    {
        if (saveBtnLabel != null && saveFeedbackUntil > 0f && Time.unscaledTime >= saveFeedbackUntil)
        {
            saveFeedbackUntil = 0f;
            saveBtnLabel.text = GameLocalization.IsVietnamese ? "LƯU GAME" : "SAVE GAME";
            saveBtnLabel.color = new Color(1f, 0.94f, 0.50f, 1f);
        }

        // Cho phép bấm ESC để pause/resume — bỏ qua khi đang mở Shop / Scroll / Mutation / Cursed UI
        // hoặc ngay trong frame vừa dùng ESC để đóng Shop!
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (MerchantShopUI.IsOpen || Time.frameCount - MerchantShopUI.LastClosedFrame <= 1)
                return;
            if (ScrollUpgradeUI.IsOpen || MutationSystem.IsPickerOpen || CursedSkillUI.IsOpen)
                return;

            TogglePause();
        }
    }

    public void TogglePause()
    {
        if (isPaused) Resume();
        else Pause();
    }

    public void Pause()
    {
        if (isPaused) return;
        isPaused = true;

        prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;          // dừng gameplay
        AudioListener.pause = true;    // pause toàn bộ âm thanh

        if (pausePanel)
        {
            EnsureTopOverlay(pausePanel, 610);
            pausePanel.SetActive(true);
            EnsureSaveGameButton();
        }
    }

    private void EnsureSaveGameButton()
    {
        if (pausePanel == null) return;

        Transform saveTr = pausePanel.transform.Find("BtnSaveGame");
        GameObject saveGo;
        if (saveTr == null)
        {
            saveGo = new GameObject("BtnSaveGame", typeof(RectTransform), typeof(Image), typeof(Button));
            saveGo.transform.SetParent(pausePanel.transform, false);

            var img = saveGo.GetComponent<Image>();
            HorrorUITheme.ApplyButton(img, primaryRed: true, tint: new Color(0.95f, 0.72f, 0.32f, 1f));

            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(saveGo.transform, false);
            saveBtnLabel = lblGo.GetComponent<TextMeshProUGUI>();
            GameFontManager.Apply(saveBtnLabel);
            saveBtnLabel.fontStyle = FontStyles.Bold;
            saveBtnLabel.alignment = TextAlignmentOptions.Center;
            saveBtnLabel.enableAutoSizing = true;
            saveBtnLabel.fontSizeMin = 20f;
            saveBtnLabel.fontSizeMax = 52f;
            saveBtnLabel.raycastTarget = false;
            var lrt = saveBtnLabel.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(14f, 6f);
            lrt.offsetMax = new Vector2(-14f, -6f);

            saveGo.GetComponent<Button>().onClick.AddListener(OnClickSaveGame);
        }
        else
        {
            saveGo = saveTr.gameObject;
            saveBtnLabel = saveGo.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (saveBtnLabel != null)
        {
            GameFontManager.Apply(saveBtnLabel);
            saveBtnLabel.text = GameLocalization.IsVietnamese ? "LƯU GAME" : "SAVE GAME";
            saveBtnLabel.color = new Color(1f, 0.94f, 0.50f, 1f);
        }

        LayoutAllPauseButtons(saveGo);
    }

    /// <summary>
    /// Uniformly sizes and spaces all 5 Pause buttons cleanly inside PausePanel:
    /// 1. MENU CHÍNH  |  2. LƯU GAME (right above TIẾP TỤC)  |  3. TIẾP TỤC  |  4. CHƠI LẠI  |  5. THOÁT
    /// </summary>
    private void LayoutAllPauseButtons(GameObject saveGo)
    {
        var panelRt = pausePanel.GetComponent<RectTransform>();
        if (panelRt == null) return;

        // Gather existing buttons (prefer explicit serialized refs, fallback to scene order)
        var ordered = new System.Collections.Generic.List<RectTransform>();
        RectTransform rtMenu = mainMenuButton != null ? mainMenuButton.GetComponent<RectTransform>() : null;
        RectTransform rtResume = resumeButton != null ? resumeButton.GetComponent<RectTransform>() : null;
        RectTransform rtRestart = restartButton != null ? restartButton.GetComponent<RectTransform>() : null;
        RectTransform rtQuit = quitButton != null ? quitButton.GetComponent<RectTransform>() : null;
        RectTransform rtSave = saveGo != null ? saveGo.GetComponent<RectTransform>() : null;

        // Fallback lookup by child button names if any serialized ref was unassigned
        var allBtns = pausePanel.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < allBtns.Length; i++)
        {
            var b = allBtns[i];
            if (b == null || b.gameObject == pausePanel || b.gameObject == saveGo) continue;
            var brt = b.GetComponent<RectTransform>();
            if (brt == null) continue;
            string low = b.gameObject.name.ToLowerInvariant();
            if (rtMenu == null && low.Contains("menu")) rtMenu = brt;
            else if (rtResume == null && (low.Contains("resume") || low.Contains("continue") || low.Contains("tiep"))) rtResume = brt;
            else if (rtRestart == null && (low.Contains("restart") || low.Contains("replay") || low.Contains("choi"))) rtRestart = brt;
            else if (rtQuit == null && (low.Contains("quit") || low.Contains("exit") || low.Contains("thoat"))) rtQuit = brt;
        }

        if (rtMenu != null) ordered.Add(rtMenu);
        if (rtSave != null) ordered.Add(rtSave);       // Placed directly ABOVE TIẾP TỤC!
        if (rtResume != null) ordered.Add(rtResume);
        if (rtRestart != null) ordered.Add(rtRestart);
        if (rtQuit != null) ordered.Add(rtQuit);

        if (ordered.Count == 0) return;

        float panelW = panelRt.rect.width > 100f ? panelRt.rect.width : 754f;
        float panelH = panelRt.rect.height > 100f ? panelRt.rect.height : 1098f;

        // Clean area below the TẠM DỪNG banner down to above the bottom frame border
        float topEdgeY = panelH * 0.145f;
        float botEdgeY = -panelH * 0.435f;
        float availH = topEdgeY - botEdgeY;
        float gap = Mathf.Clamp(panelH * 0.024f, 14f, 28f);
        float btnH = Mathf.Min((availH - gap * (ordered.Count - 1)) / ordered.Count, panelH * 0.105f);
        float btnW = panelW * 0.66f;

        float totalStackH = ordered.Count * btnH + (ordered.Count - 1) * gap;
        float startCenterY = (topEdgeY + botEdgeY) * 0.5f + totalStackH * 0.5f - btnH * 0.5f;

        for (int i = 0; i < ordered.Count; i++)
        {
            var rt = ordered[i];
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            rt.sizeDelta = new Vector2(btnW, btnH);
            rt.anchoredPosition = new Vector2(0f, startCenterY - i * (btnH + gap));

            var tmp = rt.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null)
            {
                GameFontManager.Apply(tmp);
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 18f;
                tmp.fontSizeMax = Mathf.Clamp(btnH * 0.54f, 28f, 52f);
                var lrt = tmp.rectTransform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(14f, 6f);
                lrt.offsetMax = new Vector2(-14f, -6f);
                lrt.localScale = Vector3.one;
            }
        }
    }

    public void OnClickSaveGame()
    {
        bool ok = RunSaveManager.SaveAtLatestCheckpoint(out bool usedCp);
        if (saveBtnLabel != null)
        {
            bool vi = GameLocalization.IsVietnamese;
            if (ok)
            {
                saveBtnLabel.text = usedCp
                    ? (vi ? "ĐÃ LƯU TẠI CHECKPOINT!" : "SAVED AT CHECKPOINT!")
                    : (vi ? "ĐÃ LƯU DỮ LIỆU!" : "GAME SAVED!");
                saveBtnLabel.color = new Color(0.45f, 1f, 0.58f, 1f);
                saveFeedbackUntil = Time.unscaledTime + 1.8f;
            }
            else
            {
                saveBtnLabel.text = vi ? "KHÔNG THỂ LƯU!" : "CANNOT SAVE!";
                saveBtnLabel.color = new Color(1f, 0.4f, 0.35f, 1f);
                saveFeedbackUntil = Time.unscaledTime + 1.5f;
            }
        }
    }

    private static void EnsureTopOverlay(GameObject uiPanel, int sortOrder)
    {
        if (uiPanel == null) return;
        var parentCanvas = uiPanel.GetComponentInParent<Canvas>(true);
        if (parentCanvas != null && parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay && parentCanvas.sortingOrder >= sortOrder)
            return;

        var overlayGo = new GameObject("TopOverlayCanvas_" + uiPanel.name);
        var overlayCanvas = overlayGo.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = sortOrder;

        var scaler = overlayGo.AddComponent<CanvasScaler>();
        var srcScaler = parentCanvas != null ? parentCanvas.GetComponent<CanvasScaler>() : null;
        if (srcScaler != null)
        {
            scaler.uiScaleMode = srcScaler.uiScaleMode;
            scaler.referenceResolution = srcScaler.referenceResolution;
            scaler.screenMatchMode = srcScaler.screenMatchMode;
            scaler.matchWidthOrHeight = srcScaler.matchWidthOrHeight;
            scaler.scaleFactor = srcScaler.scaleFactor;
        }
        else
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
        }

        overlayGo.AddComponent<GraphicRaycaster>();
        uiPanel.transform.SetParent(overlayGo.transform, false);
    }

    public void Resume()
    {
        if (!isPaused) return;
        isPaused = false;

        Time.timeScale = prevTimeScale <= 0 ? 1f : prevTimeScale;
        AudioListener.pause = false;

        if (pausePanel) pausePanel.SetActive(false);
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Scene current = SceneManager.GetActiveScene();
        SceneManager.LoadScene(current.buildIndex);
    }

    public void ToMainMenu()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneTransition.Load("MainMenu");
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
