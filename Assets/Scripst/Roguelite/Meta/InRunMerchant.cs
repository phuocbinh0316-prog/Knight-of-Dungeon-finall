using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Thương Nhân Trong Màn (In-Run Merchant NPC) kiểu Dead Cells:
/// Đứng gần nhấn [F] để dùng Vàng (Gold nhặt từ Coin / Quái / Rương) mua vật phẩm chiến đấu ngay giữa màn!
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Collider2D))]
public class InRunMerchant : MonoBehaviour
{
    private bool playerNear;
    private GameObject promptObj;
    private SpriteRenderer npcSr;
    private int animFrame;
    private float animTimer;

    private static Sprite[] blacksmithFrames;
    private static MerchantShopUI shopUI;

    private const float BlacksmithAnimFps = 4.5f; // Chuyển động rèn búa chậm rãi, tự nhiên

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticShop()
    {
        shopUI = null;
        blacksmithFrames = null;
    }

    private static Sprite[] GetBlacksmithFrames()
    {
        if (blacksmithFrames != null && blacksmithFrames.Length > 0 && blacksmithFrames[0] != null)
            return blacksmithFrames;

        var list = new System.Collections.Generic.List<Sprite>(7);
        for (int i = 0; i < 7; i++)
        {
            string path = $"BlacksmithNPC/blacksmith_{i}";
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex == null)
            {
                var spDirect = Resources.Load<Sprite>(path);
                if (spDirect != null) tex = spDirect.texture;
            }
            if (tex == null) break;

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            // Feet & anvil base sit at 17px from bottom of 96x96 frame -> pivotY = 17/96
            // PPU = 18 -> 55px visual height ≈ 3.05 world units (matching Fire Knight height)
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 17f / 96f), 18f);
            sp.name = $"blacksmith_{i}";
            list.Add(sp);
        }

        blacksmithFrames = list.ToArray();
        return blacksmithFrames;
    }

    private void ApplyBlacksmithVisual()
    {
        var frames = GetBlacksmithFrames();
        if (frames == null || frames.Length == 0) return;

        npcSr = GetComponent<SpriteRenderer>();
        if (npcSr == null) npcSr = gameObject.AddComponent<SpriteRenderer>();
        npcSr.sprite = frames[0];
        npcSr.color = Color.white;
        CombatVFX.ApplyVfxLayer(npcSr, 22, useWorldLayer: true);
    }

    private void OnEnable()
    {
        ApplyBlacksmithVisual();
    }

    private void Start()
    {
        ApplyBlacksmithVisual();
        if (!Application.isPlaying) return;

        var col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;

        if (npcSr == null)
        {
            BuildProceduralMerchantSprite();
            npcSr = GetComponent<SpriteRenderer>();
        }

        promptObj = new GameObject("MerchantPrompt");
        promptObj.transform.SetParent(transform);
        promptObj.transform.localPosition = new Vector3(0f, 3.45f, 0f);

        bool vi = GameLocalization.IsVietnamese;

        // Khung nền đen than viền vàng gọn gàng vừa khít với chữ (cân bằng riêng cho VT323 & RasterForge)
        var bgObj = new GameObject("PromptBg");
        bgObj.transform.SetParent(promptObj.transform);
        bgObj.transform.localPosition = Vector3.zero;
        bgObj.transform.localScale = vi ? new Vector3(0.66f, 0.78f, 1f) : new Vector3(0.84f, 0.76f, 1f);
        var bgSr = bgObj.AddComponent<SpriteRenderer>();
        bgSr.sprite = GetPromptBadge();
        CombatVFX.ApplyVfxLayer(bgSr, 114);

        var tmp = promptObj.AddComponent<TextMeshPro>();
        GameFontManager.Apply(tmp);
        tmp.text = vi
            ? "<color=#FFD700><b>[F]</b></color> <color=#FFFFFF><b>CỬA HÀNG THỢ RÈN</b></color>\n<size=80%><color=#FFE57F><b>(Dùng Vàng Mua Nâng Cấp)</b></color></size>"
            : "<color=#FFD700><b>[F]</b></color> <color=#FFFFFF><b>MERCHANT SHOP</b></color>\n<size=80%><color=#FFE57F><b>(Spend Gold for Upgrades)</b></color></size>";
        tmp.fontSize = vi ? 4.9f : 3.3f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        CombatVFX.ApplyVfxLayer(tmp.renderer, 115);
        promptObj.SetActive(false);
    }

    private static Sprite cachedPromptBadge;

    private static Sprite GetPromptBadge()
    {
        if (cachedPromptBadge != null) return cachedPromptBadge;
        const int bw = 136, bh = 32; // Mở rộng bề ngang dài ra để tất cả các chữ nằm trọn bên trong khung
        var tex = new Texture2D(bw, bh, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color border = new Color(1f, 0.84f, 0.28f, 0.95f);   // Viền vàng kim tinh tế
        Color inner = new Color(0.04f, 0.06f, 0.12f, 0.92f);  // Đen than navy đậm đà, tương phản cực rõ
        for (int y = 0; y < bh; y++)
        {
            for (int x = 0; x < bw; x++)
            {
                bool isBorder = x == 0 || x == bw - 1 || y == 0 || y == bh - 1;
                tex.SetPixel(x, y, isBorder ? border : inner);
            }
        }
        tex.Apply();
        cachedPromptBadge = Sprite.Create(tex, new Rect(0, 0, bw, bh), new Vector2(0.5f, 0.5f), 16f);
        return cachedPromptBadge;
    }

    private void BuildProceduralMerchantSprite()
    {
        // Tạo NPC Thương nhân áo choàng xanh ngọc + đèn lồng vàng pixel art sắc nét
        const int w = 22, h = 28;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color clear = new Color(0, 0, 0, 0);
        Color dark = new Color(0.08f, 0.08f, 0.14f, 1f);
        Color cloak = new Color(0.14f, 0.42f, 0.48f, 1f);
        Color cloakHi = new Color(0.24f, 0.65f, 0.72f, 1f);
        Color gold = new Color(1f, 0.84f, 0.22f, 1f);
        Color eye = new Color(1f, 0.92f, 0.45f, 1f);

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, clear);

        // Thân áo choàng
        for (int y = 1; y <= 17; y++)
        {
            int pad = y > 12 ? 4 : 3;
            for (int x = pad; x < w - pad; x++)
            {
                bool edge = x == pad || x == w - pad - 1 || y == 1;
                tex.SetPixel(x, y, edge ? dark : (x < w / 2 ? cloakHi : cloak));
            }
        }
        // Mũ trùm đầu
        for (int y = 17; y <= 25; y++)
        {
            int pad = y > 22 ? 6 : 5;
            for (int x = pad; x < w - pad; x++)
            {
                bool edge = x == pad || x == w - pad - 1 || y == 25;
                bool face = y >= 18 && y <= 22 && x >= 7 && x <= 14;
                if (edge) tex.SetPixel(x, y, dark);
                else if (face) tex.SetPixel(x, y, dark);
                else tex.SetPixel(x, y, cloakHi);
            }
        }
        // Đôi mắt phát sáng vàng dưới mũ trùm
        tex.SetPixel(9, 20, eye);
        tex.SetPixel(12, 20, eye);
        // Túi vàng / Đèn lồng bên hông
        for (int y = 7; y <= 12; y++)
            for (int x = 16; x <= 20; x++)
                tex.SetPixel(x, y, (x == 16 || x == 20 || y == 7 || y == 12) ? dark : gold);

        tex.Apply();

        var sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 16f);
        CombatVFX.ApplyVfxLayer(sr, 22, useWorldLayer: true);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        // Animate all 7 Blacksmith forging frames smoothly at a relaxed pace (4.5 FPS)
        var frames = GetBlacksmithFrames();
        if (npcSr != null && frames != null && frames.Length > 0)
        {
            animTimer += Time.deltaTime;
            float frameDur = 1f / BlacksmithAnimFps;
            if (animTimer >= frameDur)
            {
                animTimer -= frameDur;
                animFrame = (animFrame + 1) % frames.Length;
                npcSr.sprite = frames[animFrame];
            }
        }

        var p = FindAnyObjectByType<Player>();
        if (p != null)
        {
            float dist = Vector2.Distance(transform.position, p.transform.position);
            bool isNear = dist <= 2.4f;
            if (isNear != playerNear)
            {
                playerNear = isNear;
                if (promptObj != null) promptObj.SetActive(isNear);
            }
        }

        if (UnityEngine.Random.value < 0.05f)
        {
            CombatVFX.SpawnBurst(transform.position + new Vector3(0.45f, 0.7f, 0f), new Color(1f, 0.85f, 0.25f, 0.7f), 1, 0.3f, 1.0f, 0.12f, 0.35f, -1.2f);
        }

        if (playerNear && Input.GetKeyDown(KeyCode.F) && !ScrollUpgradeUI.IsOpen && !MutationSystem.IsPickerOpen)
        {
            OpenShop();
        }
    }

    private void OpenShop()
    {
        if (shopUI == null)
        {
            var go = new GameObject("InRunMerchantShopUI");
            DontDestroyOnLoad(go);
            shopUI = go.AddComponent<MerchantShopUI>();
            shopUI.BuildUI();
        }
        shopUI.Open();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<Player>() != null)
        {
            playerNear = true;
            if (promptObj != null) promptObj.SetActive(true);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<Player>() != null)
        {
            playerNear = false;
            if (promptObj != null) promptObj.SetActive(false);
        }
    }
}

public class MerchantShopUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    public static int LastClosedFrame { get; private set; } = -10;

    private GameObject root;
    private TextMeshProUGUI titleHeaderTxt;
    private TextMeshProUGUI goldHeaderTxt;
    private TextMeshProUGUI feedbackTxt;
    private readonly TextMeshProUGUI[] rowTitles = new TextMeshProUGUI[5];
    private readonly TextMeshProUGUI[] rowDescs = new TextMeshProUGUI[5];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        IsOpen = false;
        LastClosedFrame = -10;
    }

    public void BuildUI()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 490;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        root = new GameObject("ShopPanel");
        root.transform.SetParent(transform, false);
        var bg = root.AddComponent<Image>();
        bg.color = new Color(0.04f, 0.05f, 0.11f, 0.88f);
        var br = bg.rectTransform;
        br.anchorMin = Vector2.zero;
        br.anchorMax = Vector2.one;
        br.offsetMin = Vector2.zero;
        br.offsetMax = Vector2.zero;

        var box = new GameObject("Window");
        box.transform.SetParent(root.transform, false);
        var bImg = box.AddComponent<Image>();
        HorrorUITheme.ApplyPanel(bImg, wide: true);
        bImg.rectTransform.sizeDelta = new Vector2(720, 500);
        var outl = box.AddComponent<Outline>();
        outl.effectColor = new Color(0.35f, 0.85f, 0.8f);
        outl.effectDistance = new Vector2(2.5f, -2.5f);

        titleHeaderTxt = MakeText(box.transform, "IN-RUN MERCHANT SHOP", 26, new Color(0.45f, 0.96f, 0.88f), new Vector2(0, 206), new Vector2(640, 42));
        goldHeaderTxt = MakeText(box.transform, "YOUR GOLD: 0 G", 19, new Color(1f, 0.86f, 0.25f), new Vector2(0, 162), new Vector2(640, 30));

        CreateShopRow(box.transform, 0, new Vector2(0, 100), 20, BuyFlask);
        CreateShopRow(box.transform, 1, new Vector2(0, 38), 25, BuyFullHeal);
        CreateShopRow(box.transform, 2, new Vector2(0, -24), 30, BuyCoating);
        CreateShopRow(box.transform, 3, new Vector2(0, -86), 35, BuyMutation);
        CreateShopRow(box.transform, 4, new Vector2(0, -148), 40, BuyScroll);

        feedbackTxt = MakeText(box.transform, "Press [1]-[5] or Click to Buy / [ESC] to Close", 14, new Color(0.8f, 0.84f, 0.94f), new Vector2(0, -210), new Vector2(640, 28));
        feedbackTxt.enableAutoSizing = true;
        feedbackTxt.fontSizeMin = 10f;
        feedbackTxt.fontSizeMax = 14f;
        feedbackTxt.textWrappingMode = TextWrappingModes.NoWrap;

        root.SetActive(false);
    }

    private void CreateShopRow(Transform parent, int index, Vector2 pos, int cost, Action onBuy)
    {
        var row = new GameObject("Row_" + index);
        row.transform.SetParent(parent, false);
        var img = row.AddComponent<Image>();
        HorrorUITheme.ApplyButton(img, primaryRed: false);
        img.rectTransform.sizeDelta = new Vector2(628, 52);
        img.rectTransform.anchoredPosition = pos;
        row.AddComponent<RectMask2D>();

        var outl = row.AddComponent<Outline>();
        outl.effectColor = new Color(0.32f, 0.36f, 0.56f);
        outl.effectDistance = new Vector2(1.5f, -1.5f);

        var btn = row.AddComponent<Button>();
        btn.onClick.AddListener(() => onBuy());

        // Clean internal padding (18px left, 18px right) with larger VT323-friendly font sizes
        rowTitles[index] = MakeText(row.transform, "", 20, Color.white, new Vector2(-46, 11), new Vector2(500, 24), TextAlignmentOptions.Left);
        rowTitles[index].enableAutoSizing = true;
        rowTitles[index].fontSizeMin = 15f;
        rowTitles[index].fontSizeMax = 21f;
        rowTitles[index].textWrappingMode = TextWrappingModes.NoWrap;

        rowDescs[index] = MakeText(row.transform, "", 16, new Color(0.76f, 0.82f, 0.92f), new Vector2(-46, -12), new Vector2(500, 22), TextAlignmentOptions.Left);
        rowDescs[index].enableAutoSizing = true;
        rowDescs[index].fontSizeMin = 12f;
        rowDescs[index].fontSizeMax = 16.5f;
        rowDescs[index].textWrappingMode = TextWrappingModes.NoWrap;

        var priceTxt = MakeText(row.transform, $"{cost} G", 23, new Color(1f, 0.86f, 0.25f), new Vector2(246, 0), new Vector2(100, 34), TextAlignmentOptions.Right);
        priceTxt.textWrappingMode = TextWrappingModes.NoWrap;
    }

    private TextMeshProUGUI MakeText(Transform parent, string txt, float size, Color color, Vector2 pos, Vector2 dims, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var go = new GameObject("Txt");
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        GameFontManager.Apply(tmp);
        tmp.text = txt;
        tmp.fontSize = size;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = align;
        tmp.rectTransform.sizeDelta = dims;
        tmp.rectTransform.anchoredPosition = pos;
        return tmp;
    }

    public void Open()
    {
        if (root.activeSelf) return;
        HitStop.Cancel();
        Time.timeScale = 0f;
        bool vi = GameLocalization.IsVietnamese;
        if (titleHeaderTxt != null)
        {
            string mapName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.ToUpperInvariant();
            titleHeaderTxt.text = vi ? $"CỬA HÀNG THỢ RÈN - {mapName}" : $"MERCHANT SHOP - {mapName}";
        }
        RefreshLocalizedRows(vi);
        RefreshGold();
        if (feedbackTxt != null)
            feedbackTxt.text = vi
                ? "Bấm [1]-[5] hoặc Click để Mua / [ESC] để Đóng"
                : "Press [1]-[5] or Click to Buy / [ESC] to Close";
        root.SetActive(true);
        IsOpen = true;
    }

    private void RefreshLocalizedRows(bool vi)
    {
        if (rowTitles[0] != null) rowTitles[0].text = vi ? "[1] NẠP BÌNH MÁU" : "[1] REFILL HEALTH FLASK";
        if (rowDescs[0] != null) rowDescs[0].text = vi ? "Hồi phục +1 lượt Bình Máu [R]" : "Restore +1 Health Flask [R] charge";

        if (rowTitles[1] != null) rowTitles[1].text = vi ? "[2] TIỆC HỒI ĐẦY MÁU" : "[2] FULL HEAL FEAST";
        if (rowDescs[1] != null) rowDescs[1].text = vi ? "Hồi ngay 100% lượng Máu" : "Immediately restore 100% HP";

        if (rowTitles[2] != null) rowTitles[2].text = vi ? "[3] PHỦ LỬA / ĐỘC LÊN KIẾM" : "[3] ELEMENTAL BLADE COATING";
        if (rowDescs[2] != null) rowDescs[2].text = vi ? "45% gây Cháy hoặc Độc mỗi đòn chém" : "Coat blade with Fire/Poison (45% Burn/Poison per hit)";

        if (rowTitles[3] != null) rowTitles[3].text = vi ? "[4] KHO BÁU DI VẬT" : "[4] MUTATION RELIC";
        if (rowDescs[3] != null) rowDescs[3].text = vi ? "Chọn 1 trong 3 Di Vật tăng sức mạnh" : "Choose 1 of 3 Mutation Relics";

        if (rowTitles[4] != null) rowTitles[4].text = vi ? "[5] CUỘN SỨC MẠNH" : "[5] POWER SCROLL";
        if (rowDescs[4] != null) rowDescs[4].text = vi ? "Chọn Cuồng Bạo / Chiến Thuật / Sinh Tồn" : "Choose Brutality / Tactics / Survival";
    }

    public void Close()
    {
        if (!root.activeSelf) return;
        root.SetActive(false);
        IsOpen = false;
        LastClosedFrame = Time.frameCount;
        HitStop.Cancel();
        Time.timeScale = 1f;
    }

    private void RefreshGold()
    {
        bool vi = GameLocalization.IsVietnamese;
        if (goldHeaderTxt != null)
            goldHeaderTxt.text = vi ? $"VÀNG CỦA BẠN: {RunManager.Get().Gold} G" : $"YOUR GOLD: {RunManager.Get().Gold} G";
    }

    private void Update()
    {
        if (root == null || !root.activeSelf) return;

        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        if (Input.GetKeyDown(KeyCode.Alpha1)) BuyFlask();
        else if (Input.GetKeyDown(KeyCode.Alpha2)) BuyFullHeal();
        else if (Input.GetKeyDown(KeyCode.Alpha3)) BuyCoating();
        else if (Input.GetKeyDown(KeyCode.Alpha4)) BuyMutation();
        else if (Input.GetKeyDown(KeyCode.Alpha5)) BuyScroll();
    }

    private bool TryPurchase(int cost, string successMsg)
    {
        bool vi = GameLocalization.IsVietnamese;
        if (!RunManager.Get().TrySpendGold(cost))
        {
            if (feedbackTxt != null)
                feedbackTxt.text = vi
                    ? "<color=#FF5566>Không đủ Vàng! Hãy nhặt xu hoặc hạ thêm quái.</color>"
                    : "<color=#FF5566>Not enough Gold! Collect coins or defeat more foes.</color>";
            return false;
        }
        RefreshGold();
        if (feedbackTxt != null) feedbackTxt.text = $"<color=#4CE880>{successMsg}</color>";
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_TakeCoin();
        return true;
    }

    private void BuyFlask()
    {
        bool vi = GameLocalization.IsVietnamese;
        var p = FindAnyObjectByType<Player>();
        var flask = p != null ? p.GetComponent<RallyAndFlask>() : null;
        if (flask == null) return;
        if (flask.FlaskCharges >= flask.MaxFlaskCharges)
        {
            if (feedbackTxt != null)
                feedbackTxt.text = vi ? "<color=#FFD940>Bình Máu đã đầy!</color>" : "<color=#FFD940>Health Flask is already full!</color>";
            return;
        }
        if (TryPurchase(20, vi ? "Đã nạp +1 Bình Máu [R]!" : "Restored +1 Health Flask [R]!"))
        {
            flask.AddFlaskCharge(1, false);
        }
    }

    private void BuyFullHeal()
    {
        bool vi = GameLocalization.IsVietnamese;
        var p = FindAnyObjectByType<Player>();
        if (p == null) return;
        if (TryPurchase(25, vi ? "Đã hồi đầy 100% Máu!" : "Restored 100% HP!"))
        {
            p.Heal(p.MaxHealth);
        }
    }

    private void BuyCoating()
    {
        bool vi = GameLocalization.IsVietnamese;
        if (MutationSystem.HasElementalCoating)
        {
            if (feedbackTxt != null)
                feedbackTxt.text = vi ? "<color=#FFD940>Kiếm đã được phủ Lửa/Độc rồi!</color>" : "<color=#FFD940>Blade is already coated with Fire/Poison!</color>";
            return;
        }
        if (TryPurchase(30, vi ? "Đã phủ Lửa/Độc lên thanh kiếm!" : "Coated weapon with Fire/Poison!"))
        {
            MutationSystem.EnableElementalCoating();
        }
    }

    private void BuyMutation()
    {
        bool vi = GameLocalization.IsVietnamese;
        if (TryPurchase(35, vi ? "Đang mở Kho Báu Di Vật..." : "Opening Mutation Relic..."))
        {
            Close();
            MutationSystem.ShowMutationPicker(vi ? "DI VẬT THỢ RÈN!" : "MERCHANT MUTATION RELIC!");
        }
    }

    private void BuyScroll()
    {
        bool vi = GameLocalization.IsVietnamese;
        if (TryPurchase(40, vi ? "Đang mở Cuộn Sức Mạnh..." : "Opening Power Scroll..."))
        {
            Close();
            ScrollUpgradeUI.ShowScrollChoice(vi ? "CUỘN SỨC MẠNH THỢ RÈN!" : "MERCHANT POWER SCROLL!");
        }
    }
}
