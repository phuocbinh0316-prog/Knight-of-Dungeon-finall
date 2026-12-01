using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Hệ thống số nổi Pixel Art (từ bộ Pixel Floating Text & Damage Numbers):
/// - Damage / Critical: hiện ở 2 bên trái hoặc phải của quái vật hoặc nhân vật khi bị đánh.
/// - Heal (+số xanh lá): hiện ở 1 bên bất kỳ (trái/phải) của nhân vật khi hồi máu.
/// - Coin (+số vàng kim): hiện ở 1 bên bất kỳ (trái/phải) của nhân vật khi nhặt vàng/coin.
/// </summary>
public class DamagePopup : MonoBehaviour
{
    public enum PixelStyle
    {
        Damage,
        Critical,
        Heal,
        Gold,
        Burn
    }

    private static readonly Dictionary<string, Sprite> glyphCache = new Dictionary<string, Sprite>();

    private SpriteRenderer[] glyphRenderers;
    private Vector3 velocity;
    private float timer;
    private float baseScale = 1f;
    private Color tintColor = Color.white;
    private const float Lifetime = 0.75f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        glyphCache.Clear();
    }

    /// <summary>Hiện số sát thương (-number, ví dụ -4, -12!) bằng sprite Pixel Art ở bên trái hoặc phải mục tiêu.</summary>
    public static void Spawn(Vector2 position, float damage, Color color, bool isCritical = false)
    {
        int dmgInt = Mathf.Max(1, Mathf.CeilToInt(damage));
        string text = isCritical ? $"-{dmgInt}!" : $"-{dmgInt}";
        PixelStyle style = isCritical ? PixelStyle.Critical : PixelStyle.Damage;
        SpawnPixelNumber(position, text, style, isCritical ? 1.25f : 1.0f, isCritical ? 4.6f : 3.6f, Color.white);
    }

    /// <summary>Hiện số sát thương màu xám (-number) cho các skill bị động từ rương nguyền rủa.</summary>
    public static void SpawnGray(Vector2 position, float damage)
    {
        int dmgInt = Mathf.Max(1, Mathf.CeilToInt(damage));
        SpawnPixelNumber(position, $"-{dmgInt}", PixelStyle.Damage, 0.98f, 3.5f, new Color(0.72f, 0.75f, 0.80f, 1f));
    }

    /// <summary>Hiện số sát thương thiêu đốt (-number màu lửa Burn từ asset).</summary>
    public static void SpawnBurn(Vector2 position, float damage)
    {
        int dmgInt = Mathf.Max(1, Mathf.CeilToInt(damage));
        SpawnPixelNumber(position, $"-{dmgInt}", PixelStyle.Burn, 0.95f, 3.4f, Color.white);
    }

    /// <summary>Hiện số hồi máu (+HP màu xanh lá) bằng sprite Pixel Art ở 1 bên bất kỳ của nhân vật.</summary>
    public static void SpawnHeal(Vector2 position, float healAmount)
    {
        int val = Mathf.Max(1, Mathf.CeilToInt(healAmount));
        SpawnPixelNumber(position, $"+{val}", PixelStyle.Heal, 1.05f, 3.8f, Color.white);
    }

    /// <summary>Hiện số Coin nhặt được (+Coin màu vàng) bằng sprite Pixel Art ở 1 bên bất kỳ của nhân vật.</summary>
    public static void SpawnCoin(Vector2 position, int coinAmount)
    {
        int val = Mathf.Max(1, coinAmount);
        SpawnPixelNumber(position, $"+{val}", PixelStyle.Gold, 1.0f, 3.8f, Color.white);
    }

    /// <summary>Hiện chữ BLOCK từ asset PixelFloatingText (khi đỡ đòn bằng Defend [L]).</summary>
    public static void SpawnBlock(Vector2 position)
    {
        var sp = Resources.Load<Sprite>("PixelNumbers/Words/Block");
        if (sp == null) return;
        var go = new GameObject("PixelWord_Block");
        float side = Random.value < 0.5f ? -1f : 1f;
        go.transform.position = position + new Vector2(side * 0.95f, 1.45f);
        var popup = go.AddComponent<DamagePopup>();
        popup.baseScale = 1.05f;
        popup.tintColor = Color.white;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.color = Color.white;
        CombatVFX.ApplyVfxLayer(sr, 115);
        popup.glyphRenderers = new[] { sr };
        popup.velocity = new Vector3(side * 1.4f, 3.4f, 0f);
    }

    /// <summary>Đã tắt toàn bộ chữ TMP tự tạo — chỉ hiển thị số & chữ từ bộ asset PixelFloatingText.</summary>
    public static void SpawnText(Vector2 position, string text, Color color, float fontSize = 6.5f)
    {
        // Giữ chữ BLOCK bằng sprite từ asset nếu là sự kiện đỡ đòn
        if (!string.IsNullOrEmpty(text) && text.Contains("BLOCK"))
        {
            SpawnBlock(position);
        }
    }

    private static void SpawnPixelNumber(Vector2 position, string text, PixelStyle style, float scale, float vy, Color tint)
    {
        var go = new GameObject($"PixelNum_{style}");
        // Hiện lệch ra 2 bên trái hoặc phải của nhân vật / quái vật (không đè lên thân)
        float side = Random.value < 0.5f ? -1f : 1f;
        float offsetX = side * Random.Range(0.85f, 1.35f);
        float offsetY = Random.Range(0.85f, 1.35f);
        go.transform.position = position + new Vector2(offsetX, offsetY);

        var popup = go.AddComponent<DamagePopup>();
        popup.SetupPixelNumber(text, style, side, scale, vy, tint);
    }

    private static Sprite LoadGlyph(PixelStyle style, char ch)
    {
        string token = ch switch
        {
            '+' => "plus",
            '-' => "minus",
            '!' => "exclamation",
            _ => ch.ToString()
        };
        string path = $"PixelNumbers/{style}/{token}";
        if (glyphCache.TryGetValue(path, out Sprite cached)) return cached;

        Sprite loaded = Resources.Load<Sprite>(path);
        glyphCache[path] = loaded;
        return loaded;
    }

    private void SetupPixelNumber(string text, PixelStyle style, float side, float scale, float vy, Color tint)
    {
        baseScale = scale;
        tintColor = tint;
        var sprites = new List<Sprite>(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            var sp = LoadGlyph(style, text[i]);
            if (sp != null) sprites.Add(sp);
        }

        if (sprites.Count == 0)
        {
            Destroy(gameObject);
            return;
        }

        glyphRenderers = new SpriteRenderer[sprites.Count];
        const float spacing = 0.56f;
        float totalW = (sprites.Count - 1) * spacing;
        float startX = -totalW * 0.5f;

        for (int i = 0; i < sprites.Count; i++)
        {
            var gObj = new GameObject("Glyph_" + i);
            gObj.transform.SetParent(transform, false);
            gObj.transform.localPosition = new Vector3(startX + i * spacing, 0f, 0f);
            var sr = gObj.AddComponent<SpriteRenderer>();
            sr.sprite = sprites[i];
            sr.color = tintColor;
            CombatVFX.ApplyVfxLayer(sr, 110 + i);
            glyphRenderers[i] = sr;
        }

        float vx = side * Random.Range(1.8f, 3.0f);
        velocity = new Vector3(vx, vy, 0f);
        transform.localScale = Vector3.one * (baseScale * 1.25f);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        timer += dt;

        velocity.y -= 7.2f * dt;
        transform.position += velocity * dt;

        float t = Mathf.Clamp01(timer / Lifetime);
        float s = t < 0.18f
            ? Mathf.Lerp(baseScale * 1.32f, baseScale * 1.05f, t / 0.18f)
            : Mathf.Lerp(baseScale * 1.05f, baseScale * 0.85f, (t - 0.18f) / 0.82f);
        transform.localScale = Vector3.one * s;

        float alpha = 1f - Mathf.Clamp01((t - 0.55f) / 0.45f);
        if (glyphRenderers != null)
        {
            for (int i = 0; i < glyphRenderers.Length; i++)
            {
                if (glyphRenderers[i] == null) continue;
                var c = tintColor;
                c.a = alpha;
                glyphRenderers[i].color = c;
            }
        }

        if (timer >= Lifetime) Destroy(gameObject);
    }
}
