using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Map 2 Aerial Monster: FLYING EYE from LuizMelo's "Monsters Creatures Fantasy" pack.
/// - Hovers in the air above platforms with full Flight (8) animation.
/// - When the Player enters its detection zone, swoops DOWN from the sky to attack with Attack (8) / Attack2 (8).
/// - Full Take Hit (4) and Death (4) animations (drops to ground and fades out).
/// </summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public class Map2FlyingEye : MonoBehaviour, IDamageable
{
    [Header("Stats")]
    public float maxHealth = 20f;
    public float patrolSpeed = 2.2f;
    public float swoopSpeed = 4.8f;
    public float returnSpeed = 3.2f;
    public float attackDamage = 5f;
    public float aggroRangeX = 9.5f;
    public float aggroRangeY = 7.5f;
    public float leashRange = 14.5f;
    public float attackRange = 1.85f;
    public float attackCooldown = 1.2f;
    public float patrolWidth = 3.4f;
    public int goldReward = 11;
    public int cellReward = 3;

    private enum State { Flight, Attack, TakeHit, Death }

    private static readonly Dictionary<string, Sprite[]> animCache = new Dictionary<string, Sprite[]>();

    private Sprite[] sFlight, sAttack, sAttack2, sTakeHit, sDeath;
    private SpriteRenderer sr;
    private CircleCollider2D bodyCol;
    private Rigidbody2D rb;
    private Transform playerTr;

    private Vector3 homePos;
    private bool hasHomePos;
    private float hoverSeed;

    private State state = State.Flight;
    private bool useAttack2;
    private int frameIndex;
    private float frameTimer;
    private bool hitFiredThisAttack;

    private float currentHp;
    private bool isDead;
    private bool facingRight = true;
    private bool isAggro;
    private float nextAttackTime;
    private float retreatUntil;

    private GameObject hpBarRoot;
    private Transform hpFillTr;
    private float displayedHpRatio = 1f;
    private static Sprite solidSprite;

    public bool IsDead => isDead;
    public bool IsAlive => !isDead;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        animCache.Clear();
        solidSprite = null;
    }

    private static Sprite[] LoadAnim(string animName, int count)
    {
        if (animCache.TryGetValue(animName, out var cached) && cached != null && cached.Length > 0 && cached[0] != null)
            return cached;

        var list = new List<Sprite>(count);
        for (int i = 0; i < count; i++)
        {
            string resPath = $"Map2Monsters/FlyingEye/{animName}_{i}";
            Texture2D tex = Resources.Load<Texture2D>(resPath);
            if (tex == null)
            {
                var sp = Resources.Load<Sprite>(resPath);
                if (sp != null) tex = sp.texture;
            }
            if (tex == null) break;

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            // 31px / 12.5 = ~2.48u tall to match player-scale monsters
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 12.5f);
            sprite.name = $"FlyingEye_{animName}_{i}";
            list.Add(sprite);
        }

        var arr = list.ToArray();
        if (arr.Length > 0) animCache[animName] = arr;
        return arr;
    }

    private void LoadAllAnimations()
    {
        sFlight = LoadAnim("flight", 8);
        sAttack = LoadAnim("attack", 8);
        sAttack2 = LoadAnim("attack2", 8);
        sTakeHit = LoadAnim("takehit", 4);
        sDeath = LoadAnim("death", 4);
    }

    private void OnEnable()
    {
        EnsureComponents();
        LoadAllAnimations();
        if (sr != null && sFlight != null && sFlight.Length > 0 && sr.sprite == null)
            sr.sprite = sFlight[0];
    }

    private void Start()
    {
        EnsureComponents();
        LoadAllAnimations();
        if (sr != null && sFlight != null && sFlight.Length > 0)
            sr.sprite = sFlight[0];

        if (!Application.isPlaying) return;

        homePos = transform.position;
        hasHomePos = true;
        hoverSeed = Random.Range(0f, 100f);
        currentHp = maxHealth;
        isDead = false;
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
        sr.sortingOrder = 6;

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0) gameObject.layer = enemyLayer;
        try { gameObject.tag = "Enemy"; } catch { }

        bodyCol = GetComponent<CircleCollider2D>();
        if (bodyCol == null) bodyCol = gameObject.AddComponent<CircleCollider2D>();
        bodyCol.radius = 1.15f;
        bodyCol.isTrigger = true;

        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }
    }

    private void BuildHpBar()
    {
        if (hpBarRoot != null) return;
        hpBarRoot = new GameObject("HPBar");
        hpBarRoot.transform.SetParent(transform, false);
        hpBarRoot.transform.localPosition = new Vector3(0f, 1.65f, 0f);

        Sprite solid = GetSolidSprite();
        var bg = new GameObject("Bg");
        bg.transform.SetParent(hpBarRoot.transform, false);
        bg.transform.localPosition = new Vector3(-0.68f, 0f, 0f);
        bg.transform.localScale = new Vector3(1.36f, 0.20f, 1f);
        var bgSr = bg.AddComponent<SpriteRenderer>();
        bgSr.sprite = solid;
        bgSr.color = new Color(0.05f, 0.05f, 0.08f, 0.94f);
        CombatVFX.ApplyVfxLayer(bgSr, 118);

        var fill = new GameObject("Fill");
        fill.transform.SetParent(hpBarRoot.transform, false);
        fill.transform.localPosition = new Vector3(-0.62f, 0f, 0f);
        fill.transform.localScale = new Vector3(1.24f, 0.12f, 1f);
        var fillSr = fill.AddComponent<SpriteRenderer>();
        fillSr.sprite = solid;
        fillSr.color = new Color(0.95f, 0.22f, 0.28f, 1f);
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

        if (state == State.TakeHit || state == State.Attack) return;

        UpdateFlightAI();
    }

    private void UpdateFlightAI()
    {
        if (!hasHomePos) { homePos = transform.position; hasHomePos = true; }

        float speedMult = 1f;
        var status = GetComponent<StatusEffectController>();
        if (status != null) speedMult = status.SpeedMultiplier;

        if (playerTr != null)
        {
            Vector3 pTarget = playerTr.position + Vector3.up * 0.95f;
            float dxFromHome = Mathf.Abs(playerTr.position.x - homePos.x);
            float dyFromHome = Mathf.Abs(playerTr.position.y - homePos.y);
            float distToPlayer = Vector2.Distance(transform.position, pTarget);

            if (!isAggro && dxFromHome <= aggroRangeX && dyFromHome <= aggroRangeY)
                isAggro = true;
            else if (isAggro && Vector2.Distance(homePos, playerTr.position) > leashRange)
                isAggro = false;

            if (isAggro)
            {
                facingRight = pTarget.x >= transform.position.x;
                if (sr != null) sr.flipX = !facingRight;

                // Brief pull-up right after an attack so combat feels dynamic
                if (Time.time < retreatUntil)
                {
                    Vector3 retreatTarget = pTarget + new Vector3(facingRight ? -1.8f : 1.8f, 2.2f, 0f);
                    transform.position = Vector3.MoveTowards(transform.position, retreatTarget, returnSpeed * speedMult * Time.deltaTime);
                    return;
                }

                // Swoop down toward the player!
                if (distToPlayer <= attackRange && Time.time >= nextAttackTime)
                {
                    StartAttack();
                    return;
                }

                // Approach slightly in front of player's chest height
                Vector3 swoopPos = pTarget + new Vector3(facingRight ? -1.1f : 1.1f, 0.25f, 0f);
                transform.position = Vector3.MoveTowards(transform.position, swoopPos, swoopSpeed * speedMult * Time.deltaTime);
                return;
            }
        }

        // Hover patrol smoothly in the sky above its territory
        float t = Time.time * 0.85f + hoverSeed;
        Vector3 patrolTarget = homePos + new Vector3(Mathf.Sin(t) * patrolWidth, Mathf.Sin(t * 2.1f) * 0.65f, 0f);
        float moveX = patrolTarget.x - transform.position.x;
        if (Mathf.Abs(moveX) > 0.05f)
        {
            facingRight = moveX > 0f;
            if (sr != null) sr.flipX = !facingRight;
        }
        transform.position = Vector3.MoveTowards(transform.position, patrolTarget, patrolSpeed * speedMult * Time.deltaTime);
    }

    private void StartAttack()
    {
        useAttack2 = !useAttack2 && sAttack2 != null && sAttack2.Length > 0;
        hitFiredThisAttack = false;
        nextAttackTime = Time.time + attackCooldown;
        EnterState(State.Attack);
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
            case State.Attack:  return (useAttack2 && sAttack2 != null && sAttack2.Length > 0) ? sAttack2 : sAttack;
            case State.TakeHit: return sTakeHit;
            case State.Death:   return sDeath;
            default:            return sFlight;
        }
    }

    private float GetFps()
    {
        switch (state)
        {
            case State.Flight:  return 11f;
            case State.Attack:  return 11.5f;
            case State.TakeHit: return 10f;
            case State.Death:   return 7f;
            default:            return 10f;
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
                DealBiteHitToPlayer();
            }

            if (frameIndex >= frames.Length)
            {
                if (state == State.Death)
                {
                    frameIndex = frames.Length - 1;
                    sr.sprite = frames[frameIndex];
                    return;
                }
                else if (state == State.Attack)
                {
                    retreatUntil = Time.time + 0.55f;
                    EnterState(State.Flight);
                    return;
                }
                else if (state == State.TakeHit)
                {
                    EnterState(State.Flight);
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

    private void DealBiteHitToPlayer()
    {
        if (playerTr == null || isDead) return;
        float dist = Vector2.Distance(transform.position, playerTr.position + Vector3.up * 0.9f);
        if (dist <= attackRange + 0.65f)
        {
            var p = playerTr.GetComponent<Player>();
            if (p != null)
                p.TakeDamageP(attackDamage, transform.position, gameObject);
        }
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
        hpFillTr.localScale = new Vector3(1.24f * displayedHpRatio, 0.12f, 1f);
    }

    public void TakeDamage(float amount, Vector2 hitPoint)
    {
        TakeDamageDirect(amount, isCrit: false, fromPassive: false);
    }

    public void TakeDamageDirect(float amount, bool isCrit = false, bool fromPassive = false)
    {
        if (isDead) return;
        isAggro = true;

        currentHp = Mathf.Max(0f, currentHp - amount);
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();

        if (fromPassive)
            DamagePopup.SpawnGray(transform.position + Vector3.up * 0.4f, amount);
        else
            DamagePopup.Spawn(transform.position + Vector3.up * 0.4f, amount, isCrit ? new Color(1f, 0.85f, 0.2f) : Color.white, isCrit);

        if (currentHp <= 0f)
        {
            Die();
        }
        else if (state != State.Attack)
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
        if (hpBarRoot != null) hpBarRoot.SetActive(false);

        RunManager.Get().AddGold(goldReward);
        RunManager.Get().AddCells(cellReward);
        KillStreakManager.Get().RegisterKill(transform.position);
        CurseSystem.OnEnemyKilled();
        DamagePopup.SpawnCoin(transform.position + Vector3.up * 0.4f, goldReward);

        StartCoroutine(DeathDropAndFadeRoutine());
    }

    private IEnumerator DeathDropAndFadeRoutine()
    {
        float fallSpeed = 0f;
        float t = 0f;
        while (t < 0.7f)
        {
            t += Time.deltaTime;
            fallSpeed += 12f * Time.deltaTime;
            transform.position += Vector3.down * fallSpeed * Time.deltaTime;
            yield return null;
        }
        float fade = 0f;
        while (fade < 0.4f)
        {
            fade += Time.deltaTime;
            if (sr != null)
                sr.color = new Color(1f, 1f, 1f, 1f - (fade / 0.4f));
            yield return null;
        }
        Destroy(gameObject);
    }
}
