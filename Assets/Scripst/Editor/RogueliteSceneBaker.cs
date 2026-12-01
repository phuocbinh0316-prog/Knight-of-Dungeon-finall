using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Knight.Editor
{
    /// <summary>
    /// Công cụ nướng (Bake) toàn bộ yếu tố Roguelite trực tiếp vào Scene (.unity):
    /// - Cửa Hàng Thương Nhân (InRunMerchant) ngay đầu mỗi map cạnh điểm xuất phát Player.
    /// - Rương Kho Báu Vàng (Treasure Chests) trên các bệ nhảy / sàn phẳng.
    /// - Rương Nguyền Rủa Tím (Cursed Chests) trên cao.
    /// - Cuộn Sức Mạnh (Power Scrolls) lơ lửng trên bệ.
    /// - Quái Tinh Anh Địa Ngục (Infernal Elite Demon) to lớn ngầu lòi với Horned Helmet & Lava Greatsword.
    /// - Quái Mini Giáo Binh Địa Ngục (Hellspawn Mini Cultist) với ngọn giáo phát sáng.
    ///
    /// Tất cả xuất hiện 100% TRỰC TIẾP TRONG SCENE VIEW NGAY Ở EDIT MODE TRƯỚC KHI BẤM PLAY!
    /// </summary>
    public static class RogueliteSceneBaker
    {
        private const string RootName = "[Roguelite_Objects]";

        [MenuItem("Roguelite/Bake HUD + Checkpoint + Elites into Active Scene (Safe)", false, 5)]
        public static void BakeVisualsIntoActiveSceneSafe()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogWarning("[RogueliteSceneBaker] Không tìm thấy Scene đang mở.");
                return;
            }

            // 1. Dựng & hiển thị trực tiếp ProCombatHUD_Canvas (HP/Stamina/Coin + Stats + 5 ô Skill) ngay trong Scene View & Game View
            BakeProCombatHudIntoActiveScene(scene);

            // 2. Đặt Tượng Thiên Thần Đá Checkpoint ở giữa map (nếu chưa có)
            PlaceCheckpointInActiveScene();

            // 3. Cập nhật ngoại hình Quái Tinh Anh (và Phù Thủy ở Map 2) hiển thị trực tiếp trong Scene View mà KHÔNG di chuyển vị trí hay đụng Tilemap
            BakeElitesVisualsInActiveScene(scene);

            // 4. Cập nhật nhân vật Player sang Fire Knight hiển thị trực tiếp ngay trong Scene View (Edit Mode)
            BakeFireKnightPlayerInActiveScene();

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"<color=#10B981><b>[Roguelite]</b> Đã hiển thị đầy đủ Fire Knight + HUD + Checkpoint + Quái Tinh Anh trực tiếp vào Scene '{scene.name}' (KHÔNG đụng Tilemap). Hãy bấm Ctrl+S để lưu!</color>");
        }

        private static void BakeFireKnightPlayerInActiveScene()
        {
            var player = Object.FindAnyObjectByType<Player>();
            if (player == null) return;

            var fkIdle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/FireKnight/idle_0.png");
            var sr = player.GetComponent<SpriteRenderer>();
            if (sr != null && fkIdle != null)
            {
                Undo.RecordObject(sr, "Apply Fire Knight Sprite");
                sr.sprite = fkIdle;
                sr.color = Color.white;
            }

            var anim = player.GetComponent<Animator>();
            if (anim != null)
            {
                Undo.RecordObject(anim, "Disable Legacy Animator");
                anim.enabled = false;
            }

            if (player.GetComponent<FireKnightController>() == null)
            {
                Undo.AddComponent<FireKnightController>(player.gameObject);
            }

            EditorUtility.SetDirty(player.gameObject);
        }

        [MenuItem("Roguelite/Bake HUD into Active Scene Only", false, 6)]
        public static void BakeHudMenuOnly()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return;
            BakeProCombatHudIntoActiveScene(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"<color=#10B981><b>[HUD]</b> Đã dựng ProCombatHUD_Canvas trực tiếp vào Scene '{scene.name}'. Bấm Ctrl+S để lưu!</color>");
        }

        private static void BakeProCombatHudIntoActiveScene(Scene scene)
        {
            const string prefabDir = "Assets/Prefabs/Roguelite";
            const string prefabPath = prefabDir + "/ProCombatHUD_Canvas.prefab";
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
            if (!AssetDatabase.IsValidFolder(prefabDir)) AssetDatabase.CreateFolder("Assets/Prefabs", "Roguelite");

            // Xóa HUD cũ nếu đã có trong scene để dựng lại bản mới nhất (tránh trùng)
            var existingHuds = Object.FindObjectsByType<ProCombatHUD>(FindObjectsSortMode.None);
            foreach (var h in existingHuds)
            {
                if (h != null) Undo.DestroyObjectImmediate(h.gameObject);
            }

            var hudGo = new GameObject("ProCombatHUD_Canvas");
            var hud = hudGo.AddComponent<ProCombatHUD>();
            hud.BuildHUDForEditor();

            // Lưu thành Prefab thật trong Project để chứng minh thiết kế và dùng lại cho các map khác
            var prefabAsset = PrefabUtility.SaveAsPrefabAsset(hudGo, prefabPath);
            Object.DestroyImmediate(hudGo);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, scene);
            instance.name = "ProCombatHUD_Canvas";
            var instHud = instance.GetComponent<ProCombatHUD>();
            if (instHud != null) instHud.ConfigureCanvasCamera();
            Undo.RegisterCreatedObjectUndo(instance, "Bake ProCombatHUD into Scene");
            EditorUtility.SetDirty(instance);
        }

        private static void BakeElitesVisualsInActiveScene(Scene scene)
        {
            int tier = DetectTier(scene.name);

            if (tier == 2)
            {
                // Map 2: Quái Tinh Anh là Spectral Soul Reaper (Map2ReaperElite) + Phù Thủy (DarkWitchEnemy)
                var reaperSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Map2Elite/reaper_idle.png");
                var witchSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Map2Witch/witch_idle.png");

                // Đảm bảo có ít nhất 1 Map2ReaperElite hiện hình rõ trong Scene View
                var reapers = Object.FindObjectsByType<Map2ReaperElite>(FindObjectsSortMode.None);
                if (reapers.Length > 0)
                {
                    foreach (var r in reapers)
                    {
                        if (r == null) continue;
                        var oldElite = r.GetComponent<EliteEnemy>();
                        if (oldElite != null) Undo.DestroyObjectImmediate(oldElite);
                        var sr = r.GetComponent<SpriteRenderer>();
                        if (sr != null && reaperSprite != null) { Undo.RecordObject(sr, "Set Reaper Sprite"); sr.sprite = reaperSprite; sr.color = Color.white; }
                        EditorUtility.SetDirty(r.gameObject);
                    }
                }
                else
                {
                    // Chuyển các EliteEnemy cũ trên Map 2 sang Map2ReaperElite
                    var oldElites = Object.FindObjectsByType<EliteEnemy>(FindObjectsSortMode.None);
                    foreach (var oe in oldElites)
                    {
                        if (oe == null) continue;
                        var go = oe.gameObject;
                        Undo.DestroyObjectImmediate(oe);
                        if (go.GetComponent<Map2ReaperElite>() == null) Undo.AddComponent<Map2ReaperElite>(go);
                        go.name = "Map2_Spectral_Reaper_Elite";
                        var sr = go.GetComponent<SpriteRenderer>();
                        if (sr != null && reaperSprite != null) { Undo.RecordObject(sr, "Set Reaper Sprite"); sr.sprite = reaperSprite; sr.color = Color.white; }
                        EditorUtility.SetDirty(go);
                    }
                }

                // Cập nhật hình Phù Thủy (DarkWitchEnemy) cho các RangedEnemy trên Map 2
                var rangedEnemies = Object.FindObjectsByType<RangedEnemy>(FindObjectsSortMode.None);
                foreach (var re in rangedEnemies)
                {
                    if (re == null) continue;
                    if (re.GetComponent<DarkWitchEnemy>() == null) Undo.AddComponent<DarkWitchEnemy>(re.gameObject);
                    var sr = re.GetComponent<SpriteRenderer>();
                    if (sr != null && witchSprite != null) { Undo.RecordObject(sr, "Set Witch Sprite"); sr.sprite = witchSprite; sr.color = Color.white; }
                    EditorUtility.SetDirty(re.gameObject);
                }
            }
            else
            {
                // Map 1 & Map 3: Đảm bảo Quái Tinh Anh Địa Ngục (Infernal_Elite_Demon) có sẵn hình sprite + component EliteEnemy trong Scene View
                var eliteSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/HellElite/hell_idle.png");
                var elites = Object.FindObjectsByType<EliteEnemy>(FindObjectsSortMode.None);
                if (elites.Length == 0)
                {
                    // Nếu chưa có quái nào gắn EliteEnemy, tự chọn con PatrolEnemy1 gần giữa map nhất
                    var enemies = new List<PatrolEnemy1>(Object.FindObjectsByType<PatrolEnemy1>(FindObjectsSortMode.None));
                    if (enemies.Count > 0)
                    {
                        enemies.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
                        var mid = enemies[enemies.Count / 2];
                        if (mid != null)
                        {
                            Undo.AddComponent<EliteEnemy>(mid.gameObject);
                            mid.gameObject.name = "Infernal_Elite_Demon";
                            elites = new[] { mid.GetComponent<EliteEnemy>() };
                        }
                    }
                }

                foreach (var el in elites)
                {
                    if (el == null) continue;
                    var sr = el.GetComponent<SpriteRenderer>();
                    if (sr != null && eliteSprite != null)
                    {
                        Undo.RecordObject(sr, "Set Elite Sprite");
                        sr.sprite = eliteSprite;
                        sr.color = Color.white;
                    }
                    EditorUtility.SetDirty(el.gameObject);
                }
            }
        }

        [MenuItem("Roguelite/Bake Roguelite Elements Into Scenes", false, 10)]
        public static void BakeAllScenes()
        {
            string[] scenePaths = new string[]
            {
                "Assets/Scenes/map 1.unity",
                "Assets/Scenes/map 2.unity",
                "Assets/Scenes/map 3.unity"
            };

            foreach (var path in scenePaths)
            {
                BakeSceneAtPath(path);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("<color=#10B981><b>[RogueliteSceneBaker]</b> Đã nướng hoàn tất toàn bộ yếu tố Roguelite vào map 1, map 2, map 3!</color>");
        }

        [MenuItem("Roguelite/Bake Current Scene Only", false, 11)]
        public static void BakeCurrentScene()
        {
            var active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path))
            {
                Debug.LogWarning("[RogueliteSceneBaker] Scene hiện tại chưa được lưu.");
                return;
            }
            BakeSceneAtPath(active.path);
            AssetDatabase.SaveAssets();
            Debug.Log($"<color=#10B981><b>[RogueliteSceneBaker]</b> Đã nướng thành công vào Scene: {active.name}</color>");
        }

        [MenuItem("Roguelite/Place Checkpoint Statue in Active Scene", false, 12)]
        public static void PlaceCheckpointInActiveScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogWarning("[RogueliteSceneBaker] Không tìm thấy Scene đang mở.");
                return;
            }

            // 1. Tải sprite tượng Checkpoint từ Resources
            var idleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Checkpoint/checkpoint_angel_idle.png");
            if (idleSprite == null)
            {
                Debug.LogError("[RogueliteSceneBaker] Không tìm thấy Assets/Resources/Checkpoint/checkpoint_angel_idle.png!");
                return;
            }

            // 2. Tạo / cập nhật Prefab Checkpoint_AngelStatue.prefab để có thể kéo thả vào mọi Scene
            const string prefabDir = "Assets/Prefabs/Roguelite";
            const string prefabPath = prefabDir + "/Checkpoint_AngelStatue.prefab";
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
            if (!AssetDatabase.IsValidFolder(prefabDir)) AssetDatabase.CreateFolder("Assets/Prefabs", "Roguelite");

            var temp = new GameObject("Checkpoint_AngelStatue");
            temp.layer = 2;
            var sr = temp.AddComponent<SpriteRenderer>();
            sr.sprite = idleSprite;
            sr.color = Color.white;
            sr.sortingOrder = 4;

            var col = temp.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(2.2f, 2.8f);
            col.offset = new Vector2(0f, 1.4f);

            temp.AddComponent<CheckpointStatue>();

            var labelGo = new GameObject("CheckpointLabel");
            labelGo.layer = 2;
            labelGo.transform.SetParent(temp.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 3.25f, 0f);
            var tmp = labelGo.AddComponent<TMPro.TextMeshPro>();
            tmp.text = "CHECKPOINT";
            tmp.fontSize = 3.2f;
            tmp.fontStyle = TMPro.FontStyles.Bold;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = new Color(0.92f, 0.92f, 0.96f, 0.95f);
            tmp.sortingOrder = 25;
            tmp.rectTransform.sizeDelta = new Vector2(6f, 1f);

            var prefabAsset = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
            Object.DestroyImmediate(temp);

            // 3. Nếu Scene đã có sẵn Checkpoint_AngelStatue thì chọn luôn để chỉnh vị trí; ngược lại đặt mới ở giữa map
            var existing = Object.FindAnyObjectByType<CheckpointStatue>();
            GameObject instance;
            if (existing != null)
            {
                instance = existing.gameObject;
                var esr = instance.GetComponent<SpriteRenderer>();
                if (esr != null && esr.sprite == null) esr.sprite = idleSprite;
                Undo.RecordObject(instance.transform, "Update Checkpoint Statue");
            }
            else
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, scene);
                instance.name = "Checkpoint_AngelStatue";
                GameObject root = GameObject.Find(RootName);
                if (root != null) instance.transform.SetParent(root.transform, true);

                Vector3 midGroundPos = FindMidMapGroundPosition();
                instance.transform.position = midGroundPos;
                Undo.RegisterCreatedObjectUndo(instance, "Place Checkpoint Statue");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = instance;
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.FrameSelected();
            }

            Debug.Log($"<color=#EF4444><b>[Checkpoint]</b> Đã đặt {instance.name} vào Scene '{scene.name}' tại {instance.transform.position}. Bạn có thể kéo chỉnh vị trí rồi bấm Ctrl+S để lưu!</color>");
        }

        private static Vector3 FindMidMapGroundPosition()
        {
            var player = Object.FindAnyObjectByType<Player>();
            float minX = player != null ? player.transform.position.x : -10f;
            float maxX = minX + 40f;
            float minY = player != null ? player.transform.position.y - 6f : -6f;
            float maxY = player != null ? player.transform.position.y + 12f : 12f;

            var allCols = Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None);
            foreach (var c in allCols)
            {
                if (c == null || c.isTrigger || !c.enabled) continue;
                if (c.GetComponentInParent<Player>() != null || c.GetComponentInParent<PatrolEnemy1>() != null) continue;
                Bounds b = c.bounds;
                if (b.size.x < 1f && b.size.y < 0.2f) continue;
                minX = Mathf.Min(minX, b.min.x);
                maxX = Mathf.Max(maxX, b.max.x);
                minY = Mathf.Min(minY, b.min.y);
                maxY = Mathf.Max(maxY, b.max.y);
            }

            float midX = (minX + maxX) * 0.5f;
            float[] probeHeights = { maxY + 2f, Mathf.Lerp(minY, maxY, 0.55f) + 2f, (player != null ? player.transform.position.y : 0f) + 4f, 4f };

            for (float offset = 0f; offset <= 45f; offset += 2.0f)
            {
                float[] xs = offset == 0f ? new[] { midX } : new[] { midX + offset, midX - offset };
                foreach (float x in xs)
                {
                    foreach (float py in probeHeights)
                    {
                        RaycastHit2D[] hits = Physics2D.RaycastAll(new Vector2(x, py), Vector2.down, 25f);
                        foreach (var h in hits)
                        {
                            if (h.collider == null || h.collider.isTrigger) continue;
                            if (h.collider.GetComponentInParent<Player>() != null || h.collider.GetComponentInParent<PatrolEnemy1>() != null) continue;
                            if (h.normal.y < 0.75f) continue;
                            return new Vector3(h.point.x, h.point.y, 0f);
                        }
                    }
                }
            }

            // Fallback an toàn cho Map 1 (cạnh cao nguyên trung tâm)
            return new Vector3(midX, player != null ? player.transform.position.y : 0f, 0f);
        }

        public static void BakeSceneAtPath(string path)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError($"[RogueliteSceneBaker] Không thể mở Scene: {path}");
                return;
            }

            int tier = DetectTier(scene.name);

            // Tải Sprites
            var sMerchant = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Roguelite/merchant.png");
            var sTreasure = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Roguelite/treasure_chest.png");
            var sCursed = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Roguelite/cursed_chest.png");
            var sScroll = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Roguelite/power_scroll.png");
            var sElite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/HellElite/hell_idle.png");
            var sMini = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/HellMini/mini_idle.png");

            // Tải Prefabs nếu có
            var pMerchant = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Roguelite/InRunMerchant.prefab");
            var pTreasure = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Roguelite/TreasureChest.prefab");
            var pCursed = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Roguelite/CursedChest.prefab");
            var pScroll = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Roguelite/PowerScroll.prefab");

            // 1. Quản lý GameObject Root [Roguelite_Objects]
            GameObject root = GameObject.Find(RootName);
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }
            root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Bake Roguelite Objects");

            // 2. Tìm Player
            var player = Object.FindAnyObjectByType<Player>();
            Vector3 pPos = player != null ? player.transform.position : GetFallbackPlayerPos(tier);

            // 3. Đặt Thương Nhân (InRunMerchant) ở đầu map cạnh Player
            Vector3 merchantPos = pPos + new Vector3(2.8f, 0f, 0f);
            var mObj = pMerchant != null ? (GameObject)PrefabUtility.InstantiatePrefab(pMerchant) : new GameObject("InRunMerchant_Shop");
            mObj.name = "InRunMerchant_Shop";
            mObj.transform.SetParent(root.transform);
            mObj.transform.position = merchantPos;
            EnsureSpriteAndCollider(mObj, sMerchant, typeof(InRunMerchant), new Vector2(2.2f, 2.2f), new Vector2(0f, 0.9f));

            // 4. Lấy danh sách toạ độ đặt vật phẩm theo từng Map
            var (scrollPositions, treasurePositions, cursedPositions) = GetPlatformPositions(tier, pPos);

            // Đặt Power Scrolls
            for (int i = 0; i < scrollPositions.Length; i++)
            {
                var sObj = pScroll != null ? (GameObject)PrefabUtility.InstantiatePrefab(pScroll) : new GameObject($"PowerScroll_{i + 1}");
                sObj.name = $"PowerScroll_{i + 1}";
                sObj.transform.SetParent(root.transform);
                sObj.transform.position = scrollPositions[i];
                EnsureSpriteAndCollider(sObj, sScroll, typeof(PowerScrollPickup), new Vector2(1.4f, 1.4f), Vector2.zero);
            }

            // Đặt Treasure Chests
            for (int i = 0; i < treasurePositions.Length; i++)
            {
                var tObj = pTreasure != null ? (GameObject)PrefabUtility.InstantiatePrefab(pTreasure) : new GameObject($"TreasureChest_{i + 1}");
                tObj.name = $"TreasureChest_{i + 1}";
                tObj.transform.SetParent(root.transform);
                tObj.transform.position = treasurePositions[i];
                EnsureSpriteAndCollider(tObj, sTreasure, typeof(TreasureChest), new Vector2(1.6f, 1.4f), new Vector2(0f, 0.5f));
            }

            // Đặt Cursed Chests
            for (int i = 0; i < cursedPositions.Length; i++)
            {
                var cObj = pCursed != null ? (GameObject)PrefabUtility.InstantiatePrefab(pCursed) : new GameObject($"CursedChest_{i + 1}");
                cObj.name = $"CursedChest_{i + 1}";
                cObj.transform.SetParent(root.transform);
                cObj.transform.position = cursedPositions[i];
                EnsureSpriteAndCollider(cObj, sCursed, typeof(CursedChest), new Vector2(1.6f, 1.4f), new Vector2(0f, 0.5f));
            }

            // 5. Cập nhật Tạo hình Quái trong Scene View (Quái Tinh Anh & Quái Mini Địa Ngục)
            BakeEnemies(tier, sElite, sMini);

            EditorUtility.SetDirty(root);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[RogueliteSceneBaker] Đã lưu Scene {scene.name} với đầy đủ Thương nhân, Rương, Cuộn sách và Quái vật.");
        }

        private static void BakeEnemies(int tier, Sprite sElite, Sprite sMini)
        {
            var enemies = new List<PatrolEnemy1>(Object.FindObjectsByType<PatrolEnemy1>(FindObjectsSortMode.None));
            if (enemies.Count == 0) return;

            enemies.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));

            // Số lượng Elite tương ứng với độ khó của Map
            int eliteTargetCount = tier == 1 ? 1 : (tier == 2 ? 2 : 3);
            var eliteIndices = new HashSet<int>();

            if (tier == 1)
            {
                // Map 1: Chọn quái ở giữa bản đồ (vị trí đảo đá hoặc cầu gỗ trung tâm)
                int midIndex = Mathf.Clamp(enemies.Count / 2, 0, enemies.Count - 1);
                eliteIndices.Add(midIndex);
            }
            else if (tier == 2)
            {
                if (enemies.Count >= 2) { eliteIndices.Add(enemies.Count / 3); eliteIndices.Add(enemies.Count * 2 / 3); }
                else eliteIndices.Add(0);
            }
            else
            {
                for (int i = 0; i < eliteTargetCount && i < enemies.Count; i++)
                {
                    eliteIndices.Add((i * enemies.Count) / eliteTargetCount);
                }
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null) continue;

                bool isElite = eliteIndices.Contains(i);
                if (isElite)
                {
                    // Quái Tinh Anh Địa Ngục (Infernal Elite Demon)
                    e.gameObject.name = $"Infernal_Elite_Demon_{i + 1}";
                    if (e.GetComponent<EliteEnemy>() == null) e.gameObject.AddComponent<EliteEnemy>();

                    // Ẩn SpriteRenderer cũ của quái gốc để Animator không đè hình con quạ
                    var hostSr = e.GetComponent<SpriteRenderer>();
                    if (hostSr != null) hostSr.enabled = false;

                    // Gắn hình ảnh Quái Tinh Anh Địa Ngục
                    Transform visualT = e.transform.Find("HellDemonVisual");
                    GameObject visualObj = visualT != null ? visualT.gameObject : new GameObject("HellDemonVisual");
                    visualObj.transform.SetParent(e.transform, false);
                    visualObj.transform.localPosition = Vector3.zero;
                    visualObj.transform.localScale = new Vector3(1.16f, 1.16f, 1f);

                    var vSr = visualObj.GetComponent<SpriteRenderer>() ?? visualObj.AddComponent<SpriteRenderer>();
                    if (sElite != null) vSr.sprite = sElite;
                    vSr.sortingLayerName = "Enemy";
                    vSr.sortingOrder = 6;
                    vSr.enabled = true;
                }
                else
                {
                    // Quái Mini Giáo Binh Địa Ngục (Hellspawn Cultist)
                    e.gameObject.name = $"Hellspawn_Mini_Cultist_{i + 1}";
                    if (e.GetComponent<MiniHellspawn>() == null) e.gameObject.AddComponent<MiniHellspawn>();

                    var hostSr = e.GetComponent<SpriteRenderer>();
                    if (hostSr != null) hostSr.enabled = false;

                    // Gắn hình ảnh Quái Mini Địa Ngục
                    Transform visualT = e.transform.Find("HellMiniVisual");
                    GameObject visualObj = visualT != null ? visualT.gameObject : new GameObject("HellMiniVisual");
                    visualObj.transform.SetParent(e.transform, false);
                    visualObj.transform.localPosition = Vector3.zero;
                    visualObj.transform.localScale = Vector3.one;

                    var vSr = visualObj.GetComponent<SpriteRenderer>() ?? visualObj.AddComponent<SpriteRenderer>();
                    if (sMini != null) vSr.sprite = sMini;
                    vSr.sortingLayerName = "Enemy";
                    vSr.sortingOrder = 5;
                    vSr.enabled = true;
                }

                EditorUtility.SetDirty(e.gameObject);
            }
        }

        private static void EnsureSpriteAndCollider(GameObject go, Sprite sprite, System.Type compType, Vector2 colSize, Vector2 colOffset)
        {
            var sr = go.GetComponent<SpriteRenderer>() ?? go.AddComponent<SpriteRenderer>();
            if (sprite != null) sr.sprite = sprite;
            sr.sortingOrder = 5;

            var col = go.GetComponent<BoxCollider2D>() ?? go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = colSize;
            col.offset = colOffset;

            if (compType != null && go.GetComponent(compType) == null)
            {
                go.AddComponent(compType);
            }
            EditorUtility.SetDirty(go);
        }

        private static (Vector3[] scrolls, Vector3[] treasures, Vector3[] cursed) GetPlatformPositions(int tier, Vector3 playerPos)
        {
            if (tier == 1)
            {
                return (
                    new Vector3[]
                    {
                        new Vector3(-2.8f, 0.4f, 0f),
                        new Vector3(6.5f, 2.2f, 0f)
                    },
                    new Vector3[]
                    {
                        new Vector3(-0.5f, -1.63f, 0f),
                        new Vector3(8.2f, -1.63f, 0f)
                    },
                    new Vector3[]
                    {
                        new Vector3(0.5f, 0.5f, 0f)
                    }
                );
            }
            else if (tier == 2)
            {
                return (
                    new Vector3[]
                    {
                        playerPos + new Vector3(8f, 1.5f, 0f),
                        playerPos + new Vector3(22f, 3.0f, 0f),
                        playerPos + new Vector3(38f, 1.2f, 0f)
                    },
                    new Vector3[]
                    {
                        playerPos + new Vector3(14f, 0f, 0f),
                        playerPos + new Vector3(28f, 0.5f, 0f),
                        playerPos + new Vector3(45f, 0f, 0f)
                    },
                    new Vector3[]
                    {
                        playerPos + new Vector3(18f, 3.5f, 0f),
                        playerPos + new Vector3(34f, 4.0f, 0f)
                    }
                );
            }
            else
            {
                return (
                    new Vector3[]
                    {
                        playerPos + new Vector3(6f, 1.5f, 0f),
                        playerPos + new Vector3(18f, 2.8f, 0f),
                        playerPos + new Vector3(32f, 2.0f, 0f)
                    },
                    new Vector3[]
                    {
                        playerPos + new Vector3(11f, 0f, 0f),
                        playerPos + new Vector3(24f, 0.5f, 0f),
                        playerPos + new Vector3(40f, 0f, 0f)
                    },
                    new Vector3[]
                    {
                        playerPos + new Vector3(15f, 3.2f, 0f),
                        playerPos + new Vector3(29f, 3.8f, 0f)
                    }
                );
            }
        }

        private static Vector3 GetFallbackPlayerPos(int tier)
        {
            if (tier == 1) return new Vector3(-9.92f, -1.56f, 0f);
            if (tier == 2) return new Vector3(73.37f, 0.81f, 0f);
            return new Vector3(29.5f, -5.9f, 0f);
        }

        private static int DetectTier(string sceneName)
        {
            string s = sceneName.ToLowerInvariant();
            if (s.Contains("3")) return 3;
            if (s.Contains("2")) return 2;
            return 1;
        }
    }
}
