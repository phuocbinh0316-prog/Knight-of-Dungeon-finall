using System;
using System.Collections;
using System.Linq;
using UnityEngine;

/// <summary>Plays the Unity-exported PixelFX ice frames and self-destructs.</summary>
public sealed class BossIceFxPlayer : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private Sprite[] frames;
    private float frameRate;
    private bool loop;
    private float lifetime;

    public static BossIceFxPlayer Spawn(string effectName, Vector3 groundOrigin, SpriteRenderer reference,
        bool flipX = false, float lifetime = -1f, float scale = 1f)
    {
        var go = new GameObject($"IceFX_{effectName}");
        var player = go.AddComponent<BossIceFxPlayer>();
        player.frames = Resources.LoadAll<Sprite>($"Boss/IceFX/{effectName}")
            .OrderBy(sprite => sprite.name, StringComparer.Ordinal).ToArray();
        player.frameRate = 15f;
        player.loop = effectName == "blizzard-vortex";
        player.lifetime = lifetime;
        player.spriteRenderer = go.AddComponent<SpriteRenderer>();
        player.spriteRenderer.flipX = flipX;
        if (reference != null)
        {
            player.spriteRenderer.sortingLayerID = reference.sortingLayerID;
            player.spriteRenderer.sortingOrder = reference.sortingOrder + 8;
        }
        go.transform.localScale = Vector3.one * scale;
        go.transform.position = groundOrigin + GetOriginOffset(effectName, flipX, scale);
        return player;
    }

    private void Start() => StartCoroutine(PlayRoutine());

    private IEnumerator PlayRoutine()
    {
        if (frames == null || frames.Length == 0)
        {
            Destroy(gameObject);
            yield break;
        }

        float elapsed = 0f;
        int index = 0;
        do
        {
            spriteRenderer.sprite = frames[index];
            yield return new WaitForSeconds(1f / frameRate);
            elapsed += 1f / frameRate;
            index = (index + 1) % frames.Length;
        }
        while ((loop && (lifetime < 0f || elapsed < lifetime)) || (!loop && index != 0));
        Destroy(gameObject);
    }

    /// <summary>
    /// Tính offset từ mặt sàn (groundOrigin.y) lên tâm sprite sao cho chân hiệu ứng băng/lốc xoáy bám SÁT mặt đất!
    /// </summary>
    public static Vector3 GetOriginOffset(string effectName, bool flipX, float scale = 1f)
    {
        return effectName switch
        {
            // frost-nova (288x192, bottom_pad=25px, PPU=32): chân băng bám sát mặt sàn
            "frost-nova" => new Vector3(0f, 1.90f * scale, 0f),
            // ice-spikes (264x112, bottom_pad=2px, PPU=32): chân cọc băng bám sát mặt sàn
            "ice-spikes" => new Vector3((flipX ? -3.45f : 3.45f) * scale, 1.48f * scale, 0f),
            // icicle-fall (152x120, bottom_pad=14px, PPU=32): treo cao trên đầu Boss rồi rơi xuống
            "icicle-fall" => new Vector3(0f, 4.10f * scale, 0f),
            // blizzard-vortex (128x116, bottom_pad=1px, PPU=32): hạ thấp xuống chạm sát mặt sàn băng
            "blizzard-vortex" => new Vector3(0f, 1.32f * scale, 0f),
            _ => Vector3.zero
        };
    }
}
