using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Multi-slot Checkpoint Save Data Manager (up to 10 save slots per Difficulty Mode):
/// - Triggered by the SAVE GAME button in Pause Menu (ESC) — saves at the latest activated Checkpoint
///   (or player's current position if no Checkpoint has been activated yet in this map).
/// - Also supports Load Data UI per Difficulty (Easy / Hard), showing newest save first + up to 10 history saves.
/// </summary>
public class RunSaveManager : MonoBehaviour
{
    public const int MaxSlotsPerMode = 10;
    private const string PrefKeySlots = "KOD_SaveSlotsList_v2";

    [Serializable]
    public class SavedRunData
    {
        public string slotId;
        public string savedAt;
        public bool hasSave;
        public string sceneName;
        public int difficulty;
        public float playerX;
        public float playerY;
        public bool savedAtCheckpoint;
        public float currentHp;
        public int gold;
        public int cellsThisRun;
        public int kills;
        public int depth;
        public int brutalityLv;
        public int tacticsLv;
        public int survivalLv;
        public List<int> mutations = new List<int>();
        public bool hasElementalCoating;
        public List<int> cursedIds = new List<int>();
        public List<int> cursedLevels = new List<int>();
        public bool hasCheckpoint;
        public string cpScene;
        public float cpX;
        public float cpY;
    }

    [Serializable]
    private class SaveSlotsWrapper
    {
        public List<SavedRunData> slots = new List<SavedRunData>();
    }

    private static RunSaveManager instance;
    private static SavedRunData pendingRestoreData;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInit()
    {
        if (instance == null)
        {
            var go = new GameObject("RunSaveManager");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<RunSaveManager>();
        }
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (pendingRestoreData != null && instance != null && IsPlayableMap(scene.name))
        {
            instance.StartCoroutine(instance.ApplyPendingPlayerRestore(pendingRestoreData));
            pendingRestoreData = null;
        }
    }

    public static bool IsPlayableMap(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;
        string norm = sceneName.ToLowerInvariant().Replace(" ", "");
        return norm == "map1" || norm == "map2" || norm == "map3";
    }

    private static SaveSlotsWrapper LoadAllWrapper()
    {
        string json = PlayerPrefs.GetString(PrefKeySlots, "");
        if (string.IsNullOrEmpty(json)) return new SaveSlotsWrapper();
        try
        {
            var w = JsonUtility.FromJson<SaveSlotsWrapper>(json);
            if (w == null || w.slots == null) return new SaveSlotsWrapper();
            return w;
        }
        catch
        {
            return new SaveSlotsWrapper();
        }
    }

    private static void PersistWrapper(SaveSlotsWrapper wrapper)
    {
        PlayerPrefs.SetString(PrefKeySlots, JsonUtility.ToJson(wrapper));
        PlayerPrefs.Save();
    }

    public static List<SavedRunData> GetSlotsForDifficulty(DifficultyMode mode)
    {
        var all = LoadAllWrapper().slots;
        var filtered = new List<SavedRunData>();
        int targetDiff = (int)mode;
        for (int i = 0; i < all.Count; i++)
        {
            var s = all[i];
            if (s != null && s.hasSave && s.difficulty == targetDiff && IsPlayableMap(s.sceneName))
                filtered.Add(s);
        }
        return filtered;
    }

    public static int GetSlotCount(DifficultyMode mode) => GetSlotsForDifficulty(mode).Count;

    public static bool HasSavedRun() => LoadAllWrapper().slots.Count > 0;

    public static SavedRunData LoadData()
    {
        var all = LoadAllWrapper().slots;
        return all.Count > 0 ? all[0] : null;
    }

    public static void ClearSave()
    {
        pendingRestoreData = null;
    }

    public static void DeleteSlot(string slotId)
    {
        if (string.IsNullOrEmpty(slotId)) return;
        var wrapper = LoadAllWrapper();
        wrapper.slots.RemoveAll(s => s == null || s.slotId == slotId);
        PersistWrapper(wrapper);
    }

    /// <summary>
    /// Saves the current run at the latest activated Checkpoint (or current player position if none yet)
    /// into the Load Data history (newest first, up to 10 saves per Difficulty Mode).
    /// Returns true on success and outputs whether a Checkpoint position was used.
    /// </summary>
    public static bool SaveAtLatestCheckpoint(out bool usedCheckpoint)
    {
        usedCheckpoint = false;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !IsPlayableMap(scene.name)) return false;

        var player = FindAnyObjectByType<Player>();
        if (player == null || player.CurrentHp <= 0f) return false;

        Vector3 savePos = player.transform.position;
        if (CheckpointManager.TryGetCheckpoint(scene.name, out Vector3 cpPos))
        {
            savePos = cpPos;
            usedCheckpoint = true;
        }

        var rm = RunManager.Existing;
        var entry = new SavedRunData
        {
            slotId = Guid.NewGuid().ToString("N").Substring(0, 10),
            savedAt = DateTime.Now.ToString("dd/MM HH:mm:ss"),
            hasSave = true,
            sceneName = scene.name,
            difficulty = (int)GameDifficulty.Current,
            playerX = savePos.x,
            playerY = savePos.y,
            savedAtCheckpoint = usedCheckpoint,
            currentHp = player.CurrentHp,
            gold = rm != null ? rm.Gold : 0,
            cellsThisRun = rm != null ? rm.CellsThisRun : 0,
            kills = rm != null ? rm.Kills : 0,
            depth = rm != null ? rm.Depth : 1,
            brutalityLv = ScrollUpgradeUI.BrutalityLevel,
            tacticsLv = ScrollUpgradeUI.TacticsLevel,
            survivalLv = ScrollUpgradeUI.SurvivalLevel,
            hasElementalCoating = MutationSystem.HasElementalCoating,
            hasCheckpoint = usedCheckpoint,
            cpScene = usedCheckpoint ? scene.name : "",
            cpX = usedCheckpoint ? savePos.x : 0f,
            cpY = usedCheckpoint ? savePos.y : 0f
        };

        foreach (var m in MutationSystem.ActiveMutations)
            entry.mutations.Add((int)m);

        foreach (var kv in CursedPassiveSystem.ActiveSkills)
        {
            if (kv.Value > 0)
            {
                entry.cursedIds.Add((int)kv.Key);
                entry.cursedLevels.Add(kv.Value);
            }
        }

        var wrapper = LoadAllWrapper();
        // Insert newest save at the very top
        wrapper.slots.Insert(0, entry);

        // Enforce maximum 10 saves per Difficulty Mode
        int countForMode = 0;
        for (int i = 0; i < wrapper.slots.Count; i++)
        {
            if (wrapper.slots[i].difficulty == entry.difficulty)
            {
                countForMode++;
                if (countForMode > MaxSlotsPerMode)
                {
                    wrapper.slots.RemoveAt(i);
                    i--;
                }
            }
        }

        PersistWrapper(wrapper);
        return true;
    }

    /// <summary>Backwards-compatible helper used when exiting via PauseMenu.</summary>
    public static void SaveCurrentRun()
    {
        SaveAtLatestCheckpoint(out _);
    }

    public static bool LoadSlot(SavedRunData data)
    {
        if (data == null || !data.hasSave || !IsPlayableMap(data.sceneName))
            return false;

        GameDifficulty.SetMode((DifficultyMode)data.difficulty);
        ScrollUpgradeUI.RestoreRunStats(data.brutalityLv, data.tacticsLv, data.survivalLv);

        MutationSystem.ResetRun();
        if (data.mutations != null)
        {
            foreach (int m in data.mutations)
                MutationSystem.AddMutation((MutationType)m);
        }
        if (data.hasElementalCoating)
            MutationSystem.EnableElementalCoating();

        CursedPassiveSystem.ResetAll();
        if (data.cursedIds != null && data.cursedLevels != null)
        {
            int count = Mathf.Min(data.cursedIds.Count, data.cursedLevels.Count);
            for (int i = 0; i < count; i++)
                CursedPassiveSystem.RestoreSkillLevel((CursedSkillId)data.cursedIds[i], data.cursedLevels[i]);
        }

        CurseSystem.ResetCurse();
        RunManager.Get().RestoreState(data.depth, data.cellsThisRun, data.gold, data.kills);

        CheckpointManager.Clear();
        if (data.hasCheckpoint && !string.IsNullOrEmpty(data.cpScene))
            CheckpointManager.SetCheckpoint(data.cpScene, new Vector3(data.cpX, data.cpY, 0f));

        pendingRestoreData = data;
        Time.timeScale = 1f;
        SceneTransition.Load(data.sceneName);
        return true;
    }

    public static bool ResumeSavedRun()
    {
        var latest = LoadData();
        return latest != null && LoadSlot(latest);
    }

    private IEnumerator ApplyPendingPlayerRestore(SavedRunData data)
    {
        yield return null;
        yield return null;

        var player = FindAnyObjectByType<Player>();
        if (player != null)
        {
            player.RestoreSavedState(new Vector3(data.playerX, data.playerY, 0f), data.currentHp);
        }
    }
}
