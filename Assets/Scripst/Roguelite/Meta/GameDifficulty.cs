using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum DifficultyMode
{
    Easy = 0,
    Hard = 1
}

/// <summary>
/// Manages Easy (default current balance) vs Hard (Nightmare) mode:
/// - Hard Mode spawns extra reinforcement enemies on Map 1 & Map 2,
///   boosts enemy/boss HP (+35%), damage (+35%), movement speed (+22%),
///   speeds up enemy/boss attacks & skills (-32% cooldown), and rewards +30% Gold/Cells.
/// </summary>
public static class GameDifficulty
{
    private const string PrefKey = "KOD_DifficultyMode";

    public static DifficultyMode Current { get; private set; } = DifficultyMode.Easy;
    public static bool IsHard => Current == DifficultyMode.Hard;

    public static float EnemyHpMult => IsHard ? 1.35f : 1.0f;
    public static float EnemyDamageMult => IsHard ? 1.35f : 1.0f;
    public static float EnemySpeedMult => IsHard ? 1.22f : 1.0f;
    public static float EnemyCooldownMult => IsHard ? 0.68f : 1.0f;
    public static float RewardMult => IsHard ? 1.30f : 1.0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadSaved()
    {
        Current = (DifficultyMode)PlayerPrefs.GetInt(PrefKey, 0);
    }

    public static void SetMode(DifficultyMode mode)
    {
        Current = mode;
        PlayerPrefs.SetInt(PrefKey, (int)mode);
        PlayerPrefs.Save();
    }

    public static string GetLocalizedName(DifficultyMode mode, bool vi)
    {
        if (mode == DifficultyMode.Hard) return vi ? "KHÓ" : "HARD";
        return vi ? "DỄ" : "EASY";
    }
}

/// <summary>
/// Automatically spawns extra reinforcement enemies in Hard Mode on Map 1 & Map 2
/// without modifying any .unity scene files.
/// </summary>
public class HardModeReinforcementSpawner : MonoBehaviour
{
    private static HardModeReinforcementSpawner instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (instance == null)
        {
            var go = new GameObject("HardModeReinforcementSpawner");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HardModeReinforcementSpawner>();
        }
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        instance.TrySpawnForScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (instance != null) instance.TrySpawnForScene(scene);
    }

    private void TrySpawnForScene(Scene scene)
    {
        if (!GameDifficulty.IsHard || !scene.IsValid() || !scene.isLoaded) return;
        string norm = scene.name.ToLowerInvariant().Replace(" ", "");
        if (norm == "map1" || norm == "map2")
            StartCoroutine(SpawnExtraEnemiesDelayed(norm));
    }

    private IEnumerator SpawnExtraEnemiesDelayed(string mapNorm)
    {
        // Wait briefly so scene spawners (like Map2MonstersSpawner) finish spawning base enemies first
        yield return new WaitForSeconds(0.45f);
        if (!GameDifficulty.IsHard) yield break;

        if (mapNorm == "map1")
        {
            var enemies = Object.FindObjectsByType<PatrolEnemy1>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int spawned = 0;
            for (int i = 0; i < enemies.Length && spawned < 6; i += 2)
            {
                var src = enemies[i];
                if (src == null || !src.gameObject.activeInHierarchy) continue;
                var clone = Instantiate(src.gameObject, src.transform.position + new Vector3(2.2f, 0.25f, 0f), src.transform.rotation);
                clone.name = src.gameObject.name + "_HardReinforcement";
                spawned++;
            }
        }
        else if (mapNorm == "map2")
        {
            var monsters = Object.FindObjectsByType<Map2FantasyMonster>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int spawned = 0;
            for (int i = 0; i < monsters.Length && spawned < 5; i += 2)
            {
                var src = monsters[i];
                if (src == null || !src.gameObject.activeInHierarchy) continue;
                var clone = Instantiate(src.gameObject, src.transform.position + new Vector3(2.4f, 0.2f, 0f), src.transform.rotation);
                clone.name = src.gameObject.name + "_HardReinforcement";
                spawned++;
            }

            var eyes = Object.FindObjectsByType<Map2FlyingEye>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int eyesSpawned = 0;
            for (int i = 0; i < eyes.Length && eyesSpawned < 3; i += 2)
            {
                var src = eyes[i];
                if (src == null || !src.gameObject.activeInHierarchy) continue;
                var clone = Instantiate(src.gameObject, src.transform.position + new Vector3(2.6f, 0.8f, 0f), src.transform.rotation);
                clone.name = src.gameObject.name + "_HardReinforcement";
                eyesSpawned++;
            }
        }
    }
}
