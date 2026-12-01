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

    public static BossIceFxPlayer Spawn(string effectName, Vector3 origin, SpriteRenderer reference,
        bool flipX = false, float lifetime = -1f)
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
        go.transform.position = origin + GetOriginOffset(effectName, flipX);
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

    private static Vector3 GetOriginOffset(string effectName, bool flipX)
    {
        return effectName switch
        {
            "frost-nova" => new Vector3(0f, 1.6875f, 0f),
            "ice-spikes" => new Vector3(flipX ? -3.375f : 3.375f, 1.25f, 0f),
            "icicle-fall" => new Vector3(0f, 1.25f, 0f),
            "blizzard-vortex" => new Vector3(0f, 1.375f, 0f),
            _ => Vector3.zero
        };
    }
}
