#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Automatically applies Main Menu polish directly in Scene View (Edit Mode) when MainMenu is open:
/// - Moves KNIGHT OF DUNGEON title upward above Fire Knight's head.
/// - Removes stray OpenShopButton ("UPGRADE SHOP") & PlayRunButton.
/// - Populates AboutPanel with full game info and SettingPanel with Language Selector & How to Play Controls Guide.
/// </summary>
[InitializeOnLoad]
public static class MainMenuLayoutPolisher
{
    static MainMenuLayoutPolisher()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += TryAutoPolish;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        TryAutoPolish();
    }

    private static void TryAutoPolish()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;
        if (scene.name.ToLowerInvariant().Replace(" ", "") != "mainmenu") return;

        // Auto-apply so updated compact Setting/About/Audio layout updates immediately in Edit Mode
        var settingPanel = GameObject.Find("SettingPanel");
        bool needsPolish = GameObject.Find("OpenShopButton") != null
            || GameObject.Find("ControlsGuideSection") == null
            || (settingPanel != null && settingPanel.GetComponent<RectTransform>().sizeDelta.x > 1000f);
        if (needsPolish)
            PolishOpenScene(log: true);
    }

    [MenuItem("Tools/Knight2D/Polish Main Menu Layout (Title, About, Setting)")]
    public static void MenuPolish()
    {
        PolishOpenScene(log: true);
    }

    public static void PolishOpenScene(bool log)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        var enhancer = Object.FindAnyObjectByType<MainMenuEnhancer>();
        if (enhancer == null)
        {
            var go = new GameObject("MainMenuEnhancer");
            Undo.RegisterCreatedObjectUndo(go, "Create MainMenuEnhancer");
            enhancer = go.AddComponent<MainMenuEnhancer>();
        }

        enhancer.ApplyAll(allowDestroyImmediate: true);
        EditorSceneManager.MarkSceneDirty(scene);
        SceneView.RepaintAll();

        if (log)
            Debug.Log("[MainMenuLayoutPolisher] Polished MainMenu (Title raised, Upgrade Shop removed, About filled, Setting Language + Controls Guide added). Press Ctrl+S to save!");
    }
}
#endif
