using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Vật phẩm Cuộn Sức Mạnh (Power Scroll) đặt trong màn chơi:
/// - Trước khi nhặt: hiển thị cuộn Common Scroll tĩnh nhấp nhô nhẹ.
/// - Khi đứng gần và nhấn [F]: kích hoạt chuỗi animation mở cuộn + phát sáng ma thuật trong 1.5s,
///   sau đó mới mở bảng chọn 1 trong 3 nhánh thuộc tính!
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class PowerScrollPickup : MonoBehaviour
{
    private const float ActivateDuration = 1.5f;
    private static Sprite[] cachedActivateFrames;

    private bool playerNear;
    private bool isActivating;
    private GameObject promptObj;
    private Vector3 basePos;
    private Transform playerTransform;
    private SpriteRenderer scrollSr;

    private void Start()
    {
        // Đặt sang layer Ignore Raycast (2) + isTrigger để mọi quái vật & Boss luôn đi xuyên qua không bị chặn
        gameObject.layer = 2;
        basePos = transform.position;
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        scrollSr = GetComponent<SpriteRenderer>();
        if (scrollSr == null)
        {
            var res = Resources.Load<Sprite>("Roguelite/power_scroll");
            if (res != null)
            {
                scrollSr = gameObject.AddComponent<SpriteRenderer>();
                scrollSr.sprite = res;
                CombatVFX.ApplyVfxLayer(scrollSr, 25, useWorldLayer: true);
            }
            else
            {
                BuildScrollSprite();
                scrollSr = GetComponent<SpriteRenderer>();
            }
        }

        if (cachedActivateFrames == null)
        {
            var list = new List<Sprite>(20);
            for (int i = 0; i < 20; i++)
            {
                var s = Resources.Load<Sprite>("Roguelite/ScrollCommon/scroll_activate_" + i);
                if (s != null) list.Add(s);
            }
            cachedActivateFrames = list.ToArray();
        }

        var p = FindAnyObjectByType<Player>();
        if (p != null) playerTransform = p.transform;

        promptObj = new GameObject("ScrollPrompt");
        promptObj.transform.SetParent(transform);
        promptObj.transform.localPosition = new Vector3(0f, 2.45f, 0f);

        bool vi = GameLocalization.IsVietnamese;

        var bgObj = new GameObject("PromptBg");
        bgObj.transform.SetParent(promptObj.transform);
        bgObj.transform.localPosition = Vector3.zero;
        bgObj.transform.localScale = vi ? new Vector3(0.56f, 0.76f, 1f) : new Vector3(0.68f, 0.74f, 1f);
        var bgSr = bgObj.AddComponent<SpriteRenderer>();
        bgSr.sprite = GetPromptBadge();
        CombatVFX.ApplyVfxLayer(bgSr, 111);

        var tmp = promptObj.AddComponent<TextMeshPro>();
        GameFontManager.Apply(tmp);
        tmp.text = vi
            ? "<color=#FBBF24><b>[F]</b></color> <color=#FFFFFF><b>CUỘN SỨC MẠNH</b></color>\n<size=80%><color=#FEF08A><b>(Chọn 1 Nhánh Sức Mạnh)</b></color></size>"
            : "<color=#FBBF24><b>[F]</b></color> <color=#FFFFFF><b>POWER SCROLL</b></color>\n<size=80%><color=#FEF08A><b>(Choose 1 Power Path)</b></color></size>";
        tmp.fontSize = vi ? 4.9f : 3.3f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        CombatVFX.ApplyVfxLayer(tmp.renderer, 112);
        promptObj.SetActive(false);
    }

    private static Sprite cachedPromptBadge;

    private static Sprite GetPromptBadge()
    {
        if (cachedPromptBadge != null) return cachedPromptBadge;
        const int bw = 140, bh = 32;
        var tex = new Texture2D(bw, bh, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color border = new Color(0.98f, 0.75f, 0.14f, 0.95f);
        Color inner = new Color(0.04f, 0.06f, 0.12f, 0.92f);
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

    private void BuildScrollSprite()
    {
        const int w = 18, h = 20;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color clear = new Color(0, 0, 0, 0);
        Color dark = new Color(0.14f, 0.09f, 0.06f, 1f);
        Color paper = new Color(0.96f, 0.89f, 0.68f, 1f);
        Color paperShade = new Color(0.82f, 0.72f, 0.48f, 1f);
        Color rod = new Color(0.85f, 0.62f, 0.16f, 1f);
        Color ribbon = new Color(0.92f, 0.2f, 0.3f, 1f);

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, clear);

        for (int y = 3; y <= 16; y++)
        {
            for (int x = 4; x <= 13; x++)
            {
                bool edge = x == 4 || x == 13;
                bool tie = (y == 9 || y == 10);
                if (edge) tex.SetPixel(x, y, dark);
                else if (tie) tex.SetPixel(x, y, ribbon);
                else tex.SetPixel(x, y, x > 10 ? paperShade : paper);
            }
        }
        for (int x = 2; x <= 15; x++)
        {
            tex.SetPixel(x, 17, dark); tex.SetPixel(x, 16, rod); tex.SetPixel(x, 15, dark);
            tex.SetPixel(x, 4, dark);  tex.SetPixel(x, 3, rod);  tex.SetPixel(x, 2, dark);
        }
        tex.Apply();

        var sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
        CombatVFX.ApplyVfxLayer(sr, 25, useWorldLayer: true);
    }

    private void Update()
    {
        if (isActivating) return;

        transform.position = basePos + Vector3.up * (0.65f + Mathf.Sin(Time.time * 3f) * 0.14f);

        if (playerTransform == null)
        {
            var p = FindAnyObjectByType<Player>();
            if (p != null) playerTransform = p.transform;
        }

        // Tự động kiểm tra khoảng cách người chơi (2.2m)
        if (playerTransform != null)
        {
            float dist = Vector2.Distance(transform.position, playerTransform.position);
            bool isNear = dist <= 2.2f;
            if (isNear != playerNear)
            {
                playerNear = isNear;
                if (promptObj != null) promptObj.SetActive(isNear);
            }
        }

        if (UnityEngine.Random.value < 0.06f)
        {
            CombatVFX.SpawnBurst(transform.position + Vector3.up * 0.2f, new Color(1f, 0.85f, 0.35f, 0.8f), 1, 0.3f, 1.2f, 0.12f, 0.35f, 0.5f);
        }

        if (playerNear && Input.GetKeyDown(KeyCode.F) && !ScrollUpgradeUI.IsOpen && !MutationSystem.IsPickerOpen)
        {
            StartCoroutine(PlayActivateAnimationThenOpenUI());
        }
    }

    private IEnumerator PlayActivateAnimationThenOpenUI()
    {
        isActivating = true;
        if (promptObj != null) promptObj.SetActive(false);

        Vector3 startPos = transform.position;
        Vector3 liftPos = startPos + Vector3.up * 0.45f;
        bool midBurstDone = false;

        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
        CombatVFX.SpawnBurst(startPos, new Color(1f, 0.88f, 0.42f, 0.95f), 8, 1.2f, 3.6f, 0.16f, 0.35f, -1.2f);

        float elapsed = 0f;
        int totalFrames = (cachedActivateFrames != null) ? cachedActivateFrames.Length : 0;

        while (elapsed < ActivateDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / ActivateDuration);

            // Cuộn giấy bay nhẹ lên trong lúc mở ra và phát sáng kích hoạt
            transform.position = Vector3.Lerp(startPos, liftPos, Mathf.SmoothStep(0f, 1f, t));

            if (scrollSr != null && totalFrames > 0)
            {
                int frameIdx = Mathf.Min(totalFrames - 1, Mathf.FloorToInt(t * totalFrames));
                scrollSr.sprite = cachedActivateFrames[frameIdx];
            }

            // Đúng lúc cuộn giấy mở bung và bắt đầu tan thành ánh sáng (~55% thời lượng)
            if (!midBurstDone && t >= 0.55f)
            {
                midBurstDone = true;
                CombatVFX.SpawnShockwave(transform.position, new Color(1f, 0.85f, 0.35f, 0.9f), 0.2f, 2.2f, 0.4f);
                CombatVFX.SpawnBurst(transform.position, new Color(1f, 0.92f, 0.55f, 1f), 14, 1.8f, 5.2f, 0.18f, 0.45f, -1.5f);
            }

            yield return null;
        }

        // Sau đúng 1.5s chạy xong animation -> mở bảng chọn thuộc tính Power Scroll!
        ScrollUpgradeUI.ShowScrollChoice("POWER SCROLL ACQUIRED!");
        Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isActivating) return;
        if (other.GetComponentInParent<Player>() != null)
        {
            playerNear = true;
            if (promptObj != null) promptObj.SetActive(true);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (isActivating) return;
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
