using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum MutationType
{
    FrostDash,       // Dash xuyên qua quái đóng băng (Frost) ngay phía sau lưng
    ChainLightning,  // Đòn Crit phóng tia sét lan sang 2 quái gần nhất
    VampiricCrit,    // Hạ gục quái bằng đòn Crit hồi +1 HP thật
    ComboFrenzy,     // Mỗi đòn đánh trúng tích tầng tăng tốc đánh (+8%) & sát thương (+10%), tối đa 5 tầng
    Berserker        // Khi máu <= 45%: +45% sát thương & mọi đòn đánh đều thành CRIT!
}

/// <summary>
/// Hệ thống Bùa Đột Biến (Mutations / Relics) kiểu Dead Cells (tối đa 3 ô hoạt động trong 1 Run)
/// với giao diện thẻ 3 dải gọn gàng (có RectMask2D chống tràn chữ) và không bao giờ gây kẹt slow-mo!
/// </summary>
public class MutationSystem : MonoBehaviour
{
    private static MutationSystem instance;

    public const int MaxSlots = 3;

    public static readonly List<MutationType> ActiveMutations = new List<MutationType>();
    public static bool HasElementalCoating { get; private set; }

    public static int FrenzyStacks { get; private set; }
    private static float frenzyExpireTime;
    private const float FrenzyDuration = 3.5f;
    private const int MaxFrenzyStacks = 5;

    public static event Action OnMutationsChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void InitStaticOnPlay()
    {
        instance = null;
        ActiveMutations.Clear();
        HasElementalCoating = false;
        FrenzyStacks = 0;
        frenzyExpireTime = 0f;
        OnMutationsChanged = null;
    }

    public static bool Has(MutationType type) => ActiveMutations.Contains(type);
    public static bool IsPickerOpen => instance != null && instance.pickerRoot != null && instance.pickerRoot.activeSelf;

    public static float GetDamageMultiplier(Player p)
    {
        float mult = 1f;
        if (Has(MutationType.ComboFrenzy) && Time.time <= frenzyExpireTime)
        {
            mult += FrenzyStacks * 0.10f;
        }
        if (Has(MutationType.Berserker) && p != null && p.MaxHealth > 0f && (p.CurrentHp / p.MaxHealth) <= 0.45f)
        {
            mult += 0.45f;
        }
        return mult;
    }

    public static float GetAttackCooldownMultiplier()
    {
        if (Has(MutationType.ComboFrenzy) && Time.time <= frenzyExpireTime)
        {
            return Mathf.Max(0.55f, 1f - FrenzyStacks * 0.08f);
        }
        return 1f;
    }

    public static bool IsBerserkerCritActive(Player p)
    {
        return Has(MutationType.Berserker) && p != null && p.MaxHealth > 0f && (p.CurrentHp / p.MaxHealth) <= 0.45f;
    }

    public static void ResetRun()
    {
        ActiveMutations.Clear();
        HasElementalCoating = false;
        FrenzyStacks = 0;
        frenzyExpireTime = 0f;
        OnMutationsChanged?.Invoke();
    }

    public static void EnableElementalCoating()
    {
        HasElementalCoating = true;
        OnMutationsChanged?.Invoke();
    }

    public static void AddMutation(MutationType type)
    {
        if (ActiveMutations.Contains(type)) return;
        if (ActiveMutations.Count >= MaxSlots) ActiveMutations.RemoveAt(0);
        ActiveMutations.Add(type);
        OnMutationsChanged?.Invoke();
    }

    public static void OnPlayerHitTarget(Player player, GameObject target, float damageDealt, bool isCrit)
    {
        if (player == null || target == null) return;

        if (Has(MutationType.ComboFrenzy))
        {
            if (Time.time > frenzyExpireTime) FrenzyStacks = 0;
            FrenzyStacks = Mathf.Min(MaxFrenzyStacks, FrenzyStacks + 1);
            frenzyExpireTime = Time.time + FrenzyDuration;
            OnMutationsChanged?.Invoke();
        }

        if (HasElementalCoating && UnityEngine.Random.value < 0.45f)
        {
            var st = StatusEffectController.GetOrAdd(target);
            if (st != null)
            {
                bool burn = UnityEngine.Random.value < 0.5f;
                st.Apply(burn ? StatusType.Burn : StatusType.Poison, 3.5f, 0.7f);
            }
        }

        if (isCrit && Has(MutationType.ChainLightning))
        {
            TriggerChainLightning(player, target, damageDealt * 0.6f);
        }
    }

    public static void OnDashThroughEnemy(GameObject enemyRoot)
    {
        if (enemyRoot == null || !Has(MutationType.FrostDash)) return;
        var st = StatusEffectController.GetOrAdd(enemyRoot);
        if (st != null && !st.IsFrosted)
        {
            st.Apply(StatusType.Frost, 3.2f);
            CombatVFX.SpawnShockwave(enemyRoot.transform.position, new Color(0.45f, 0.92f, 1f, 0.9f), 0.25f, 1.8f, 0.24f);
        }
    }

    public static void OnEnemyKilled(bool wasCritOrAfflicted, Vector3 enemyPos)
    {
        if (!Has(MutationType.VampiricCrit) || !wasCritOrAfflicted) return;
        var player = FindAnyObjectByType<Player>();
        if (player != null && player.CurrentHp > 0f && player.CurrentHp < player.MaxHealth)
        {
            player.Heal(1f);
            DamagePopup.SpawnText(player.transform.position + Vector3.up * 0.9f, "VAMPIRIC +1 HP", new Color(0.95f, 0.2f, 0.45f), 5.8f);
            CombatVFX.SpawnBurst(enemyPos, new Color(0.95f, 0.15f, 0.35f, 0.95f), 8, 2f, 5f, 0.18f, 0.35f, 2f);
        }
    }

    private static void TriggerChainLightning(Player player, GameObject originEnemy, float zapDamage)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(originEnemy.transform.position, 6.5f);
        var done = new HashSet<GameObject> { player.gameObject, originEnemy };
        int jumped = 0;

        foreach (var h in hits)
        {
            if (jumped >= 2) break;
            if (h == null) continue;
            GameObject root = h.attachedRigidbody != null ? h.attachedRigidbody.gameObject : h.gameObject;
            if (!done.Add(root)) continue;

            bool isEnemy = false;
            var e1 = root.GetComponent<PatrolEnemy1>();
            if (e1 != null && !e1.IsDead)
            {
                isEnemy = true;
                e1.takeDamageE(zapDamage, false, originEnemy.transform.position, bypassShield: true);
            }
            else
            {
                var boss = root.GetComponent<PatrolBoss>();
                if (boss != null && boss.IsAlive)
                {
                    isEnemy = true;
                    boss.takeDamageE(zapDamage, false);
                }
                else
                {
                    var d = root.GetComponent<IDamageable>();
                    if (d != null && root.GetComponent<Player>() == null)
                    {
                        isEnemy = true;
                        d.TakeDamage(zapDamage, root.transform.position);
                        DamagePopup.Spawn(root.transform.position, zapDamage, new Color(0.55f, 0.92f, 1f), false);
                    }
                }
            }

            if (isEnemy)
            {
                jumped++;
                CombatVFX.SpawnLightningBolt(originEnemy.transform.position + Vector3.up * 0.3f, root.transform.position + Vector3.up * 0.3f, new Color(0.45f, 0.92f, 1f, 1f), 0.24f);
                CombatVFX.SpawnBurst(root.transform.position, new Color(0.55f, 0.95f, 1f, 1f), 6, 2f, 5f, 0.15f, 0.25f, 3f);
                player.NotifyDamageDealt(zapDamage);
            }
        }
    }

    public static string GetShortName(MutationType t)
    {
        bool vi = GameLocalization.IsVietnamese;
        return t switch
        {
            MutationType.FrostDash => vi ? "LƯỚT BĂNG" : "FROST DASH",
            MutationType.ChainLightning => vi ? "SÉT LAN" : "LIGHTNING",
            MutationType.VampiricCrit => vi ? "HÚT MÁU" : "VAMPIRIC",
            MutationType.ComboFrenzy => vi ? "CUỒNG CÔNG" : "FRENZY",
            MutationType.Berserker => vi ? "CUỒNG NỘ" : "BERSERKER",
            _ => t.ToString()
        };
    }

    public static string GetStatLine(MutationType t)
    {
        bool vi = GameLocalization.IsVietnamese;
        return t switch
        {
            MutationType.FrostDash => vi ? "Đóng Băng Khi Lướt\nBăng 3.2s + Chậm 45%" : "Frost on Dash\nFrost 3.2s + 45% Slow",
            MutationType.ChainLightning => vi ? "Sét Lan Khi Chí Mạng\n60% Sát Thương 2 Quái" : "Chain Lightning on Crit\n60% DMG to 2 Targets",
            MutationType.VampiricCrit => vi ? "Kết Liễu Hút Máu\n+1 HP Mỗi Mạng Crit" : "Lifesteal Finisher\n+1 HP per Crit / Status Kill",
            MutationType.ComboFrenzy => vi ? "Tích Tầng (Tối Đa 5)\n+50% DMG & +40% Tốc Đánh" : "Combo Stacks (Max 5)\n+50% DMG & +40% Atk Speed",
            MutationType.Berserker => vi ? "Cuồng Nộ Máu <= 45%\n+45% DMG & 100% CRIT" : "Low HP Fury (<=45%)\n+45% DMG & 100% CRIT",
            _ => ""
        };
    }

    public static string GetDescription(MutationType t)
    {
        bool vi = GameLocalization.IsVietnamese;
        return t switch
        {
            MutationType.FrostDash => vi
                ? "- Lướt xuyên qua quái sẽ đóng băng chúng phía sau lưng.\n- Kết hợp cực mạnh với Đánh Lén & Sát Thương Cộng Hưởng (+40%)."
                : "- Dashing through enemies freezes them behind you.\n- Pairs strongly with Backstab Crit & Synergy (+40%).",
            MutationType.ChainLightning => vi
                ? "- Mỗi đòn Chí Mạng phóng tia sét lan sang 2 quái gần nhất.\n- Quét đám đông cực nhanh với chuỗi chém liên hoàn."
                : "- Every Critical Hit chains lightning to 2 nearby enemies.\n- Clears crowds rapidly with 3-hit combos.",
            MutationType.VampiricCrit => vi
                ? "- Hạ gục quái bằng Chí Mạng hoặc hiệu ứng Cháy/Băng hồi ngay +1 HP."
                : "- Killing enemies with Crits or Burn/Bleed/Frost restores +1 HP.",
            MutationType.ComboFrenzy => vi
                ? "- Mỗi đòn trúng tích 1 tầng Cuồng Công trong 3.5 giây.\n- Đánh liên tục để chém với tốc độ cực nhanh."
                : "- Each hit builds 1 Frenzy stack for 3.5 seconds.\n- Keep attacking continuously to slash at blazing speed.",
            MutationType.Berserker => vi
                ? "- Khi máu dưới 45%, mọi đòn đánh đều thành Chí Mạng với +45% sát thương."
                : "- Below 45% HP, all attacks become guaranteed Crits with +45% damage.",
            _ => ""
        };
    }

    public static Color GetColor(MutationType t) => t switch
    {
        MutationType.FrostDash => new Color(0.35f, 0.88f, 1f),
        MutationType.ChainLightning => new Color(1f, 0.88f, 0.25f),
        MutationType.VampiricCrit => new Color(0.95f, 0.22f, 0.42f),
        MutationType.ComboFrenzy => new Color(1f, 0.52f, 0.16f),
        MutationType.Berserker => new Color(0.92f, 0.14f, 0.2f),
        _ => Color.white
    };

    // ==================== MUTATION PICKER UI ====================

    private GameObject pickerRoot;
    private TextMeshProUGUI pickerTitleTxt;
    private TextMeshProUGUI pickerSubTxt;
    private readonly List<MutationType> currentChoices = new List<MutationType>();
    private readonly List<GameObject> cardObjects = new List<GameObject>();

    public static MutationSystem Get()
    {
        if (instance == null)
        {
            var go = new GameObject("MutationSystem");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MutationSystem>();
            instance.BuildPickerUI();
        }
        return instance;
    }

    public static void ShowMutationPicker(string title = "MUTATION RELIC UNLOCKED!")
    {
        Get().OpenPicker(title);
    }

    private void BuildPickerUI()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 510;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        pickerRoot = new GameObject("MutationPickerRoot");
        pickerRoot.transform.SetParent(transform, false);
        var bg = pickerRoot.AddComponent<Image>();
        bg.color = new Color(0.04f, 0.03f, 0.09f, 0.88f);
        StretchFill(bg.rectTransform);

        pickerTitleTxt = CreateFittedText(pickerRoot.transform, "MUTATION RELIC UNLOCKED!", 28, 42, new Color(0.84f, 0.54f, 1f), TextAlignmentOptions.Center);
        SetCenterBox(pickerTitleTxt.rectTransform, new Vector2(0, 242), new Vector2(980, 54));

        pickerSubTxt = CreateFittedText(pickerRoot.transform, "Choose 1 Mutation Relic - Click or Press [1] [2] [3] ([ESC] Skip)", 16, 22, new Color(0.8f, 0.84f, 0.94f), TextAlignmentOptions.Center);
        SetCenterBox(pickerSubTxt.rectTransform, new Vector2(0, 198), new Vector2(980, 32));

        pickerRoot.SetActive(false);
    }

    private void OpenPicker(string title)
    {
        if (pickerRoot.activeSelf) return;

        var pool = new List<MutationType>();
        foreach (MutationType m in Enum.GetValues(typeof(MutationType)))
        {
            if (!ActiveMutations.Contains(m)) pool.Add(m);
        }
        if (pool.Count == 0)
        {
            ScrollUpgradeUI.ShowScrollChoice("ALL MUTATIONS OWNED - BONUS SCROLL!");
            return;
        }

        for (int i = 0; i < pool.Count; i++)
        {
            int j = UnityEngine.Random.Range(i, pool.Count);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }

        currentChoices.Clear();
        int count = Mathf.Min(3, pool.Count);
        for (int i = 0; i < count; i++) currentChoices.Add(pool[i]);

        foreach (var c in cardObjects) if (c != null) Destroy(c);
        cardObjects.Clear();

        float spacing = 312f;
        float startX = -(count - 1) * spacing * 0.5f;
        for (int i = 0; i < count; i++)
        {
            int idx = i;
            var mut = currentChoices[i];
            var card = CreateMutationCard(pickerRoot.transform, new Vector2(startX + i * spacing, -24), idx + 1, mut, () => SelectChoice(idx));
            cardObjects.Add(card);
        }

        HitStop.Cancel();
        Time.timeScale = 0f;
        bool vi = GameLocalization.IsVietnamese;
        if (pickerTitleTxt != null)
            pickerTitleTxt.text = vi ? "KHO BÁU DI VẬT!" : title;
        if (pickerSubTxt != null)
            pickerSubTxt.text = vi
                ? "Chọn 1 Di Vật - Click hoặc Bấm [1] [2] [3] ([ESC] Bỏ Qua)"
                : "Choose 1 Mutation Relic - Click or Press [1] [2] [3] ([ESC] Skip)";
        pickerRoot.SetActive(true);
    }

    private GameObject CreateMutationCard(Transform parent, Vector2 pos, int keyNum, MutationType mut, Action onClick)
    {
        Color accent = GetColor(mut);
        const float cardW = 290f;
        const float cardH = 346f; // 58 Header + 72 Stat + 162 Body + 2 Divider + 52 Footer = 346px

        var card = new GameObject("MutCard_" + mut);
        card.transform.SetParent(parent, false);
        var cardImg = card.AddComponent<Image>();
        HorrorUITheme.ApplyPanel(cardImg, wide: false, tint: Color.Lerp(Color.white, accent, 0.14f));
        SetCenterBox(cardImg.rectTransform, pos, new Vector2(cardW, cardH));

        var outline = card.AddComponent<Outline>();
        outline.effectColor = accent;
        outline.effectDistance = new Vector2(2f, -2f);
        card.AddComponent<RectMask2D>();

        var btn = card.AddComponent<Button>();
        btn.onClick.AddListener(() => onClick());

        // Dải 1: Header (0..58)
        var header = CreateBand(card.transform, "Header", 0f, 58f, new Color(0.08f, 0.1f, 0.18f, 1f));
        var badge = new GameObject("Badge");
        badge.transform.SetParent(header.transform, false);
        var bImg = badge.AddComponent<Image>();
        bImg.color = new Color(accent.r * 0.35f, accent.g * 0.35f, accent.b * 0.35f, 1f);
        var br = bImg.rectTransform;
        br.anchorMin = new Vector2(0, 0.5f);
        br.anchorMax = new Vector2(0, 0.5f);
        br.pivot = new Vector2(0, 0.5f);
        br.anchoredPosition = new Vector2(12, 0);
        br.sizeDelta = new Vector2(36, 36);
        var bOut = badge.AddComponent<Outline>();
        bOut.effectColor = accent;
        bOut.effectDistance = new Vector2(1.5f, -1.5f);

        var kTxt = CreateFittedText(badge.transform, keyNum.ToString(), 18, 24, Color.white, TextAlignmentOptions.Center);
        StretchFill(kTxt.rectTransform, 2, 2, 2, 2);

        var tTxt = CreateFittedText(header.transform, GetShortName(mut), 18, 26, Color.Lerp(accent, Color.white, 0.35f), TextAlignmentOptions.Left);
        tTxt.textWrappingMode = TextWrappingModes.NoWrap;
        StretchFill(tTxt.rectTransform, 58, 10, 6, 6);

        // Dải 2: Stat Strip (58..130)
        var statBand = CreateBand(card.transform, "StatBand", 58f, 72f, new Color(accent.r * 0.32f, accent.g * 0.28f, accent.b * 0.38f, 0.95f));
        var sTxt = CreateFittedText(statBand.transform, GetStatLine(mut), 14f, 19.5f, Color.white, TextAlignmentOptions.Left);
        StretchFill(sTxt.rectTransform, 14, 14, 6, 6);

        // Dải 3: Mô tả (130..292)
        var body = CreateBand(card.transform, "Body", 130f, 162f, new Color(0.04f, 0.06f, 0.11f, 1f));
        var dTxt = CreateFittedText(body.transform, GetDescription(mut), 14f, 19f, new Color(0.90f, 0.93f, 0.98f), TextAlignmentOptions.TopLeft);
        StretchFill(dTxt.rectTransform, 14, 14, 10, 8);

        CreateBand(card.transform, "Divider", 292f, 2f, new Color(accent.r, accent.g, accent.b, 0.55f));

        // Dải 4: Footer (294..346)
        var footer = CreateBand(card.transform, "Footer", 294f, 52f, new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.28f, 1f));
        HorrorUITheme.ApplyButton(footer.GetComponent<Image>(), primaryRed: true, tint: Color.Lerp(Color.white, accent, 0.25f));
        bool vi = GameLocalization.IsVietnamese;
        string slotNote = ActiveMutations.Count >= MaxSlots
            ? (vi ? "(THAY THẾ)" : "(REPLACE)")
            : (vi ? $"Ô {ActiveMutations.Count + 1}/{MaxSlots}" : $"SLOT {ActiveMutations.Count + 1}/{MaxSlots}");
        string footLabel = vi ? $"TRANG BỊ [{keyNum}] - {slotNote}" : $"EQUIP [{keyNum}] - {slotNote}";
        var fTxt = CreateFittedText(footer.transform, footLabel, 13f, 18f, Color.Lerp(accent, Color.white, 0.45f), TextAlignmentOptions.Center);
        fTxt.textWrappingMode = TextWrappingModes.NoWrap;
        StretchFill(fTxt.rectTransform, 10, 10, 6, 6);

        return card;
    }

    private static GameObject CreateBand(Transform parent, string name, float topOffset, float height, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        var r = img.rectTransform;
        r.anchorMin = new Vector2(0, 1);
        r.anchorMax = new Vector2(1, 1);
        r.pivot = new Vector2(0.5f, 1);
        r.anchoredPosition = new Vector2(0, -topOffset);
        r.sizeDelta = new Vector2(0, height);
        return go;
    }

    private static TextMeshProUGUI CreateFittedText(Transform parent, string content, float minSize, float maxSize, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject("Txt");
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        GameFontManager.Apply(tmp);
        tmp.text = content;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = minSize;
        tmp.fontSizeMax = maxSize;
        tmp.lineSpacing = 4f;
        return tmp;
    }

    private static void StretchFill(RectTransform r, float left = 0, float right = 0, float top = 0, float bottom = 0)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(left, bottom);
        r.offsetMax = new Vector2(-right, -top);
    }

    private static void SetCenterBox(RectTransform r, Vector2 pos, Vector2 size)
    {
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    private void Update()
    {
        if (FrenzyStacks > 0 && Time.time > frenzyExpireTime)
        {
            FrenzyStacks = 0;
            OnMutationsChanged?.Invoke();
        }

        if (pickerRoot == null || !pickerRoot.activeSelf) return;

        if (Input.GetKeyDown(KeyCode.Alpha1) && currentChoices.Count >= 1) SelectChoice(0);
        else if (Input.GetKeyDown(KeyCode.Alpha2) && currentChoices.Count >= 2) SelectChoice(1);
        else if (Input.GetKeyDown(KeyCode.Alpha3) && currentChoices.Count >= 3) SelectChoice(2);
        else if (Input.GetKeyDown(KeyCode.Escape)) ClosePicker();
    }

    private void SelectChoice(int idx)
    {
        if (idx < 0 || idx >= currentChoices.Count) return;
        var chosen = currentChoices[idx];
        AddMutation(chosen);
        ClosePicker();

        var p = FindAnyObjectByType<Player>();
        if (p != null)
        {
            Color col = GetColor(chosen);
            DamagePopup.SpawnText(p.transform.position + Vector3.up * 1.2f, $"MUTATION: {GetShortName(chosen)}!", col, 7.2f);
            CombatVFX.SpawnShockwave(p.transform.position, col, 0.35f, 3.0f, 0.38f);
        }
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Win();
    }

    private void ClosePicker()
    {
        pickerRoot.SetActive(false);
        HitStop.Cancel();
        Time.timeScale = 1f;
    }
}
