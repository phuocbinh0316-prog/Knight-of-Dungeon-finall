using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Full 8-layer Hand-Painted Frostland Parallax Background spanning the ENTIRE map in Scene View
/// AND scrolling infinitely with multi-layer 2.5D parallax, drifting snow clouds, and 2-layer falling snow in Play Mode.
/// Uses all 8 PNG assets in Assets/Resources/FrostlandBG/.
/// </summary>
[ExecuteAlways]
[DefaultExecutionOrder(120)]
public class FrostlandParallaxBG : MonoBehaviour
{
    private class ParallaxBand
    {
        public string Name;
        public Transform Root;
        public float TileWidth;
        public float ScrollFactor;    // 0 = locked to camera (sky), higher = moves faster as camera moves
        public float AutoDriftX;      // continuous horizontal drift (e.g. clouds)
        public float YOffset;         // offset relative to map/camera base
        public bool CenterOnBaseY;
        public float VerticalParallax;
        public float DriftAccum;
        public float StaticCenterX;
        public float StaticBaseY;
    }

    private class SnowGrid
    {
        public Transform Root;
        public float TileW;
        public float TileH;
        public float ScrollFactorX;
        public float DriftX;
        public float DriftY;
        public float AccumX;
        public float AccumY;
        public float StaticCenterX;
        public float StaticCenterY;
    }

    private readonly List<ParallaxBand> bands = new List<ParallaxBand>();
    private readonly List<SnowGrid> snowGrids = new List<SnowGrid>();
    private static readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();
    private bool built;
    private float baseCamY;
    private bool hasBaseCamY;

    // Version marker so Editor builder can auto-upgrade old 3-tile instances to full-map coverage
    public const int CurrentLayoutVersion = 2;
    [SerializeField, HideInInspector] private int layoutVersion = 0;
    public int LayoutVersion => layoutVersion;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureOnFrostlandScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureOnFrostlandScene(scene);
    }

    public static void EnsureOnFrostlandScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        string lower = scene.name.ToLowerInvariant();
        if (lower != "map 1" && lower != "map1") return;

        DisableLegacyFrostlandBackground();

        var existing = Object.FindAnyObjectByType<FrostlandParallaxBG>();
        if (existing == null)
        {
            var go = new GameObject("FrostlandParallaxBG");
            existing = go.AddComponent<FrostlandParallaxBG>();
        }
        if (existing.layoutVersion < CurrentLayoutVersion)
            existing.Rebuild();
        else
            existing.EnsureBuilt();
    }

    public static void DisableLegacyFrostlandBackground()
    {
        string[] legacyNames =
        {
            "Frostland Sky",
            "Frostland Mountains",
            "Frostland Snowfield",
            "Frostland Foreground",
            "sky",
            "sky (1)",
            "sky (2)",
            "sky (3)"
        };

        var allSrs = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allSrs.Length; i++)
        {
            var sr = allSrs[i];
            if (sr == null) continue;
            if (sr.GetComponentInParent<FrostlandParallaxBG>() != null) continue;
            string n = sr.gameObject.name;
            for (int j = 0; j < legacyNames.Length; j++)
            {
                if (n == legacyNames[j])
                {
                    if (sr.gameObject.activeSelf) sr.gameObject.SetActive(false);
                    break;
                }
            }
        }
    }

    private void OnEnable()
    {
        EnsureBuilt();
    }

    public void Rebuild()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
        bands.Clear();
        snowGrids.Clear();
        built = false;
        EnsureBuilt();
    }

    private void ComputeMapBounds(out float minX, out float maxX, out float minY, out float maxY)
    {
        bool found = false;
        minX = -30f; maxX = 240f;
        minY = -12f; maxY = 26f;

        var tilemaps = Object.FindObjectsByType<TilemapRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var tr in tilemaps)
        {
            if (tr == null) continue;
            Bounds b = tr.bounds;
            if (b.size.sqrMagnitude < 0.01f) continue;
            if (!found)
            {
                minX = b.min.x; maxX = b.max.x;
                minY = b.min.y; maxY = b.max.y;
                found = true;
            }
            else
            {
                if (b.min.x < minX) minX = b.min.x;
                if (b.max.x > maxX) maxX = b.max.x;
                if (b.min.y < minY) minY = b.min.y;
                if (b.max.y > maxY) maxY = b.max.y;
            }
        }

        // Generous horizontal & vertical margin so full map is covered cleanly
        minX -= 32f;
        maxX += 42f;
        minY -= 8f;
        maxY += 16f;
    }

    public void EnsureBuilt()
    {
        if (built && bands.Count > 0 && layoutVersion >= CurrentLayoutVersion) return;

        if (transform.childCount > 0)
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }
        bands.Clear();
        snowGrids.Clear();

        ComputeMapBounds(out float minX, out float maxX, out float minY, out float maxY);
        float mapWidth = Mathf.Max(120f, maxX - minX);
        float mapCenterX = (minX + maxX) * 0.5f;
        float mapHeight = Mathf.Max(22f, maxY - minY);
        float mapCenterY = (minY + maxY) * 0.5f;

        const float scale = 1.25f;
        float skyScaleY = Mathf.Max(scale, (mapHeight + 12f) / 14.4f);

        // 1. Sky backdrop spanning ENTIRE map width & height
        AddBand("01_Sky", "sky", scale, skyScaleY, sortingOrder: -60, scrollFactor: 0.0f, autoDriftX: 0f,
            yOffset: 0f, centerOnBaseY: true, verticalParallax: 0f, alpha: 1f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: mapCenterY);

        // 2. Drifting snow clouds in the upper sky across the entire map
        AddBand("02_SnowCloud", "snow_cloud", 1.15f, 1.15f, sortingOrder: -59, scrollFactor: 0.05f, autoDriftX: 0.45f,
            yOffset: mapHeight * 0.24f, centerOnBaseY: true, verticalParallax: 0.02f, alpha: 0.90f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: mapCenterY);

        // 3. Far distant misty peaks across the entire map
        AddBand("03_BG_Mountains", "bg_mountains", scale, scale, sortingOrder: -58, scrollFactor: 0.08f, autoDriftX: 0f,
            yOffset: 5.5f, centerOnBaseY: false, verticalParallax: 0.04f, alpha: 1f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: minY);

        // 4. Sculpted mid-far frost mountains across the entire map
        AddBand("04_Mountains", "mountains", scale, scale, sortingOrder: -57, scrollFactor: 0.16f, autoDriftX: 0f,
            yOffset: 3.6f, centerOnBaseY: false, verticalParallax: 0.07f, alpha: 1f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: minY);

        // 5. Sweeping glacial midground ridges across the entire map
        AddBand("05_Midground", "midground", scale, scale, sortingOrder: -56, scrollFactor: 0.28f, autoDriftX: 0f,
            yOffset: 1.8f, centerOnBaseY: false, verticalParallax: 0.11f, alpha: 1f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: minY);

        // 6. Rolling snow dunes with dark boulders across the entire map
        AddBand("06_Foreground_2", "foreground_2", scale, scale, sortingOrder: -55, scrollFactor: 0.44f, autoDriftX: 0f,
            yOffset: 0.4f, centerOnBaseY: false, verticalParallax: 0.15f, alpha: 1f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: minY);

        // 7. Closest textured icy snowfield ledge across the entire map
        AddBand("07_Foreground_1", "foreground_1", scale, scale, sortingOrder: -54, scrollFactor: 0.62f, autoDriftX: 0f,
            yOffset: -0.6f, centerOnBaseY: false, verticalParallax: 0.19f, alpha: 1f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: minY);

        // 8. Two-layer falling & drifting snowflakes (top-right -> bottom-left diagonal) covering the ENTIRE map
        AddSnowGrid("08_Snowflakes_Far", "snowflakes", 2.1f, sortingOrder: -53, scrollFactorX: 0.25f,
            driftX: 2.6f, driftY: 3.2f, alpha: 0.50f,
            coverWidth: mapWidth, coverHeight: mapHeight, staticCenterX: mapCenterX, staticCenterY: mapCenterY);
        AddSnowGrid("09_Snowflakes_Near", "snowflakes", 1.9f, sortingOrder: 32, scrollFactorX: 0.55f,
            driftX: 4.6f, driftY: 5.4f, alpha: 0.65f,
            coverWidth: mapWidth, coverHeight: mapHeight, staticCenterX: mapCenterX, staticCenterY: mapCenterY);

        layoutVersion = CurrentLayoutVersion;
        built = true;
        UpdateParallax(0f);
    }

    private void AddBand(string layerName, string resName, float scaleX, float scaleY, int sortingOrder,
        float scrollFactor, float autoDriftX, float yOffset, bool centerOnBaseY,
        float verticalParallax, float alpha, float coverWidth, float staticCenterX, float staticBaseY)
    {
        Sprite sp = LoadFrostSprite(resName, bottomPivot: !centerOnBaseY);
        if (sp == null) return;

        var rootGo = new GameObject(layerName);
        rootGo.transform.SetParent(transform, false);

        float tileW = sp.bounds.size.x * scaleX;
        int halfCount = Mathf.Max(2, Mathf.CeilToInt((coverWidth * 0.5f) / tileW) + 1);

        for (int i = -halfCount; i <= halfCount; i++)
        {
            var tileGo = new GameObject($"{layerName}_{i + halfCount}");
            tileGo.transform.SetParent(rootGo.transform, false);
            tileGo.transform.localPosition = new Vector3(i * tileW, 0f, 0f);
            tileGo.transform.localScale = new Vector3(scaleX, scaleY, 1f);

            var sr = tileGo.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = sortingOrder;
            sr.color = new Color(1f, 1f, 1f, alpha);
        }

        bands.Add(new ParallaxBand
        {
            Name = layerName,
            Root = rootGo.transform,
            TileWidth = tileW,
            ScrollFactor = scrollFactor,
            AutoDriftX = autoDriftX,
            YOffset = yOffset,
            CenterOnBaseY = centerOnBaseY,
            VerticalParallax = verticalParallax,
            StaticCenterX = staticCenterX,
            StaticBaseY = staticBaseY
        });
    }

    private void AddSnowGrid(string layerName, string resName, float scale, int sortingOrder,
        float scrollFactorX, float driftX, float driftY, float alpha,
        float coverWidth, float coverHeight, float staticCenterX, float staticCenterY)
    {
        Sprite sp = LoadFrostSprite(resName, bottomPivot: false);
        if (sp == null) return;

        var rootGo = new GameObject(layerName);
        rootGo.transform.SetParent(transform, false);

        float tileW = sp.bounds.size.x * scale;
        float tileH = sp.bounds.size.y * scale;
        int halfX = Mathf.Max(2, Mathf.CeilToInt((coverWidth * 0.5f) / tileW) + 1);
        int halfY = Mathf.Max(2, Mathf.CeilToInt((coverHeight * 0.5f) / tileH) + 1);

        for (int gx = -halfX; gx <= halfX; gx++)
        {
            for (int gy = -halfY; gy <= halfY; gy++)
            {
                var tileGo = new GameObject($"{layerName}_{gx + halfX}_{gy + halfY}");
                tileGo.transform.SetParent(rootGo.transform, false);
                tileGo.transform.localPosition = new Vector3(gx * tileW, gy * tileH, 0f);
                tileGo.transform.localScale = new Vector3(scale, scale, 1f);

                var sr = tileGo.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.sortingOrder = sortingOrder;
                sr.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        snowGrids.Add(new SnowGrid
        {
            Root = rootGo.transform,
            TileW = tileW,
            TileH = tileH,
            ScrollFactorX = scrollFactorX,
            DriftX = driftX,
            DriftY = driftY,
            StaticCenterX = staticCenterX,
            StaticCenterY = staticCenterY
        });
    }

    private static Sprite LoadFrostSprite(string resName, bool bottomPivot)
    {
        string key = resName + (bottomPivot ? "_b" : "_c");
        if (spriteCache.TryGetValue(key, out var cached) && cached != null)
            return cached;

        Texture2D tex = Resources.Load<Texture2D>("FrostlandBG/" + resName);
        if (tex == null)
        {
            var spDirect = Resources.Load<Sprite>("FrostlandBG/" + resName);
            if (spDirect != null) tex = spDirect.texture;
        }
        if (tex == null) return null;

        tex.wrapMode = TextureWrapMode.Clamp;
        Vector2 pivot = bottomPivot ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f);
        var created = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, 100f);
        created.name = "Frostland_" + key;
        spriteCache[key] = created;
        return created;
    }

    private void LateUpdate()
    {
        if (!built) EnsureBuilt();
        float dt = Application.isPlaying ? Time.deltaTime : 0f;
        UpdateParallax(dt);
    }

    private void UpdateParallax(float dt)
    {
        // In Edit Mode: keep all layers centered cleanly across the ENTIRE map so Scene View looks complete!
        if (!Application.isPlaying)
        {
            for (int i = 0; i < bands.Count; i++)
            {
                var b = bands[i];
                if (b.Root == null) continue;
                b.Root.position = new Vector3(b.StaticCenterX, b.StaticBaseY + b.YOffset, 20f);
            }
            for (int i = 0; i < snowGrids.Count; i++)
            {
                var s = snowGrids[i];
                if (s.Root == null) continue;
                s.Root.position = new Vector3(s.StaticCenterX, s.StaticCenterY, 5f);
            }
            return;
        }

        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 camPos = cam.transform.position;
        if (!hasBaseCamY)
        {
            baseCamY = camPos.y;
            hasBaseCamY = true;
        }

        float orthoH = cam.orthographic ? cam.orthographicSize : 7f;
        float camBottomY = camPos.y - orthoH * 1.08f;
        float deltaY = camPos.y - baseCamY;

        for (int i = 0; i < bands.Count; i++)
        {
            var b = bands[i];
            if (b.Root == null) continue;

            if (dt > 0f && b.AutoDriftX != 0f)
                b.DriftAccum += b.AutoDriftX * dt;

            float x = camPos.x;
            if (b.TileWidth > 0.1f && (b.ScrollFactor != 0f || b.AutoDriftX != 0f))
            {
                float raw = (camPos.x * b.ScrollFactor + b.DriftAccum) % b.TileWidth;
                if (raw < 0f) raw += b.TileWidth;
                x = camPos.x - raw;
            }

            float y = b.CenterOnBaseY
                ? (b.Name == "02_SnowCloud" ? camPos.y + orthoH * 0.36f : camPos.y) - deltaY * b.VerticalParallax
                : camBottomY + Mathf.Min(b.YOffset, 4.2f) - deltaY * b.VerticalParallax;

            b.Root.position = new Vector3(x, y, 20f);
        }

        for (int i = 0; i < snowGrids.Count; i++)
        {
            var s = snowGrids[i];
            if (s.Root == null) continue;

            if (dt > 0f)
            {
                s.AccumX += s.DriftX * dt;
                s.AccumY += s.DriftY * dt;
            }

            // World-space diagonal fall from top-right to bottom-left (-X, -Y),
            // completely independent of camPos.y so snow NEVER stalls when the player jumps!
            float patternX = -s.AccumX + camPos.x * (1f - s.ScrollFactorX);
            float patternY = -s.AccumY;

            float relX = patternX - camPos.x;
            relX -= Mathf.Floor(relX / s.TileW) * s.TileW;

            float relY = patternY - camPos.y;
            relY -= Mathf.Floor(relY / s.TileH) * s.TileH;

            s.Root.position = new Vector3(
                camPos.x + relX - s.TileW * 0.5f,
                camPos.y + relY - s.TileH * 0.5f,
                5f
            );
        }
    }
}
