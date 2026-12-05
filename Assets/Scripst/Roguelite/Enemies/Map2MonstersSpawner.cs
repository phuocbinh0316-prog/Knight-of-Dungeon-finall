using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Shared Map 2 Monster Populator (used by both Edit Mode Builder and Runtime fallback).
/// - Removes all legacy enemies in Map 2.
/// - Scans all walkable ground surfaces across the entire Map 2.
/// - Evenly distributes Skeleton, Goblin, Mushroom on platforms and Flying Eye in the air above.
/// </summary>
public static class Map2MonstersSpawner
{
    public const string ContainerName = "Map2_FantasyMonsters";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitRuntime()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryPopulateRuntime(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryPopulateRuntime(scene);
    }

    public static bool IsMap2Scene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return false;
        string lower = scene.name.ToLowerInvariant().Replace(" ", "");
        return lower == "map2";
    }

    private static void TryPopulateRuntime(Scene scene)
    {
        if (!IsMap2Scene(scene)) return;

        // If already populated with Fantasy Monsters in Edit Mode, only clean up any stray legacy enemies
        if (Object.FindObjectsByType<Map2FantasyMonster>(FindObjectsSortMode.None).Length > 0 ||
            Object.FindObjectsByType<Map2FlyingEye>(FindObjectsSortMode.None).Length > 0)
        {
            RemoveLegacyEnemies(allowDestroyImmediate: false);
            return;
        }

        ReplaceAllMap2Enemies(allowDestroyImmediate: false);
    }

    public static int RemoveLegacyEnemies(bool allowDestroyImmediate)
    {
        var toRemove = new HashSet<GameObject>();

        foreach (var e in Object.FindObjectsByType<PatrolEnemy1>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (e != null) toRemove.Add(e.gameObject);
        foreach (var b in Object.FindObjectsByType<PatrolBoss>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (b != null) toRemove.Add(b.gameObject);
        foreach (var r in Object.FindObjectsByType<RangedEnemy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r != null) toRemove.Add(r.gameObject);
        foreach (var re in Object.FindObjectsByType<Map2ReaperElite>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (re != null) toRemove.Add(re.gameObject);
        foreach (var el in Object.FindObjectsByType<EliteEnemy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (el != null) toRemove.Add(el.gameObject);

        // Also check any GameObject tagged "Enemy" that isn't one of our new Map 2 monsters
        try
        {
            foreach (var go in GameObject.FindGameObjectsWithTag("Enemy"))
            {
                if (go == null) continue;
                if (go.GetComponentInParent<Map2FantasyMonster>() != null) continue;
                if (go.GetComponentInParent<Map2FlyingEye>() != null) continue;
                if (go.GetComponentInParent<Map2MinotaurBoss>() != null) continue;
                if (go.GetComponentInParent<Player>() != null) continue;
                toRemove.Add(go);
            }
        }
        catch { }

        int count = 0;
        foreach (var go in toRemove)
        {
            if (go == null) continue;
            count++;
            if (allowDestroyImmediate) Object.DestroyImmediate(go);
            else Object.Destroy(go);
        }
        return count;
    }

    public static int ReplaceAllMap2Enemies(bool allowDestroyImmediate)
    {
        RemoveLegacyEnemies(allowDestroyImmediate);

        // Remove previous container if rebuilding
        var oldContainer = GameObject.Find(ContainerName);
        if (oldContainer != null)
        {
            if (allowDestroyImmediate) Object.DestroyImmediate(oldContainer);
            else Object.Destroy(oldContainer);
        }

        // Compute Map 2 horizontal and vertical bounds from Tilemaps
        float minX = -85f, maxX = 185f, minY = -20f, maxY = 38f;
        bool hasBounds = false;
        var tilemaps = Object.FindObjectsByType<TilemapRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var tr in tilemaps)
        {
            if (tr == null) continue;
            Bounds b = tr.bounds;
            if (b.size.sqrMagnitude < 1f) continue;
            if (!hasBounds)
            {
                minX = b.min.x; maxX = b.max.x;
                minY = b.min.y; maxY = b.max.y;
                hasBounds = true;
            }
            else
            {
                if (b.min.x < minX) minX = b.min.x;
                if (b.max.x > maxX) maxX = b.max.x;
                if (b.min.y < minY) minY = b.min.y;
                if (b.max.y > maxY) maxY = b.max.y;
            }
        }

        var player = Object.FindAnyObjectByType<Player>();
        Vector2 playerPos = player != null ? (Vector2)player.transform.position : new Vector2(9999f, 9999f);

        // Scan across entire map X range to find valid ground surfaces
        var groundSpots = new List<Vector2>();
        float stepX = 10.5f;
        float lastPlacedX = -9999f;

        for (float x = minX + 4f; x <= maxX - 4f; x += 2.5f)
        {
            if (x - lastPlacedX < stepX) continue;

            // Cast downward from above maxY to find the top walkable surface at this X
            var hits = Physics2D.RaycastAll(new Vector2(x, maxY + 6f), Vector2.down, (maxY - minY) + 18f);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (var h in hits)
            {
                var c = h.collider;
                if (c == null || c.isTrigger) continue;
                if (c.GetComponentInParent<Player>() != null) continue;
                if (c.CompareTag("checkroi")) continue;

                // Ensure there is open headroom above the floor (at least 2.4 units)
                var headHit = Physics2D.Raycast(h.point + Vector2.up * 0.25f, Vector2.up, 2.4f);
                if (headHit.collider != null && !headHit.collider.isTrigger && headHit.collider.GetComponentInParent<Player>() == null)
                    continue;

                // Avoid spawning right on top of Player spawn
                if (Vector2.Distance(h.point, playerPos) < 6.5f)
                    continue;

                // Ensure platform has ground on at least one side (not a tiny 1-tile spike)
                bool leftOk = HasSolidGroundAt(h.point + new Vector2(-1.0f, 0.4f));
                bool rightOk = HasSolidGroundAt(h.point + new Vector2(1.0f, 0.4f));
                if (!leftOk && !rightOk) continue;

                groundSpots.Add(h.point);
                lastPlacedX = x;
                break;
            }
        }

        var container = new GameObject(ContainerName);
        int spawned = 0;

        // 1. Evenly distribute Skeleton, Goblin, Mushroom across all ground spots
        FantasyMonsterKind[] cycle = { FantasyMonsterKind.Skeleton, FantasyMonsterKind.Goblin, FantasyMonsterKind.Mushroom };
        for (int i = 0; i < groundSpots.Count; i++)
        {
            var kind = cycle[i % cycle.Length];
            var pos = groundSpots[i];

            var go = new GameObject($"{kind}_{i + 1}");
            go.transform.SetParent(container.transform, false);
            go.transform.position = new Vector3(pos.x, pos.y + 0.02f, 0f);

            var monster = go.AddComponent<Map2FantasyMonster>();
            monster.monsterKind = kind;
            monster.ConfigureStatsByKind();
            spawned++;
        }

        // 2. Evenly distribute Flying Eye monsters hovering in the air above every 2nd ground spot
        int flyIndex = 0;
        for (int i = 1; i < groundSpots.Count; i += 2)
        {
            var gPos = groundSpots[i];
            float hoverY = gPos.y + 4.4f;

            // Check sky clearance so Flying Eye doesn't spawn inside a ceiling
            var ceilHit = Physics2D.Raycast(gPos + Vector2.up * 0.5f, Vector2.up, 5.2f);
            if (ceilHit.collider != null && !ceilHit.collider.isTrigger && ceilHit.collider.GetComponentInParent<Player>() == null)
            {
                hoverY = Mathf.Min(hoverY, ceilHit.point.y - 1.2f);
                if (hoverY < gPos.y + 2.4f) continue;
            }

            flyIndex++;
            var go = new GameObject($"FlyingEye_{flyIndex}");
            go.transform.SetParent(container.transform, false);
            go.transform.position = new Vector3(gPos.x, hoverY, 0f);
            go.AddComponent<Map2FlyingEye>();
            spawned++;
        }

        return spawned;
    }

    private static bool HasSolidGroundAt(Vector2 origin)
    {
        var hits = Physics2D.RaycastAll(origin, Vector2.down, 1.0f);
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null || c.isTrigger) continue;
            if (c.GetComponentInParent<Player>() != null) continue;
            if (c.CompareTag("checkroi")) continue;
            return true;
        }
        return false;
    }
}
