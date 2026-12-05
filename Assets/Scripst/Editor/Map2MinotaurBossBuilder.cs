#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Places the Map 2 Minotaur Boss directly on Scene View at the open boss arena at the end of Map 2,
/// without touching any existing monsters or modifying .unity files externally.
/// </summary>
[InitializeOnLoad]
public static class Map2MinotaurBossBuilder
{
    static Map2MinotaurBossBuilder()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += TryAutoPlaceInMap2;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        TryAutoPlaceInMap2();
    }

    private static void TryAutoPlaceInMap2()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!Map2MonstersSpawner.IsMap2Scene(scene)) return;

        if (Object.FindAnyObjectByType<Map2MinotaurBoss>() != null) return;
        PlaceBossInOpenScene(log: true);
    }

    [MenuItem("Tools/Knight2D/Place Minotaur Boss in Map 2 Arena")]
    public static void MenuPlaceMinotaurBoss()
    {
        PlaceBossInOpenScene(log: true);
    }

    public static void PlaceBossInOpenScene(bool log)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        var existing = Object.FindAnyObjectByType<Map2MinotaurBoss>();
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            if (log) Debug.Log("[Map2MinotaurBossBuilder] Minotaur Boss already exists in scene.");
            return;
        }

        // Find the rightmost open flat arena floor in Map 2 (near the end before the right wall)
        Vector3 arenaPos = FindRightmostArenaFloor();

        var bossGo = new GameObject("Map2_MinotaurBoss");
        Undo.RegisterCreatedObjectUndo(bossGo, "Create Map2 Minotaur Boss");
        bossGo.transform.position = arenaPos;

        var boss = bossGo.AddComponent<Map2MinotaurBoss>();

        // Wire up Key_0.prefab if present so defeating Minotaur drops the exact Map Key prefab!
        var keyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Key_0.prefab");
        if (keyPrefab != null)
        {
            boss.SetKeyPrefab(keyPrefab);
            EditorUtility.SetDirty(boss);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        SceneView.RepaintAll();
        Selection.activeGameObject = bossGo;

        if (log)
            Debug.Log($"[Map2MinotaurBossBuilder] Placed Minotaur Boss at {arenaPos} in '{scene.name}'. You can adjust its position and press Ctrl+S to save!");
    }

    private static Vector3 FindRightmostArenaFloor()
    {
        float maxX = 160f, minY = -20f, maxY = 30f;
        bool hasBounds = false;
        var tilemaps = Object.FindObjectsByType<TilemapRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var tr in tilemaps)
        {
            if (tr == null) continue;
            Bounds b = tr.bounds;
            if (b.size.sqrMagnitude < 1f) continue;
            if (!hasBounds)
            {
                maxX = b.max.x; minY = b.min.y; maxY = b.max.y;
                hasBounds = true;
            }
            else
            {
                if (b.max.x > maxX) maxX = b.max.x;
                if (b.min.y < minY) minY = b.min.y;
                if (b.max.y > maxY) maxY = b.max.y;
            }
        }

        // Scan inward from the rightmost edge to find the open flat ground floor with >= 6u headroom
        for (float x = maxX - 6f; x >= maxX - 55f; x -= 2f)
        {
            var hits = Physics2D.RaycastAll(new Vector2(x, maxY + 4f), Vector2.down, (maxY - minY) + 16f);
            // Check from LOWEST solid floor upward (the bottom open arena shown in the screenshot)
            System.Array.Sort(hits, (a, b) => b.distance.CompareTo(a.distance));
            foreach (var h in hits)
            {
                var c = h.collider;
                if (c == null || c.isTrigger) continue;
                if (c.GetComponentInParent<Player>() != null) continue;
                if (c.CompareTag("checkroi")) continue;

                // Ensure at least 5.5 units of vertical headroom for the towering Minotaur Boss
                var head = Physics2D.Raycast(h.point + Vector2.up * 0.4f, Vector2.up, 5.5f);
                if (head.collider != null && !head.collider.isTrigger && head.collider.GetComponentInParent<Player>() == null)
                    continue;

                return new Vector3(h.point.x, h.point.y + 0.02f, 0f);
            }
        }

        return new Vector3(148f, -12f, 0f);
    }
}
#endif
