#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Automatically builds the full 8-layer FrostlandParallaxBG in Edit Mode when map 1 is open,
/// so all 8 hand-painted layers are visible directly in Scene View without modifying .unity externally.
/// </summary>
[InitializeOnLoad]
public static class FrostlandParallaxBuilder
{
    static FrostlandParallaxBuilder()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += TrySetupOpenScene;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        TrySetupOpenScene();
    }

    private static void TrySetupOpenScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        string lower = scene.name.ToLowerInvariant();
        if (lower != "map 1" && lower != "map1") return;

        var existing = Object.FindAnyObjectByType<FrostlandParallaxBG>();
        if (existing != null && existing.LayoutVersion >= FrostlandParallaxBG.CurrentLayoutVersion) return;
        BuildInOpenScene(log: false);
    }

    [MenuItem("Tools/Knight2D/Build Full Frostland Parallax BG")]
    public static void MenuBuild()
    {
        BuildInOpenScene(log: true);
    }

    public static void BuildInOpenScene(bool log)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        FrostlandParallaxBG.DisableLegacyFrostlandBackground();

        var existing = Object.FindAnyObjectByType<FrostlandParallaxBG>();
        if (existing == null)
        {
            var go = new GameObject("FrostlandParallaxBG");
            Undo.RegisterCreatedObjectUndo(go, "Create FrostlandParallaxBG");
            existing = go.AddComponent<FrostlandParallaxBG>();
        }

        existing.Rebuild();
        EditorSceneManager.MarkSceneDirty(scene);
        SceneView.RepaintAll();

        if (log)
            Debug.Log($"[FrostlandParallaxBuilder] Built full 8-layer Frostland Parallax BG in '{scene.name}'. Press Ctrl+S to save!");
    }
}
#endif
