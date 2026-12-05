#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Configures all ToffeeCraft Horror UI sprites in Assets/Resources/HorrorUI/ as crisp 9-sliced Sprites
/// and automatically applies the Horror UI theme to all UI panels (Main Menu, About, Setting, Pause,
/// Game Over / Replay, Game Win) directly in Scene View (Edit Mode).
/// </summary>
[InitializeOnLoad]
public static class HorrorUIEditorApplier
{
    private static readonly (string file, Vector4 border)[] SliceSpecs =
    {
        ("Assets/Resources/HorrorUI/horror_panel_main.png",   new Vector4(10, 10, 10, 14)),
        ("Assets/Resources/HorrorUI/horror_panel_wide.png",   new Vector4(10, 10, 10, 14)),
        ("Assets/Resources/HorrorUI/horror_btn_red.png",      new Vector4(4, 4, 4, 4)),
        ("Assets/Resources/HorrorUI/horror_btn_dark.png",     new Vector4(4, 4, 4, 4)),
        ("Assets/Resources/HorrorUI/horror_btn_square.png",   new Vector4(3, 3, 3, 3)),
        ("Assets/Resources/HorrorUI/horror_pill_red.png",     new Vector4(6, 4, 6, 4)),
        ("Assets/Resources/HorrorUI/horror_skull_emblem.png", Vector4.zero),
    };

    static HorrorUIEditorApplier()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += TryAutoApply;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        TryAutoApply();
    }

    private static void TryAutoApply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        EnsureSpriteImporters();
        ApplyToOpenScene(log: false);
    }

    [MenuItem("Tools/Knight2D/Apply Horror UI Theme to Open Scene")]
    public static void MenuApplyHorrorUI()
    {
        EnsureSpriteImporters();
        ApplyToOpenScene(log: true);
    }

    private static void EnsureSpriteImporters()
    {
        for (int i = 0; i < SliceSpecs.Length; i++)
        {
            var (path, border) = SliceSpecs[i];
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;

            bool dirty = false;
            if (imp.textureType != TextureImporterType.Sprite)
            {
                imp.textureType = TextureImporterType.Sprite;
                dirty = true;
            }
            if (imp.spriteImportMode != SpriteImportMode.Single)
            {
                imp.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }
            if (imp.filterMode != FilterMode.Point)
            {
                imp.filterMode = FilterMode.Point;
                dirty = true;
            }
            if (imp.textureCompression != TextureImporterCompression.Uncompressed)
            {
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                dirty = true;
            }
            if (border.sqrMagnitude > 0.1f && (imp.spriteBorder - border).sqrMagnitude > 0.1f)
            {
                imp.spriteBorder = border;
                dirty = true;
            }

            if (dirty) imp.SaveAndReimport();
        }
    }

    public static void ApplyToOpenScene(bool log)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        int count = HorrorUITheme.ApplyToAllScenePanels();
        if (count > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            SceneView.RepaintAll();
            if (log)
                Debug.Log($"[HorrorUIEditorApplier] Reskinned {count} UI panel(s)/button(s) in '{scene.name}' with Horror UI Pack. Press Ctrl+S to save!");
        }
    }
}
#endif
