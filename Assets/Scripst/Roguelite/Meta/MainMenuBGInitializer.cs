using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Runtime fallback ensuring the MainMenu background displays the Fire Knight key art
/// (Assets/Resources/MainMenuBG/knight_of_dungeon_bg.png).
/// </summary>
public static class MainMenuBGInitializer
{
    private static Sprite cachedBg;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        ApplyIfMainMenu(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyIfMainMenu(scene);
    }

    private static void ApplyIfMainMenu(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        string lower = scene.name.ToLowerInvariant().Replace(" ", "");
        if (lower != "mainmenu") return;

        Sprite bgSprite = LoadBgSprite();
        if (bgSprite == null) return;

        var menuGo = GameObject.Find("Menu");
        if (menuGo != null)
        {
            var img = menuGo.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = bgSprite;
                img.color = Color.white;
                img.preserveAspect = false;
            }
        }
    }

    private static Sprite LoadBgSprite()
    {
        if (cachedBg != null) return cachedBg;

        cachedBg = Resources.Load<Sprite>("MainMenuBG/knight_of_dungeon_bg");
        if (cachedBg != null) return cachedBg;

        var tex = Resources.Load<Texture2D>("MainMenuBG/knight_of_dungeon_bg");
        if (tex != null)
        {
            cachedBg = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
        return cachedBg;
    }
}
