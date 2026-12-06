using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Enhances MainMenu at runtime (and provides shared layout helpers for Edit Mode):
/// - Moves KNIGHT OF DUNGEON title upward so it never overlaps Fire Knight's face.
/// - Removes stray OpenShopButton ("UPGRADE SHOP") & PlayRunButton between Setting and About.
/// - Populates the About panel with full Knight of Dungeon information.
/// - Adds Language Selector (English / Tieng Viet) & How to Play Controls Guide inside SettingPanel.
/// </summary>
public class MainMenuEnhancer : MonoBehaviour
{
    private TextMeshProUGUI playTxt, settingTxt, aboutTxt, quitTxt;
    private TextMeshProUGUI aboutHeaderTxt, aboutBodyTxt;
    private TextMeshProUGUI settingHeaderTxt;
    private TextMeshProUGUI langLabelTxt, musicLabelTxt, sfxLabelTxt, enBtnTxt, viBtnTxt;
    private TextMeshProUGUI controlsHeaderTxt, controlsLeftTxt, controlsRightTxt;
    private Image enBtnBg, viBtnBg;
    private Outline enBtnOutline, viBtnOutline;

    // Subtle Main Menu ambient animation & pixel particles
    private RectTransform titleRt;
    private Vector2 titleBasePos;
    private RectTransform bgRt;
    private Vector3 bgBaseScale = Vector3.one;
    private readonly List<MenuParticle> menuParticles = new List<MenuParticle>();

    private struct MenuParticle
    {
        public RectTransform Rt;
        public Image Img;
        public Vector2 Vel;
        public float Phase;
        public float BaseAlpha;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryAttach(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryAttach(scene);
    }

    private static void TryAttach(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        if (scene.name.ToLowerInvariant().Replace(" ", "") != "mainmenu") return;

        var existing = Object.FindAnyObjectByType<MainMenuEnhancer>();
        if (existing == null)
        {
            var go = new GameObject("MainMenuEnhancer");
            existing = go.AddComponent<MainMenuEnhancer>();
        }
        existing.ApplyAll(allowDestroyImmediate: false);
    }

    private void OnEnable()
    {
        GameLocalization.OnLanguageChanged += OnLangChanged;
    }

    private void OnDisable()
    {
        GameLocalization.OnLanguageChanged -= OnLangChanged;
    }

    private void OnLangChanged(GameLanguage _)
    {
        RefreshLocalizedTexts();
    }

    public void ApplyAll(bool allowDestroyImmediate)
    {
        // 1. Move KNIGHT OF DUNGEON title higher up so Fire Knight's face is 100% clear + force ALL CAPS
        var gameNameGo = FindByName("GameName");
        if (gameNameGo != null)
        {
            var rt = gameNameGo.GetComponent<RectTransform>();
            if (rt != null && rt.anchoredPosition.y < 290f)
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 315f);
            titleRt = rt;
            if (titleRt != null) titleBasePos = titleRt.anchoredPosition;

            var titleTmp = gameNameGo.GetComponent<TextMeshProUGUI>();
            if (titleTmp != null)
            {
                titleTmp.text = "KNIGHT OF DUNGEON";
                var logoFont = GameFontManager.LatinTMPFont;
                if (logoFont != null) titleTmp.font = logoFont;
            }
        }

        // 1b. Spawn subtle ambient pixel embers & snow motes on MainMenu (Play Mode only)
        if (Application.isPlaying && !allowDestroyImmediate)
        {
            SetupMenuAmbience();
        }

        // 2. Remove stray UPGRADE SHOP & PLAY ROGUELITE buttons peeking between Setting and About
        RemoveByName("OpenShopButton", allowDestroyImmediate);
        RemoveByName("PlayRunButton", allowDestroyImmediate);

        // 3. Cache main menu button labels
        playTxt = FindChildTMP("Play");
        settingTxt = FindChildTMP("Setting");
        aboutTxt = FindChildTMP("About");
        quitTxt = FindChildTMP("Quit");

        // 4. Populate AboutPanel ("thongtin")
        var aboutPanel = FindByName("AboutPanel");
        if (aboutPanel != null)
        {
            var headerT = aboutPanel.transform.Find("Text (TMP) (1)");
            if (headerT != null) aboutHeaderTxt = headerT.GetComponent<TextMeshProUGUI>();

            var infoT = aboutPanel.transform.Find("thongtin");
            if (infoT != null)
            {
                var rt = infoT.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = new Vector2(0f, -25f);
                    rt.sizeDelta = new Vector2(720f, 440f);
                }
                aboutBodyTxt = infoT.GetComponent<TextMeshProUGUI>();
                if (aboutBodyTxt != null)
                {
                    GameFontManager.Apply(aboutBodyTxt);
                    aboutBodyTxt.alignment = TextAlignmentOptions.TopLeft;
                    aboutBodyTxt.textWrappingMode = TextWrappingModes.Normal;
                    aboutBodyTxt.overflowMode = TextOverflowModes.Overflow;
                    aboutBodyTxt.enableAutoSizing = true;
                    aboutBodyTxt.fontSizeMin = 20f;
                    aboutBodyTxt.fontSizeMax = 27f;
                    aboutBodyTxt.lineSpacing = 6f;
                    aboutBodyTxt.color = new Color(0.92f, 0.94f, 0.98f, 1f);
                }
            }
        }

        // 5. Add Language Selector + How to Play Controls Guide inside SettingPanel
        var settingPanel = FindByName("SettingPanel");
        if (settingPanel != null)
        {
            var headerT = settingPanel.transform.Find("Text (TMP)");
            if (headerT != null) settingHeaderTxt = headerT.GetComponent<TextMeshProUGUI>();

            BuildOrBindSettingExtras(settingPanel.transform, allowDestroyImmediate);
        }

        RefreshLocalizedTexts();
    }

    private void BuildOrBindSettingExtras(Transform settingPanel, bool allowDestroyImmediate)
    {
        // Clean rebuild of our managed extras so Edit Mode & Play Mode stay 100% identical
        var oldLang = settingPanel.Find("LanguageSection");
        if (oldLang != null)
        {
            if (allowDestroyImmediate) DestroyImmediate(oldLang.gameObject);
            else Destroy(oldLang.gameObject);
        }
        var oldGuide = settingPanel.Find("ControlsGuideSection");
        if (oldGuide != null)
        {
            if (allowDestroyImmediate) DestroyImmediate(oldGuide.gameObject);
            else Destroy(oldGuide.gameObject);
        }

        // --- LANGUAGE SELECTOR ROW (upper section of compact 860x680 SettingPanel) ---
        var langGo = new GameObject("LanguageSection");
        langGo.transform.SetParent(settingPanel, false);
        var langRt = langGo.AddComponent<RectTransform>();
        langRt.anchorMin = new Vector2(0.5f, 0.5f);
        langRt.anchorMax = new Vector2(0.5f, 0.5f);
        langRt.anchoredPosition = new Vector2(0f, 175f);
        langRt.sizeDelta = new Vector2(720f, 58f);

        var langBg = langGo.AddComponent<Image>();
        HorrorUITheme.ApplyButton(langBg, primaryRed: false);

        langLabelTxt = CreateTMP(langGo.transform, "LangLabel", "LANGUAGE:", 25f, new Color(1f, 0.86f, 0.35f),
            new Vector2(-215f, 0f), new Vector2(240f, 44f), TextAlignmentOptions.MidlineLeft);

        (enBtnBg, enBtnOutline, enBtnTxt) = CreateLangButton(langGo.transform, "BtnEnglish", "ENGLISH", new Vector2(50f, 0f), () =>
        {
            GameLocalization.SetLanguage(GameLanguage.English);
            RefreshLocalizedTexts();
        });
        (viBtnBg, viBtnOutline, viBtnTxt) = CreateLangButton(langGo.transform, "BtnVietnamese", "TIẾNG VIỆT", new Vector2(240f, 0f), () =>
        {
            GameLocalization.SetLanguage(GameLanguage.Vietnamese);
            RefreshLocalizedTexts();
        });

        // --- REDESIGNED VOLUME SLIDERS (RowMusic & RowSFX neatly aligned with Horror UI track/fill/handle) ---
        musicLabelTxt = RestyleAudioRow(settingPanel, "RowMusic", "MUSIC", yPos: 85f);
        sfxLabelTxt = RestyleAudioRow(settingPanel, "RowSFX", "SFX", yPos: 15f);

        // Remove the bell icon + checkbox ("TB") from SettingPanel
        var tb = settingPanel.Find("TB");
        if (tb != null)
        {
            if (allowDestroyImmediate) DestroyImmediate(tb.gameObject);
            else Destroy(tb.gameObject);
        }

        // --- HOW TO PLAY / CONTROLS GUIDE BOX (lower half of compact SettingPanel) ---
        var guideGo = new GameObject("ControlsGuideSection");
        guideGo.transform.SetParent(settingPanel, false);
        var guideRt = guideGo.AddComponent<RectTransform>();
        guideRt.anchorMin = new Vector2(0.5f, 0.5f);
        guideRt.anchorMax = new Vector2(0.5f, 0.5f);
        guideRt.anchoredPosition = new Vector2(0f, -180f);
        guideRt.sizeDelta = new Vector2(740f, 220f);

        var guideBg = guideGo.AddComponent<Image>();
        HorrorUITheme.ApplyPanel(guideBg, wide: true);

        controlsHeaderTxt = CreateTMP(guideGo.transform, "ControlsHeader", "HOW TO PLAY - CONTROLS", 27f,
            new Color(1f, 0.84f, 0.32f), new Vector2(0f, 80f), new Vector2(700f, 36f), TextAlignmentOptions.Center);

        controlsLeftTxt = CreateTMP(guideGo.transform, "ControlsLeft", "", 22f, new Color(0.92f, 0.95f, 1f),
            new Vector2(-178f, -16f), new Vector2(356f, 166f), TextAlignmentOptions.TopLeft);
        controlsLeftTxt.lineSpacing = 5f;

        controlsRightTxt = CreateTMP(guideGo.transform, "ControlsRight", "", 22f, new Color(0.92f, 0.95f, 1f),
            new Vector2(184f, -16f), new Vector2(364f, 166f), TextAlignmentOptions.TopLeft);
        controlsRightTxt.lineSpacing = 5f;
    }

    private static TextMeshProUGUI RestyleAudioRow(Transform settingPanel, string rowName, string labelText, float yPos)
    {
        var rowT = settingPanel.Find(rowName);
        if (rowT == null) return null;

        var rrt = rowT.GetComponent<RectTransform>();
        if (rrt != null)
        {
            rrt.anchorMin = new Vector2(0.5f, 0.5f);
            rrt.anchorMax = new Vector2(0.5f, 0.5f);
            rrt.pivot = new Vector2(0.5f, 0.5f);
            rrt.anchoredPosition = new Vector2(0f, yPos);
            rrt.sizeDelta = new Vector2(720f, 54f);
            rrt.localScale = Vector3.one;
        }

        // Replace giant circular icon background on RowMusic/RowSFX with sleek Horror bar container
        var rowImg = rowT.GetComponent<Image>();
        if (rowImg != null) HorrorUITheme.ApplyButton(rowImg, primaryRed: false);

        // Hide oversized legacy child icon image
        var legacyIcon = rowT.Find("Image");
        if (legacyIcon != null) legacyIcon.gameObject.SetActive(false);

        // Clean Horror label on left
        TextMeshProUGUI audioLbl;
        var oldLbl = rowT.Find("AudioLabel");
        if (oldLbl == null)
        {
            audioLbl = CreateTMP(rowT, "AudioLabel", labelText, 28f, new Color(0.96f, 0.92f, 0.86f),
                new Vector2(-240f, 0f), new Vector2(180f, 42f), TextAlignmentOptions.MidlineLeft);
        }
        else
        {
            audioLbl = oldLbl.GetComponent<TextMeshProUGUI>();
        }

        // Restyle Slider track, crimson fill, and Horror square handle
        var slider = rowT.GetComponentInChildren<Slider>(true);
        if (slider != null)
        {
            var srt = slider.GetComponent<RectTransform>();
            if (srt != null)
            {
                srt.anchorMin = new Vector2(0.5f, 0.5f);
                srt.anchorMax = new Vector2(0.5f, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.anchoredPosition = new Vector2(75f, 0f);
                srt.sizeDelta = new Vector2(460f, 24f);
                srt.localScale = Vector3.one;
            }

            var bgT = slider.transform.Find("Background");
            if (bgT != null)
            {
                var bgImg = bgT.GetComponent<Image>();
                if (bgImg != null)
                {
                    HorrorUITheme.ApplyButton(bgImg, primaryRed: false, tint: new Color(0.45f, 0.42f, 0.45f, 1f));
                }
            }

            if (slider.fillRect != null)
            {
                var fillImg = slider.fillRect.GetComponent<Image>();
                if (fillImg != null)
                {
                    HorrorUITheme.ApplyButton(fillImg, primaryRed: true, tint: new Color(1f, 0.35f, 0.28f, 1f));
                }
            }

            if (slider.handleRect != null)
            {
                slider.handleRect.sizeDelta = new Vector2(28f, 34f);
                var hImg = slider.handleRect.GetComponent<Image>();
                if (hImg != null)
                {
                    HorrorUITheme.ApplySquareSlot(hImg, tint: new Color(1f, 0.85f, 0.45f, 1f));
                }
            }
        }
        return audioLbl;
    }

    private (Image bg, Outline outline, TextMeshProUGUI labelTxt) CreateLangButton(Transform parent, string name, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(180f, 44f);

        var img = go.AddComponent<Image>();
        img.color = new Color(0.16f, 0.17f, 0.28f, 1f);
        var outl = go.AddComponent<Outline>();
        outl.effectColor = new Color(0.45f, 0.48f, 0.65f, 1f);
        outl.effectDistance = new Vector2(2f, -2f);

        var btn = go.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        var lbl = CreateTMP(go.transform, "Label", label, 26f, Color.white, Vector2.zero, new Vector2(170f, 38f), TextAlignmentOptions.Center);
        return (img, outl, lbl);
    }

    private static TextMeshProUGUI CreateTMP(Transform parent, string name, string text, float size, Color color, Vector2 pos, Vector2 dims, TextAlignmentOptions align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        GameFontManager.Apply(tmp);
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        var rt = tmp.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = dims;
        return tmp;
    }

    public void RefreshLocalizedTexts()
    {
        bool vi = GameLocalization.IsVietnamese;

        if (playTxt != null) playTxt.text = vi ? "CHƠI NGAY" : "PLAY";
        if (settingTxt != null) settingTxt.text = vi ? "CÀI ĐẶT" : "SETTING";
        if (aboutTxt != null) aboutTxt.text = vi ? "GIỚI THIỆU" : "ABOUT";
        if (quitTxt != null) quitTxt.text = vi ? "THOÁT" : "QUIT";
        if (aboutHeaderTxt != null) aboutHeaderTxt.text = vi ? "GIỚI THIỆU" : "ABOUT";
        if (settingHeaderTxt != null) settingHeaderTxt.text = vi ? "CÀI ĐẶT" : "SETTING";
        if (langLabelTxt != null)
        {
            langLabelTxt.text = vi ? "NGÔN NGỮ:" : "LANGUAGE:";
            langLabelTxt.fontSize = vi ? 30f : 20f;
        }
        if (musicLabelTxt != null)
        {
            musicLabelTxt.text = vi ? "ÂM NHẠC" : "MUSIC";
            musicLabelTxt.fontSize = vi ? 29f : 20f;
        }
        if (sfxLabelTxt != null)
        {
            sfxLabelTxt.text = vi ? "HIỆU ỨNG" : "SFX";
            sfxLabelTxt.fontSize = vi ? 29f : 20f;
        }
        if (enBtnTxt != null) enBtnTxt.fontSize = vi ? 26f : 18f;
        if (viBtnTxt != null) viBtnTxt.fontSize = vi ? 26f : 18f;
        if (controlsHeaderTxt != null)
        {
            controlsHeaderTxt.text = vi ? "HƯỚNG DẪN CHƠI - ĐIỀU KHIỂN" : "HOW TO PLAY - CONTROLS";
            controlsHeaderTxt.fontSize = vi ? 31f : 23f;
        }
        if (aboutBodyTxt != null)
        {
            aboutBodyTxt.fontSizeMin = vi ? 22f : 14f;
            aboutBodyTxt.fontSizeMax = vi ? 28f : 19f;
            aboutBodyTxt.lineSpacing = vi ? 5f : 7f;
        }

        if (aboutBodyTxt != null)
        {
            aboutBodyTxt.text = vi
                ? "<color=#FFD940><b>KNIGHT OF DUNGEON</b></color>\n" +
                  "Game hành động 2D Roguelite theo phong cách Dark Fantasy.\n\n" +
                  "<color=#FF884D><b>CỐT TRUYỆN:</b></color>\n" +
                  "Hóa thân thành Hiệp Sĩ Lửa (Fire Knight) cầm đại kiếm rực cháy, vượt qua các vùng đất bị nguyền rủa để hạ gục các Boss cổ đại.\n\n" +
                  "<color=#66E0FF><b>CÁC MÀN CHƠI & TÍNH NĂNG:</b></color>\n" +
                  "- Map 1 - Frostland: Núi tuyết, Quái Tinh Anh & Boss Frost Guardian.\n" +
                  "- Map 2 - Gloomwood: Rừng âm u, Quái vật Fantasy, Flying Eye & Boss Minotaur.\n" +
                  "- Hệ thống Roguelite: Cuộn Sức Mạnh, Rương Bị Nguyền (Kỹ năng bị động), Di Vật & Cửa Hàng Thợ Rèn.\n\n" +
                  "<color=#A8B8D8>Phát triển trên Unity 6 (2D Pixel Art).</color>"
                : "<color=#FFD940><b>KNIGHT OF DUNGEON</b></color>\n" +
                  "A 2D Dark-Fantasy Action Roguelite Platformer.\n\n" +
                  "<color=#FF884D><b>STORY:</b></color>\n" +
                  "Step into the crimson armor of the Fire Knight, wielding a blazing greatsword to purge cursed realms and defeat ancient Bosses.\n\n" +
                  "<color=#66E0FF><b>REALMS & FEATURES:</b></color>\n" +
                  "- Map 1 - Frostland: Frozen peaks, Frost Elites & the Frost Guardian Boss.\n" +
                  "- Map 2 - Gloomwood: Dark forest, Skeletons, Goblins, Flying Eyes & Minotaur Warlord.\n" +
                  "- Roguelite Systems: Power Scrolls, Cursed Chest Passive Skills, Mutation Relics & Blacksmith Shop.\n\n" +
                  "<color=#A8B8D8>Built with Unity 6 (2D Pixel Art).</color>";
        }

        if (controlsLeftTxt != null)
        {
            controlsLeftTxt.fontSize = vi ? 25f : 17.5f;
            controlsLeftTxt.lineSpacing = vi ? 4f : 6f;
            controlsLeftTxt.text = vi
                ? "<color=#FFD940><b>[A / D]</b></color>  Di chuyển Trái / Phải\n" +
                  "<color=#FFD940><b>[W]</b></color>  Nhảy\n" +
                  "<color=#FFD940><b>[Shift]</b></color>  Lướt / Né đòn (Dash)\n" +
                  "<color=#FFD940><b>[U]</b></color>  Phòng thủ / Đỡ đòn\n" +
                  "<color=#FFD940><b>[R]</b></color>  Uống Bình Máu"
                : "<color=#FFD940><b>[A / D]</b></color>  Move Left / Right\n" +
                  "<color=#FFD940><b>[W]</b></color>  Jump\n" +
                  "<color=#FFD940><b>[Shift]</b></color>  Dash / Dodge Roll\n" +
                  "<color=#FFD940><b>[U]</b></color>  Defend / Block\n" +
                  "<color=#FFD940><b>[R]</b></color>  Drink Health Flask";
        }

        if (controlsRightTxt != null)
        {
            controlsRightTxt.fontSize = vi ? 25f : 17.5f;
            controlsRightTxt.lineSpacing = vi ? 4f : 6f;
            controlsRightTxt.text = vi
                ? "<color=#FF7043><b>[J]</b></color>  Đánh thường / Liên hoàn\n" +
                  "<color=#FF7043><b>[K]</b></color>  Đòn chém nặng 3 nhát\n" +
                  "<color=#FF7043><b>[L]</b></color>  Chiêu đặc biệt (Cháy 5s)\n" +
                  "<color=#66E0FF><b>[F]</b></color>  Tương tác (Rương / Shop)\n" +
                  "<color=#66E0FF><b>[ESC]</b></color>  Tạm dừng / Đóng bảng"
                : "<color=#FF7043><b>[J]</b></color>  Normal Attack / Combo\n" +
                  "<color=#FF7043><b>[K]</b></color>  Heavy 3-Hit Attack\n" +
                  "<color=#FF7043><b>[L]</b></color>  Special Fire (5s Burn)\n" +
                  "<color=#66E0FF><b>[F]</b></color>  Interact (Chest / Shop)\n" +
                  "<color=#66E0FF><b>[ESC]</b></color>  Pause / Close Menu";
        }

        // Highlight active language button with Horror Red (active) vs Horror Dark (inactive)
        if (enBtnBg != null && enBtnOutline != null)
        {
            HorrorUITheme.ApplyButton(enBtnBg, primaryRed: !vi);
            enBtnOutline.effectColor = !vi ? new Color(1f, 0.85f, 0.25f, 1f) : new Color(0.35f, 0.35f, 0.45f, 0.8f);
        }
        if (viBtnBg != null && viBtnOutline != null)
        {
            HorrorUITheme.ApplyButton(viBtnBg, primaryRed: vi);
            viBtnOutline.effectColor = vi ? new Color(1f, 0.85f, 0.25f, 1f) : new Color(0.35f, 0.35f, 0.45f, 0.8f);
        }
    }

    private void SetupMenuAmbience()
    {
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        // Locate MainMenu background image for gentle breathing sway
        foreach (var img in canvas.GetComponentsInChildren<Image>(true))
        {
            string n = img.gameObject.name.ToLowerInvariant();
            if (n.Contains("background") || n.Contains("bg") || n == "panel" || n == "image")
            {
                var rt = img.rectTransform;
                if (rt != null && rt.rect.width > 900f)
                {
                    bgRt = rt;
                    bgBaseScale = rt.localScale;
                    break;
                }
            }
        }

        // Remove old particle layer if re-initializing
        var existingLayer = canvas.transform.Find("MenuAmbientParticles");
        if (existingLayer != null) Destroy(existingLayer.gameObject);
        menuParticles.Clear();

        var layer = new GameObject("MenuAmbientParticles");
        layer.transform.SetParent(canvas.transform, false);
        var lrt = layer.AddComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = Vector2.zero;
        // Put particles behind buttons/panels but above the background image
        layer.transform.SetSiblingIndex(bgRt != null ? bgRt.GetSiblingIndex() + 1 : 1);

        // 30 pixel particles: 16 warm fire embers rising on left (Fire Knight's sword) + 14 cold snow motes drifting on right (Citadel)
        for (int i = 0; i < 30; i++)
        {
            bool isEmber = i < 16;
            var pGo = new GameObject(isEmber ? "Ember_" + i : "Snow_" + i);
            pGo.transform.SetParent(layer.transform, false);
            var img = pGo.AddComponent<Image>();
            img.raycastTarget = false;
            Color c = isEmber
                ? Color.Lerp(new Color(1f, 0.42f, 0.12f), new Color(1f, 0.86f, 0.30f), Random.value)
                : new Color(0.84f, 0.94f, 1f);
            float baseA = Random.Range(0.45f, 0.88f);
            img.color = new Color(c.r, c.g, c.b, baseA);

            var prt = img.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            float sz = isEmber ? Random.Range(4f, 8f) : Random.Range(3f, 6f);
            prt.sizeDelta = new Vector2(sz, sz);
            prt.anchoredPosition = isEmber
                ? new Vector2(Random.Range(-640f, 80f), Random.Range(-360f, 360f))
                : new Vector2(Random.Range(-100f, 660f), Random.Range(-360f, 360f));

            Vector2 vel = isEmber
                ? new Vector2(Random.Range(8f, 28f), Random.Range(24f, 58f))
                : new Vector2(Random.Range(-38f, -14f), Random.Range(-32f, -14f));

            menuParticles.Add(new MenuParticle
            {
                Rt = prt,
                Img = img,
                Vel = vel,
                Phase = Random.Range(0f, Mathf.PI * 2f),
                BaseAlpha = baseA
            });
        }
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;

        // Gentle breathing float on KNIGHT OF DUNGEON title
        if (titleRt != null)
        {
            float bob = Mathf.Sin(t * 1.8f) * 5f;
            titleRt.anchoredPosition = new Vector2(titleBasePos.x, titleBasePos.y + bob);
        }

        // Note: Background animation is now driven by the seamless looping pixel-art video (MainMenuBGInitializer)

        // Drift pixel embers & snow motes
        for (int i = 0; i < menuParticles.Count; i++)
        {
            var p = menuParticles[i];
            if (p.Rt == null) continue;
            Vector2 pos = p.Rt.anchoredPosition;
            pos.x += (p.Vel.x + Mathf.Sin(t * 1.4f + p.Phase) * 10f) * dt;
            pos.y += p.Vel.y * dt;

            if (pos.x > 680f) pos.x = -660f;
            if (pos.x < -680f) pos.x = 660f;
            if (pos.y > 390f) pos.y = -380f;
            if (pos.y < -390f) pos.y = 380f;
            p.Rt.anchoredPosition = pos;

            if (p.Img != null)
            {
                Color c = p.Img.color;
                c.a = p.BaseAlpha * (0.65f + 0.35f * Mathf.Sin(t * 3.0f + p.Phase));
                p.Img.color = c;
            }
        }
    }

    private static GameObject FindByName(string exactName)
    {
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == exactName)
                return all[i].gameObject;
        }
        return null;
    }

    private static void RemoveByName(string exactName, bool allowDestroyImmediate)
    {
        var go = FindByName(exactName);
        if (go == null) return;
        if (allowDestroyImmediate) Object.DestroyImmediate(go);
        else Object.Destroy(go);
    }

    private static TextMeshProUGUI FindChildTMP(string parentName)
    {
        var go = FindByName(parentName);
        return go != null ? go.GetComponentInChildren<TextMeshProUGUI>(true) : null;
    }
}
