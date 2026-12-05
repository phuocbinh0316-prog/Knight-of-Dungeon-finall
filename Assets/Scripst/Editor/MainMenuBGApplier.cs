#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Automatically imports Assets/Resources/MainMenuBG/knight_of_dungeon_bg.png as a crisp Sprite
/// and assigns it to the MainMenu background ("Menu" Image) directly in Scene View (Edit Mode).
/// </summary>
[InitializeOnLoad]
public static class MainMenuBGApplier
{
    private const string BgAssetPath = "Assets/Resources/MainMenuBG/knight_of_dungeon_bg.png";

    static MainMenuBGApplier()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += TryApplyIfMainMenu;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        TryApplyIfMainMenu();
    }

    private static void TryApplyIfMainMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;
        if (scene.name.ToLowerInvariant().Replace(" ", "") != "mainmenu") return;

        ApplyToOpenScene(log: false);
    }

    [MenuItem("Tools/Knight2D/Apply Fire Knight Main Menu Background")]
    public static void MenuApply()
    {
        ApplyToOpenScene(log: true);
    }

    public static void ApplyToOpenScene(bool log)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        // Ensure TextureImporter is configured as Sprite so Image.sprite accepts it directly in Edit Mode
        var importer = AssetImporter.GetAtPath(BgAssetPath) as TextureImporter;
        if (importer != null)
        {
            bool needsReimport = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                needsReimport = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                needsReimport = true;
            }
            if (importer.maxTextureSize < 2048)
            {
                importer.maxTextureSize = 2048;
                needsReimport = true;
            }
            if (needsReimport)
                importer.SaveAndReimport();
        }

        Sprite bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BgAssetPath);
        if (bgSprite == null)
        {
            if (log) Debug.LogWarning($"[MainMenuBGApplier] Could not load Sprite at {BgAssetPath}");
            return;
        }

        var menuGo = GameObject.Find("Menu");
        if (menuGo == null)
        {
            if (log) Debug.LogWarning("[MainMenuBGApplier] Could not find 'Menu' GameObject in MainMenu scene.");
            return;
        }

        var img = menuGo.GetComponent<Image>();
        if (img != null && img.sprite != bgSprite)
        {
            Undo.RecordObject(img, "Apply Fire Knight Main Menu Background");
            img.sprite = bgSprite;
            img.color = Color.white;
            img.preserveAspect = false;
            EditorUtility.SetDirty(img);
            EditorSceneManager.MarkSceneDirty(scene);
            SceneView.RepaintAll();
            if (log)
                Debug.Log("[MainMenuBGApplier] Applied new Fire Knight Main Menu background! Press Ctrl+S to save.");
        }
    }
}
#endif
