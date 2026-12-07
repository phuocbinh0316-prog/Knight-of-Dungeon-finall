using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum FantasyMonsterKind
{
    Skeleton,
    Goblin,
    Mushroom
}

/// <summary>
/// Map 2 Ground Monster from LuizMelo's "Monsters Creatures Fantasy" pack.
/// Supports Skeleton, Goblin, and Mushroom with full sliced animations:
/// - Idle (4), Walk/Run (4 or 8), Attack (8), Attack2 (8), Shield (4 for Skeleton), Take Hit (4), Death (4).
/// </summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public class Map2FantasyMonster : MonoBehaviour, IDamageable
{
    [Header("Monster Type")]
    public FantasyMonsterKind monsterKind = FantasyMonsterKind.Skeleton;

    [Header("Stats")]
    public float maxHealth = 28f;
    public float moveSpeed = 2.6f;
    public float chaseSpeed = 3.5f;
    public float attackDamage = 6f;
    public float aggroRange = 7.5f;
    public float attackRange = 2.1f;
    public float attackCooldown = 1.15f;
    public int goldReward = 10;
    public int cellReward = 3;

    private enum State { Idle, Walk, Attack, Shield, TakeHit, Death }

    private static readonly Dictionary<string, Sprite[]> animCache = new Dictionary<string, Sprite[]>();

    private Sprite[] sIdle, sWalk, sAttack, sAttack2, sShield, sTakeHit, sDeath;
    private SpriteRenderer sr;
    private Rigidbody2D rb;
    private BoxCollider2D bodyCol;
    private Transform playerTr;

    private State state = State.Idle;
    private bool useAttack2;
    private int frameIndex;
    private float frameTimer;
    private bool hitFiredThisAttack;

    private float currentHp;
    private bool isDead;
    private bool facingRight = true;
    private float nextAttackTime;
    private float nextTurnTime;
    private float idlePauseUntil;
    private float shieldUntil;
    private float nextShieldAllowedTime;

    private GameObject hpBarRoot;
    private Transform hpFillTr;
    private float displayedHpRatio = 1f;
    private static Sprite solidSprite;

    public bool IsDead => isDead;
    public bool IsAlive => !isDead;
    public bool IsFacingRight => facingRight;
    public bool IsShielding => state == State.Shield && !isDead;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        animCache.Clear();
        solidSprite = null;
    }

    private static float GetPpuForKind(string monsterFolder)
    {
        // Match Fire Knight player visual height (~3.1 - 3.3 world units)
        if (monsterFolder == "Skeleton") return 15.5f; // 51px / 15.5 = 3.29u
        if (monsterFolder == "Goblin")   return 12.0f; // 36px / 12.0 = 3.00u
        return 12.2f;                                  // Mushroom: 37px / 12.2 = 3.03u
    }

    private static Sprite[] LoadAnim(string monsterFolder, string animName, int count)
    {
        string key = $"{monsterFolder}/{animName}";
        if (animCache.TryGetValue(key, out var cached) && cached != null && cached.Length > 0 && cached[0] != null)
            return cached;

        float ppu = GetPpuForKind(monsterFolder);
        var list = new List<Sprite>(count);
        for (int i = 0; i < count; i++)
        {
            string resPath = $"Map2Monsters/{monsterFolder}/{animName}_{i}";
            Texture2D tex = Resources.Load<Texture2D>(resPath);
            if (tex == null)
            {
                var sp = Resources.Load<Sprite>(resPath);
                if (sp != null) tex = sp.texture;
            }
            if (tex == null) break;

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            // Feet sit at y=101 in 150x150 frame -> 49px from bottom -> pivotY = 49/150 = 0.3267f
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 49f / 150f), ppu);
            sprite.name = $"{monsterFolder}_{animName}_{i}";
            list.Add(sprite);
        }

        var arr = list.ToArray();
        if (arr.Length > 0) animCache[key] = arr;
        return arr;
    }

    private void LoadAllAnimations()
    {
        string folder = monsterKind.ToString();
        sIdle = LoadAnim(folder, "idle", 4);
        sWalk = LoadAnim(folder, "walk", monsterKind == FantasyMonsterKind.Skeleton ? 4 : 8);
        sAttack = LoadAnim(folder, "attack", 8);
        sAttack2 = LoadAnim(folder, "attack2", 8);
        sShield = monsterKind == FantasyMonsterKind.Skeleton ? LoadAnim(folder, "shield", 4) : null;
        sTakeHit = LoadAnim(folder, "takehit", 4);
        sDeath = LoadAnim(folder, "death", 4);
    }

    public void ConfigureStatsByKind()
    {
        switch (monsterKind)
        {
            case FantasyMonsterKind.Skeleton:
                maxHealth = 32f;
                moveSpeed = 2.2f;
                chaseSpeed = 3.1f;
                attackDamage = 7f;
                attackRange = 2.25f;
                attackCooldown = 1.25f;
                goldReward = 12;
                cellReward = 4;
                break;
            case FantasyMonsterKind.Goblin:
                maxHealth = 22f;
                moveSpeed = 3.1f;
                chaseSpeed = 4.3f;
                attackDamage = 5f;
                attackRange = 1.95f;
                attackCooldown = 0.95f;
                goldReward = 10;
                cellReward = 3;
                break;
            case FantasyMonsterKind.Mushroom:
                maxHealth = 28f;
                moveSpeed = 2.4f;
                chaseSpeed = 3.3f;
                attackDamage = 6f;
                attackRange = 2.0f;
                attackCooldown = 1.15f;
                goldReward = 11;
                cellReward = 3;
                break;
        }

        if (GameDifficulty.IsHard)
        {
            maxHealth *= GameDifficulty.EnemyHpMult;
            moveSpeed *= GameDifficulty.EnemySpeedMult;
            chaseSpeed *= GameDifficulty.EnemySpeedMult;
            attackDamage *= GameDifficulty.EnemyDamageMult;
            attackCooldown *= GameDifficulty.EnemyCooldownMult;
        }
    }

    private void OnEnable()
    {
        EnsureComponents();
        LoadAllAnimations();
        // Always refresh idle sprite in Edit Mode so updated scale/PPU appears immediately on Scene View
        if (sr != null && sIdle != null && sIdle.Length > 0)
            sr.sprite = sIdle[0];
    }

    private void Start()
    {
        EnsureComponents();
        LoadAllAnimations();
        if (sr != null && sIdle != null && sIdle.Length > 0)
            sr.sprite = sIdle[0];

        if (!Application.isPlaying) return;

        currentHp = maxHealth;
        isDead = false;
        facingRight = Random.value > 0.5f;
        ApplyFacing();
        BuildHpBar();

        var p = FindAnyObjectByType<Player>();
        if (p != null) playerTr = p.transform;
    }

    private void EnsureComponents()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        int enemySort = SortingLayer.NameToID("Enemy");
        if (enemySort != 0) sr.sortingLayerID = enemySort;
        sr.sortingOrder = 5;

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0) gameObject.layer = enemyLayer;
        try { gameObject.tag = "Enemy"; } catch { }

        bodyCol = GetComponent<BoxCollider2D>();
        if (bodyCol == null) bodyCol = gameObject.AddComponent<BoxCollider2D>();
        float colH = monsterKind == FantasyMonsterKind.Skeleton ? 3.0f : 2.7f;
        bodyCol.size = new Vector2(1.45f, colH);
        bodyCol.offset = new Vector2(0f, colH * 0.5f);

        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody2D>();
            rb.gravityScale = 2.5f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }
    }

    private void BuildHpBar()
    {
        if (hpBarRoot != null) return;
        hpBarRoot = new GameObject("HPBar");
        hpBarRoot.transform.SetParent(transform, false);
        float topY = monsterKind == FantasyMonsterKind.Skeleton ? 3.55f : 3.25f;
        hpBarRoot.transform.localPosition = new Vector3(0f, topY, 0f);

        Sprite solid = GetSolidSprite();
        // Centered outer black border (pivot is left-aligned (0, 0.5), so start at -0.78f for width 1.56f)
        var bg = new GameObject("Bg");
        bg.transform.SetParent(hpBarRoot.transform, false);
        bg.transform.localPosition = new Vector3(-0.78f, 0f, 0f);
        bg.transform.localScale = new Vector3(1.56f, 0.22f, 1f);
        var bgSr = bg.AddComponent<SpriteRenderer>();
        bgSr.sprite = solid;
        bgSr.color = new Color(0.05f, 0.05f, 0.08f, 0.94f);
        CombatVFX.ApplyVfxLayer(bgSr, 118);

        var fill = new GameObject("Fill");
        fill.transform.SetParent(hpBarRoot.transform, false);
        fill.transform.localPosition = new Vector3(-0.72f, 0f, 0f);
        fill.transform.localScale = new Vector3(1.44f, 0.14f, 1f);
        var fillSr = fill.AddComponent<SpriteRenderer>();
        fillSr.sprite = solid;
        fillSr.color = new Color(0.92f, 0.16f, 0.2f, 1f);
        CombatVFX.ApplyVfxLayer(fillSr, 119);
        hpFillTr = fill.transform;
    }

    private static Sprite GetSolidSprite()
    {
        if (solidSprite != null) return solidSprite;
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                tex.SetPixel(x, y, Color.white);
        tex.Apply();
        solidSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0f, 0.5f), 4f);
        return solidSprite;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (Time.timeScale <= 0f) return;

        UpdateHpBarVisual();
        StepAnimation();

        if (isDead) return;

        if (playerTr == null)
        {
            var p = FindAnyObjectByType<Player>();
            if (p != null) playerTr = p.transform;
        }

        if (state == State.TakeHit || state == State.Attack)
        {
            if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (state == State.Shield)
        {
            if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (Time.time >= shieldUntil)
                EnterState(State.Idle);
            return;
        }

        UpdateAI();
    }

    private void UpdateAI()
    {
        float speedMult = 1f;
        var status = GetComponent<StatusEffectController>();
        if (status != null) speedMult = status.SpeedMultiplier;

        if (playerTr != null)
        {
            float dx = playerTr.position.x - transform.position.x;
            float dy = Mathf.Abs(playerTr.position.y - transform.position.y);
            float distX = Mathf.Abs(dx);

            if (distX <= aggroRange && dy <= 3.2f)
            {
                // Face player
                if (distX > 0.2f)
                {
                    facingRight = dx > 0f;
                    ApplyFacing();
                }

                // In attack range -> Attack (or Skeleton Shield occasionally)
                if (distX <= attackRange)
                {
                    if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                    if (Time.time >= nextAttackTime)
                    {
                        if (monsterKind == FantasyMonsterKind.Skeleton && sShield != null && sShield.Length > 0
                            && Time.time >= nextShieldAllowedTime && Random.value < 0.22f)
                        {
                            StartShield();
                        }
                        else
                        {
                            StartAttack();
                        }
                    }
                    else if (state != State.Idle)
                    {
                        EnterState(State.Idle);
                    }
                    return;
                }

                // Chase player if ground ahead exists
                float dir = facingRight ? 1f : -1f;
                if (HasGroundAhead(dir) && !HasWallAhead(dir))
                {
                    if (rb != null) rb.linearVelocity = new Vector2(dir * chaseSpeed * speedMult, rb.linearVelocity.y);
                    if (state != State.Walk) EnterState(State.Walk);
                }
                else
                {
                    if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                    if (state != State.Idle) EnterState(State.Idle);
                }
                return;
            }
        }

        // Patrol smoothly across platform
        if (Time.time < idlePauseUntil)
        {
            if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (state != State.Idle) EnterState(State.Idle);
            return;
        }

        float pDir = facingRight ? 1f : -1f;
        if ((!HasGroundAhead(pDir) || HasWallAhead(pDir)) && Time.time >= nextTurnTime)
        {
            facingRight = !facingRight;
            ApplyFacing();
            nextTurnTime = Time.time + 0.5f;
            idlePauseUntil = Time.time + Random.Range(0.4f, 0.9f);
            if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            EnterState(State.Idle);
            return;
        }

        if (rb != null) rb.linearVelocity = new Vector2(pDir * moveSpeed * speedMult, rb.linearVelocity.y);
        if (state != State.Walk) EnterState(State.Walk);
    }

    private bool HasGroundAhead(float dir)
    {
        Vector2 origin = (Vector2)transform.position + new Vector2(dir * 0.85f, 0.35f);
        var hits = Physics2D.RaycastAll(origin, Vector2.down, 1.35f);
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null || c.isTrigger) continue;
            if (c.transform.IsChildOf(transform) || c.transform == transform) continue;
            if (c.GetComponentInParent<Player>() != null) continue;
            if (c.GetComponentInParent<Map2FantasyMonster>() != null) continue;
            if (c.GetComponentInParent<Map2FlyingEye>() != null) continue;
            return true;
        }
        return false;
    }

    private bool HasWallAhead(float dir)
    {
        Vector2 origin = (Vector2)transform.position + new Vector2(dir * 0.5f, 0.8f);
        var hits = Physics2D.RaycastAll(origin, new Vector2(dir, 0f), 0.55f);
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null || c.isTrigger) continue;
            if (c.transform.IsChildOf(transform) || c.transform == transform) continue;
            if (c.GetComponentInParent<Player>() != null) continue;
            if (c.GetComponentInParent<Map2FantasyMonster>() != null) continue;
            if (c.GetComponentInParent<Map2FlyingEye>() != null) continue;
            return true;
        }
        return false;
    }

    private void StartAttack()
    {
        useAttack2 = !useAttack2 && sAttack2 != null && sAttack2.Length > 0;
        hitFiredThisAttack = false;
        nextAttackTime = Time.time + attackCooldown;
        EnterState(State.Attack);
    }

    private void StartShield()
    {
        shieldUntil = Time.time + 1.15f;
        nextShieldAllowedTime = Time.time + 4.5f;
        EnterState(State.Shield);
    }

    private void EnterState(State newState)
    {
        state = newState;
        frameIndex = 0;
        frameTimer = 0f;
        var frames = GetCurrentFrames();
        if (sr != null && frames != null && frames.Length > 0)
            sr.sprite = frames[0];
    }

    private Sprite[] GetCurrentFrames()
    {
        switch (state)
        {
            case State.Walk:    return sWalk;
            case State.Attack:  return (useAttack2 && sAttack2 != null && sAttack2.Length > 0) ? sAttack2 : sAttack;
            case State.Shield:  return (sShield != null && sShield.Length > 0) ? sShield : sIdle;
            case State.TakeHit: return sTakeHit;
            case State.Death:   return sDeath;
            default:            return sIdle;
        }
    }

    private float GetFps()
    {
        switch (state)
        {
            case State.Idle:    return 7f;
            case State.Walk:    return monsterKind == FantasyMonsterKind.Skeleton ? 7.5f : 10f;
            case State.Attack:  return 10.5f;
            case State.Shield:  return 8f;
            case State.TakeHit: return 10f;
            case State.Death:   return 7f;
            default:            return 8f;
        }
    }

    private void StepAnimation()
    {
        var frames = GetCurrentFrames();
        if (frames == null || frames.Length == 0 || sr == null) return;

        frameTimer += Time.deltaTime;
        float dur = 1f / GetFps();
        while (frameTimer >= dur)
        {
            frameTimer -= dur;
            frameIndex++;

            if (state == State.Attack && !hitFiredThisAttack && frameIndex >= 6)
            {
                hitFiredThisAttack = true;
                DealMeleeHitToPlayer();
            }

            if (frameIndex >= frames.Length)
            {
                if (state == State.Death)
                {
                    frameIndex = frames.Length - 1;
                    sr.sprite = frames[frameIndex];
                    return;
                }
                else if (state == State.Shield && Time.time < shieldUntil)
                {
                    frameIndex = frames.Length - 1;
                }
                else if (state == State.Attack || state == State.TakeHit)
                {
                    EnterState(State.Idle);
                    return;
                }
                else
                {
                    frameIndex = 0;
                }
            }

            sr.sprite = frames[frameIndex];
        }
    }

    private void DealMeleeHitToPlayer()
    {
        if (playerTr == null || isDead) return;
        float dx = playerTr.position.x - transform.position.x;
        float dy = Mathf.Abs(playerTr.position.y - transform.position.y);
        bool inFront = (facingRight && dx >= -0.35f) || (!facingRight && dx <= 0.35f);
        if (inFront && Mathf.Abs(dx) <= attackRange + 0.55f && dy <= 2.1f)
        {
            var p = playerTr.GetComponent<Player>();
            if (p != null)
                p.TakeDamageP(attackDamage, transform.position, gameObject);
        }
    }

    private void ApplyFacing()
    {
        if (sr != null) sr.flipX = !facingRight;
    }

    private void UpdateHpBarVisual()
    {
        if (hpBarRoot == null || hpFillTr == null) return;
        if (isDead)
        {
            if (hpBarRoot.activeSelf) hpBarRoot.SetActive(false);
            return;
        }
        float ratio = maxHealth > 0f ? Mathf.Clamp01(currentHp / maxHealth) : 0f;
        displayedHpRatio = Mathf.Lerp(displayedHpRatio, ratio, Time.deltaTime * 10f);
        hpFillTr.localScale = new Vector3(1.44f * displayedHpRatio, 0.14f, 1f);
    }

    public void TakeDamage(float amount, Vector2 hitPoint)
    {
        TakeDamageDirect(amount, isCrit: false, fromPassive: false);
    }

    public void TakeDamageDirect(float amount, bool isCrit = false, bool fromPassive = false)
    {
        if (isDead) return;

        // Skeleton Shield blocks frontal hits!
        if (IsShielding)
        {
            DamagePopup.SpawnText(transform.position + Vector3.up * 1.6f, "BLOCK", Color.cyan, 4.8f);
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();
            return;
        }

        // Skeleton can reactively raise shield when hit if off cooldown
        if (monsterKind == FantasyMonsterKind.Skeleton && sShield != null && sShield.Length > 0
            && state != State.Attack && Time.time >= nextShieldAllowedTime && Random.value < 0.25f)
        {
            StartShield();
        }

        currentHp = Mathf.Max(0f, currentHp - amount);
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();

        if (fromPassive)
            DamagePopup.SpawnGray(transform.position + Vector3.up * 1.1f, amount);
        else
            DamagePopup.Spawn(transform.position + Vector3.up * 1.1f, amount, isCrit ? new Color(1f, 0.85f, 0.2f) : Color.white, isCrit);

        if (currentHp <= 0f)
        {
            Die();
        }
        else if (state != State.Attack && state != State.Shield)
        {
            EnterState(State.TakeHit);
        }
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;
        EnterState(State.Death);

        if (bodyCol != null) bodyCol.enabled = false;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }
        if (hpBarRoot != null) hpBarRoot.SetActive(false);

        RunManager.Get().AddGold(goldReward);
        RunManager.Get().AddCells(cellReward);
        KillStreakManager.Get().RegisterKill(transform.position);
        CurseSystem.OnEnemyKilled();
        DamagePopup.SpawnCoin(transform.position + Vector3.up * 0.9f, goldReward);

        StartCoroutine(DeathFadeRoutine());
    }

    private IEnumerator DeathFadeRoutine()
    {
        yield return new WaitForSeconds(0.85f);
        float t = 0f;
        while (t < 0.45f)
        {
            t += Time.deltaTime;
            if (sr != null)
                sr.color = new Color(1f, 1f, 1f, 1f - (t / 0.45f));
            yield return null;
        }
        Destroy(gameObject);
    }
}
