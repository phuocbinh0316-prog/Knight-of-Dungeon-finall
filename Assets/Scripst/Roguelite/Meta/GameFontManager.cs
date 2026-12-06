using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Central pixel font manager:
/// - English mode: Raster Forge pixel typeface (Assets/Resources/Fonts/RasterForge.ttf)
/// - Vietnamese mode: VT323 pixel typeface (Assets/Resources/Fonts/VT323-Regular.ttf) with full Vietnamese diacritics!
/// Automatically switches fonts across all TMP_Text and UI.Text whenever the language changes or a scene loads.
/// </summary>
public static class GameFontManager
{
    private const string BasicLatinChars =
        " !\"#$%&'()*+,-./0123456789:;<=>?@" +
        "ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`" +
        "abcdefghijklmnopqrstuvwxyz{|}~";

    private const string VietnameseChars =
        "ÀÁÂÃÈÉÊÌÍÒÓÔÕÙÚÝàáâãèéêìíòóôõùúý" +
        "ĂăĐđĨĩŨũƠơƯư" +
        "ẠạẢảẤấẦầẨẩẪẫẬậẮắẰằẲẳẴẵẶặ" +
        "ẸẹẺẻẼẽẾếỀềỂểỄễỆệỈỉỊị" +
        "ỌọỎỏỐốỒồỔổỖỗỘộỚớỜờỞởỠỡỢợ" +
        "ỤụỦủỨứỪừỬửỮữỰựỲỳỴỵỶỷỸỹ—–";

    private static Font cachedLatinFont;
    private static Font cachedViFont;
    private static TMP_FontAsset cachedLatinTmpFont;
    private static TMP_FontAsset cachedViTmpFont;
    private static bool hooked;

    public static Font PixelFont
    {
        get
        {
            if (GameLocalization.IsVietnamese)
            {
                var vi = VietnameseFont;
                if (vi != null) return vi;
            }
            return LatinFont;
        }
    }

    public static Font LatinFont
    {
        get
        {
            if (cachedLatinFont == null)
            {
                cachedLatinFont = Resources.Load<Font>("Fonts/RasterForge");
                if (cachedLatinFont == null)
                    cachedLatinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return cachedLatinFont;
        }
    }

    public static Font VietnameseFont
    {
        get
        {
            if (cachedViFont == null)
                cachedViFont = Resources.Load<Font>("Fonts/VT323-Regular");
            return cachedViFont;
        }
    }

    public static TMP_FontAsset VietnameseTMPFont
    {
        get
        {
            if (cachedViTmpFont == null)
            {
                Font vf = VietnameseFont;
                if (vf != null)
                {
                    cachedViTmpFont = TMP_FontAsset.CreateFontAsset(vf, 64, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
                    if (cachedViTmpFont != null)
                    {
                        cachedViTmpFont.name = "VT323_Vietnamese_TMP";
                        cachedViTmpFont.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                        cachedViTmpFont.hideFlags = HideFlags.DontUnloadUnusedAsset;
                        if (cachedViTmpFont.material != null)
                            cachedViTmpFont.material.hideFlags = HideFlags.DontUnloadUnusedAsset;

                        cachedViTmpFont.TryAddCharacters(BasicLatinChars + VietnameseChars, out _);

                        var fallback = TMP_Settings.defaultFontAsset;
                        if (fallback != null && fallback != cachedViTmpFont)
                        {
                            if (cachedViTmpFont.fallbackFontAssetTable == null)
                                cachedViTmpFont.fallbackFontAssetTable = new List<TMP_FontAsset>();
                            cachedViTmpFont.fallbackFontAssetTable.Add(fallback);
                        }
                    }
                }
            }
            return cachedViTmpFont;
        }
    }

    public static TMP_FontAsset LatinTMPFont
    {
        get
        {
            if (cachedLatinTmpFont == null)
            {
                cachedLatinTmpFont = Resources.Load<TMP_FontAsset>("Fonts/RasterForge_TMP");
                if (cachedLatinTmpFont == null || cachedLatinTmpFont.material == null)
                {
                    Font f = LatinFont;
                    if (f != null)
                    {
                        cachedLatinTmpFont = TMP_FontAsset.CreateFontAsset(f);
                        if (cachedLatinTmpFont != null)
                        {
                            cachedLatinTmpFont.name = "RasterForge_BasicLatin_TMP";
                            cachedLatinTmpFont.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                            cachedLatinTmpFont.hideFlags = HideFlags.DontUnloadUnusedAsset;
                            if (cachedLatinTmpFont.material != null)
                                cachedLatinTmpFont.material.hideFlags = HideFlags.DontUnloadUnusedAsset;
                            cachedLatinTmpFont.TryAddCharacters(BasicLatinChars, out _);
                        }
                    }
                }

                // Always add VT323 Vietnamese TMP as first fallback on RasterForge so accented chars never show missing boxes
                if (cachedLatinTmpFont != null)
                {
                    if (cachedLatinTmpFont.fallbackFontAssetTable == null)
                        cachedLatinTmpFont.fallbackFontAssetTable = new List<TMP_FontAsset>();

                    var viFallback = VietnameseTMPFont;
                    if (viFallback != null && !cachedLatinTmpFont.fallbackFontAssetTable.Contains(viFallback))
                        cachedLatinTmpFont.fallbackFontAssetTable.Insert(0, viFallback);

                    var defFallback = TMP_Settings.defaultFontAsset;
                    if (defFallback != null && defFallback != cachedLatinTmpFont && !cachedLatinTmpFont.fallbackFontAssetTable.Contains(defFallback))
                        cachedLatinTmpFont.fallbackFontAssetTable.Add(defFallback);
                }
            }
            return cachedLatinTmpFont;
        }
    }

    public static TMP_FontAsset PixelTMPFont
    {
        get
        {
            if (GameLocalization.IsVietnamese)
            {
                var viTmp = VietnameseTMPFont;
                if (viTmp != null && viTmp.material != null)
                    return viTmp;
            }

            return LatinTMPFont;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cachedLatinFont = null;
        cachedViFont = null;
        cachedLatinTmpFont = null;
        cachedViTmpFont = null;
        hooked = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameLocalization.OnLanguageChanged += OnLanguageChanged;
        }
        ApplyToAllInScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyToAllInScene();
    }

    private static void OnLanguageChanged(GameLanguage _)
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
                if (allTmp[i] == null) continue;
                // Keep the main English title logo ALWAYS uppercase in bold RasterForge
                if (allTmp[i].gameObject.name == "GameName")
                {
                    if (!string.IsNullOrEmpty(allTmp[i].text))
                        allTmp[i].text = allTmp[i].text.ToUpperInvariant();
                    var logoFont = LatinTMPFont;
                    if (logoFont != null && allTmp[i].font != logoFont)
                        allTmp[i].font = logoFont;
                    continue;
                }
                if (allTmp[i].font != tmpFont)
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
