#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Automatically replaces all legacy enemies in Map 2 with LuizMelo's "Monsters Creatures Fantasy"
/// (Skeleton, Goblin, Mushroom, and aerial Flying Eye) directly in Edit Mode when Map 2 is open.
/// </summary>
[InitializeOnLoad]
public static class Map2MonstersBuilder
{
    static Map2MonstersBuilder()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += TryAutoBuildIfMap2;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        TryAutoBuildIfMap2();
    }

    private static void TryAutoBuildIfMap2()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!Map2MonstersSpawner.IsMap2Scene(scene)) return;

        // NEVER overwrite or move existing Map2FantasyMonster positions that the user arranged!
        var existingGround = Object.FindObjectsByType<Map2FantasyMonster>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (existingGround.Length > 0)
        {
            // Only add Flying Eyes if none exist yet, preserving 100% of existing monster positions
            var existingFly = Object.FindObjectsByType<Map2FlyingEye>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (existingFly.Length == 0)
            {
                AddFlyingEyesOnly(existingGround, log: true);
            }
            return;
        }

        if (GameObject.Find(Map2MonstersSpawner.ContainerName) != null) return;
        BuildInOpenScene(log: true);
    }

    [MenuItem("Tools/Knight2D/Add Flying Eyes to Map 2 (Keep Existing Monsters)")]
    public static void MenuAddFlyingEyesOnly()
    {
        var existingGround = Object.FindObjectsByType<Map2FantasyMonster>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        AddFlyingEyesOnly(existingGround, log: true);
    }

    public static void AddFlyingEyesOnly(Map2FantasyMonster[] groundMonsters, bool log)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        var container = GameObject.Find("Map2_FlyingEyes");
        if (container == null)
        {
            container = new GameObject("Map2_FlyingEyes");
            Undo.RegisterCreatedObjectUndo(container, "Create Map2_FlyingEyes");
        }

        var positions = new System.Collections.Generic.List<Vector3>();
        if (groundMonsters != null && groundMonsters.Length > 0)
        {
            var sorted = new System.Collections.Generic.List<Map2FantasyMonster>(groundMonsters);
            sorted.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));

            // Place a Flying Eye hovering ~4.6 units in the air above every 2nd ground monster
            for (int i = 0; i < sorted.Count; i += 2)
            {
                Vector3 p = sorted[i].transform.position;
                positions.Add(new Vector3(p.x + 2.0f, p.y + 4.8f, 0f));
            }
        }
        else
        {
            // Fallback evenly spaced aerial positions across Map 2
            for (float x = -50f; x <= 140f; x += 28f)
                positions.Add(new Vector3(x, 6f, 0f));
        }

        for (int i = 0; i < positions.Count; i++)
        {
            var go = new GameObject($"FlyingEye_{i + 1}");
            Undo.RegisterCreatedObjectUndo(go, "Add Flying Eye");
            go.transform.SetParent(container.transform, false);
            go.transform.position = positions[i];
            go.AddComponent<Map2FlyingEye>();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        SceneView.RepaintAll();
        if (log)
            Debug.Log($"[Map2MonstersBuilder] Added {positions.Count} Flying Eye(s) in the sky across '{scene.name}' while keeping ALL existing monster positions intact! Press Ctrl+S to save.");
    }

    [MenuItem("Tools/Knight2D/Replace Map 2 Enemies with Fantasy Monsters")]
    public static void MenuReplaceMap2Enemies()
    {
        BuildInOpenScene(log: true);
    }

    public static void BuildInOpenScene(bool log)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        int spawned = Map2MonstersSpawner.ReplaceAllMap2Enemies(allowDestroyImmediate: true);
        EditorSceneManager.MarkSceneDirty(scene);
        SceneView.RepaintAll();

        if (log)
            Debug.Log($"[Map2MonstersBuilder] Removed legacy Map 2 enemies and placed {spawned} Monsters Creatures Fantasy enemies (Skeleton, Goblin, Mushroom, Flying Eye) evenly across '{scene.name}'. Press Ctrl+S to save!");
    }
}
#endif
