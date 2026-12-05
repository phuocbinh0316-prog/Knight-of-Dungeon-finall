#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Places 3 Angel Stone Checkpoint Statues evenly across Map 2 (early-mid, mid-late, and pre-Boss arena)
/// directly on Scene View (Edit Mode), without touching any existing monsters or modifying .unity files externally.
/// </summary>
[InitializeOnLoad]
public static class Map2CheckpointBuilder
{
    static Map2CheckpointBuilder()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += TryAutoAddInMap2;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        TryAutoAddInMap2();
    }

    private static void TryAutoAddInMap2()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!Map2MonstersSpawner.IsMap2Scene(scene)) return;

        var existing = Object.FindObjectsByType<CheckpointStatue>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (existing.Length > 0)
        {
            // Keep ALL user-arranged X positions, match Map 1 scale (1,1,1), and snap flush to the Map 2 floor!
            NormalizeAndSnapExistingCheckpoints(existing, log: false);
            return;
        }

        AddCheckpointsToOpenScene(log: true);
    }

    [MenuItem("Tools/Knight2D/Snap Map 2 Checkpoints to Floor & Match Map 1 Size")]
    public static void MenuSnapAndMatchCheckpoints()
    {
        var existing = Object.FindObjectsByType<CheckpointStatue>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        NormalizeAndSnapExistingCheckpoints(existing, log: true);
    }

    public static void NormalizeAndSnapExistingCheckpoints(CheckpointStatue[] statues, bool log)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || statues == null || statues.Length == 0) return;

        // Match Map 1 Checkpoint_AngelStatue exact scale (1, 1, 1)
        var container = GameObject.Find("Map2_Checkpoints");
        if (container != null && container.transform.localScale != Vector3.one)
        {
            Undo.RecordObject(container.transform, "Normalize Checkpoint Container Scale");
            container.transform.localScale = Vector3.one;
        }

        int updated = 0;
        for (int i = 0; i < statues.Length; i++)
        {
            var st = statues[i];
            if (st == null) continue;
            Transform t = st.transform;
            Vector3 oldPos = t.position;
            Vector3 oldScale = t.localScale;

            // Match Map 1 Checkpoint_AngelStatue exact localScale (1, 1, 1)
            Vector3 newScale = Vector3.one;
            Vector3 newPos = oldPos;

            // Keep exact X that user arranged; snap Y directly onto solid Map 2 floor beneath it
            var hits = Physics2D.RaycastAll(new Vector2(oldPos.x, oldPos.y + 3.0f), Vector2.down, 12.0f);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int h = 0; h < hits.Length; h++)
            {
                var c = hits[h].collider;
                if (c == null || c.isTrigger) continue;
                if (c.transform.IsChildOf(t) || c.transform == t) continue;
                if (c.GetComponentInParent<Player>() != null) continue;
                if (c.GetComponentInParent<Map2FantasyMonster>() != null) continue;
                if (c.GetComponentInParent<Map2MinotaurBoss>() != null) continue;
                if (c.CompareTag("checkroi")) continue;

                // Plant stone pedestal 0.04u firmly into the tile top surface (zero hover gap)
                newPos = new Vector3(oldPos.x, hits[h].point.y - 0.04f, oldPos.z);
                break;
            }

            if ((newPos - oldPos).sqrMagnitude > 0.0001f || (newScale - oldScale).sqrMagnitude > 0.0001f)
            {
                Undo.RecordObject(t, "Match Map 1 Checkpoint Size & Snap Floor");
                t.localScale = newScale;
                t.position = newPos;
                EditorUtility.SetDirty(t);
                updated++;
            }
        }

        if (updated > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            SceneView.RepaintAll();
            if (log)
                Debug.Log($"[Map2CheckpointBuilder] Matched Map 1 size (1,1,1) and snapped {updated} Checkpoint(s) flush onto Map 2 floor (keeping your exact X positions). Press Ctrl+S to save!");
        }
    }

    [MenuItem("Tools/Knight2D/Add Checkpoints to Map 2")]
    public static void MenuAddCheckpoints()
    {
        AddCheckpointsToOpenScene(log: true);
    }

    public static void AddCheckpointsToOpenScene(bool log)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        // Compute Map 2 horizontal/vertical bounds from Tilemaps
        float minX = -85f, maxX = 165f, minY = -20f, maxY = 35f;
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

        Sprite idleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Checkpoint/checkpoint_angel_idle.png");
        if (idleSprite == null)
            idleSprite = Resources.Load<Sprite>("Checkpoint/checkpoint_angel_idle");

        var container = GameObject.Find("Map2_Checkpoints");
        if (container == null)
        {
            container = new GameObject("Map2_Checkpoints");
            Undo.RegisterCreatedObjectUndo(container, "Create Map2_Checkpoints");
        }

        // 3 strategic checkpoints across Map 2: ~30%, ~58%, and ~82% (pre-Boss)
        float[] fractions = { 0.30f, 0.58f, 0.82f };
        int placed = 0;

        for (int i = 0; i < fractions.Length; i++)
        {
            float targetX = Mathf.Lerp(minX, maxX, fractions[i]);
            Vector3 pos = FindFloorNearX(targetX, minY, maxY);

            var go = new GameObject($"Checkpoint_Map2_{i + 1}");
            Undo.RegisterCreatedObjectUndo(go, "Create Map 2 Checkpoint");
            go.transform.SetParent(container.transform, false);
            go.transform.position = pos;
            go.layer = 2; // Ignore Raycast so enemies walk cleanly past

            var sr = go.AddComponent<SpriteRenderer>();
            if (idleSprite != null) sr.sprite = idleSprite;
            sr.sortingOrder = 4;

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.8f, 2.4f);
            col.offset = new Vector2(0f, 1.2f);

            go.AddComponent<CheckpointStatue>();
            placed++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        SceneView.RepaintAll();

        if (log)
            Debug.Log($"[Map2CheckpointBuilder] Placed {placed} Angel Checkpoint Statues across '{scene.name}'. Drag to adjust positions if desired and press Ctrl+S to save!");
    }

    private static Vector3 FindFloorNearX(float startX, float minY, float maxY)
    {
        float[] offsets = { 0f, 2f, -2f, 4f, -4f, 6f, -6f, 8f, -8f };
        for (int k = 0; k < offsets.Length; k++)
        {
            float x = startX + offsets[k];
            var hits = Physics2D.RaycastAll(new Vector2(x, maxY + 4f), Vector2.down, (maxY - minY) + 16f);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                var c = h.collider;
                if (c == null || c.isTrigger) continue;
                if (c.GetComponentInParent<Player>() != null) continue;
                if (c.CompareTag("checkroi")) continue;

                // Ensure open headroom above statue
                var head = Physics2D.Raycast(h.point + Vector2.up * 0.3f, Vector2.up, 2.8f);
                if (head.collider != null && !head.collider.isTrigger && head.collider.GetComponentInParent<Player>() == null)
                    continue;

                return new Vector3(h.point.x, h.point.y + 0.02f, 0f);
            }
        }
        return new Vector3(startX, 0f, 0f);
    }
}
#endif
