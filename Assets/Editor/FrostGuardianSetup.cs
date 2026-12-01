#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>One-shot importer/prefab setup for the Map1 Frost Guardian.</summary>
public static class FrostGuardianSetup
{
    private const string PrefabPath = "Assets/Prefabs/Boos.prefab";

    [MenuItem("Tools/Knight2D/Setup Frost Guardian Boss")]
    public static void Run()
    {
        ConfigureTextureFolder("Assets/Resources/Boss/FrostGuardian", 32f);
        ConfigureTextureFolder("Assets/Resources/Boss/IceFX", 32f);
        ConfigureTextureFolder("Assets/Resources/UI/BossHealthBar", 16f);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        ConfigurePrefab();
        AssetDatabase.SaveAssets();
        Debug.Log("[FrostGuardianSetup] Imported boss/UI/VFX sprites and upgraded Boos.prefab without changing Map1 layout.");
    }

    private static void ConfigureTextureFolder(string root, float pixelsPerUnit)
    {
        string absoluteRoot = Path.GetFullPath(root);
        if (!Directory.Exists(absoluteRoot)) return;

        foreach (string absolutePath in Directory.GetFiles(absoluteRoot, "*.png", SearchOption.AllDirectories))
        {
            string normalized = absolutePath.Replace('\\', '/');
            int assetsIndex = normalized.IndexOf("/Assets/", StringComparison.OrdinalIgnoreCase);
            if (assetsIndex < 0) continue;
            string assetPath = normalized.Substring(assetsIndex + 1);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) continue;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
    }

    private static void ConfigurePrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var spriteRenderer = root.GetComponent<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                spriteRenderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                    "Assets/Resources/Boss/FrostGuardian/idle/idle_1.png");
                spriteRenderer.sortingOrder = 6;
                spriteRenderer.color = Color.white;
            }

            var legacyAnimator = root.GetComponent<Animator>();
            if (legacyAnimator != null) legacyAnimator.enabled = false;
            if (root.GetComponent<FrostGuardianAnimator>() == null) root.AddComponent<FrostGuardianAnimator>();
            if (root.GetComponent<FrostGuardianIceSkills>() == null) root.AddComponent<FrostGuardianIceSkills>();

            var collider = root.GetComponent<BoxCollider2D>();
            if (collider != null)
            {
                collider.offset = new Vector2(0f, -0.35f);
                collider.size = new Vector2(1.75f, 2.7f);
            }

            Transform attackPoint = root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == "attackPoint");
            if (attackPoint != null) attackPoint.localPosition = new Vector3(-1.35f, -0.25f, 0f);
            Transform checkPoint = root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == "CheckPonts");
            if (checkPoint != null) checkPoint.localPosition = new Vector3(-0.65f, -1.72f, 0f);
            Transform legacyBar = root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == "HpBar");
            if (legacyBar != null) legacyBar.gameObject.SetActive(false);

            var boss = root.GetComponent<PatrolBoss>();
            if (boss != null)
            {
                var serializedBoss = new SerializedObject(boss);
                serializedBoss.FindProperty("attackRange").floatValue = 12f;
                serializedBoss.FindProperty("retrieveDistance").floatValue = 3.1f;
                serializedBoss.FindProperty("chaseSpeed").floatValue = 3.4f;
                serializedBoss.FindProperty("attackRadius").floatValue = 1.75f;
                serializedBoss.FindProperty("damageE").floatValue = 6f;
                serializedBoss.FindProperty("maxHealth").floatValue = 450f;
                serializedBoss.FindProperty("bossTitle").stringValue = "FROST GUARDIAN";
                serializedBoss.FindProperty("awakeningDistance").floatValue = 14f;
                serializedBoss.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
#endif
