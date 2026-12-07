using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Map 3 Two-Phase Final Boss:
/// - PHASE 1: FLYING DEMON (Assets/Resources/Map3BossP1/: idle 4f, flying 4f, attack 8f, hurt 4f, death 7f)
///            Hovers across the Wasteland using melee swoop attack + the 2 Fire Skill FX (50% skill rate).
/// - TRANSITION: Plays Flying Demon DEATH -> displays dramatic Phase 2 Warning Banner ->
///            summons Phase 2 via 22-frame REVERSE death animation!
/// - PHASE 2: INFERNAL DEMON LORD (Assets/Resources/Map3Boss/: idle 6f, walk 12f, cleave 15f, takehit 5f, death 22f)
///            Giant ground Demon (~8.9 world units tall) with Cleave + 2 Fire Skill FX (50% skill rate) -> GameWin on defeat!
/// </summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public class Map3DemonBoss : MonoBehaviour, IDamageable
{
    [Header("Phase 1 — Flying Demon")]
    [SerializeField] private string phase1Title = "FLYING DEMON";
    [SerializeField] private float phase1MaxHealth = 110f;
    [SerializeField] private float p1MoveSpeed = 3.8f;
    [SerializeField] private float p1AttackRange = 5.0f;
    [SerializeField] private float p1AttackDamage = 2.5f;
    [SerializeField] private float p1HoverHeight = 1.15f;

    [Header("Phase 2 — Infernal Demon Lord")]
    [SerializeField] private string phase2Title = "INFERNAL DEMON LORD";
    [SerializeField] private float phase2MaxHealth = 160f;
    [SerializeField] private float p2MoveSpeed = 2.8f;
    [SerializeField] private float p2AttackRange = 5.4f;
    [SerializeField] private float p2CleaveDamage = 3.0f;

    [Header("Shared Encounter & Skills")]
    [SerializeField] private float awakeningDistance = 18f;
    [SerializeField] private float skillCastRange = 14.5f;
    [SerializeField] private float skillDamage = 2.5f;
    [SerializeField] private float attackCooldown = 1.85f;

    private enum BossState
    {
        Dormant,
        P1Idle,
        P1Fly,
        P1Attack,
        P1CastSkill,
        P1Hurt,
        P1Death,
        Phase2Warning,
        P2IntroReverseDeath,
        P2Idle,
        P2Walk,
        P2Cleave,
        P2CastSkill,
        P2TakeHit,
        P2Death
    }

    private enum AttackMode { NormalAttack, SkillFlameWave, SkillHellfireBolt }

    private static readonly Dictionary<string, Sprite[]> animCache = new Dictionary<string, Sprite[]>();

    // Phase 1 sprites (Flying Demon)
    private Sprite[] p1Idle, p1Fly, p1Attack, p1Hurt, p1Death;
    // Phase 2 sprites (Infernal Demon Lord)
    private Sprite[] p2Idle, p2Walk, p2Cleave, p2TakeHit, p2Death;

    private SpriteRenderer sr;
    private Rigidbody2D rb;
    private BoxCollider2D bodyCol;
    private Transform playerTr;

    private BossState state = BossState.Dormant;
    private AttackMode currentAttackMode = AttackMode.NormalAttack;
    private int nextSkillIndex = 0; // Alternates Skill 1 (Flame Wave) & Skill 2 (Hellfire Bolt)
    private int frameIndex;
    private float frameTimer;
    private float castTimer;
    private bool meleeHitFired;
    private bool skillLaunched;

    private float currentHp;
    private float activeMaxHp;
    private bool alive = true;
    private bool facingRight = false; // Both sprite sets face LEFT by default
    private float nextAttackTime;
    private float nextHurtAnimTime;
    private float hitFlashUntil;

    private GameObject warningCanvasGo;

    public string BossTitle => IsPhase2 ? phase2Title : phase1Title;
    public float CurrentHp => currentHp;
    public float MaxHealth => activeMaxHp > 0f ? activeMaxHp : phase1MaxHealth;
    public bool IsAlive => alive && (currentHp > 0f || state == BossState.P1Death || state == BossState.Phase2Warning || state == BossState.P2IntroReverseDeath);
    public bool IsDead => !alive;
    public bool IsPhase2 { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        animCache.Clear();
    }

    private static Sprite[] LoadSeq(string folder, string prefix, int count, Vector2 pivot, float ppu)
    {
        string key = $"{folder}/{prefix}";
        if (animCache.TryGetValue(key, out var cached) && cached != null && cached.Length > 0 && cached[0] != null)
            return cached;

        var list = new List<Sprite>(count);
        for (int i = 0; i < count; i++)
        {
            string resPath = $"{folder}/{prefix}_{i}";
            Texture2D tex = Resources.Load<Texture2D>(resPath);
            if (tex == null)
            {
                var sp = Resources.Load<Sprite>(resPath);
                if (sp != null) tex = sp.texture;
            }
            if (tex == null) break;

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu);
            sprite.name = $"{folder}_{prefix}_{i}";
            list.Add(sprite);
        }

        var arr = list.ToArray();
        if (arr.Length > 0) animCache[key] = arr;
        return arr;
    }

    private void LoadAllAnimations()
    {
        // Phase 1: Flying Demon (79x69, PPU=14.5 -> ~4.76 world units tall)
        Vector2 p1Pivot = new Vector2(0.5f, 0.06f);
        p1Idle   = LoadSeq("Map3BossP1", "idle",   4, p1Pivot, 14.5f);
        p1Fly    = LoadSeq("Map3BossP1", "flying", 4, p1Pivot, 14.5f);
        p1Attack = LoadSeq("Map3BossP1", "attack", 8, p1Pivot, 14.5f);
        p1Hurt   = LoadSeq("Map3BossP1", "hurt",   4, p1Pivot, 14.5f);
        p1Death  = LoadSeq("Map3BossP1", "death",  7, p1Pivot, 14.5f);

        // Phase 2: Infernal Demon Lord (288x160, PPU=11.8 -> ~8.9 world units tall)
        Vector2 p2Pivot = new Vector2(0.5f, 2f / 160f);
        p2Idle    = LoadSeq("Map3Boss", "idle",    6,  p2Pivot, 11.8f);
        p2Walk    = LoadSeq("Map3Boss", "walk",    12, p2Pivot, 11.8f);
        p2Cleave  = LoadSeq("Map3Boss", "cleave",  15, p2Pivot, 11.8f);
        p2TakeHit = LoadSeq("Map3Boss", "takehit", 5,  p2Pivot, 11.8f);
        p2Death   = LoadSeq("Map3Boss", "death",   22, p2Pivot, 11.8f);
    }

    private void EnsureComponents()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 6;

        rb = GetComponent<Rigidbody2D>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        bodyCol = GetComponent<BoxCollider2D>();
        if (bodyCol == null) bodyCol = gameObject.AddComponent<BoxCollider2D>();
        ApplyPhase1Collider();

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        gameObject.layer = enemyLayer >= 0 ? enemyLayer : 7;

        try { gameObject.tag = "Enemy"; } catch { }
    }

    private void ApplyPhase1Collider()
    {
        if (bodyCol == null) return;
        bodyCol.size = new Vector2(3.2f, 3.6f);
        bodyCol.offset = new Vector2(0f, 1.8f);
        bodyCol.isTrigger = false;
    }

    private void ApplyPhase2Collider()
    {
        if (bodyCol == null) return;
        bodyCol.size = new Vector2(3.4f, 6.4f);
        bodyCol.offset = new Vector2(0f, 3.2f);
        bodyCol.isTrigger = false;
    }

    private void OnEnable()
    {
        EnsureComponents();
        LoadAllAnimations();
        if (!Application.isPlaying && sr != null && p1Idle != null && p1Idle.Length > 0)
        {
            sr.sprite = p1Idle[0];
            sr.flipX = facingRight;
            sr.color = Color.white;
        }
    }

    private void Start()
    {
        EnsureComponents();
        LoadAllAnimations();

        if (!Application.isPlaying)
        {
            if (sr != null && p1Idle != null && p1Idle.Length > 0)
            {
                sr.sprite = p1Idle[0];
                sr.flipX = facingRight;
                sr.color = Color.white;
            }
            return;
        }

        phase1MaxHealth = Mathf.Min(phase1MaxHealth, 110f) * GameDifficulty.EnemyHpMult;
        phase2MaxHealth = Mathf.Min(phase2MaxHealth, 160f) * GameDifficulty.EnemyHpMult;
        p1MoveSpeed *= GameDifficulty.EnemySpeedMult;
        p2MoveSpeed *= GameDifficulty.EnemySpeedMult;
        p1AttackDamage *= GameDifficulty.EnemyDamageMult;
        p2CleaveDamage *= GameDifficulty.EnemyDamageMult;
        skillDamage *= GameDifficulty.EnemyDamageMult;
        attackCooldown *= GameDifficulty.EnemyCooldownMult;

        IsPhase2 = false;
        activeMaxHp = phase1MaxHealth;
        currentHp = activeMaxHp;
        alive = true;
        state = BossState.Dormant;
        facingRight = false;
        ApplyFacing();
        ApplyPhase1Collider();

        // Phase 1 Flying Demon hovers above the Wasteland ground
        transform.position = new Vector3(transform.position.x, Map3WastelandParallaxBG.GroundSurfaceY + p1HoverHeight, 0f);
        if (sr != null && p1Idle != null && p1Idle.Length > 0)
        {
            sr.sprite = p1Idle[0];
            sr.color = Color.white;
        }
        if (bodyCol != null) bodyCol.enabled = true;
    }

    private void OnDestroy()
    {
        if (warningCanvasGo != null) Destroy(warningCanvasGo);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        if (playerTr == null)
        {
            var p = FindAnyObjectByType<Player>();
            if (p != null) playerTr = p.transform;
        }

        UpdateHitFlash();

        switch (state)
        {
            case BossState.Dormant:             UpdateDormant(); break;
            case BossState.P1Idle:              UpdateP1Idle(); break;
            case BossState.P1Fly:               UpdateP1Fly(); break;
            case BossState.P1Attack:            UpdateP1Attack(); break;
            case BossState.P1CastSkill:         UpdateCastSkill(isPhase2: false); break;
            case BossState.P1Hurt:              UpdateP1Hurt(); break;
            case BossState.P1Death:             UpdateP1Death(); break;
            case BossState.Phase2Warning:       break; // Driven by coroutine
            case BossState.P2IntroReverseDeath: UpdateP2IntroReverseDeath(); break;
            case BossState.P2Idle:              UpdateP2Idle(); break;
            case BossState.P2Walk:              UpdateP2Walk(); break;
            case BossState.P2Cleave:            UpdateP2Cleave(); break;
            case BossState.P2CastSkill:         UpdateCastSkill(isPhase2: true); break;
            case BossState.P2TakeHit:           UpdateP2TakeHit(); break;
            case BossState.P2Death:             UpdateP2Death(); break;
        }
    }

    private void UpdateHitFlash()
    {
        if (sr == null || state == BossState.Phase2Warning) return;
        if (Time.time < hitFlashUntil)
            sr.color = new Color(1f, 0.35f, 0.25f, 1f);
        else if (state == BossState.P1CastSkill || state == BossState.P2CastSkill)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 24f);
            sr.color = Color.Lerp(new Color(1f, 0.72f, 0.35f, 1f), new Color(1f, 0.96f, 0.75f, 1f), pulse);
        }
        else
            sr.color = IsPhase2 ? new Color(1f, 0.88f, 0.80f, 1f) : Color.white;
    }

    private void ApplyFacing()
    {
        if (sr != null) sr.flipX = facingRight;
    }

    private void FacePlayer()
    {
        if (playerTr == null) return;
        float dx = playerTr.position.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.25f)
        {
            facingRight = dx > 0f;
            ApplyFacing();
        }
    }

    private float GetP1HoverY()
    {
        return Map3WastelandParallaxBG.GroundSurfaceY + p1HoverHeight + Mathf.Sin(Time.time * 2.6f) * 0.42f;
    }

    private void UpdateDormant()
    {
        StepLoopAnim(p1Idle, 8f);
        transform.position = new Vector3(transform.position.x, GetP1HoverY(), 0f);
        if (playerTr == null) return;

        float dist = Mathf.Abs(playerTr.position.x - transform.position.x);
        if (dist <= awakeningDistance)
        {
            FacePlayer();
            ProCombatHUD.RegisterDemonBoss(this);
            CombatVFX.SpawnShockwave(transform.position + Vector3.up * 1.4f, new Color(1f, 0.42f, 0.14f, 0.9f), 0.35f, 6.2f, 0.45f);
            CameraShake.Shake(0.26f);
            nextAttackTime = Time.time + 0.85f;
            EnterState(BossState.P1Idle);
        }
    }

    private void EnterState(BossState next)
    {
        state = next;
        frameIndex = 0;
        frameTimer = 0f;
        castTimer = 0f;
        meleeHitFired = false;
        skillLaunched = false;

        if (next == BossState.P1CastSkill || next == BossState.P2CastSkill)
        {
            FacePlayer();
            float yOff = next == BossState.P2CastSkill ? 2.6f : 1.6f;
            CombatVFX.SpawnShockwave(transform.position + Vector3.up * yOff, new Color(1f, 0.52f, 0.14f, 0.9f), 0.3f, 5.2f, 0.38f);
        }

        Sprite[] seq = GetSeqForState(next);
        if (sr != null && seq != null && seq.Length > 0)
            sr.sprite = seq[0];
    }

    private Sprite[] GetSeqForState(BossState s)
    {
        switch (s)
        {
            case BossState.P1Idle:      return p1Idle;
            case BossState.P1Fly:       return p1Fly;
            case BossState.P1Attack:
            case BossState.P1CastSkill: return p1Attack;
            case BossState.P1Hurt:      return p1Hurt;
            case BossState.P1Death:     return p1Death;
            case BossState.P2Walk:      return p2Walk;
            case BossState.P2Cleave:    return p2Cleave;
            case BossState.P2TakeHit:   return p2TakeHit;
            case BossState.P2Death:     return p2Death;
            default:                    return p2Idle;
        }
    }

    // ==================== PHASE 1: FLYING DEMON ====================

    private void StartP1AttackDecision(float horizDist)
    {
        // 50% Fire Skill (alternating Flame Wave & Hellfire Bolt) vs 50% Normal Swoop Attack
        bool useSkill = Random.value < 0.5f;
        if (useSkill)
        {
            currentAttackMode = nextSkillIndex == 0 ? AttackMode.SkillFlameWave : AttackMode.SkillHellfireBolt;
            nextSkillIndex = (nextSkillIndex + 1) % 2;
            EnterState(BossState.P1CastSkill);
        }
        else if (horizDist <= p1AttackRange)
        {
            currentAttackMode = AttackMode.NormalAttack;
            EnterState(BossState.P1Attack);
        }
        else
        {
            currentAttackMode = AttackMode.NormalAttack;
            EnterState(BossState.P1Fly);
        }
    }

    private void UpdateP1Idle()
    {
        StepLoopAnim(p1Idle, 8.5f);
        transform.position = new Vector3(transform.position.x, GetP1HoverY(), 0f);
        if (playerTr == null) return;

        FacePlayer();
        float horizDist = Mathf.Abs(playerTr.position.x - transform.position.x);
        if (Time.time >= nextAttackTime && horizDist <= skillCastRange)
        {
            StartP1AttackDecision(horizDist);
        }
        else if (horizDist > p1AttackRange + 0.65f)
        {
            EnterState(BossState.P1Fly);
        }
    }

    private void UpdateP1Fly()
    {
        StepLoopAnim(p1Fly, 11f);
        if (playerTr == null)
        {
            EnterState(BossState.P1Idle);
            return;
        }

        FacePlayer();
        float dx = playerTr.position.x - transform.position.x;
        float horizDist = Mathf.Abs(dx);

        if (horizDist <= p1AttackRange - 0.35f)
        {
            if (Time.time >= nextAttackTime)
                StartP1AttackDecision(horizDist);
            else
                EnterState(BossState.P1Idle);
            return;
        }

        if (horizDist <= skillCastRange && Time.time >= nextAttackTime)
        {
            if (Random.value < 0.5f)
            {
                currentAttackMode = nextSkillIndex == 0 ? AttackMode.SkillFlameWave : AttackMode.SkillHellfireBolt;
                nextSkillIndex = (nextSkillIndex + 1) % 2;
                EnterState(BossState.P1CastSkill);
                return;
            }
            nextAttackTime = Time.time + 0.45f;
        }

        float dir = dx >= 0f ? 1f : -1f;
        float nextX = Mathf.Clamp(transform.position.x + dir * p1MoveSpeed * Time.deltaTime,
            Map3WastelandParallaxBG.ArenaMinX + 3f, Map3WastelandParallaxBG.ArenaMaxX - 3f);
        transform.position = new Vector3(nextX, GetP1HoverY(), 0f);
    }

    private void UpdateP1Attack()
    {
        transform.position = new Vector3(transform.position.x, GetP1HoverY(), 0f);
        if (p1Attack == null || p1Attack.Length == 0)
        {
            EnterState(BossState.P1Idle);
            return;
        }

        frameTimer += Time.deltaTime;
        const float frameDur = 1f / 13f;
        while (frameTimer >= frameDur)
        {
            frameTimer -= frameDur;
            frameIndex++;

            if (frameIndex == 4 && !meleeHitFired)
            {
                meleeHitFired = true;
                ExecuteP1MeleeHit();
            }

            if (frameIndex >= p1Attack.Length)
            {
                nextAttackTime = Time.time + attackCooldown;
                EnterState(BossState.P1Idle);
                return;
            }
            if (sr != null) sr.sprite = p1Attack[frameIndex];
        }
    }

    private void ExecuteP1MeleeHit()
    {
        float dir = facingRight ? 1f : -1f;
        CombatVFX.SpawnBurst(transform.position + new Vector3(dir * 2.2f, 1.4f, 0f), new Color(1f, 0.45f, 0.15f, 1f), 10, 2f, 5f, 0.18f, 0.3f, 2.5f);
        CameraShake.Shake(0.22f);

        if (playerTr != null)
        {
            Vector2 delta = playerTr.position - transform.position;
            bool inFront = (dir > 0f && delta.x >= -1.0f && delta.x <= 5.2f) ||
                           (dir < 0f && delta.x <= 1.0f && delta.x >= -5.2f);
            bool inHeight = Mathf.Abs(delta.y) <= 3.6f;

            if (inFront && inHeight)
            {
                var playerComp = playerTr.GetComponent<Player>();
                if (playerComp != null)
                    playerComp.TakeDamageP(p1AttackDamage, transform.position, gameObject);
            }
        }
    }

    private void UpdateP1Hurt()
    {
        transform.position = new Vector3(transform.position.x, GetP1HoverY(), 0f);
        if (p1Hurt == null || p1Hurt.Length == 0)
        {
            EnterState(BossState.P1Idle);
            return;
        }

        frameTimer += Time.deltaTime;
        const float frameDur = 1f / 14f;
        while (frameTimer >= frameDur)
        {
            frameTimer -= frameDur;
            frameIndex++;
            if (frameIndex >= p1Hurt.Length)
            {
                EnterState(BossState.P1Idle);
                return;
            }
            if (sr != null) sr.sprite = p1Hurt[frameIndex];
        }
    }

    private void UpdateP1Death()
    {
        if (p1Death == null || p1Death.Length == 0)
        {
            StartCoroutine(TransitionToPhase2Routine());
            state = BossState.Phase2Warning;
            return;
        }

        frameTimer += Time.deltaTime;
        const float frameDur = 1f / 10f;
        while (frameTimer >= frameDur)
        {
            frameTimer -= frameDur;
            frameIndex++;
            if (frameIndex >= p1Death.Length)
            {
                state = BossState.Phase2Warning;
                StartCoroutine(TransitionToPhase2Routine());
                return;
            }
            if (sr != null) sr.sprite = p1Death[frameIndex];
        }
    }

    // ==================== PHASE 1 -> PHASE 2 TRANSITION + WARNING UI ====================

    private IEnumerator TransitionToPhase2Routine()
    {
        if (bodyCol != null) bodyCol.enabled = false;
        if (sr != null) sr.color = new Color(1f, 1f, 1f, 0f);

        // Drop boss position to Wasteland ground for Phase 2 awakening
        transform.position = new Vector3(transform.position.x, Map3WastelandParallaxBG.GroundSurfaceY, 0f);

        // Show dramatic Phase 2 Warning Banner to player
        ShowPhase2WarningBanner();
        CameraShake.Shake(0.45f);
        CombatVFX.SpawnShockwave(transform.position + Vector3.up * 0.8f, new Color(1f, 0.25f, 0.08f, 0.95f), 0.45f, 9.5f, 0.65f);

        float wait = 2.2f;
        float pulseT = 0f;
        while (pulseT < wait)
        {
            pulseT += Time.deltaTime;
            if (Mathf.FloorToInt(pulseT * 2f) != Mathf.FloorToInt((pulseT - Time.deltaTime) * 2f))
                CameraShake.Shake(0.18f);
            yield return null;
        }

        HidePhase2WarningBanner();

        // Switch to Phase 2: Infernal Demon Lord & play 22-frame REVERSE death awakening!
        IsPhase2 = true;
        activeMaxHp = phase2MaxHealth;
        currentHp = activeMaxHp;
        ApplyPhase2Collider();
        FacePlayer();

        state = BossState.P2IntroReverseDeath;
        frameIndex = (p2Death != null && p2Death.Length > 0) ? p2Death.Length - 1 : 0;
        frameTimer = 0f;
        if (sr != null)
        {
            sr.color = Color.white;
            if (p2Death != null && p2Death.Length > 0)
                sr.sprite = p2Death[frameIndex];
        }
        CombatVFX.SpawnShockwave(transform.position + Vector3.up * 0.6f, new Color(1f, 0.35f, 0.1f, 0.95f), 0.4f, 7.5f, 0.55f);
        CameraShake.Shake(0.35f);
    }

    private void ShowPhase2WarningBanner()
    {
        HidePhase2WarningBanner();

        warningCanvasGo = new GameObject("Map3_Phase2WarningCanvas");
        var canvas = warningCanvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 520;
        var scaler = warningCanvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;

        var box = new GameObject("WarningBox");
        box.transform.SetParent(warningCanvasGo.transform, false);
        var brt = box.AddComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.anchoredPosition = new Vector2(0f, 115f);
        brt.sizeDelta = new Vector2(860f, 132f);

        var bg = box.AddComponent<Image>();
        HorrorUITheme.ApplyPanel(bg, wide: true);
        bg.color = new Color(0.95f, 0.32f, 0.28f, 0.96f);

        bool vi = GameLocalization.IsVietnamese;

        var titleGo = new GameObject("WarningTitle");
        titleGo.transform.SetParent(box.transform, false);
        var titleTmp = titleGo.AddComponent<TextMeshProUGUI>();
        GameFontManager.Apply(titleTmp);
        titleTmp.text = vi ? "! CẢNH BÁO — GIAI ĐOẠN 2 !" : "! WARNING — PHASE II !";
        titleTmp.fontSize = vi ? 44f : 32f;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.color = new Color(1f, 0.88f, 0.25f, 1f);
        titleTmp.alignment = TextAlignmentOptions.Center;
        var trt = titleTmp.rectTransform;
        trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
        trt.anchoredPosition = new Vector2(0f, 24f);
        trt.sizeDelta = new Vector2(820f, 48f);

        var subGo = new GameObject("WarningSub");
        subGo.transform.SetParent(box.transform, false);
        var subTmp = subGo.AddComponent<TextMeshProUGUI>();
        GameFontManager.Apply(subTmp);
        subTmp.text = vi
            ? "CHÚA QUỶ ĐỊA NGỤC ĐANG THỨC TỈNH!"
            : "INFERNAL DEMON LORD IS AWAKENING!";
        subTmp.fontSize = vi ? 34f : 22f;
        subTmp.fontStyle = FontStyles.Bold;
        subTmp.color = new Color(1f, 0.95f, 0.92f, 1f);
        subTmp.alignment = TextAlignmentOptions.Center;
        var srt = subTmp.rectTransform;
        srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
        srt.anchoredPosition = new Vector2(0f, -24f);
        srt.sizeDelta = new Vector2(820f, 44f);
    }

    private void HidePhase2WarningBanner()
    {
        if (warningCanvasGo != null)
        {
            Destroy(warningCanvasGo);
            warningCanvasGo = null;
        }
    }

    private void UpdateP2IntroReverseDeath()
    {
        if (p2Death == null || p2Death.Length == 0)
        {
            FinishP2Intro();
            return;
        }

        frameTimer += Time.deltaTime;
        const float frameDur = 1f / 14f;
        while (frameTimer >= frameDur)
        {
            frameTimer -= frameDur;
            frameIndex--;
            if (frameIndex < 0)
            {
                FinishP2Intro();
                return;
            }
            if (sr != null) sr.sprite = p2Death[frameIndex];
            if (frameIndex == 10 || frameIndex == 2)
                CameraShake.Shake(0.2f);
        }
    }

    private void FinishP2Intro()
    {
        if (bodyCol != null) bodyCol.enabled = true;
        ProCombatHUD.RegisterDemonBoss(this);
        CombatVFX.SpawnShockwave(transform.position + Vector3.up * 1.4f, new Color(1f, 0.45f, 0.12f, 0.95f), 0.5f, 9.2f, 0.48f);
        CameraShake.Shake(0.42f);
        nextAttackTime = Time.time + 0.85f;
        EnterState(BossState.P2Idle);
    }

    // ==================== PHASE 2: INFERNAL DEMON LORD ====================

    private void StartP2AttackDecision(float horizDist)
    {
        // 50% Fire Skill (CastSkill stance — NOT Cleave!) vs 50% Normal Cleave
        bool useSkill = Random.value < 0.5f;
        if (useSkill)
        {
            currentAttackMode = nextSkillIndex == 0 ? AttackMode.SkillFlameWave : AttackMode.SkillHellfireBolt;
            nextSkillIndex = (nextSkillIndex + 1) % 2;
            EnterState(BossState.P2CastSkill);
        }
        else if (horizDist <= p2AttackRange)
        {
            currentAttackMode = AttackMode.NormalAttack;
            EnterState(BossState.P2Cleave);
        }
        else
        {
            currentAttackMode = AttackMode.NormalAttack;
            EnterState(BossState.P2Walk);
        }
    }

    private void UpdateP2Idle()
    {
        StepLoopAnim(p2Idle, 8f);
        if (playerTr == null) return;

        FacePlayer();
        float horizDist = Mathf.Abs(playerTr.position.x - transform.position.x);
        if (Time.time >= nextAttackTime && horizDist <= skillCastRange)
        {
            StartP2AttackDecision(horizDist);
        }
        else if (horizDist > p2AttackRange + 0.65f)
        {
            EnterState(BossState.P2Walk);
        }
    }

    private void UpdateP2Walk()
    {
        StepLoopAnim(p2Walk, 11.5f);
        if (playerTr == null)
        {
            EnterState(BossState.P2Idle);
            return;
        }

        FacePlayer();
        float dx = playerTr.position.x - transform.position.x;
        float horizDist = Mathf.Abs(dx);

        if (horizDist <= p2AttackRange - 0.35f)
        {
            if (Time.time >= nextAttackTime)
                StartP2AttackDecision(horizDist);
            else
                EnterState(BossState.P2Idle);
            return;
        }

        if (horizDist <= skillCastRange && Time.time >= nextAttackTime)
        {
            if (Random.value < 0.5f)
            {
                currentAttackMode = nextSkillIndex == 0 ? AttackMode.SkillFlameWave : AttackMode.SkillHellfireBolt;
                nextSkillIndex = (nextSkillIndex + 1) % 2;
                EnterState(BossState.P2CastSkill);
                return;
            }
            nextAttackTime = Time.time + 0.45f;
        }

        float dir = dx >= 0f ? 1f : -1f;
        float nextX = Mathf.Clamp(transform.position.x + dir * p2MoveSpeed * Time.deltaTime,
            Map3WastelandParallaxBG.ArenaMinX + 3f, Map3WastelandParallaxBG.ArenaMaxX - 3f);
        transform.position = new Vector3(nextX, Map3WastelandParallaxBG.GroundSurfaceY, 0f);
    }

    private void UpdateP2Cleave()
    {
        if (p2Cleave == null || p2Cleave.Length == 0)
        {
            EnterState(BossState.P2Idle);
            return;
        }

        frameTimer += Time.deltaTime;
        const float frameDur = 1f / 14f;
        while (frameTimer >= frameDur)
        {
            frameTimer -= frameDur;
            frameIndex++;

            if (frameIndex == 9 && !meleeHitFired)
            {
                meleeHitFired = true;
                ExecuteP2CleaveHit();
            }

            if (frameIndex >= p2Cleave.Length)
            {
                nextAttackTime = Time.time + attackCooldown * 0.85f;
                EnterState(BossState.P2Idle);
                return;
            }
            if (sr != null) sr.sprite = p2Cleave[frameIndex];
        }
    }

    private void ExecuteP2CleaveHit()
    {
        float dir = facingRight ? 1f : -1f;
        Vector3 hitCenter = transform.position + new Vector3(dir * 3.8f, 1.5f, 0f);

        CombatVFX.SpawnShockwave(hitCenter + Vector3.down * 1.2f, new Color(1f, 0.42f, 0.12f, 0.9f), 0.35f, 5.2f, 0.35f);
        CameraShake.Shake(0.32f);

        if (playerTr != null)
        {
            Vector2 delta = playerTr.position - transform.position;
            bool inFront = (dir > 0f && delta.x >= -1.0f && delta.x <= 6.8f) ||
                           (dir < 0f && delta.x <= 1.0f && delta.x >= -6.8f);
            bool inHeight = delta.y >= -1.0f && delta.y <= 4.8f;

            if (inFront && inHeight)
            {
                var playerComp = playerTr.GetComponent<Player>();
                if (playerComp != null)
                    playerComp.TakeDamageP(p2CleaveDamage, transform.position, gameObject);
            }
        }
    }

    // ==================== SHARED FIRE SKILL CASTING (BOTH PHASE 1 & PHASE 2) ====================

    private void UpdateCastSkill(bool isPhase2)
    {
        FacePlayer();

        // Phase 1 Flying Demon uses its 8-frame ATTACK.png (jaw opens wide glowing fire on frame 4) to spit Fire Skills!
        if (!isPhase2)
        {
            transform.position = new Vector3(transform.position.x, GetP1HoverY(), 0f);
            if (p1Attack == null || p1Attack.Length == 0)
            {
                EnterState(BossState.P1Idle);
                return;
            }

            frameTimer += Time.deltaTime;
            const float p1FrameDur = 1f / 11f;
            while (frameTimer >= p1FrameDur)
            {
                frameTimer -= p1FrameDur;
                frameIndex++;

                if (frameIndex == 4 && !skillLaunched)
                {
                    skillLaunched = true;
                    float dir = facingRight ? 1f : -1f;
                    CombatVFX.SpawnBurst(transform.position + new Vector3(dir * 1.8f, 1.5f, 0f), new Color(1f, 0.55f, 0.15f, 1f), 12, 2f, 6f, 0.2f, 0.35f, 3f);
                    CameraShake.Shake(0.22f);
                    if (currentAttackMode == AttackMode.SkillFlameWave)
                        SpawnFlameWave(dir, false);
                    else
                        SpawnHellfireBolt(dir, false);
                }

                if (frameIndex >= p1Attack.Length)
                {
                    nextAttackTime = Time.time + attackCooldown;
                    EnterState(BossState.P1Idle);
                    return;
                }
                if (sr != null) sr.sprite = p1Attack[frameIndex];
            }
            return;
        }

        // Phase 2 Infernal Demon Lord uses its dedicated channeling stance (NOT normal Cleave)
        StepLoopAnim(p2Idle, 11f);
        castTimer += Time.deltaTime;
        const float windupDur = 0.42f;
        const float totalDur = 0.72f;

        if (!skillLaunched && castTimer >= windupDur)
        {
            skillLaunched = true;
            float dir = facingRight ? 1f : -1f;
            CombatVFX.SpawnBurst(transform.position + new Vector3(dir * 2.0f, 2.2f, 0f), new Color(1f, 0.55f, 0.15f, 1f), 12, 2f, 6f, 0.2f, 0.35f, 3f);
            CameraShake.Shake(0.24f);

            if (currentAttackMode == AttackMode.SkillFlameWave)
            {
                SpawnFlameWave(dir, true);
            }
            else
            {
                SpawnHellfireBolt(dir, true);
                StartCoroutine(SpawnDelayedSecondBolt(dir));
            }
        }

        if (castTimer >= totalDur)
        {
            nextAttackTime = Time.time + attackCooldown * 0.85f;
            EnterState(BossState.P2Idle);
        }
    }

    private void SpawnFlameWave(float dir, bool isPhase2)
    {
        var fxGo = new GameObject("DemonBoss_FlameWave");
        float offset = isPhase2 ? 3.4f : 2.4f;
        fxGo.transform.position = new Vector3(transform.position.x + dir * offset, Map3WastelandParallaxBG.GroundSurfaceY, 0f);
        var wave = fxGo.AddComponent<DemonBossFlameWaveFX>();
        wave.Init(dir, isPhase2 ? 10.2f : 8.4f, isPhase2 ? skillDamage + 0.5f : skillDamage, gameObject);
    }

    private void SpawnHellfireBolt(float dir, bool isPhase2)
    {
        var fxGo = new GameObject("DemonBoss_HellfireBolt");
        float offset = isPhase2 ? 3.0f : 2.2f;
        fxGo.transform.position = new Vector3(transform.position.x + dir * offset, Map3WastelandParallaxBG.GroundSurfaceY + 1.55f, 0f);
        var bolt = fxGo.AddComponent<DemonBossFireballFX>();
        bolt.Init(dir, isPhase2 ? 14.8f : 12.2f, isPhase2 ? skillDamage + 0.5f : skillDamage, gameObject);
    }

    private IEnumerator SpawnDelayedSecondBolt(float dir)
    {
        yield return new WaitForSeconds(0.24f);
        if (alive && IsPhase2 && this != null) SpawnHellfireBolt(dir, true);
    }

    private void UpdateP2TakeHit()
    {
        if (p2TakeHit == null || p2TakeHit.Length == 0)
        {
            EnterState(BossState.P2Idle);
            return;
        }

        frameTimer += Time.deltaTime;
        const float frameDur = 1f / 14f;
        while (frameTimer >= frameDur)
        {
            frameTimer -= frameDur;
            frameIndex++;
            if (frameIndex >= p2TakeHit.Length)
            {
                EnterState(BossState.P2Idle);
                return;
            }
            if (sr != null) sr.sprite = p2TakeHit[frameIndex];
        }
    }

    private void UpdateP2Death()
    {
        if (p2Death == null || p2Death.Length == 0)
        {
            OnFinalDeathFinished();
            return;
        }

        frameTimer += Time.deltaTime;
        const float frameDur = 1f / 11f;
        while (frameTimer >= frameDur)
        {
            frameTimer -= frameDur;
            frameIndex++;
            if (frameIndex >= p2Death.Length)
            {
                OnFinalDeathFinished();
                return;
            }
            if (sr != null) sr.sprite = p2Death[frameIndex];
        }
    }

    private void OnFinalDeathFinished()
    {
        var gm = FindAnyObjectByType<GameManager>();
        if (gm != null) gm.GameWin();
        Destroy(gameObject);
    }

    private void StepLoopAnim(Sprite[] seq, float fps)
    {
        if (seq == null || seq.Length == 0) return;
        frameTimer += Time.deltaTime;
        float frameDur = 1f / fps;
        while (frameTimer >= frameDur)
        {
            frameTimer -= frameDur;
            frameIndex = (frameIndex + 1) % seq.Length;
            if (sr != null) sr.sprite = seq[frameIndex];
        }
    }

    // ==================== IDamageable ====================

    public void TakeDamage(float amount, Vector2 hitPoint)
    {
        TakeDamage(amount, (Vector3)hitPoint, null);
    }

    public void TakeDamage(float amount)
    {
        TakeDamage(amount, transform.position, null);
    }

    public void TakeDamage(float amount, Vector3 hitSource, GameObject attacker)
    {
        if (!alive) return;
        if (state == BossState.P1Death || state == BossState.Phase2Warning ||
            state == BossState.P2IntroReverseDeath || state == BossState.P2Death)
            return;

        // If player hits Flying Demon before walking into awakeningDistance, wake it up immediately
        if (state == BossState.Dormant)
        {
            ProCombatHUD.RegisterDemonBoss(this);
            EnterState(BossState.P1Idle);
        }

        float dmg = Mathf.Max(1f, amount);
        currentHp = Mathf.Max(0f, currentHp - dmg);
        hitFlashUntil = Time.time + 0.14f;

        float popupY = IsPhase2 ? 4.2f : 2.6f;
        DamagePopup.Spawn(transform.position + Vector3.up * popupY, dmg, new Color(1f, 0.92f, 0.45f));

        if (currentHp <= 0f)
        {
            if (!IsPhase2)
            {
                // Phase 1 defeated -> Play Flying Demon DEATH -> Warning Banner -> Phase 2 Awakening!
                if (bodyCol != null) bodyCol.enabled = false;
                CombatVFX.SpawnShockwave(transform.position + Vector3.up * 1.5f, new Color(1f, 0.35f, 0.1f, 0.95f), 0.4f, 7.5f, 0.5f);
                CameraShake.Shake(0.35f);
                EnterState(BossState.P1Death);
            }
            else
            {
                DieFinal();
            }
            return;
        }

        if (Time.time >= nextHurtAnimTime)
        {
            if (!IsPhase2 && state != BossState.P1Attack && state != BossState.P1CastSkill)
            {
                nextHurtAnimTime = Time.time + 1.25f;
                EnterState(BossState.P1Hurt);
            }
            else if (IsPhase2 && state != BossState.P2Cleave && state != BossState.P2CastSkill)
            {
                nextHurtAnimTime = Time.time + 1.35f;
                EnterState(BossState.P2TakeHit);
            }
        }
    }

    private void DieFinal()
    {
        if (!alive) return;
        alive = false;
        if (bodyCol != null) bodyCol.enabled = false;
        ProCombatHUD.UnregisterDemonBoss(this);

        KillStreakManager.Get().RegisterKill(transform.position);
        RunManager.Get().AddGold(150);
        RunManager.Get().AddCells(30);
        CombatVFX.SpawnShockwave(transform.position + Vector3.up * 2.0f, new Color(1f, 0.35f, 0.1f, 0.95f), 0.5f, 10f, 0.6f);
        CameraShake.Shake(0.45f);

        EnterState(BossState.P2Death);
    }
}

/// <summary>
/// Shared sprite loader for Map 3 Demon Boss Fire Skill FX (Assets/Resources/Map3BossFX/).
/// </summary>
internal static class DemonBossFxAssets
{
    private static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => cache.Clear();

    public static Sprite[] Load(string prefix, int count, Vector2 pivot, float ppu)
    {
        string key = $"{prefix}_{pivot.y:F2}_{ppu:F1}";
        if (cache.TryGetValue(key, out var cached) && cached != null && cached.Length > 0 && cached[0] != null)
            return cached;

        var list = new List<Sprite>(count);
        for (int i = 0; i < count; i++)
        {
            var tex = Resources.Load<Texture2D>($"Map3BossFX/{prefix}_{i}");
            if (tex == null)
            {
                var sp = Resources.Load<Sprite>($"Map3BossFX/{prefix}_{i}");
                if (sp != null) tex = sp.texture;
            }
            if (tex == null) break;

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu);
            s.name = $"DemonFX_{prefix}_{i}";
            list.Add(s);
        }

        var arr = list.ToArray();
        if (arr.Length > 0) cache[key] = arr;
        return arr;
    }
}

/// <summary>
/// Skill 1 — Infernal Flame Wave (flame_spawn_0..2 -> flame_loop_0..3 -> flame_end_0..6).
/// </summary>
public class DemonBossFlameWaveFX : MonoBehaviour
{
    private Sprite[] sSpawn, sLoop, sEnd;
    private SpriteRenderer sr;
    private float dir, speed, damage;
    private GameObject owner;
    private Player cachedPlayer;
    private bool hasHitPlayer;

    public void Init(float moveDir, float moveSpeed, float dmg, GameObject bossOwner)
    {
        dir = moveDir >= 0f ? 1f : -1f;
        speed = moveSpeed;
        damage = dmg;
        owner = bossOwner;

        Vector2 pivot = new Vector2(0.5f, 0.14f);
        const float ppu = 11.5f;
        sSpawn = DemonBossFxAssets.Load("flame_spawn", 3, pivot, ppu);
        sLoop = DemonBossFxAssets.Load("flame_loop", 4, pivot, ppu);
        sEnd = DemonBossFxAssets.Load("flame_end", 7, pivot, ppu);

        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 14;
        sr.flipX = dir < 0f;
        sr.color = Color.white;
        if (sSpawn != null && sSpawn.Length > 0) sr.sprite = sSpawn[0];

        cachedPlayer = Object.FindAnyObjectByType<Player>();
        StartCoroutine(RunRoutine());
    }

    private IEnumerator RunRoutine()
    {
        if (sSpawn != null)
        {
            for (int i = 0; i < sSpawn.Length; i++)
            {
                sr.sprite = sSpawn[i];
                yield return new WaitForSeconds(1f / 16f);
            }
        }

        float travelTime = 1.65f;
        float timer = 0f;
        int loopIdx = 0;
        float animTimer = 0f;
        const float loopDur = 1f / 14f;

        while (timer < travelTime)
        {
            float dt = Time.deltaTime;
            timer += dt;
            animTimer += dt;

            float nx = transform.position.x + dir * speed * dt;
            transform.position = new Vector3(nx, Map3WastelandParallaxBG.GroundSurfaceY, 0f);

            if (sLoop != null && sLoop.Length > 0 && animTimer >= loopDur)
            {
                animTimer -= loopDur;
                loopIdx = (loopIdx + 1) % sLoop.Length;
                sr.sprite = sLoop[loopIdx];
            }

            if (!hasHitPlayer && cachedPlayer != null)
            {
                var pCol = cachedPlayer.GetComponent<Collider2D>();
                Bounds fxBox = new Bounds(transform.position + Vector3.up * 1.25f, new Vector3(2.8f, 2.5f, 2f));
                bool hit = pCol != null
                    ? fxBox.Intersects(pCol.bounds)
                    : (Mathf.Abs(cachedPlayer.transform.position.x - transform.position.x) <= 1.85f &&
                       Mathf.Abs(cachedPlayer.transform.position.y - (transform.position.y + 1.1f)) <= 1.9f);
                if (hit)
                {
                    hasHitPlayer = true;
                    cachedPlayer.TakeDamageP(damage, transform.position, owner);
                    break;
                }
            }

            if (nx <= Map3WastelandParallaxBG.ArenaMinX + 1f || nx >= Map3WastelandParallaxBG.ArenaMaxX - 1f)
                break;

            yield return null;
        }

        if (sEnd != null)
        {
            for (int i = 0; i < sEnd.Length; i++)
            {
                sr.sprite = sEnd[i];
                yield return new WaitForSeconds(1f / 15f);
            }
        }

        Destroy(gameObject);
    }
}

/// <summary>
/// Skill 2 — Hellfire Bolt (bolt_fly_0..3 -> bolt_hit_0..5).
/// </summary>
public class DemonBossFireballFX : MonoBehaviour
{
    private Sprite[] sFly, sHit;
    private SpriteRenderer sr;
    private float dir, speed, damage;
    private GameObject owner;
    private Player cachedPlayer;

    public void Init(float moveDir, float moveSpeed, float dmg, GameObject bossOwner)
    {
        dir = moveDir >= 0f ? 1f : -1f;
        speed = moveSpeed;
        damage = dmg;
        owner = bossOwner;

        Vector2 pivot = new Vector2(0.5f, 0.5f);
        const float ppu = 12.5f;
        sFly = DemonBossFxAssets.Load("bolt_fly", 4, pivot, ppu);
        sHit = DemonBossFxAssets.Load("bolt_hit", 6, pivot, ppu);

        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 15;
        sr.flipX = dir < 0f;
        sr.color = Color.white;
        if (sFly != null && sFly.Length > 0) sr.sprite = sFly[0];

        cachedPlayer = Object.FindAnyObjectByType<Player>();
        StartCoroutine(RunRoutine());
    }

    private IEnumerator RunRoutine()
    {
        float maxFlight = 1.85f;
        float timer = 0f;
        int flyIdx = 0;
        float animTimer = 0f;
        const float flyDur = 1f / 16f;

        while (timer < maxFlight)
        {
            float dt = Time.deltaTime;
            timer += dt;
            animTimer += dt;

            float nx = transform.position.x + dir * speed * dt;
            transform.position = new Vector3(nx, transform.position.y, 0f);

            if (sFly != null && sFly.Length > 0 && animTimer >= flyDur)
            {
                animTimer -= flyDur;
                flyIdx = (flyIdx + 1) % sFly.Length;
                sr.sprite = sFly[flyIdx];
            }

            if (cachedPlayer != null)
            {
                var pCol = cachedPlayer.GetComponent<Collider2D>();
                Bounds fxBox = new Bounds(transform.position, new Vector3(2.4f, 2.2f, 2f));
                bool hit = pCol != null
                    ? fxBox.Intersects(pCol.bounds)
                    : (Mathf.Abs(cachedPlayer.transform.position.x - transform.position.x) <= 1.6f &&
                       Mathf.Abs(cachedPlayer.transform.position.y - transform.position.y) <= 1.8f);
                if (hit)
                {
                    cachedPlayer.TakeDamageP(damage, transform.position, owner);
                    break;
                }
            }

            if (nx <= Map3WastelandParallaxBG.ArenaMinX + 1f || nx >= Map3WastelandParallaxBG.ArenaMaxX - 1f)
                break;

            yield return null;
        }

        CameraShake.Shake(0.16f);
        if (sHit != null)
        {
            for (int i = 0; i < sHit.Length; i++)
            {
                sr.sprite = sHit[i];
                yield return new WaitForSeconds(1f / 18f);
            }
        }

        Destroy(gameObject);
    }
}
