#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Batch-safe checks for the final Map1 Frost Guardian encounter.</summary>
public static class FrostGuardianValidation
{
    public static void Run()
    {
        AssertFrameCount("Boss/FrostGuardian/idle", 6);
        AssertFrameCount("Boss/FrostGuardian/walk", 10);
        AssertFrameCount("Boss/FrostGuardian/1_atk", 14);
        AssertFrameCount("Boss/FrostGuardian/take_hit", 7);
        AssertFrameCount("Boss/FrostGuardian/death", 16);
        AssertFrameCount("Boss/IceFX/frost-nova", 52);
        AssertFrameCount("Boss/IceFX/ice-spikes", 46);
        AssertFrameCount("Boss/IceFX/icicle-fall", 40);
        AssertFrameCount("Boss/IceFX/blizzard-vortex", 30);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Boos.prefab");
        Require(prefab != null, "Boos.prefab is missing");
        Require(prefab.GetComponent<PatrolBoss>() != null, "Boos.prefab has no PatrolBoss");
        Require(prefab.GetComponent<FrostGuardianAnimator>() != null, "Boos.prefab has no FrostGuardianAnimator");
        Require(prefab.GetComponent<FrostGuardianIceSkills>() != null, "Boos.prefab has no FrostGuardianIceSkills");
        Require(prefab.GetComponent<SpriteRenderer>()?.sprite != null, "Frost Guardian preview sprite is missing");
        Require(prefab.GetComponent<Animator>() == null || !prefab.GetComponent<Animator>().enabled,
            "Legacy boss Animator must be disabled");

        EditorSceneManager.OpenScene("Assets/Scenes/map 1.unity", OpenSceneMode.Single);
        PatrolBoss sceneBoss = UnityEngine.Object.FindAnyObjectByType<PatrolBoss>();
        Require(sceneBoss != null, "Map1 final boss instance is missing");
        Require(Mathf.Abs(sceneBoss.transform.position.x - 313f) < 0.01f &&
                Mathf.Abs(sceneBoss.transform.position.y - 22.8f) < 0.01f,
            $"Map1 boss moved unexpectedly: {sceneBoss.transform.position}");

        var hudObject = new GameObject("FrostGuardianHUDValidation");
        var hud = hudObject.AddComponent<ProCombatHUD>();
        hud.BuildHUDForEditor();
        Transform bar = hudObject.transform.Find("BossHealthBar");
        Require(bar != null, "Boss health bar was not built");
        var rect = bar.GetComponent<RectTransform>();
        Require(rect != null && rect.anchorMin == new Vector2(1f, 0f), "Boss health bar is not bottom-right anchored");
        Transform fill = bar.Find("BossHpBg/BossHp");
        Require(fill != null && fill.GetComponent<Image>()?.sprite != null, "Health Bar asset is not bound to the boss fill");
        Require(fill.GetComponent<RectTransform>().rect.width >= 580f, "Boss health bar is not long enough");
        UnityEngine.Object.DestroyImmediate(hudObject);

        Debug.Log("[FrostGuardianValidation] PASS — 53 boss frames, 168 PixelFX frames, reverse-spawn component, four skills, long bottom-right HUD, Map1 boss position unchanged.");
    }

    private static void AssertFrameCount(string path, int expected)
    {
        int actual = Resources.LoadAll<Sprite>(path).Length;
        Require(actual == expected, $"{path}: expected {expected} sprites, found {actual}");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("[FrostGuardianValidation] " + message);
    }
}
#endif
