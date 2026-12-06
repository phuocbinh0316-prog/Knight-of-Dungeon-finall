using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Full Hand-Painted Wasteland Arena & Parallax System for Map 3 ("map 3"):
/// - Disables ALL legacy green tilemaps (Grid / Ground / platform), old floating coins, old background sprites,
///   and old Map 3 monsters.
/// - Locks 07_Foreground_1 (foreground_1.png) as the solid walkable Wasteland ground with a Layer-6 Ground BoxCollider2D.
/// - Places the Player, Blacksmith Shop (InRunMerchant_Shop), Chests, and Power Scrolls directly onto the Wasteland ground.
/// - Drives smooth 2.5D multi-layer parallax (Sky, DustCloud_Far, Mountains, Middleground, DustCloud_Mid,
///   Foreground_2) and 2-layer drifting dust/ember particles matching Map 1-2 motion.
/// </summary>
[ExecuteAlways]
[DefaultExecutionOrder(120)]
public class Map3WastelandParallaxBG : MonoBehaviour
{
    public const float GroundBaseY = -8.0f;
    public const float GroundSurfaceY = -3.2f;
    public const float ArenaMinX = -24f;
    public const float ArenaMaxX = 185f;
    public const float PlayerSpawnX = -8f;

    private class ParallaxBand
    {
        public string Name;
        public Transform Root;
        public float TileWidth;
        public float ScrollFactor;
        public float AutoDriftX;
        public float YOffset;
        public bool CenterOnBaseY;
        public bool WorldLocked;
        public float VerticalParallax;
        public float DriftAccum;
        public float StaticCenterX;
        public float StaticBaseY;
    }

    private class ParticleGrid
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
    private readonly List<ParticleGrid> particleGrids = new List<ParticleGrid>();
    private static readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();
    private bool built;
    private float baseCamY;
    private bool hasBaseCamY;

    public const int CurrentLayoutVersion = 6;
    [SerializeField, HideInInspector] private int layoutVersion = 0;
    public int LayoutVersion => layoutVersion;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        spriteCache.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureOnWastelandScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureOnWastelandScene(scene);
    }

    public static bool IsMap3(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return false;
        string lower = scene.name.ToLowerInvariant().Replace(" ", "");
        return lower == "map3";
    }

    public static void EnsureOnWastelandScene(Scene scene)
    {
        if (!IsMap3(scene)) return;

        DisableLegacyMap3Assets();

        var existing = Object.FindAnyObjectByType<Map3WastelandParallaxBG>();
        if (existing == null)
        {
            var go = new GameObject("Map3WastelandParallaxBG");
            existing = go.AddComponent<Map3WastelandParallaxBG>();
        }
        if (existing.layoutVersion < CurrentLayoutVersion)
            existing.Rebuild();
        else
            existing.EnsureBuilt();

        PlacePlayerAndShopOnGround();
        EnsureCheckpointOnGround();
        EnsureDemonBossOnGround();
    }

    public static void EnsureCheckpointOnGround()
    {
        var cp = Object.FindAnyObjectByType<CheckpointStatue>();
        if (cp == null)
        {
            var go = new GameObject("Map3_CheckpointStatue");
            cp = go.AddComponent<CheckpointStatue>();
        }
        cp.gameObject.layer = 2;
        cp.transform.position = new Vector3(PlayerSpawnX + 18f, GroundSurfaceY, 0f);
        cp.transform.localScale = Vector3.one;

        // Ensure sprite is visible immediately in Scene View (Edit Mode) as well as Play Mode
        var sr = cp.GetComponent<SpriteRenderer>();
        if (sr == null) sr = cp.gameObject.AddComponent<SpriteRenderer>();
        if (sr.sprite == null)
        {
            var sp = Resources.Load<Sprite>("Checkpoint/checkpoint_angel_idle")
                     ?? Resources.Load<Sprite>("Checkpoint/checkpoint_angel_active");
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>("Checkpoint/checkpoint_angel_idle")
                          ?? Resources.Load<Texture2D>("Checkpoint/checkpoint_angel_active");
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Point;
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), 16f);
                }
            }
            if (sp != null) sr.sprite = sp;
        }
        sr.color = Color.white;
        sr.sortingOrder = 4;
    }

    public static void EnsureDemonBossOnGround()
    {
        var boss = Object.FindAnyObjectByType<Map3DemonBoss>();
        if (boss == null)
        {
            var go = new GameObject("Map3_InfernalDemonBoss");
            boss = go.AddComponent<Map3DemonBoss>();
        }
        boss.transform.position = new Vector3(PlayerSpawnX + 36f, GroundSurfaceY, 0f);
    }

    /// <summary>
    /// Hides ALL legacy Map 3 green tilemaps (Grid / Ground / platform), old floating props,
    /// legacy ocean/sky/cloud background sprites, and legacy Map 3 monsters.
    /// </summary>
    public static void DisableLegacyMap3Assets()
    {
        // 1. Disable ALL legacy green Tilemaps & Grids (Ảnh 1)
        foreach (var tm in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tm != null && tm.gameObject.activeSelf)
                tm.gameObject.SetActive(false);
        }
        foreach (var grid in Object.FindObjectsByType<Grid>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (grid != null && grid.gameObject.activeSelf)
                grid.gameObject.SetActive(false);
        }

        // 2. Disable legacy background sprites & old floating decorative objects
        string[] legacyPrefixes =
        {
            "sky",
            "clouds",
            "sea",
            "far-grounds",
            "fround",
            "grass",
            "ground",
            "platform",
            "coin",
            "filee"
        };

        var allSrs = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allSrs.Length; i++)
        {
            var sr = allSrs[i];
            if (sr == null) continue;
            if (sr.GetComponentInParent<Map3WastelandParallaxBG>() != null) continue;
            if (sr.GetComponentInParent<Player>() != null) continue;
            if (sr.GetComponentInParent<InRunMerchant>() != null) continue;
            if (sr.GetComponentInParent<TreasureChest>() != null) continue;
            if (sr.GetComponentInParent<CursedChest>() != null) continue;
            if (sr.GetComponentInParent<PowerScrollPickup>() != null) continue;

            string lower = sr.gameObject.name.ToLowerInvariant();
            for (int j = 0; j < legacyPrefixes.Length; j++)
            {
                if (lower == legacyPrefixes[j] || lower.StartsWith(legacyPrefixes[j] + " "))
                {
                    if (sr.gameObject.activeSelf) sr.gameObject.SetActive(false);
                    break;
                }
            }
        }

        // 3. Disable ALL Power Scrolls, Treasure Chests, Cursed Chests, and Coins in Map 3
        foreach (var s in Object.FindObjectsByType<PowerScrollPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (s != null && s.gameObject.activeSelf) s.gameObject.SetActive(false);

        foreach (var c in Object.FindObjectsByType<TreasureChest>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c != null && c.gameObject.activeSelf) c.gameObject.SetActive(false);

        foreach (var cc in Object.FindObjectsByType<CursedChest>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (cc != null && cc.gameObject.activeSelf) cc.gameObject.SetActive(false);

        // 4. Disable legacy Map 3 monsters & any Coin/Scroll/Chest parent containers (never touch UI Canvas!)
        foreach (var e in Object.FindObjectsByType<PatrolEnemy1>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (e != null && e.gameObject.activeSelf) e.gameObject.SetActive(false);

        foreach (var e in Object.FindObjectsByType<RangedEnemy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (e != null && e.gameObject.activeSelf) e.gameObject.SetActive(false);

        foreach (var b in Object.FindObjectsByType<PatrolBoss>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (b != null && b.gameObject.activeSelf) b.gameObject.SetActive(false);

        var allTransforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allTransforms.Length; i++)
        {
            var t = allTransforms[i];
            if (t == null) continue;
            if (t.GetComponentInParent<Canvas>(true) != null) continue;
            if (t.GetComponentInParent<Map3WastelandParallaxBG>(true) != null) continue;
            if (t.GetComponentInParent<Player>(true) != null) continue;
            if (t.GetComponentInParent<InRunMerchant>(true) != null) continue;

            string n = t.name;
            string low = n.ToLowerInvariant();
            bool isCoinOrLoot =
                t.CompareTag("Coin") ||
                low == "coin" || low.StartsWith("coin ") || low.StartsWith("coin(") || low.Contains("coin") ||
                low.Contains("scroll") || low.Contains("chest") || low.Contains("ruong");

            if (isCoinOrLoot || n == "enemy" || n.StartsWith("enemy ") || n == "Infernal_Elite_Demon")
            {
                if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// Places Player, Blacksmith Shop, Chests, Power Scrolls, and Fall-Pit trigger cleanly
    /// onto the solid Wasteland rocky ground (GroundSurfaceY).
    /// </summary>
    public static void PlacePlayerAndShopOnGround()
    {
        // 1. Place Player right on top of the Wasteland ground (unless respawning at saved Checkpoint in Play Mode)
        var player = Object.FindAnyObjectByType<Player>();
        bool hasSavedCp = Application.isPlaying && CheckpointManager.HasCheckpointFor(SceneManager.GetActiveScene().name);
        if (player != null && !hasSavedCp)
        {
            player.transform.position = new Vector3(PlayerSpawnX, GroundSurfaceY + 1.15f, 0f);
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null && Application.isPlaying)
                rb.linearVelocity = Vector2.zero;
        }

        // 2. Place Blacksmith Shop right next to the Player on the Wasteland ground
        var shop = Object.FindAnyObjectByType<InRunMerchant>();
        if (shop != null)
        {
            shop.transform.position = new Vector3(PlayerSpawnX + 6.5f, GroundSurfaceY, 0f);
        }

        // 3. Lower fall-death trigger (CheckRoi) safely below the Wasteland ground
        var checkRoi = GameObject.Find("CheckRoi");
        if (checkRoi != null)
        {
            var p = checkRoi.transform.position;
            checkRoi.transform.position = new Vector3(p.x, GroundBaseY - 16f, p.z);
        }
    }

    private void OnEnable()
    {
        EnsureBuilt();
    }

    private void Start()
    {
        if (!Application.isPlaying) return;
        if (!IsMap3(SceneManager.GetActiveScene())) return;
        DisableLegacyMap3Assets();
        StartCoroutine(CleanupLateSpawnedLoot());
    }

    private System.Collections.IEnumerator CleanupLateSpawnedLoot()
    {
        // Wait 1 frame and 0.15s so any late AfterSceneLoad spawners (e.g. RogueliteAutoSetup) are also cleaned
        yield return null;
        DisableLegacyMap3Assets();
        yield return new WaitForSeconds(0.15f);
        DisableLegacyMap3Assets();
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
        particleGrids.Clear();
        built = false;
        EnsureBuilt();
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
        particleGrids.Clear();

        float minX = ArenaMinX - 36f;
        float maxX = ArenaMaxX + 46f;
        float mapWidth = maxX - minX;
        float mapCenterX = (minX + maxX) * 0.5f;
        float mapHeight = 32f;
        float mapCenterY = GroundBaseY + 11f;

        const float scale = 1.25f;
        float skyScaleY = Mathf.Max(scale, (mapHeight + 12f) / 14.4f);

        // 0. Solid Walkable Wasteland Ground Collider + Arena Walls (Layer 6 = Ground)
        BuildWastelandGroundCollider();

        // 1. Sky backdrop spanning ENTIRE Wasteland arena
        AddBand("01_Sky", "sky", scale, skyScaleY, sortingOrder: -60, scrollFactor: 0.0f, autoDriftX: 0f,
            yOffset: 0f, centerOnBaseY: true, worldLocked: false, verticalParallax: 0f, alpha: 1f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: mapCenterY);

        // 2. High drifting wasteland dust clouds in the upper sky
        AddBand("02_DustCloud_Far", "dust_cloud", 1.15f, 1.15f, sortingOrder: -59, scrollFactor: 0.05f, autoDriftX: 0.65f,
            yOffset: 6.5f, centerOnBaseY: true, worldLocked: false, verticalParallax: 0.02f, alpha: 0.85f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: mapCenterY);

        // 3. Distant crimson-capped wasteland mountains
        AddBand("03_Mountains", "mountains", scale, scale, sortingOrder: -58, scrollFactor: 0.12f, autoDriftX: 0f,
            yOffset: 5.0f, centerOnBaseY: false, worldLocked: false, verticalParallax: 0.05f, alpha: 1f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: GroundBaseY);

        // 4. Sweeping red-rock middleground ridges
        AddBand("04_Middleground", "middleground", scale, scale, sortingOrder: -57, scrollFactor: 0.24f, autoDriftX: 0f,
            yOffset: 3.1f, centerOnBaseY: false, worldLocked: false, verticalParallax: 0.09f, alpha: 1f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: GroundBaseY);

        // 5. Mid-layer drifting warm dust haze rolling across the canyon
        AddBand("05_DustCloud_Mid", "dust_cloud", 1.25f, 1.0f, sortingOrder: -56, scrollFactor: 0.30f, autoDriftX: 1.25f,
            yOffset: 2.2f, centerOnBaseY: false, worldLocked: false, verticalParallax: 0.11f, alpha: 0.42f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: GroundBaseY);

        // 6. Rolling crimson foreground_2 hills behind the walkable floor
        AddBand("06_Foreground_2", "foreground_2", scale, scale, sortingOrder: -55, scrollFactor: 0.45f, autoDriftX: 0f,
            yOffset: 0.9f, centerOnBaseY: false, worldLocked: false, verticalParallax: 0.14f, alpha: 1f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: GroundBaseY);

        // 7. WORLD-LOCKED walkable golden-red rocky Wasteland floor (Ảnh 2 - Player & Shop stand right here!)
        AddBand("07_Foreground_1", "foreground_1", scale, scale, sortingOrder: -5, scrollFactor: 1.0f, autoDriftX: 0f,
            yOffset: 0f, centerOnBaseY: false, worldLocked: true, verticalParallax: 0f, alpha: 1f,
            coverWidth: mapWidth, staticCenterX: mapCenterX, staticBaseY: GroundBaseY);

        // 8. Two-layer drifting wasteland dust & ember particles (far behind + near in front of player)
        AddParticleGrid("08_Particles_Far", "particles", 1.6f, sortingOrder: -53, scrollFactorX: 0.25f,
            driftX: 2.4f, driftY: -1.1f, alpha: 0.55f,
            coverWidth: mapWidth, coverHeight: mapHeight, staticCenterX: mapCenterX, staticCenterY: mapCenterY);
        AddParticleGrid("09_Particles_Near", "particles", 1.4f, sortingOrder: 32, scrollFactorX: 0.55f,
            driftX: 4.2f, driftY: -1.8f, alpha: 0.72f,
            coverWidth: mapWidth, coverHeight: mapHeight, staticCenterX: mapCenterX, staticCenterY: mapCenterY);

        layoutVersion = CurrentLayoutVersion;
        built = true;
        UpdateParallax(0f);
    }

    private void BuildWastelandGroundCollider()
    {
        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer < 0) groundLayer = 6;

        // Flat solid floor aligned with the walkable rocky path of foreground_1.png
        var floorGo = new GameObject("Map3_WastelandGround");
        floorGo.layer = groundLayer;
        floorGo.transform.SetParent(transform, false);
        float width = (ArenaMaxX - ArenaMinX) + 40f;
        float centerX = (ArenaMinX + ArenaMaxX) * 0.5f;
        const float thickness = 4.0f;
        floorGo.transform.position = new Vector3(centerX, GroundSurfaceY - thickness * 0.5f, 0f);
        var floorCol = floorGo.AddComponent<BoxCollider2D>();
        floorCol.size = new Vector2(width, thickness);

        // Left & Right arena boundary walls
        CreateWall("Map3_LeftWall", groundLayer, ArenaMinX - 1f, GroundSurfaceY + 12f, 2f, 36f);
        CreateWall("Map3_RightWall", groundLayer, ArenaMaxX + 1f, GroundSurfaceY + 12f, 2f, 36f);
    }

    private void CreateWall(string wallName, int layer, float x, float y, float w, float h)
    {
        var wallGo = new GameObject(wallName);
        wallGo.layer = layer;
        wallGo.transform.SetParent(transform, false);
        wallGo.transform.position = new Vector3(x, y, 0f);
        var col = wallGo.AddComponent<BoxCollider2D>();
        col.size = new Vector2(w, h);
    }

    private void AddBand(string layerName, string resName, float scaleX, float scaleY, int sortingOrder,
        float scrollFactor, float autoDriftX, float yOffset, bool centerOnBaseY, bool worldLocked,
        float verticalParallax, float alpha, float coverWidth, float staticCenterX, float staticBaseY)
    {
        Sprite sp = LoadWastelandSprite(resName, bottomPivot: !centerOnBaseY);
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
            WorldLocked = worldLocked,
            VerticalParallax = verticalParallax,
            StaticCenterX = staticCenterX,
            StaticBaseY = staticBaseY
        });
    }

    private void AddParticleGrid(string layerName, string resName, float scale, int sortingOrder,
        float scrollFactorX, float driftX, float driftY, float alpha,
        float coverWidth, float coverHeight, float staticCenterX, float staticCenterY)
    {
        Sprite sp = LoadWastelandSprite(resName, bottomPivot: false);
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

        particleGrids.Add(new ParticleGrid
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

    private static Sprite LoadWastelandSprite(string resName, bool bottomPivot)
    {
        string key = resName + (bottomPivot ? "_b" : "_c");
        if (spriteCache.TryGetValue(key, out var cached) && cached != null)
            return cached;

        Texture2D tex = Resources.Load<Texture2D>("WastelandBG/" + resName);
        if (tex == null)
        {
            var spDirect = Resources.Load<Sprite>("WastelandBG/" + resName);
            if (spDirect != null) tex = spDirect.texture;
        }
        if (tex == null) return null;

        tex.wrapMode = TextureWrapMode.Clamp;
        Vector2 pivot = bottomPivot ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f);
        var created = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, 100f);
        created.name = "Wasteland_" + key;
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
        if (!Application.isPlaying)
        {
            for (int i = 0; i < bands.Count; i++)
            {
                var b = bands[i];
                if (b.Root == null) continue;
                b.Root.position = new Vector3(b.StaticCenterX, b.StaticBaseY + b.YOffset, b.WorldLocked ? 2f : 20f);
            }
            for (int i = 0; i < particleGrids.Count; i++)
            {
                var p = particleGrids[i];
                if (p.Root == null) continue;
                p.Root.position = new Vector3(p.StaticCenterX, p.StaticCenterY, 5f);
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
        float deltaY = camPos.y - baseCamY;

        for (int i = 0; i < bands.Count; i++)
        {
            var b = bands[i];
            if (b.Root == null) continue;

            // Walkable Wasteland ground (07_Foreground_1) stays firmly locked in world space!
            if (b.WorldLocked)
            {
                b.Root.position = new Vector3(b.StaticCenterX, b.StaticBaseY + b.YOffset, 2f);
                continue;
            }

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
                ? (b.Name == "02_DustCloud_Far" ? camPos.y + orthoH * 0.28f : camPos.y) - deltaY * b.VerticalParallax
                : GroundBaseY + b.YOffset - deltaY * b.VerticalParallax;

            b.Root.position = new Vector3(x, y, 20f);
        }

        for (int i = 0; i < particleGrids.Count; i++)
        {
            var p = particleGrids[i];
            if (p.Root == null) continue;

            if (dt > 0f)
            {
                p.AccumX += p.DriftX * dt;
                p.AccumY += p.DriftY * dt;
            }

            float patternX = -p.AccumX + camPos.x * (1f - p.ScrollFactorX);
            float patternY = -p.AccumY;

            float relX = patternX - camPos.x;
            relX -= Mathf.Floor(relX / p.TileW) * p.TileW;

            float relY = patternY - camPos.y;
            relY -= Mathf.Floor(relY / p.TileH) * p.TileH;

            p.Root.position = new Vector3(
                camPos.x + relX - p.TileW * 0.5f,
                camPos.y + relY - p.TileH * 0.5f,
                5f
            );
        }
    }
}
