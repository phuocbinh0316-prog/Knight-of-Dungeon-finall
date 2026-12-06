#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Automatically builds the full Wasteland Parallax BG in Edit Mode when map 3 is open,
/// hides legacy Map 3 background sprites and old monsters, and displays all 7 hand-painted
/// Wasteland layers directly in Scene View without modifying .unity externally.
/// </summary>
[InitializeOnLoad]
public static class Map3WastelandParallaxBuilder
{
    static Map3WastelandParallaxBuilder()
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
        if (!Map3WastelandParallaxBG.IsMap3(scene)) return;

        var existing = Object.FindAnyObjectByType<Map3WastelandParallaxBG>();
        var boss = Object.FindAnyObjectByType<Map3DemonBoss>();
        var cp = Object.FindAnyObjectByType<CheckpointStatue>();
        bool cpHasSprite = cp != null && cp.GetComponent<SpriteRenderer>() != null && cp.GetComponent<SpriteRenderer>().sprite != null;
        if (existing != null && existing.LayoutVersion >= Map3WastelandParallaxBG.CurrentLayoutVersion && boss != null && cpHasSprite) return;
        BuildInOpenScene(log: false);
    }

    [MenuItem("Tools/Knight2D/Build Full Map 3 Wasteland Parallax BG")]
    public static void MenuBuild()
    {
        BuildInOpenScene(log: true);
    }

    public static void BuildInOpenScene(bool log)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        Map3WastelandParallaxBG.DisableLegacyMap3Assets();

        var existing = Object.FindAnyObjectByType<Map3WastelandParallaxBG>();
        if (existing == null)
        {
            var go = new GameObject("Map3WastelandParallaxBG");
            Undo.RegisterCreatedObjectUndo(go, "Create Map3WastelandParallaxBG");
            existing = go.AddComponent<Map3WastelandParallaxBG>();
        }

        existing.Rebuild();
        Map3WastelandParallaxBG.PlacePlayerAndShopOnGround();
        Map3WastelandParallaxBG.EnsureCheckpointOnGround();
        Map3WastelandParallaxBG.EnsureDemonBossOnGround();
        EditorSceneManager.MarkSceneDirty(scene);
        SceneView.RepaintAll();

        if (log)
            Debug.Log($"[Map3WastelandParallaxBuilder] Built full Wasteland Parallax BG in '{scene.name}'. Press Ctrl+S to save!");
    }
}
#endif
