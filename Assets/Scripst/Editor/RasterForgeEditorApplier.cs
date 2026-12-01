#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Automatically creates a persistent TMP_FontAsset from Assets/Resources/Fonts/RasterForge.ttf
/// (with Basic Latin pre-populated) and applies it to all TMP_Text and UI.Text objects
/// in the open Scene in Edit Mode — without touching .unity files externally.
/// </summary>
[InitializeOnLoad]
public static class RasterForgeEditorApplier
{
    private const string TtfResourcesPath = "Fonts/RasterForge";
    private const string TmpAssetPath = "Assets/Resources/Fonts/RasterForge_TMP.asset";
    private const string BasicLatinChars =
        " !\"#$%&'()*+,-./0123456789:;<=>?@" +
        "ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`" +
        "abcdefghijklmnopqrstuvwxyz{|}~";

    static RasterForgeEditorApplier()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += ApplyToOpenSceneIfNotPlaying;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        ApplyToOpenSceneIfNotPlaying();
    }

    private static void ApplyToOpenSceneIfNotPlaying()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        ApplyToOpenScene(logSummary: false);
    }

    [MenuItem("Tools/Knight2D/Apply Raster Forge Font to Open Scene")]
    public static void MenuApplyToOpenScene()
    {
        ApplyToOpenScene(logSummary: true);
    }

    public static TMP_FontAsset GetOrCreatePersistentTMPFont()
    {
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpAssetPath);
        if (existing != null && existing.material != null && existing.atlasTexture != null)
            return existing;

        Font ttf = Resources.Load<Font>(TtfResourcesPath);
        if (ttf == null)
            ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/RasterForge.ttf");
        if (ttf == null) return null;

        if (existing != null)
            AssetDatabase.DeleteAsset(TmpAssetPath);

        var tmpFont = TMP_FontAsset.CreateFontAsset(ttf);
        if (tmpFont == null) return null;

        tmpFont.name = "RasterForge_TMP";
        tmpFont.atlasPopulationMode = AtlasPopulationMode.Dynamic;
        tmpFont.TryAddCharacters(BasicLatinChars, out _);

        var fallback = TMP_Settings.defaultFontAsset;
        if (fallback != null && fallback != tmpFont)
        {
            if (tmpFont.fallbackFontAssetTable == null)
                tmpFont.fallbackFontAssetTable = new List<TMP_FontAsset>();
            tmpFont.fallbackFontAssetTable.Add(fallback);
        }

        AssetDatabase.CreateAsset(tmpFont, TmpAssetPath);
        if (tmpFont.atlasTexture != null)
        {
            tmpFont.atlasTexture.name = "RasterForge_Atlas";
            AssetDatabase.AddObjectToAsset(tmpFont.atlasTexture, tmpFont);
        }
        if (tmpFont.material != null)
        {
            tmpFont.material.name = "RasterForge_Material";
            AssetDatabase.AddObjectToAsset(tmpFont.material, tmpFont);
        }

        EditorUtility.SetDirty(tmpFont);
        AssetDatabase.SaveAssets();
        return tmpFont;
    }

    public static void ApplyToOpenScene(bool logSummary)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        var tmpFont = GetOrCreatePersistentTMPFont();
        Font uiFont = Resources.Load<Font>(TtfResourcesPath) ?? AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/RasterForge.ttf");

        int changedCount = 0;

        if (tmpFont != null)
        {
            var allTmp = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in allTmp)
            {
                if (t == null || EditorUtility.IsPersistent(t)) continue;
                bool modified = false;

                if (t.font != tmpFont)
                {
                    Undo.RecordObject(t, "Apply Raster Forge Font");
                    t.font = tmpFont;
                    modified = true;
                }

                // Also fix any old baked Vietnamese label in Edit Mode scene
                if (!string.IsNullOrEmpty(t.text) && t.text.Contains("Hạ Elite"))
                {
                    if (!modified) Undo.RecordObject(t, "Translate Scene Label");
                    t.text = t.text.Replace("Hạ Elite", "Defeat Elite");
                    modified = true;
                }

                if (modified)
                {
                    EditorUtility.SetDirty(t);
                    changedCount++;
                }
            }
        }

        if (uiFont != null)
        {
            var allText = Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in allText)
            {
                if (t == null || EditorUtility.IsPersistent(t)) continue;
                if (t.font != uiFont)
                {
                    Undo.RecordObject(t, "Apply Raster Forge Font");
                    t.font = uiFont;
                    EditorUtility.SetDirty(t);
                    changedCount++;
                }
            }
        }

        if (changedCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            SceneView.RepaintAll();
            if (logSummary)
                Debug.Log($"[RasterForgeEditorApplier] Applied Raster Forge Font to {changedCount} text object(s) in '{scene.name}'. Press Ctrl+S to save.");
        }
        else if (logSummary)
        {
            Debug.Log($"[RasterForgeEditorApplier] All text objects in '{scene.name}' already use Raster Forge Font.");
        }
    }
}
#endif
