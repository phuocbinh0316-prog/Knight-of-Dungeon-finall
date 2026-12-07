using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Map 2 Final Boss — MINOTAUR WARLORD (Chierit's "Boss: Minotaur").
/// - Uses all animations from Assets/Resources/Map2Boss/ (idle 16f, walk 12f, atk1 16f, plus auto-loads optional death/takehit/atk2/atk3 if present).
/// - Size matches Map 1 Frost Guardian Boss (~5.56 world units tall, feet planted flush at pivotY = 0.10).
/// - Reverse-Death entrance sequence when player enters the boss arena.
/// - Uses ProCombatHUD's wolf_viciox Boss Health Bar.
/// - Drops the glowing Key ("Key" tag) upon defeat to clear Map 2 and advance to Map 3.
/// </summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public class Map2MinotaurBoss : MonoBehaviour, IDamageable
{
    [Header("Boss Identity & Stats")]
    [SerializeField] private string bossTitle = "MINOTAUR WARLORD";
    [SerializeField] private float maxHealth = 150f;
    [SerializeField] private float moveSpeed = 2.6f;
    [SerializeField] private float chargeSpeed = 7.4f;
    [SerializeField] private float awakeningDistance = 13.5f;
    [SerializeField] private float attackRange = 3.6f;
    [SerializeField] private float cleaveDamage1 = 2f;
    [SerializeField] private float cleaveDamage2 = 2.5f;
    [SerializeField] private float chargeDamage = 2.5f;
    [SerializeField] private GameObject keyPrefab;

    private enum BossState { Dormant, Intro, Idle, Walk, Atk1, Charge, Death }

    private static readonly Dictionary<string, Sprite[]> animCache = new Dictionary<string, Sprite[]>();

    private Sprite[] sIdle, sWalk, sAtk1, sDeath, sTakeHit;
    private SpriteRenderer sr;
    private Rigidbody2D rb;
    private BoxCollider2D bodyCol;
    private Transform playerTr;

    private BossState state = BossState.Dormant;
    private int frameIndex;
    private float frameTimer;
    private bool hit4Fired;
    private bool hit10Fired;

    private float currentHp;
    private bool alive = true;
    private bool facingRight = false; // Minotaur starts facing LEFT toward approaching player
    private float nextAttackTime;
    private float nextChargeTime;
    private float hitFlashUntil;

    private Vector3 baseScale = Vector3.one;

    public string BossTitle => bossTitle;
    public float CurrentHp => currentHp;
    public float MaxHealth => maxHealth;
    public bool IsAlive => alive;
    public bool IsDead => !alive;
    public bool IsPhase2 { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        animCache.Clear();
    }

    private static Sprite[] LoadSeq(string prefix, int maxCount)
    {
        if (animCache.TryGetValue(prefix, out var cached) && cached != null && cached.Length > 0 && cached[0] != null)
            return cached;

        var list = new List<Sprite>(maxCount);
        for (int i = 0; i < maxCount; i++)
        {
            string resPath = $"Map2Boss/{prefix}_{i}";
            Texture2D tex = Resources.Load<Texture2D>(resPath);
            if (tex == null)
            {
                var sp = Resources.Load<Sprite>(resPath);
                if (sp != null) tex = sp.texture;
            }
            if (tex == null) break;

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            // Feet sit at 16px from bottom of 288x160 frame; use 19px (0.11875) so hooves plant firmly onto the grass/tile surface with zero hover gap.
            // Visual height = 100px; PPU = 13.5 -> ~7.4 world units tall (matching Map 1 Frost Guardian Boss!).
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 19f / 160f), 13.5f);
            sprite.name = $"Minotaur_{prefix}_{i}";
            list.Add(sprite);
        }

        var arr = list.ToArray();
        if (arr.Length > 0) animCache[prefix] = arr;
        return arr;
    }

    private void LoadAllAnimations()
    {
        sIdle = LoadSeq("idle", 16);
        sWalk = LoadSeq("walk", 12);
        sAtk1 = LoadSeq("atk1", 16);
        sDeath = LoadSeq("death", 24);       // Optional if full pack death frames are added
        sTakeHit = LoadSeq("takehit", 8);    // Optional if full pack take_hit frames are added
    }

    private void OnEnable()
    {
        EnsureComponents();
        LoadAllAnimations();
        if (sr != null && sIdle != null && sIdle.Length > 0)
        {
            sr.sprite = sIdle[0];
            sr.flipX = facingRight;
            sr.color = Color.white;
        }
    }

    private void Start()
    {
        EnsureComponents();
        LoadAllAnimations();
        baseScale = transform.localScale;
        if (baseScale.x <= 0.01f) baseScale = Vector3.one;

        if (!Application.isPlaying)
        {
            if (sr != null && sIdle != null && sIdle.Length > 0)
                sr.sprite = sIdle[0];
            return;
        }

        // Keep serialized inspector values capped to balanced Boss stats (then scale up in Hard Mode)
        maxHealth = Mathf.Min(maxHealth, 150f) * GameDifficulty.EnemyHpMult;
        moveSpeed = Mathf.Min(moveSpeed, 2.6f) * GameDifficulty.EnemySpeedMult;
        chargeSpeed = Mathf.Min(chargeSpeed, 7.4f) * GameDifficulty.EnemySpeedMult;
        cleaveDamage1 = Mathf.Min(cleaveDamage1, 2f) * GameDifficulty.EnemyDamageMult;
        cleaveDamage2 = Mathf.Min(cleaveDamage2, 2.5f) * GameDifficulty.EnemyDamageMult;
        chargeDamage = Mathf.Min(chargeDamage, 2.5f) * GameDifficulty.EnemyDamageMult;

        currentHp = maxHealth;
        alive = true;
        IsPhase2 = false;
        state = BossState.Dormant;
        facingRight = false;
        ApplyFacing();

        // Snap cleanly onto the exact floor collider directly beneath the Boss's placed X position
        var floorHits = Physics2D.RaycastAll((Vector2)transform.position + Vector2.up * 2.0f, Vector2.down, 8.0f);
        System.Array.Sort(floorHits, (a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < floorHits.Length; i++)
        {
            var c = floorHits[i].collider;
            if (c == null || c.isTrigger) continue;
            if (c.transform.IsChildOf(transform) || c.transform == transform) continue;
            if (c.GetComponentInParent<Player>() != null) continue;
            transform.position = new Vector3(transform.position.x, floorHits[i].point.y, transform.position.z);
            break;
        }

        // Hide dormant boss & freeze physics (Kinematic) until player enters the arena so it NEVER falls through the floor!
        if (sr != null) sr.color = new Color(1f, 1f, 1f, 0f);
        if (bodyCol != null) bodyCol.enabled = false;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
        }

        var p = FindAnyObjectByType<Player>();
        if (p != null) playerTr = p.transform;
    }

    private void EnsureComponents()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        int enemySort = SortingLayer.NameToID("Enemy");
        if (enemySort != 0) sr.sortingLayerID = enemySort;
        sr.sortingOrder = 7;

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0) gameObject.layer = enemyLayer;
        try { gameObject.tag = "Enemy"; } catch { }

        bodyCol = GetComponent<BoxCollider2D>();
        if (bodyCol == null) bodyCol = gameObject.AddComponent<BoxCollider2D>();
        bodyCol.size = new Vector2(2.6f, 5.8f);
        bodyCol.offset = new Vector2(0f, 2.9f);

        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody2D>();
            rb.gravityScale = 2.5f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }
    }

    public void SetKeyPrefab(GameObject prefab)
    {
        keyPrefab = prefab;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (Time.timeScale <= 0f) return;

        if (playerTr == null)
        {
            var p = FindAnyObjectByType<Player>();
            if (p != null) playerTr = p.transform;
        }

        if (!alive) return;

        // Hit flash tint
        if (sr != null && state != BossState.Dormant && state != BossState.Intro)
        {
            Color baseTint = IsPhase2 ? new Color(1f, 0.72f, 0.72f, 1f) : Color.white;
            sr.color = Time.time < hitFlashUntil ? new Color(1f, 0.92f, 0.85f, 1f) : baseTint;
        }

        if (state == BossState.Dormant)
        {
            if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (playerTr != null && Vector2.Distance(transform.position, playerTr.position) <= awakeningDistance)
            {
                StartCoroutine(ReverseDeathIntroRoutine());
            }
            return;
        }

        if (state == BossState.Intro || state == BossState.Charge)
            return;

        StepAnimation();

        if (state == BossState.Atk1)
        {
            if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        UpdateCombatAI();
    }

    /// <summary>
    /// Boss Entrance: plays Death animation in REVERSE (or dramatic ground-emergence reverse-collapse
    /// using Minotaur's frames + rising crimson/ash burst) before awakening the Boss Health Bar.
    /// </summary>
    private IEnumerator ReverseDeathIntroRoutine()
    {
        state = BossState.Intro;
        if (rb != null) rb.linearVelocity = Vector2.zero;

        if (playerTr != null)
        {
            facingRight = playerTr.position.x > transform.position.x;
            ApplyFacing();
        }

        CameraShake.Shake(0.35f);
        CombatVFX.SpawnShockwave(transform.position + Vector3.up * 0.4f, new Color(0.9f, 0.25f, 0.18f, 0.9f), 0.3f, 4.8f, 0.55f);
        CombatVFX.SpawnBurst(transform.position + Vector3.up * 0.6f, new Color(0.95f, 0.35f, 0.18f, 0.95f), 22, 2.5f, 7.5f, 0.25f, 0.65f, 3f);
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();

        // If full-pack Death frames exist in Resources/Map2Boss/death_0..N, play them in REVERSE!
        if (sDeath != null && sDeath.Length > 0)
        {
            if (sr != null) sr.color = Color.white;
            for (int i = sDeath.Length - 1; i >= 0; i--)
            {
                if (sr != null) sr.sprite = sDeath[i];
                yield return new WaitForSeconds(0.11f);
            }
        }
        else
        {
            // Reverse-collapse emergence using Minotaur's own frames (rising from dark ash silhouette into towering warlord!)
            float dur = 1.45f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float ease = 1f - Mathf.Pow(1f - t, 3f);

                if (sr != null)
                {
                    if (sAtk1 != null && sAtk1.Length > 0)
                    {
                        int revIdx = Mathf.Clamp(Mathf.RoundToInt((1f - t) * (sAtk1.Length - 1)), 0, sAtk1.Length - 1);
                        sr.sprite = sAtk1[revIdx];
                    }
                    else if (sIdle != null && sIdle.Length > 0)
                    {
                        sr.sprite = sIdle[0];
                    }

                    Color darkAsh = new Color(0.18f, 0.06f, 0.08f, ease);
                    sr.color = Color.Lerp(darkAsh, Color.white, ease);
                }

                // Rise upward from flattened ground collapse into full Minotaur stature
                transform.localScale = new Vector3(
                    baseScale.x * Mathf.Lerp(1.22f, 1.0f, ease),
                    baseScale.y * Mathf.Lerp(0.12f, 1.0f, ease),
                    baseScale.z
                );

                if (Random.value < 0.28f)
                    CombatVFX.SpawnBurst(transform.position + Vector3.up * (ease * 2.5f), new Color(0.95f, 0.35f, 0.16f, 0.85f), 2, 1.2f, 3.8f, 0.16f, 0.35f, 1.5f);

                yield return null;
            }
        }

        transform.localScale = baseScale;
        if (sr != null) sr.color = Color.white;
        if (bodyCol != null) bodyCol.enabled = true;
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 2.5f;
            rb.linearVelocity = Vector2.zero;
        }

        CameraShake.Shake(0.28f);
        ProCombatHUD.RegisterCustomBoss(this);

        nextAttackTime = Time.time + 0.65f;
        nextChargeTime = Time.time + 4.5f;
        EnterState(BossState.Idle);
    }

    private void UpdateCombatAI()
    {
        if (playerTr == null) return;

        float dx = playerTr.position.x - transform.position.x;
        float distX = Mathf.Abs(dx);

        if (distX > 0.35f)
        {
            facingRight = dx > 0f;
            ApplyFacing();
        }

        // Skill 2: Minotaur Bull Rush Charge when player is mid-range (5.5 .. 12 units)
        if (distX >= 5.5f && distX <= 12.5f && Time.time >= nextChargeTime && Time.time >= nextAttackTime)
        {
            StartCoroutine(BullRushChargeRoutine());
            return;
        }

        // Skill 1: Twin Axe Cleave when player is in melee range
        if (distX <= attackRange && Time.time >= nextAttackTime)
        {
            StartAtk1();
            return;
        }

        // Walk menacingly toward the player
        float dir = facingRight ? 1f : -1f;
        float spd = moveSpeed * (IsPhase2 ? 1.28f : 1.0f);
        var status = GetComponent<StatusEffectController>();
        if (status != null) spd *= status.SpeedMultiplier;

        if (distX > attackRange * 0.75f && !HasWallAhead(dir))
        {
            if (rb != null) rb.linearVelocity = new Vector2(dir * spd, rb.linearVelocity.y);
            if (state != BossState.Walk) EnterState(BossState.Walk);
        }
        else
        {
            if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (state != BossState.Idle) EnterState(BossState.Idle);
        }
    }

    private void StartAtk1()
    {
        hit4Fired = false;
        hit10Fired = false;
        nextAttackTime = Time.time + (IsPhase2 ? 1.05f : 1.45f);
        EnterState(BossState.Atk1);
    }

    private IEnumerator BullRushChargeRoutine()
    {
        state = BossState.Charge;
        nextChargeTime = Time.time + (IsPhase2 ? 5.2f : 7.0f);
        nextAttackTime = Time.time + 1.4f;

        if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        if (playerTr != null)
        {
            facingRight = playerTr.position.x > transform.position.x;
            ApplyFacing();
        }

        // Brief stomp telegraph (0.45s)
        float tele = 0f;
        while (tele < 0.45f && alive)
        {
            tele += Time.deltaTime;
            if (sr != null) sr.color = Color.Lerp(Color.white, new Color(1f, 0.35f, 0.25f, 1f), Mathf.PingPong(tele * 10f, 1f));
            yield return null;
        }
        if (!alive) yield break;

        float dir = facingRight ? 1f : -1f;
        float dur = 0.72f;
        float elapsed = 0f;
        bool hitPlayer = false;
        int walkIdx = 0;
        float animT = 0f;

        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
        CameraShake.Shake(0.18f);

        while (elapsed < dur && alive)
        {
            elapsed += Time.deltaTime;
            if (HasWallAhead(dir)) break;

            float spd = chargeSpeed * (IsPhase2 ? 1.18f : 1.0f);
            if (rb != null) rb.linearVelocity = new Vector2(dir * spd, rb.linearVelocity.y);

            animT += Time.deltaTime;
            if (sWalk != null && sWalk.Length > 0 && animT >= 0.055f)
            {
                animT -= 0.055f;
                walkIdx = (walkIdx + 1) % sWalk.Length;
                if (sr != null) sr.sprite = sWalk[walkIdx];
            }

            if (Random.value < 0.35f)
                CombatVFX.SpawnBurst(transform.position + Vector3.up * 0.25f, new Color(0.75f, 0.65f, 0.5f, 0.8f), 2, 1f, 3f, 0.14f, 0.28f, 2f);

            if (!hitPlayer && playerTr != null)
            {
                float d = Vector2.Distance(transform.position + Vector3.up * 1.5f, playerTr.position + Vector3.up * 0.9f);
                if (d <= 2.4f)
                {
                    hitPlayer = true;
                    var p = playerTr.GetComponent<Player>();
                    if (p != null) p.TakeDamageP(chargeDamage, transform.position, gameObject);
                    CameraShake.Shake(0.24f);
                }
            }

            yield return null;
        }

        if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        if (!alive) yield break;

        // Chain straight into a heavy Axe Cleave if player is close!
        if (playerTr != null && Mathf.Abs(playerTr.position.x - transform.position.x) <= attackRange + 0.8f)
        {
            facingRight = playerTr.position.x > transform.position.x;
            ApplyFacing();
            StartAtk1();
        }
        else
        {
            EnterState(BossState.Idle);
        }
    }

    private void EnterState(BossState newState)
    {
        state = newState;
        frameIndex = 0;
        frameTimer = 0f;
        var frames = GetFrames();
        if (sr != null && frames != null && frames.Length > 0)
            sr.sprite = frames[0];
    }

    private Sprite[] GetFrames()
    {
        switch (state)
        {
            case BossState.Walk:  return sWalk;
            case BossState.Atk1:  return sAtk1;
            case BossState.Death: return (sDeath != null && sDeath.Length > 0) ? sDeath : sIdle;
            default:              return sIdle;
        }
    }

    private float GetFps()
    {
        float rage = IsPhase2 ? 1.18f : 1.0f;
        switch (state)
        {
            case BossState.Idle:  return 10f;
            case BossState.Walk:  return 10f * rage;
            case BossState.Atk1:  return 11.5f * rage;
            default:              return 10f;
        }
    }

    private void StepAnimation()
    {
        var frames = GetFrames();
        if (frames == null || frames.Length == 0 || sr == null) return;

        frameTimer += Time.deltaTime;
        float dur = 1f / GetFps();
        while (frameTimer >= dur)
        {
            frameTimer -= dur;
            frameIndex++;

            if (state == BossState.Atk1)
            {
                // Hit 1: wide horizontal axe sweep on frame 4
                if (!hit4Fired && frameIndex >= 4)
                {
                    hit4Fired = true;
                    DealAxeHit(cleaveDamage1, attackRange + 1.1f);
                    if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
                    CameraShake.Shake(0.16f);
                }
                // Hit 2: massive overhead downward cleave on frame 10
                if (!hit10Fired && frameIndex >= 10)
                {
                    hit10Fired = true;
                    DealAxeHit(cleaveDamage2, attackRange + 1.4f);
                    CameraShake.Shake(0.30f);
                    if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();
                    float dir = facingRight ? 1f : -1f;
                    Vector3 impactPos = transform.position + new Vector3(dir * 2.4f, 0.35f, 0f);
                    CombatVFX.SpawnShockwave(impactPos, new Color(1f, 0.42f, 0.16f, 0.95f), 0.35f, 4.2f, 0.4f);
                    CombatVFX.SpawnBurst(impactPos, new Color(1f, 0.52f, 0.18f, 0.95f), 16, 2.5f, 7f, 0.2f, 0.45f, 5f);

                    // Phase 2 Earthshatter: send 2 fiery ground shockwaves left & right!
                    if (IsPhase2)
                    {
                        StartCoroutine(EarthshatterWaveRoutine(impactPos, -1f));
                        StartCoroutine(EarthshatterWaveRoutine(impactPos, 1f));
                    }
                }
            }

            if (frameIndex >= frames.Length)
            {
                if (state == BossState.Atk1)
                {
                    EnterState(BossState.Idle);
                    return;
                }
                frameIndex = 0;
            }

            sr.sprite = frames[frameIndex];
        }
    }

    private void DealAxeHit(float dmg, float range)
    {
        if (playerTr == null || !alive) return;
        float dx = playerTr.position.x - transform.position.x;
        float dy = Mathf.Abs(playerTr.position.y - transform.position.y);
        bool inFront = (facingRight && dx >= -0.8f) || (!facingRight && dx <= 0.8f);
        if (inFront && Mathf.Abs(dx) <= range && dy <= 3.6f)
        {
            var p = playerTr.GetComponent<Player>();
            if (p != null) p.TakeDamageP(dmg, transform.position, gameObject);
        }
    }

    private IEnumerator EarthshatterWaveRoutine(Vector3 startPos, float dir)
    {
        Vector3 pos = startPos;
        bool hitPlayer = false;
        for (int step = 0; step < 6; step++)
        {
            pos += new Vector3(dir * 1.55f, 0f, 0f);
            CombatVFX.SpawnBurst(pos, new Color(1f, 0.38f, 0.12f, 0.95f), 8, 1.6f, 5.5f, 0.18f, 0.32f, 4f);
            CombatVFX.SpawnShockwave(pos, new Color(1f, 0.48f, 0.16f, 0.85f), 0.2f, 1.8f, 0.25f);

            if (!hitPlayer && playerTr != null && Vector2.Distance(pos, playerTr.position + Vector3.up * 0.5f) <= 1.5f)
            {
                hitPlayer = true;
                var p = playerTr.GetComponent<Player>();
                if (p != null) p.TakeDamageP(3f, pos, gameObject);
            }
            yield return new WaitForSeconds(0.08f);
        }
    }

    private bool HasWallAhead(float dir)
    {
        Vector2 origin = (Vector2)transform.position + new Vector2(dir * 1.35f, 1.5f);
        var hits = Physics2D.RaycastAll(origin, new Vector2(dir, 0f), 0.7f);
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

    private void ApplyFacing()
    {
        // Chierit's Minotaur sprites face LEFT by default -> flipX = true when facing RIGHT
        if (sr != null) sr.flipX = facingRight;
    }

    public void TakeDamage(float amount, Vector2 hitPoint)
    {
        TakeDamageDirect(amount, isCrit: false, fromPassive: false);
    }

    public void TakeDamageDirect(float amount, bool isCrit = false, bool fromPassive = false)
    {
        if (!alive || state == BossState.Dormant || state == BossState.Intro) return;

        currentHp = Mathf.Max(0f, currentHp - amount);
        hitFlashUntil = Time.time + 0.12f;
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();

        if (fromPassive)
            DamagePopup.SpawnGray(transform.position + Vector3.up * 2.6f, amount);
        else
            DamagePopup.Spawn(transform.position + Vector3.up * 2.6f, amount, isCrit ? new Color(1f, 0.85f, 0.2f) : Color.white, isCrit);

        if (!IsPhase2 && currentHp > 0f && currentHp <= maxHealth * 0.5f)
            EnterPhase2();

        if (currentHp <= 0f)
            Die();
    }

    private void EnterPhase2()
    {
        IsPhase2 = true;
        nextChargeTime = Time.time + 1.0f;
        HitStop.Do(0.10f);
        CameraShake.Shake(0.48f);
        CombatVFX.SpawnShockwave(transform.position + Vector3.up * 1.5f, new Color(1f, 0.25f, 0.16f, 0.95f), 0.4f, 5.5f, 0.5f);
        CombatVFX.SpawnBurst(transform.position + Vector3.up * 1.5f, new Color(1f, 0.35f, 0.15f, 1f), 26, 3f, 9f, 0.26f, 0.55f, 4f);
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();
    }

    private void Die()
    {
        if (!alive) return;
        alive = false;
        state = BossState.Death;
        StopAllCoroutines();

        if (bodyCol != null) bodyCol.enabled = false;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.constraints = RigidbodyConstraints2D.FreezeAll;
        }

        ProCombatHUD.UnregisterCustomBoss(this);

        RunManager.Get().AddCells(20);
        RunManager.Get().AddGold(50);
        CurseSystem.OnEnemyKilled();
        MutationSystem.OnEnemyKilled(true, transform.position);
        KillStreakManager.Get().RegisterKill(transform.position);
        DamagePopup.SpawnCoin(transform.position + Vector3.up * 2.0f, 50);

        CombatVFX.SpawnShockwave(transform.position + Vector3.up * 1.2f, new Color(1f, 0.42f, 0.16f, 0.95f), 0.4f, 5.5f, 0.5f);
        CombatVFX.SpawnBurst(transform.position + Vector3.up * 1.4f, new Color(1f, 0.55f, 0.2f, 1f), 28, 3f, 8.5f, 0.25f, 0.6f, 4f);
        CameraShake.Shake(0.45f);

        SpawnMap3Key();
        StartCoroutine(DeathSequenceRoutine());
    }

    private void SpawnMap3Key()
    {
        Vector3 spawnPos = transform.position + Vector3.up * 1.35f;
        if (keyPrefab != null)
        {
            Instantiate(keyPrefab, spawnPos, Quaternion.identity);
            return;
        }

        // Runtime fallback Key pickup with exact "Key" tag (triggers Player -> gameManager.GameWin() -> unlocks Map 3!)
        var keyGo = new GameObject("Map2_BossKey");
        keyGo.transform.position = spawnPos;
        try { keyGo.tag = "Key"; } catch { }

        var col = keyGo.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.85f;

        var ksr = keyGo.AddComponent<SpriteRenderer>();
        Texture2D tex = Resources.Load<Texture2D>("Map2Boss/Key");
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;
            ksr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 24f);
        }
        CombatVFX.ApplyVfxLayer(ksr, 25, useWorldLayer: true);
        keyGo.AddComponent<BossKeyBob>();
    }

    private IEnumerator DeathSequenceRoutine()
    {
        if (sDeath != null && sDeath.Length > 0)
        {
            for (int i = 0; i < sDeath.Length; i++)
            {
                if (sr != null) sr.sprite = sDeath[i];
                yield return new WaitForSeconds(0.11f);
            }
        }
        else
        {
            float dur = 1.25f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                transform.localScale = new Vector3(
                    baseScale.x * Mathf.Lerp(1.0f, 1.22f, t),
                    baseScale.y * Mathf.Lerp(1.0f, 0.14f, t),
                    baseScale.z
                );
                if (sr != null)
                    sr.color = Color.Lerp(Color.white, new Color(0.18f, 0.06f, 0.08f, 0f), t);
                yield return null;
            }
        }

        Destroy(gameObject);
    }
}

/// <summary>Gentle floating bob for the dropped Boss Key.</summary>
public class BossKeyBob : MonoBehaviour
{
    private Vector3 startPos;
    private void Start() => startPos = transform.position;
    private void Update()
    {
        transform.position = startPos + new Vector3(0f, Mathf.Sin(Time.time * 3.2f) * 0.22f, 0f);
    }
}
