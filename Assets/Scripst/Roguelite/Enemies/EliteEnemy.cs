using System.Collections;
using TMPro;
using UnityEngine;

public enum EliteAffix
{
    Teleporter, // Dịch chuyển tức thời ra sau lưng người chơi có cảnh báo dung nham
    LaserOrbs   // 2 cầu lửa địa ngục xoay quanh thân gây sát thương khi lại gần
}

/// <summary>
/// Quái Tinh Anh Địa Ngục — ★ INFERNAL ABYSSAL KNIGHT ★:
/// - Tự động thay thế ngoại hình quái thường thành Ác Quỷ Địa Ngục pixel-art Hi-bit (chế tác bằng agent-sprite-forge)
///   với đầy đủ trạng thái Idle, Walk, Overhead Wind-up + Molten Cleave Attack, và Hurt!
/// - Giữ nguyên Animator gốc ẩn đi để không làm hỏng Animation Event Attack() / OnDieAnimationEnd().
/// - Máu x2, hào quang lửa địa ngục, kỹ năng đặc biệt (Infernal Blink / Hellfire Orbs), hạ gục thưởng Gold/Cells + Mutation!
/// </summary>
public class EliteEnemy : MonoBehaviour
{
    [SerializeField] private EliteAffix affix = EliteAffix.Teleporter;
    [SerializeField] private bool randomizeAffix = true;
    [SerializeField] private float healthMultiplier = 2.0f;
    [SerializeField] private int goldReward = 20;
    [SerializeField] private int cellReward = 8;

    private static Sprite cachedIdle;
    private static Sprite cachedWalk;
    private static Sprite cachedAttack;
    private static Sprite cachedHurt;
    private static Sprite[] penguIdle, penguMove, penguHurt;
    private static Sprite[] penguPeck, penguIce, penguRay;
    private static Sprite[] penguFxIce, penguFxFreeze;
    private static bool spritesLoaded;

    private Transform player;
    private Animator hostAnimator;
    private EnemyTelegraph telegraph;
    private PatrolEnemy1 patrolEnemy;
    private GameObject labelObj;
    private GameObject eliteBadgeObj;
    private GameObject eliteHpBarRoot;
    private Transform eliteHpFill;
    private SpriteRenderer eliteHpBgSr;
    private SpriteRenderer eliteHpFillSr;
    private float displayedHpRatio = 1f;
    private GameObject visualObj;
    private SpriteRenderer visualSr;
    private readonly Transform[] orbitOrbs = new Transform[2];

    private Vector3 spawnOrigin;
    private Vector3 lastPosition;
    private float animTimer;
    private int animIndex;
    private int animState = -1; // 0=idle, 1=move, 2=hurt
    private bool penguActionPlaying;
    private float nextPenguSkillTime;
    private float penguPatrolDir = -1f;
    private float nextPenguFlipTime;
    private float orbitAngle;
    private float nextTeleportTime;
    private float nextOrbHitTime;
    private bool rewarded;

    public EliteAffix Affix => affix;

    private static Sprite[] LoadPenguSeq(string prefix, int count)
    {
        var list = new System.Collections.Generic.List<Sprite>(count);
        for (int i = 0; i < count; i++)
        {
            var s = Resources.Load<Sprite>("HellElite/Pengu/" + prefix + "_" + i);
            if (s != null) list.Add(s);
        }
        return list.ToArray();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPenguStatics()
    {
        spritesLoaded = false;
        cachedIdle = cachedWalk = cachedAttack = cachedHurt = null;
        penguIdle = penguMove = penguHurt = null;
        penguPeck = penguIce = penguRay = null;
        penguFxIce = penguFxFreeze = null;
    }

    private static void LoadHellDemonSprites()
    {
        if (spritesLoaded) return;
        spritesLoaded = true;
        penguIdle     = LoadPenguSeq("idle", 5);
        penguMove     = LoadPenguSeq("move", 8);
        penguHurt     = LoadPenguSeq("hurt", 4);
        penguPeck     = LoadPenguSeq("attack_peck", 11);
        penguIce      = LoadPenguSeq("attack_ice", 8);
        penguRay      = LoadPenguSeq("attack_ray", 14);
        penguFxIce    = LoadPenguSeq("fx_ice", 12);
        penguFxFreeze = LoadPenguSeq("fx_freeze", 5);

        cachedIdle   = (penguIdle != null && penguIdle.Length > 0) ? penguIdle[0] : Resources.Load<Sprite>("HellElite/hell_idle");
        cachedWalk   = (penguMove != null && penguMove.Length > 0) ? penguMove[0] : Resources.Load<Sprite>("HellElite/hell_walk");
        cachedAttack = (penguPeck != null && penguPeck.Length > 0) ? penguPeck[0] : Resources.Load<Sprite>("HellElite/hell_attack");
        cachedHurt   = (penguHurt != null && penguHurt.Length > 0) ? penguHurt[0] : Resources.Load<Sprite>("HellElite/hell_hurt");
    }

    private void Start()
    {
        if (randomizeAffix)
        {
            affix = UnityEngine.Random.value < 0.5f ? EliteAffix.Teleporter : EliteAffix.LaserOrbs;
        }

        hostAnimator = GetComponent<Animator>();
        patrolEnemy = GetComponent<PatrolEnemy1>();
        spawnOrigin = transform.position;
        lastPosition = transform.position;

        // Nạp bộ sprite Ác Quỷ Địa Ngục Hi-bit và thay thế ngoại hình sạch sẽ
        LoadHellDemonSprites();
        if (cachedIdle != null)
        {
            InstallHellDemonVisual();
        }
        else
        {
            // Fallback an toàn nếu chưa import xong sprite
            transform.localScale *= 1.18f;
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>())
            {
                if (sr != null) sr.color = new Color(1f, 0.55f, 0.45f, sr.color.a);
            }
        }

        // Tăng gấp đôi máu & đảm bảo đòn đánh gây 2 damage theo yêu cầu cân bằng
        if (patrolEnemy != null)
        {
            patrolEnemy.ScaleMaxHealth(healthMultiplier);
            patrolEnemy.SetDamage(2f);
        }

        var hp = GetComponent<Health>();
        if (hp != null) hp.Heal(hp.Max);

        telegraph = GetComponent<EnemyTelegraph>() ?? gameObject.AddComponent<EnemyTelegraph>();
        var p = FindAnyObjectByType<Player>();
        if (p != null) player = p.transform;

        // Hiện dấu chấm than bên trái thanh máu của quái tinh anh theo yêu cầu thiết kế
        CreateEliteBadge();
        nextPenguSkillTime = Time.time + 1.8f;
        nextTeleportTime = Time.time + 9999f;

        // Làm mới HitFlash để nháy trúng cả sprite Ác Quỷ Địa Ngục mới
        var hf = GetComponent<HitFlash>();
        if (hf != null) hf.RefreshRenderers();
    }

    private void CreateEliteBadge()
    {
        if (eliteBadgeObj != null) return;

        // Tận dụng EliteHpBar đã bake sẵn trên Scene (hoặc tự tạo nếu chưa có)
        var existingBar = transform.Find("EliteHpBar");
        if (existingBar != null)
        {
            eliteHpBarRoot = existingBar.gameObject;
            var bgT = existingBar.Find("Bg");
            var pivT = existingBar.Find("FillPivot");
            if (bgT != null) eliteHpBgSr = bgT.GetComponent<SpriteRenderer>();
            if (pivT != null)
            {
                eliteHpFill = pivT;
                var fillT = pivT.Find("Fill");
                if (fillT != null) eliteHpFillSr = fillT.GetComponent<SpriteRenderer>();
            }
            displayedHpRatio = 1f;
        }
        else if (GetComponentInChildren<UnityEngine.UI.Image>() == null && eliteHpBarRoot == null)
        {
            eliteHpBarRoot = new GameObject("EliteHpBar");
            eliteHpBarRoot.transform.SetParent(transform, false);
            eliteHpBarRoot.transform.localPosition = new Vector3(0f, 2.75f, 0f);

            var bgObj = new GameObject("Bg");
            bgObj.transform.SetParent(eliteHpBarRoot.transform, false);
            eliteHpBgSr = bgObj.AddComponent<SpriteRenderer>();
            eliteHpBgSr.sprite = GetSolidSprite();
            eliteHpBgSr.color = Color.black; // Viền đen sắc nét giống thanh máu quái thường
            bgObj.transform.localScale = new Vector3(1.68f, 0.28f, 1f);
            CombatVFX.ApplyVfxLayer(eliteHpBgSr, 110);

            var fillPivot = new GameObject("FillPivot");
            fillPivot.transform.SetParent(eliteHpBarRoot.transform, false);
            fillPivot.transform.localPosition = new Vector3(-0.76f, 0f, 0f);

            var fillObj = new GameObject("Fill");
            fillObj.transform.SetParent(fillPivot.transform, false);
            fillObj.transform.localPosition = new Vector3(0.76f, 0f, 0f);
            eliteHpFillSr = fillObj.AddComponent<SpriteRenderer>();
            eliteHpFillSr.sprite = GetSolidSprite();
            eliteHpFillSr.color = new Color(1f, 0.06f, 0.06f, 1f); // Đỏ tươi cố định giống ảnh 1
            fillObj.transform.localScale = new Vector3(1.52f, 0.16f, 1f);
            CombatVFX.ApplyVfxLayer(eliteHpFillSr, 111);
            eliteHpFill = fillPivot.transform;
            displayedHpRatio = 1f;
        }

        eliteBadgeObj = new GameObject("EliteExclamationBadge");
        eliteBadgeObj.transform.SetParent(transform, false);
        eliteBadgeObj.transform.localPosition = new Vector3(-1.15f, 2.75f, 0f);

        var tmp = eliteBadgeObj.AddComponent<TextMeshPro>();
        GameFontManager.Apply(tmp);
        tmp.text = "<color=#FF6600><b>!</b></color>";
        tmp.fontSize = 7.0f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        CombatVFX.ApplyVfxLayer(tmp.renderer, 120);
    }

    private static Sprite cachedSolidSprite;
    private static Sprite GetSolidSprite()
    {
        if (cachedSolidSprite != null) return cachedSolidSprite;
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                tex.SetPixel(x, y, Color.white);
        tex.Apply();
        cachedSolidSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        return cachedSolidSprite;
    }

    private void InstallHellDemonVisual()
    {
        int enemyLayerId = SortingLayer.NameToID("Enemy");
        var rootSr = GetComponent<SpriteRenderer>();

        // Nếu không có Animator gốc (Quái Tinh Anh độc lập trên map) -> dùng trực tiếp SpriteRenderer gốc!
        // Tránh tạo object con gây tách đôi khi di chuyển bằng phím W trong Scene View.
        if (hostAnimator == null && rootSr != null)
        {
            var oldChild = transform.Find("HellDemonVisual");
            if (oldChild != null) Destroy(oldChild.gameObject);

            visualObj = gameObject;
            visualSr = rootSr;
            visualSr.enabled = true;
            visualSr.sprite = cachedIdle;
            visualSr.color = Color.white;
            if (enemyLayerId != 0) visualSr.sortingLayerID = enemyLayerId;
            visualSr.sortingOrder = 6;
            return;
        }

        // Trường hợp nâng cấp từ quái có sẵn Animator -> ẩn SpriteRenderer gốc để Animator không đè hình
        foreach (var sr in GetComponentsInChildren<SpriteRenderer>())
        {
            if (sr == null) continue;
            if (sr.gameObject == gameObject || (sr.transform.parent == transform && sr.gameObject.name != "HellDemonVisual"))
            {
                if (sr.sortingLayerID != 0) enemyLayerId = sr.sortingLayerID;
                sr.enabled = false;
            }
        }

        var existingChild = transform.Find("HellDemonVisual");
        if (existingChild != null)
        {
            visualObj = existingChild.gameObject;
            visualSr = visualObj.GetComponent<SpriteRenderer>();
            if (visualSr != null)
            {
                visualSr.enabled = true;
                if (cachedIdle != null && visualSr.sprite == null) visualSr.sprite = cachedIdle;
            }
            return;
        }

        visualObj = new GameObject("HellDemonVisual");
        visualObj.transform.SetParent(transform, false);
        visualObj.transform.localPosition = Vector3.zero;
        visualObj.transform.localRotation = Quaternion.identity;
        visualObj.transform.localScale = Vector3.one * 1.16f;

        visualSr = visualObj.AddComponent<SpriteRenderer>();
        visualSr.sprite = cachedIdle;
        visualSr.color = Color.white;
        if (enemyLayerId != 0) visualSr.sortingLayerID = enemyLayerId;
        visualSr.sortingOrder = 6;
    }

    private void CreateEliteLabel()
    {
        // Gỡ bỏ chữ trên đầu theo yêu cầu để ngoại hình sừng, giáp và mắt rực lửa của quái tinh anh rõ nét
    }

    private void CreateOrbitOrbs()
    {
        for (int i = 0; i < 2; i++)
        {
            var orb = new GameObject("HellfireOrb_" + i);
            orb.transform.SetParent(transform);
            var sr = orb.AddComponent<SpriteRenderer>();
            sr.sprite = CombatVFX.GetCircleSprite();
            sr.color = new Color(1f, 0.35f, 0.08f, 0.96f); // Quả cầu lửa dung nham địa ngục
            CombatVFX.ApplyVfxLayer(sr, 56);
            orb.transform.localScale = Vector3.one * 0.46f;
            orbitOrbs[i] = orb.transform;
        }
    }

    private void Update()
    {
        if (rewarded) return;

        if (labelObj != null) labelObj.transform.rotation = Quaternion.identity;

        float topY = visualSr != null ? (visualSr.bounds.max.y + 0.30f) : (transform.position.y + 3.25f);

        if (eliteHpBarRoot != null)
        {
            eliteHpBarRoot.transform.rotation = Quaternion.identity;
            eliteHpBarRoot.transform.position = new Vector3(transform.position.x, topY, transform.position.z);
            if (eliteHpBgSr != null) eliteHpBgSr.color = Color.black;
            if (eliteHpFillSr != null) eliteHpFillSr.color = new Color(1f, 0.06f, 0.06f, 1f);
            if (eliteHpFill != null && patrolEnemy != null)
            {
                // Máu tụt xuống từ từ mượt mà, không đổi màu khi bị đánh trúng
                float targetRatio = Mathf.Clamp01(patrolEnemy.HpRatio);
                displayedHpRatio = Mathf.MoveTowards(displayedHpRatio, targetRatio, Time.deltaTime * 1.15f);
                eliteHpFill.localScale = new Vector3(displayedHpRatio, 1f, 1f);
            }
        }

        if (eliteBadgeObj != null)
        {
            eliteBadgeObj.transform.rotation = Quaternion.identity;
            float yWorld = topY;
            var hpImg = GetComponentInChildren<UnityEngine.UI.Image>();
            if (hpImg != null) yWorld = hpImg.transform.position.y;
            eliteBadgeObj.transform.position = new Vector3(transform.position.x - 1.12f, yWorld, transform.position.z);
        }

        // Hào quang tinh thể băng lấp lánh quanh Quái Tinh Anh Pengu
        if (UnityEngine.Random.value < 0.10f)
        {
            Color frostSpark = UnityEngine.Random.value < 0.5f
                ? new Color(0.55f, 0.94f, 1f, 0.85f)
                : new Color(0.85f, 0.98f, 1f, 0.8f);
            Vector3 offset = new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), UnityEngine.Random.Range(0.2f, 2.2f), 0f);
            CombatVFX.SpawnBurst(transform.position + offset, frostSpark, 1, 0.4f, 1.4f, 0.12f, 0.35f, -1.5f);
        }

        UpdateHellDemonAnimation();

        if (patrolEnemy != null && patrolEnemy.IsDead) return;
        if (telegraph != null && telegraph.IsStunned) return;

        // Pengu tự chủ toàn bộ tuần tra hết khu vực đảo băng + auto-target đuổi theo người chơi khi xâm phạm lãnh thổ!
        if (patrolEnemy != null && !penguActionPlaying)
        {
            patrolEnemy.ExternalControl = true;
            UpdatePenguTerritoryAI();
        }
    }

    private bool HasFloorAheadForPengu(float dir)
    {
        // Quét RaycastAll và BỎ QUA collider của chính Pengu, Player, quái khác và các Trigger (tránh tự chặn gây xoay tại chỗ!)
        Vector2 footProbe = new Vector2(transform.position.x + dir * 1.15f, transform.position.y + 0.8f);
        bool hasGround = false;
        foreach (var h in Physics2D.RaycastAll(footProbe, Vector2.down, 2.4f))
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.collider.transform == transform || h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.GetComponentInParent<Player>() != null) continue;
            if (h.collider.GetComponentInParent<PatrolEnemy1>() != null) continue;
            hasGround = true;
            break;
        }

        bool hitWall = false;
        Vector2 wallStart = new Vector2(transform.position.x + dir * 0.9f, transform.position.y + 1.0f);
        foreach (var h in Physics2D.RaycastAll(wallStart, new Vector2(dir, 0f), 0.7f))
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.collider.transform == transform || h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.GetComponentInParent<Player>() != null) continue;
            if (h.collider.GetComponentInParent<PatrolEnemy1>() != null) continue;
            hitWall = true;
            break;
        }
        return hasGround && !hitWall;
    }

    private void UpdatePenguTerritoryAI()
    {
        float dt = Time.deltaTime;
        bool playerInTerritory = false;
        float dist = 999f;
        float dx = 0f;

        if (player != null)
        {
            dx = player.position.x - transform.position.x;
            float dy = Mathf.Abs(player.position.y - transform.position.y);
            dist = Mathf.Abs(dx);
            // Xâm phạm lãnh thổ trên toàn bộ đảo băng (tầm 16.5u, cùng tầng đất)
            playerInTerritory = dist <= 16.5f && dy <= 3.2f;
        }

        if (playerInTerritory)
        {
            float targetDir = Mathf.Abs(dx) > 0.35f ? (dx >= 0f ? 1f : -1f) : penguPatrolDir;
            if (patrolEnemy != null && Mathf.Abs(dx) > 0.35f) patrolEnemy.FaceDirection(targetDir);

            // CHỈ tung đòn khi ở trong phạm vi tấn công (tầm gần <= 3.2u ưu tiên mổ Peck; tầm trung <= 6.2u dùng Ice/Ray)
            if (Time.time >= nextPenguSkillTime)
            {
                if (dist <= 3.2f)
                {
                    if (UnityEngine.Random.value < 0.72f) StartCoroutine(PenguPeckRoutine(targetDir));
                    else StartCoroutine(PenguRayRoutine(targetDir));
                    return;
                }
                else if (dist <= 6.2f)
                {
                    if (UnityEngine.Random.value < 0.5f) StartCoroutine(PenguIceTossRoutine(targetDir));
                    else StartCoroutine(PenguRayRoutine(targetDir));
                    return;
                }
            }

            // Chưa tới tầm đánh hoặc đang hồi chiêu -> auto chạy thẳng về phía người chơi (dừng sát mép vực)
            if (dist > 2.2f && HasFloorAheadForPengu(targetDir))
            {
                transform.position += new Vector3(targetDir * 4.4f * dt, 0f, 0f);
            }
        }
        else
        {
            // Không có người chơi trong lãnh thổ -> đi tuần tra qua lại hết toàn bộ mặt đảo băng!
            bool canGo = HasFloorAheadForPengu(penguPatrolDir);
            if (!canGo && Time.time >= nextPenguFlipTime)
            {
                penguPatrolDir = -penguPatrolDir;
                nextPenguFlipTime = Time.time + 0.5f;
                canGo = HasFloorAheadForPengu(penguPatrolDir);
            }
            if (patrolEnemy != null) patrolEnemy.FaceDirection(penguPatrolDir);
            if (canGo)
            {
                transform.position += new Vector3(penguPatrolDir * 2.8f * dt, 0f, 0f);
            }
        }
    }

    private void PlayPenguLoop(int stateId, Sprite[] frames, float fps, Sprite fallback)
    {
        if (animState != stateId)
        {
            animState = stateId;
            animIndex = 0;
            animTimer = 0f;
        }
        if (frames != null && frames.Length > 0)
        {
            animTimer += Time.deltaTime;
            float dur = 1f / Mathf.Max(1f, fps);
            if (animTimer >= dur)
            {
                animTimer -= dur;
                animIndex = (animIndex + 1) % frames.Length;
            }
            visualSr.sprite = frames[animIndex % frames.Length];
        }
        else if (fallback != null)
        {
            visualSr.sprite = fallback;
        }
    }

    private IEnumerator PenguPeckRoutine(float dir)
    {
        penguActionPlaying = true;
        if (patrolEnemy != null) { patrolEnemy.ExternalControl = true; patrolEnemy.FaceDirection(dir); }

        Sprite[] frames = penguPeck;
        float frameDur = 1f / 11.5f; // Tốc độ ra đòn mổ nhanh dứt khoát hơn
        bool hitDone = false;

        if (frames != null && frames.Length > 0)
        {
            for (int i = 0; i < frames.Length; i++)
            {
                if (patrolEnemy != null && patrolEnemy.IsDead) break;
                if (visualSr != null) visualSr.sprite = frames[i];

                if (!hitDone && i == 5 && player != null)
                {
                    hitDone = true;
                    float dx = player.position.x - transform.position.x;
                    if (Mathf.Sign(dx) == dir && Mathf.Abs(dx) <= 3.4f && Mathf.Abs(player.position.y - transform.position.y) <= 2.2f)
                    {
                        var pc = player.GetComponent<Player>();
                        if (pc != null) pc.TakeDamageP(6f, transform.position, gameObject);
                        CameraShake.Shake(0.18f);
                    }
                    if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
                }
                yield return new WaitForSeconds(frameDur);
            }
        }

        penguActionPlaying = false;
        nextPenguSkillTime = Time.time + 1.25f;
    }

    private IEnumerator PenguIceTossRoutine(float dir)
    {
        penguActionPlaying = true;
        if (patrolEnemy != null) { patrolEnemy.ExternalControl = true; patrolEnemy.FaceDirection(dir); }

        Sprite[] frames = penguIce;
        float frameDur = 1f / 11.0f;
        bool spawnedFx = false;

        if (frames != null && frames.Length > 0)
        {
            for (int i = 0; i < frames.Length; i++)
            {
                if (patrolEnemy != null && patrolEnemy.IsDead) break;
                if (visualSr != null) visualSr.sprite = frames[i];

                if (!spawnedFx && i == 4 && player != null)
                {
                    spawnedFx = true;
                    Vector3 targetPos = new Vector3(player.position.x, transform.position.y, 0f);
                    StartCoroutine(PlayPenguIceProjectileRoutine(transform.position + Vector3.right * dir * 0.9f, targetPos));
                    if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
                }
                yield return new WaitForSeconds(frameDur);
            }
        }

        penguActionPlaying = false;
        nextPenguSkillTime = Time.time + 1.65f;
    }

    private IEnumerator PlayPenguIceProjectileRoutine(Vector3 startPos, Vector3 landPos)
    {
        var fxGo = new GameObject("PenguFx_Ice");
        fxGo.transform.position = startPos;
        var sr = fxGo.AddComponent<SpriteRenderer>();
        if (visualSr != null) { sr.sortingLayerID = visualSr.sortingLayerID; sr.sortingOrder = visualSr.sortingOrder + 4; }
        else CombatVFX.ApplyVfxLayer(sr, 62);

        Sprite[] seq = penguFxIce;
        int n = (seq != null && seq.Length > 0) ? seq.Length : 1;
        float frameDur = 1f / 11.5f;
        bool damaged = false;

        for (int i = 0; i < n; i++)
        {
            if (seq != null && i < seq.Length) sr.sprite = seq[i];
            float t = Mathf.Clamp01(i / 7f);
            fxGo.transform.position = Vector3.Lerp(startPos, landPos, t);

            // Đúng lúc khối băng rơi xuống đất vỡ ra (frame 7) -> gây sát thương (KHÔNG gắn Frost đổi màu Player!)
            if (!damaged && i == 7)
            {
                damaged = true;
                SpawnPenguFreezeFx(landPos);
                if (player != null && Vector2.Distance(player.position, landPos) <= 2.2f)
                {
                    var pc = player.GetComponent<Player>();
                    if (pc != null) pc.TakeDamageP(5f, landPos, gameObject);
                }
                if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();
            }
            yield return new WaitForSeconds(frameDur);
        }
        Destroy(fxGo);
    }

    private void SpawnPenguFreezeFx(Vector3 pos)
    {
        if (penguFxFreeze == null || penguFxFreeze.Length == 0) return;
        var go = new GameObject("PenguFx_Freeze");
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = penguFxFreeze[0];
        if (visualSr != null) { sr.sortingLayerID = visualSr.sortingLayerID; sr.sortingOrder = visualSr.sortingOrder + 5; }
        else CombatVFX.ApplyVfxLayer(sr, 63);
        var anim = go.AddComponent<FireSpriteOneShot>();
        anim.Init(sr, penguFxFreeze, 10.5f);
    }

    private IEnumerator PenguRayRoutine(float dir)
    {
        penguActionPlaying = true;
        if (patrolEnemy != null) { patrolEnemy.ExternalControl = true; patrolEnemy.FaceDirection(dir); }

        Sprite[] frames = penguRay;
        float frameDur = 1f / 11.0f;
        bool rayHit = false;

        if (frames != null && frames.Length > 0)
        {
            for (int i = 0; i < frames.Length; i++)
            {
                if (patrolEnemy != null && patrolEnemy.IsDead) break;
                if (visualSr != null) visualSr.sprite = frames[i];

                // Khung 8..11: bắn tia laser băng gây sát thương (KHÔNG gắn Frost đổi màu hay hiện chữ FROST lên Player!)
                if (!rayHit && i >= 8 && i <= 11 && player != null)
                {
                    float dx = player.position.x - transform.position.x;
                    if (Mathf.Sign(dx) == dir && Mathf.Abs(dx) <= 6.2f && Mathf.Abs(player.position.y - transform.position.y) <= 2.2f)
                    {
                        rayHit = true;
                        var pc = player.GetComponent<Player>();
                        if (pc != null) pc.TakeDamageP(6f, transform.position, gameObject);
                        SpawnPenguFreezeFx(new Vector3(player.position.x, transform.position.y, 0f));
                        CameraShake.Shake(0.22f);
                    }
                }
                if (i == 8 && AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
                yield return new WaitForSeconds(frameDur);
            }
        }

        penguActionPlaying = false;
        nextPenguSkillTime = Time.time + 1.65f;
    }

    private void UpdateHellDemonAnimation()
    {
        if (visualSr == null || visualObj == null) return;
        if (penguActionPlaying) return;

        bool isChildVisual = visualObj != gameObject;
        bool isStunned = telegraph != null && telegraph.IsStunned;
        float speedX = Mathf.Abs(transform.position.x - lastPosition.x) / Mathf.Max(Time.deltaTime, 0.0001f);
        lastPosition = transform.position;

        if (isStunned)
        {
            PlayPenguLoop(2, penguHurt, 8.5f, cachedHurt ?? cachedIdle);
            if (isChildVisual) visualObj.transform.localPosition = new Vector3(Mathf.Sin(Time.time * 32f) * 0.04f, 0f, 0f);
            return;
        }

        if (isChildVisual) visualObj.transform.localPosition = Vector3.zero;

        if (speedX > 0.25f)
        {
            PlayPenguLoop(1, penguMove, 9.5f, cachedWalk ?? cachedIdle);
            if (isChildVisual) visualObj.transform.localScale = Vector3.one * 1.05f;
        }
        else
        {
            PlayPenguLoop(0, penguIdle, 8.0f, cachedIdle);
            if (isChildVisual) visualObj.transform.localScale = Vector3.one * 1.05f;
        }
    }

    private IEnumerator TeleportBehindPlayerRoutine()
    {
        DamagePopup.SpawnText(transform.position + Vector3.up * 2.5f, "HELL BLINK!", new Color(1f, 0.35f, 0.12f), 5.8f);
        CombatVFX.SpawnShockwave(transform.position + Vector3.up * 1.1f, new Color(1f, 0.3f, 0.1f, 0.92f), 0.3f, 2.2f, 0.28f);
        yield return new WaitForSeconds(0.35f);

        if (rewarded || player == null || (telegraph != null && telegraph.IsStunned)) yield break;

        var pComp = player.GetComponent<Player>();
        float behindDir = (pComp != null && pComp.IsFacingRight) ? -1f : 1f;
        Vector3 dest = player.position + new Vector3(behindDir * 2.2f, 0.15f, 0f);

        // Kiểm tra điểm đến vẫn nằm trên cùng nền đất & lãnh thổ của Quái Tinh Anh
        if (Mathf.Abs(dest.y - spawnOrigin.y) > 2.5f || Mathf.Abs(dest.x - spawnOrigin.x) > 13f) yield break;

        LayerMask groundMask = patrolEnemy != null ? patrolEnemy.GroundMask : (LayerMask)128;
        if (Physics2D.Raycast(dest + Vector3.up * 0.5f, Vector2.down, 2.5f, groundMask))
        {
            transform.position = dest;
            CombatVFX.SpawnShockwave(dest + Vector3.up * 1.1f, new Color(1f, 0.35f, 0.1f, 0.95f), 0.3f, 2.4f, 0.28f);
            CombatVFX.SpawnBurst(dest + Vector3.up * 1.0f, new Color(1f, 0.45f, 0.1f, 0.95f), 12, 2.5f, 6f, 0.2f, 0.35f, 2f);
        }
    }

    private void UpdateOrbitOrbs()
    {
        orbitAngle += 180f * Time.deltaTime;
        const float radius = 1.85f;

        for (int i = 0; i < orbitOrbs.Length; i++)
        {
            if (orbitOrbs[i] == null) continue;
            float rad = (orbitAngle + i * 180f) * Mathf.Deg2Rad;
            Vector3 worldPos = transform.position + new Vector3(Mathf.Cos(rad) * radius, Mathf.Sin(rad) * radius * 0.72f + 1.1f, 0f);
            orbitOrbs[i].position = worldPos;

            if (UnityEngine.Random.value < 0.25f)
            {
                CombatVFX.SpawnBurst(worldPos, new Color(1f, 0.48f, 0.1f, 0.85f), 1, 0.4f, 1.2f, 0.12f, 0.2f, 0f);
            }

            if (Time.time >= nextOrbHitTime && player != null && Vector2.Distance(worldPos, player.position) < 0.9f)
            {
                nextOrbHitTime = Time.time + 0.85f;
                var pComp = player.GetComponent<Player>();
                if (pComp != null) pComp.TakeDamageP(2f, worldPos, gameObject);
            }
        }
    }

    /// <summary>Gọi khi Quái Tinh Anh Pengu bị hạ gục — chạy animation Death của Pengu rồi mới thưởng & Destroy!</summary>
    public void OnEliteKilled()
    {
        if (rewarded) return;
        rewarded = true;

        StopAllCoroutines();
        penguActionPlaying = true;

        foreach (var orb in orbitOrbs) if (orb != null) Destroy(orb.gameObject);
        if (labelObj != null) Destroy(labelObj);
        if (eliteBadgeObj != null) Destroy(eliteBadgeObj);
        if (eliteHpBarRoot != null) Destroy(eliteHpBarRoot);

        // Vô hiệu hóa collider & physics để không va chạm nữa trong lúc chạy animation chết
        foreach (var c in GetComponentsInChildren<Collider2D>()) if (c != null) c.enabled = false;
        var rb = GetComponent<Rigidbody2D>();
        if (rb != null) { rb.linearVelocity = Vector2.zero; rb.simulated = false; }

        RunManager.Get().AddGold(goldReward);
        RunManager.Get().AddCells(cellReward);
        if (player != null) DamagePopup.SpawnCoin(player.position, goldReward);

        StartCoroutine(PenguDeathRoutine());
    }

    private IEnumerator PenguDeathRoutine()
    {
        // Chạy toàn bộ các frame Death/Hurt của Pengu trong asset (pengu_hurt_0..3) kèm hiệu ứng vỡ băng & mờ dần
        Sprite[] deathSeq = (penguHurt != null && penguHurt.Length > 0) ? penguHurt : null;
        if (deathSeq != null && visualSr != null)
        {
            for (int i = 0; i < deathSeq.Length; i++)
            {
                visualSr.sprite = deathSeq[i];
                yield return new WaitForSeconds(0.14f);
            }
        }

        CombatVFX.SpawnShockwave(transform.position + Vector3.up * 1.0f, new Color(0.55f, 0.94f, 1f, 0.9f), 0.35f, 3.8f, 0.4f);
        CombatVFX.SpawnBurst(transform.position + Vector3.up * 1.0f, new Color(0.65f, 0.95f, 1f, 1f), 20, 3f, 8f, 0.22f, 0.5f, 4f);
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();

        // Mờ dần & ngã xuống trong 0.4s rồi mới xóa xác và mở bảng thưởng Mutation
        float t = 0f;
        while (t < 0.4f)
        {
            t += Time.deltaTime;
            if (visualSr != null)
            {
                var c = visualSr.color;
                c.a = Mathf.Lerp(1f, 0f, t / 0.4f);
                visualSr.color = c;
            }
            yield return null;
        }

        if (!ScrollUpgradeUI.IsOpen)
        {
            MutationSystem.ShowMutationPicker("ELITE REWARD — CHOOSE MUTATION!");
        }
        Destroy(gameObject);
    }
}
