using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Runtime panoramic fitter for Map 2's 7 Gloomwood Parallax layers:
/// - Fits every Gloomwood layer cleanly to the full Camera viewport height so you see the
///   ENTIRE crisp dark forest panorama (sky, hills, full trees, ground, foreground foliage)
///   instead of being zoomed 2x into blurry tree branches.
/// - Smoothly tracks Camera Y and scrolls horizontally with infinite seamless 2.5D parallax.
/// </summary>
[DefaultExecutionOrder(125)]
public class Map2GloomwoodParallaxFitter : MonoBehaviour
{
    private class LayerEntry
    {
        public Transform Root;
        public float TileWidth;
        public float ScrollFactor; // 0 = locked to camera (sky), higher = closer/faster
    }

    private readonly List<LayerEntry> layers = new List<LayerEntry>();

    private static readonly (string name, float scrollFactor)[] GloomwoodLayers =
    {
        ("Gloomwood Sky",               0.00f),
        ("Gloomwood Hills",             0.08f),
        ("Gloomwood TreesBackground",   0.16f),
        ("Gloomwood TreesMidground",    0.26f),
        ("Gloomwood Ground",            0.36f),
        ("Gloomwood TreesForeground",   0.46f),
        ("Gloomwood FoliageForeground", 0.58f),
    };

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
        string lower = scene.name.ToLowerInvariant().Replace(" ", "");
        if (lower != "map2") return;

        if (Object.FindAnyObjectByType<Map2GloomwoodParallaxFitter>() != null) return;
        var go = new GameObject("Map2GloomwoodParallaxFitter");
        go.AddComponent<Map2GloomwoodParallaxFitter>();
    }

    private void Start()
    {
        Camera cam = Camera.main;
        float viewH = (cam != null && cam.orthographic ? cam.orthographicSize * 2f : 14f) * 1.06f;

        var allSrs = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        var byName = new Dictionary<string, SpriteRenderer>();
        for (int i = 0; i < allSrs.Length; i++)
        {
            if (allSrs[i] != null && !byName.ContainsKey(allSrs[i].gameObject.name))
                byName[allSrs[i].gameObject.name] = allSrs[i];
        }

        for (int i = 0; i < GloomwoodLayers.Length; i++)
        {
            var (lname, scrollFactor) = GloomwoodLayers[i];
            if (!byName.TryGetValue(lname, out var sr) || sr == null || sr.sprite == null) continue;

            // Disable old ParallaxLayer on this object so our panoramic controller drives it cleanly
            var oldParallax = sr.GetComponent<Knight.ParallaxLayer>();
            if (oldParallax != null) oldParallax.enabled = false;

            float spriteH = sr.sprite.bounds.size.y;
            float spriteW = sr.sprite.bounds.size.x;
            if (spriteH <= 0.01f || spriteW <= 0.01f) continue;

            // Scale uniformly so the FULL artwork height fits the camera viewport crisply (no 2x blurry zoom!)
            // Account for any non-unit parent scale so world height ALWAYS matches viewH exactly.
            Vector3 pScale = sr.transform.parent != null ? sr.transform.parent.lossyScale : Vector3.one;
            float pScaleX = Mathf.Abs(pScale.x) > 0.001f ? Mathf.Abs(pScale.x) : 1f;
            float pScaleY = Mathf.Abs(pScale.y) > 0.001f ? Mathf.Abs(pScale.y) : 1f;

            float worldFitScale = viewH / spriteH;
            float tileW = spriteW * worldFitScale;

            sr.transform.localScale = new Vector3(worldFitScale / pScaleX, worldFitScale / pScaleY, 1f);

            // Ensure tiled width covers wide viewports seamlessly (if using Tiled drawMode, set wide size; else add left/right clones)
            if (sr.drawMode == SpriteDrawMode.Tiled || sr.drawMode == SpriteDrawMode.Sliced)
            {
                sr.size = new Vector2(spriteW * 3f, spriteH);
            }
            else
            {
                // Spawn seamless Left & Right neighbor tiles under this layer
                for (int side = -1; side <= 1; side++)
                {
                    if (side == 0) continue;
                    var clone = new GameObject($"{lname}_Tile_{side}");
                    clone.transform.SetParent(sr.transform, false);
                    clone.transform.localPosition = new Vector3(side * spriteW, 0f, 0f);
                    clone.transform.localScale = Vector3.one;
                    var csr = clone.AddComponent<SpriteRenderer>();
                    csr.sprite = sr.sprite;
                    csr.color = sr.color;
                    csr.sortingLayerID = sr.sortingLayerID;
                    csr.sortingOrder = sr.sortingOrder;
                }
            }

            layers.Add(new LayerEntry
            {
                Root = sr.transform,
                TileWidth = tileW,
                ScrollFactor = scrollFactor
            });
        }

        UpdatePositions();
    }

    private void LateUpdate()
    {
        UpdatePositions();
    }

    private void UpdatePositions()
    {
        Camera cam = Camera.main;
        if (cam == null || layers.Count == 0) return;

        Vector3 camPos = cam.transform.position;
        for (int i = 0; i < layers.Count; i++)
        {
            var l = layers[i];
            if (l.Root == null) continue;

            float x = camPos.x;
            if (l.TileWidth > 0.1f && l.ScrollFactor > 0f)
            {
                float raw = (camPos.x * l.ScrollFactor) % l.TileWidth;
                if (raw < 0f) raw += l.TileWidth;
                x = camPos.x - raw;
            }

            l.Root.position = new Vector3(x, camPos.y, l.Root.position.z);
        }
    }
}
