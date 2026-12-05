using System;
using UnityEngine;

public enum GameLanguage
{
    English = 0,
    Vietnamese = 1
}

/// <summary>
/// Central language manager (English / Vietnamese) persisted via PlayerPrefs.
/// </summary>
public static class GameLocalization
{
    private const string PrefKey = "KnightOfDungeon_Language";
    private static bool loaded;
    private static GameLanguage current = GameLanguage.English;

    public static event Action<GameLanguage> OnLanguageChanged;

    public static GameLanguage Current
    {
        get
        {
            if (!loaded)
            {
                loaded = true;
                current = (GameLanguage)PlayerPrefs.GetInt(PrefKey, 0);
            }
            return current;
        }
    }

    public static bool IsVietnamese => Current == GameLanguage.Vietnamese;

    public static void SetLanguage(GameLanguage lang)
    {
        loaded = true;
        if (current == lang) return;
        current = lang;
        PlayerPrefs.SetInt(PrefKey, (int)lang);
        PlayerPrefs.Save();
        OnLanguageChanged?.Invoke(current);
    }

    public static string T(string en, string vi)
    {
        return IsVietnamese ? vi : en;
    }
}
