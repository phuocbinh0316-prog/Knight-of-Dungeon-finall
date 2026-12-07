using UnityEngine;
using UnityEngine.SocialPlatforms.Impl;
using TMPro;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    private int score = 0;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private GameObject gameOverUi;
    [SerializeField] private GameObject gameWinUi;
    private bool isGameOver = false;

    void Start()
    {
        UpdateScore();
        if (gameOverUi != null) gameOverUi.SetActive(false);
        if (gameWinUi != null) gameWinUi.SetActive(false);

        // thêm nhẹ để chắc chắn vào scene mới không bị đứng do timeScale = 0 từ scene trước
        Time.timeScale = 1;
    }

    // Update is called once per frame
    void Update()
    {

    }

    public void AddScore(int points)
    {
        score += points;
        RunManager.Get().AddGold(points * 5);
        UpdateScore();
    }

    private void UpdateScore()
    {
        if (scoreText != null) scoreText.text = score.ToString();
    }

    public void GameOver()
    {
        if (isGameOver) return; // chặn gọi lặp
        isGameOver = true;
        CurseSystem.ResetCurse();
        RunManager.Get().BankCells();

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SFX_Die();
        }

        score = 0;
        Time.timeScale = 0;
        ProCombatHUD.ShowRunSummary(isVictory: false);
        if (gameOverUi != null)
        {
            BringPanelToTopOverlay(gameOverUi);
            gameOverUi.SetActive(true);
            HorrorUITheme.ApplyToAllScenePanels();
            GameFontManager.ApplyToAllInScene();
            HorrorUITheme.ApplyGameEndPanel(gameOverUi);
        }
    }

    private void BringPanelToTopOverlay(GameObject uiPanel)
    {
        if (uiPanel == null) return;
        var parentCanvas = uiPanel.GetComponentInParent<Canvas>(true);
        if (parentCanvas != null && parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay && parentCanvas.sortingOrder >= 600)
            return;

        var overlayGo = new GameObject("TopOverlayCanvas_" + uiPanel.name);
        var overlayCanvas = overlayGo.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 600;

        var scaler = overlayGo.AddComponent<UnityEngine.UI.CanvasScaler>();
        var srcScaler = parentCanvas != null ? parentCanvas.GetComponent<UnityEngine.UI.CanvasScaler>() : null;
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
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
        }

        overlayGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        uiPanel.transform.SetParent(overlayGo.transform, false);
    }


    public void GameWin()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SFX_Win();
        }

        SaveSystem.SubmitScore(score);
        SaveSystem.UnlockLevel(SceneManager.GetActiveScene().buildIndex + 1);
        RunManager.Get().BankCells();
        string curWinNorm = SceneManager.GetActiveScene().name.ToLowerInvariant().Replace(" ", "");
        if (curWinNorm == "map3") RunSaveManager.ClearSave();
        score = 0;
        Time.timeScale = 0;
        ProCombatHUD.ShowRunSummary(isVictory: true);
        if (gameWinUi != null)
        {
            BringPanelToTopOverlay(gameWinUi);
            gameWinUi.SetActive(true);
            HorrorUITheme.ApplyToAllScenePanels();
            GameFontManager.ApplyToAllInScene();
            HorrorUITheme.ApplyGameEndPanel(gameWinUi);
        }
    }


    public void Replay()
    {
        isGameOver = false;
        score = 0;
        UpdateScore();
        //ko nhận inputs
        Time.timeScale = 1;
        CurseSystem.ResetCurse();
        string activeName = SceneManager.GetActiveScene().name;
        if (activeName == "Run")
        {
            KillStreakManager.Get().ResetStats();
            MutationSystem.ResetRun();
            RunManager.Get().ResetRun();
            SceneTransition.Load("Run");
            return;
        }
        // Khi chết bấm Chơi Lại trong màn chơi: GIỮ NGUYÊN toàn bộ Lõi đã chọn (Cuộn Sức Mạnh, Di Vật/Mutation, Kỹ Năng Bị Động Rương Nguyền Rủa & Vàng)
        KillStreakManager.Get().ResetStreakOnly();
        SceneTransition.Load(string.IsNullOrEmpty(activeName) ? "map 1" : activeName);
    }

    public void MainMenu()
    {
        isGameOver = false;
        score = 0;
        UpdateScore();
        //ko nhận inputs
        Time.timeScale = 1;
        KillStreakManager.Get().ResetStats();
        MutationSystem.ResetRun();
        CurseSystem.ResetCurse();
        CheckpointManager.Clear();
        RunManager.Get().ResetRun();
        SceneTransition.Load("MainMenu");
    }

    public void Continue()
    {
        isGameOver = false;
        score = 0;
        UpdateScore();
        //ko nhận inputs
        Time.timeScale = 1;
        CheckpointManager.Clear();
        gameWinUi.SetActive(false);
        if (SceneManager.GetActiveScene().name == "Run")
        {
            RunManager.Get().NextDepth();
            SceneTransition.Load("Run");
            return;
        }

        int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;

        if (nextIndex >= SceneManager.sceneCountInBuildSettings)
        {
            SceneTransition.Load("MainMenu");
        }
        else
        {
            RunManager.Get().NextDepth();
            string curNorm = SceneManager.GetActiveScene().name.ToLowerInvariant().Replace(" ", "");
            string nextScene = System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(nextIndex));
            string nextNorm = nextScene.ToLowerInvariant().Replace(" ", "");

            if (curNorm == "map1" && nextNorm == "map2")
                StoryIntroCutscene.PlayTransition("map1_to_map2", nextScene);
            else if (curNorm == "map2" && nextNorm == "map3")
                StoryIntroCutscene.PlayTransition("map2_to_map3", nextScene);
            else
                SceneTransition.Load(nextScene);
        }
    }
}
