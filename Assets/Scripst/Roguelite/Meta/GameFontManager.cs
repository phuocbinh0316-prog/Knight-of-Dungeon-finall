using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Central font manager loading the Raster Forge pixel typeface (Basic Latin)
/// from Assets/Resources/Fonts/RasterForge.ttf and applying it to all TMP and UI.Text elements.
/// </summary>
public static class GameFontManager
{
    private const string BasicLatinChars =
        " !\"#$%&'()*+,-./0123456789:;<=>?@" +
        "ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`" +
        "abcdefghijklmnopqrstuvwxyz{|}~";

    private static Font cachedFont;
    private static TMP_FontAsset cachedTmpFont;
    private static bool hookedSceneLoad;

    public static Font PixelFont
    {
        get
        {
            if (cachedFont == null)
            {
                cachedFont = Resources.Load<Font>("Fonts/RasterForge");
                if (cachedFont == null)
                    cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return cachedFont;
        }
    }

    public static TMP_FontAsset PixelTMPFont
    {
        get
        {
            if (cachedTmpFont == null)
            {
                // Prefer the persistent TMP_FontAsset created by RasterForgeEditorApplier (if present)
                cachedTmpFont = Resources.Load<TMP_FontAsset>("Fonts/RasterForge_TMP");
                if (cachedTmpFont != null && cachedTmpFont.material != null)
                    return cachedTmpFont;

                Font f = PixelFont;
                if (f != null)
                {
                    cachedTmpFont = TMP_FontAsset.CreateFontAsset(f);
                    if (cachedTmpFont != null)
                    {
                        cachedTmpFont.name = "RasterForge_BasicLatin_TMP";
                        cachedTmpFont.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                        cachedTmpFont.hideFlags = HideFlags.DontUnloadUnusedAsset;
                        if (cachedTmpFont.material != null)
                            cachedTmpFont.material.hideFlags = HideFlags.DontUnloadUnusedAsset;

                        // Pre-populate the Basic Latin (0x20-0x7E) glyph set
                        cachedTmpFont.TryAddCharacters(BasicLatinChars, out _);

                        // Keep default TMP font as fallback for any unexpected characters
                        var fallback = TMP_Settings.defaultFontAsset;
                        if (fallback != null && fallback != cachedTmpFont)
                        {
                            if (cachedTmpFont.fallbackFontAssetTable == null)
                                cachedTmpFont.fallbackFontAssetTable = new List<TMP_FontAsset>();
                            cachedTmpFont.fallbackFontAssetTable.Add(fallback);
                        }
                    }
                }
            }
            return cachedTmpFont;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (!hookedSceneLoad)
        {
            hookedSceneLoad = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        ApplyToAllInScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyToAllInScene();
    }

    public static void Apply(TMP_Text tmp)
    {
        if (tmp == null) return;
        var fontAsset = PixelTMPFont;
        if (fontAsset != null && tmp.font != fontAsset)
            tmp.font = fontAsset;
    }

    public static void Apply(Text uiText)
    {
        if (uiText == null) return;
        var font = PixelFont;
        if (font != null && uiText.font != font)
            uiText.font = font;
    }

    /// <summary>
    /// Replaces fonts on every TMP_Text and UnityEngine.UI.Text in the active scene
    /// (including inactive panels such as MainMenu, Pause, GameOver, GameWin).
    /// </summary>
    public static void ApplyToAllInScene()
    {
        var tmpFont = PixelTMPFont;
        if (tmpFont != null)
        {
            var allTmp = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allTmp.Length; i++)
            {
                if (allTmp[i] != null && allTmp[i].font != tmpFont)
                    allTmp[i].font = tmpFont;
            }
        }

        var uiFont = PixelFont;
        if (uiFont != null)
        {
            var allText = Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allText.Length; i++)
            {
                Apply(allText[i]);
            }
        }
    }
}
