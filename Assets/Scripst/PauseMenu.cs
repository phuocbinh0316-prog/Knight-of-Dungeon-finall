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
