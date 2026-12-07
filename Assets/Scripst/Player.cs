using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Mathematics;
using UnityEngine.UI;
using Unity.VisualScripting;

public class Player : MonoBehaviour
{
    [Header("Run SFX")]
    [SerializeField] private float runSfxInterval = 0.35f; // nhịp bước chân
    [SerializeField] private float runSfxVolume = 0.6f;    // nhỏ hơn jump/attack
    private float runSfxTimer = 0f;
    private GameManager gameManager;
    private Rigidbody2D rb;
    private Animator animator;
    private float moveMent;
    [SerializeField] private float moveSpeed = 10f;
    private bool facingRight = true;
    [SerializeField] private float jumpHight = 10f;
    private bool isGround = true;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private Transform groundCheck;
    private bool jumpPressed = false;
    [SerializeField] private float maxHealth = 3f;
    [SerializeField] private float attackCooldown = 0.5f;
    private float nextAttackTime = 0f;
    private float isAttackingTimer = 0f;
    private bool canDealDamage = false;

    [SerializeField] private Transform attackPoint;
    [SerializeField] private float attackRadius = 1f;
    [SerializeField] LayerMask LayerPlayer;
    [SerializeField] float damageP = 1f;
    private float currentHp;
    [SerializeField] private Image hpBar;
    private Vector3 startPos;

    [Header("Stamina (Dùng để Dash)")]
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float staminaRegenRate = 32f;
    [SerializeField] private float staminaRegenDelay = 0.65f;
    private float currentStamina;
    private float staminaRegenBlockedUntil;

    [Header("Pro Movement Feel (Dead Cells)")]
    [SerializeField] private float coyoteTime = 0.12f;
    [SerializeField] private float jumpBufferTime = 0.12f;
    [SerializeField] private float variableJumpCut = 0.52f;
    [SerializeField] private float wallCheckDistance = 0.62f;
    [SerializeField] private float wallSlideMaxFallSpeed = 2.4f;
    [SerializeField] private float wallJumpHorizontalForce = 10.5f;

    private float coyoteTimer = 0f;
    private float jumpBufferTimer = 0f;
    private bool wasGrounded = true;
    private bool isWallSliding = false;
    private int wallDirection = 0; // 1 = tường bên phải, -1 = tường bên trái
    private float wallJumpLockTimer = 0f;
    private float wallSlideDustTimer = 0f;

    private DashRoll dash;
    private WeaponHolder weapons;
    private GroundSlam groundSlam;
    private ParryShield parryShield;
    private RallyAndFlask rallyAndFlask;
    private ActiveSkills activeSkills;
    private FireKnightController fireKnight;
    private Collider2D[] ownColliders;

    private int comboStep = 0;
    private float lastAttackTime = 0f;
    private const float ComboResetTime = 0.85f;

    public float GetBaseDamage() => (weapons != null ? weapons.Damage : damageP);
    public bool IsFacingRight => facingRight;
    public bool IsGround => isGround;
    public bool IsWallSliding => isWallSliding;
    public float CurrentHp => currentHp;
    public float MaxHealth => maxHealth;
    public float CurrentStamina => currentStamina;
    public float MaxStamina => maxStamina;
    public float StaminaNormalized => maxStamina > 0f ? Mathf.Clamp01(currentStamina / maxStamina) : 0f;
    public int ComboStep => comboStep;

    public bool TryConsumeStamina(float cost)
    {
        if (currentStamina < cost) return false;
        currentStamina = Mathf.Max(0f, currentStamina - cost);
        staminaRegenBlockedUntil = Time.time + staminaRegenDelay;
        return true;
    }

    private int jumpCount = 0;
    private bool doubleJumpPressed = false;
    private bool wallJumpPressed = false;
    private int wallJumpKickDir = 0;
    private float hurtInvulnerableUntil = 0f;
    private const float PostHitInvulnDuration = 0.45f;
    private bool isDead = false;

    private void Awake()
    {
        gameManager = FindAnyObjectByType<GameManager>();
        animator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();
        ownColliders = GetComponentsInChildren<Collider2D>();

        // Tự động gắn đủ bộ cơ chế Dead Cells chuyên nghiệp (không làm hỏng prefab cũ)
        dash = GetComponent<DashRoll>() ?? gameObject.AddComponent<DashRoll>();
        weapons = GetComponent<WeaponHolder>();
        groundSlam = GetComponent<GroundSlam>() ?? gameObject.AddComponent<GroundSlam>();
        parryShield = GetComponent<ParryShield>() ?? gameObject.AddComponent<ParryShield>();
        rallyAndFlask = GetComponent<RallyAndFlask>() ?? gameObject.AddComponent<RallyAndFlask>();
        activeSkills = GetComponent<ActiveSkills>() ?? gameObject.AddComponent<ActiveSkills>();
        fireKnight = GetComponent<FireKnightController>() ?? gameObject.AddComponent<FireKnightController>();

        if (GetComponent<CameraLookAhead>() == null) gameObject.AddComponent<CameraLookAhead>();
    }

    void Start()
    {
        // Cân bằng máu cơ bản Fire Knight tối thiểu 50 HP
        if (maxHealth < 50f) maxHealth = 50f;
        maxHealth += MetaUpgrades.BonusHealth + ScrollUpgradeUI.SurvivalBonusHealth;
        currentHp = maxHealth;
        currentStamina = maxStamina;
        startPos = transform.position;

        // Khởi tạo hệ thống Pro HUD, KillStreak & gieo trải nghiệm Roguelite (Elite / Merchant / Cursed Chest / Checkpoint)
        ProCombatHUD.EnsureExists(this);
        KillStreakManager.Get();
        RogueliteSceneEnricher.EnrichCurrentScene(this);

        // Nếu đã kích hoạt tượng Checkpoint trong màn này, hồi sinh ngay tại Checkpoint!
        string activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (CheckpointManager.TryGetCheckpoint(activeScene, out Vector3 cpPos))
        {
            transform.position = cpPos;
            startPos = cpPos;
            CombatVFX.SpawnShockwave(cpPos, new Color(1f, 0.28f, 0.24f, 0.9f), 0.3f, 2.8f, 0.35f);
            DamagePopup.SpawnText(cpPos + Vector3.up * 1.8f, "RESPAWNED AT CHECKPOINT", new Color(1f, 0.45f, 0.38f), 6.5f);
        }
    }

    public void SetCheckpointPosition(Vector3 pos)
    {
        startPos = pos;
    }

    public void Heal(float amount)
    {
        float before = currentHp;
        currentHp = Mathf.Min(maxHealth, currentHp + amount);
        float gained = currentHp - before;
        if (gained > 0.05f)
        {
            DamagePopup.SpawnHeal(transform.position, gained);
        }
    }

    public void IncreaseMaxHealth(float extraHp, bool fullHeal = false)
    {
        maxHealth += extraHp;
        currentHp = fullHeal ? maxHealth : Mathf.Min(maxHealth, currentHp + extraHp);
    }

    public void NotifyDamageDealt(float damageDealt)
    {
        if (rallyAndFlask != null) rallyAndFlask.OnPlayerDealtDamage(damageDealt);
        KillStreakManager.Get().RegisterDamageDealt(damageDealt);
    }

    public void SetSpawn(Vector3 pos)
    {
        transform.position = pos;
        startPos = pos;
    }

    void Update()
    {
        if (isDead) return;
        if (Time.timeScale <= 0f) return;

        UpdateHpBar();
        UpdateStaminaRegen();
        Movement();
        CheckWallSlide();
        jump();
        Animation();
        HandleRunSFX();
    }

    private void UpdateStaminaRegen()
    {
        if (currentStamina < maxStamina && Time.time >= staminaRegenBlockedUntil)
        {
            currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRegenRate * Time.deltaTime);
        }
    }

    private void FixedUpdate()
    {
        if (jumpPressed)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
            rb.AddForce(new Vector2(0f, jumpHight), ForceMode2D.Impulse);
            jumpPressed = false;
        }
        else if (wallJumpPressed)
        {
            rb.linearVelocity = new Vector2(wallJumpKickDir * wallJumpHorizontalForce, 0f);
            rb.AddForce(new Vector2(0f, jumpHight * 0.95f), ForceMode2D.Impulse);
            wallJumpPressed = false;
        }
        else if (doubleJumpPressed)
        {
            // Triệt tiêu vận tốc rơi trước khi bật nhảy lần 2 để cú nhảy đúp mượt mà và nảy bốc
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
            rb.AddForce(new Vector2(0f, jumpHight * 0.95f), ForceMode2D.Impulse);
            doubleJumpPressed = false;
        }

        // Hãm tốc độ rơi khi đang bám tường trượt (Wall Slide)
        if (isWallSliding && rb.linearVelocity.y < -wallSlideMaxFallSpeed)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, -wallSlideMaxFallSpeed);
        }
    }

    private void Movement()
    {
        if (dash != null && dash.IsDashing) { moveMent = 0f; return; }
        if (groundSlam != null && groundSlam.IsSlamming) { moveMent = 0f; return; }

        if (wallJumpLockTimer > 0f)
        {
            wallJumpLockTimer -= Time.deltaTime;
            return;
        }

        moveMent = Input.GetAxis("Horizontal");
        transform.position += new Vector3(moveMent, 0f, 0f) * moveSpeed * Time.deltaTime;
        if (moveMent < 0f && facingRight)
        {
            transform.eulerAngles = new Vector3(0f, -180f, 0f);
            facingRight = false;
        }
        else if (moveMent > 0f && facingRight == false)
        {
            transform.eulerAngles = new Vector3(0f, 0f, 0f);
            facingRight = true;
        }
    }

    private void CheckWallSlide()
    {
        isWallSliding = false;
        wallDirection = 0;

        if (isGround || (dash != null && dash.IsDashing) || (groundSlam != null && groundSlam.IsSlamming)) return;
        if (rb == null || rb.linearVelocity.y >= 0.1f) return;

        // Quét tường hai bên ở độ cao thân nhân vật
        Vector2 origin = (Vector2)transform.position + Vector2.up * 0.15f;
        bool wallRight = IsSolidWall(Physics2D.RaycastAll(origin, Vector2.right, wallCheckDistance, groundLayer));
        bool wallLeft = IsSolidWall(Physics2D.RaycastAll(origin, Vector2.left, wallCheckDistance, groundLayer));

        if (wallRight && moveMent > 0.1f)
        {
            isWallSliding = true;
            wallDirection = 1;
        }
        else if (wallLeft && moveMent < -0.1f)
        {
            isWallSliding = true;
            wallDirection = -1;
        }

        if (isWallSliding)
        {
            wallSlideDustTimer -= Time.deltaTime;
            if (wallSlideDustTimer <= 0f)
            {
                wallSlideDustTimer = 0.14f;
                Vector3 wallPos = transform.position + new Vector3(wallDirection * 0.45f, 0.1f, 0f);
                CombatVFX.SpawnBurst(wallPos, new Color(0.85f, 0.85f, 0.9f, 0.65f), 2, 0.5f, 1.5f, 0.14f, 0.22f, 2f);
            }
        }
    }

    private bool IsSolidWall(RaycastHit2D[] hits)
    {
        foreach (var h in hits)
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.collider.gameObject == gameObject || h.collider.transform.IsChildOf(transform)) continue;
            // Không bám vào bệ nhảy một chiều mỏng
            if (h.collider.GetComponent<PlatformEffector2D>() != null) continue;
            return true;
        }
        return false;
    }

    private void jump()
    {
        if (groundSlam != null && groundSlam.IsSlamming) return;

        bool prevGround = isGround;
        isGround = groundCheck != null && Physics2D.OverlapCircle(groundCheck.position, 0.22f, groundLayer);

        // Hiệu ứng bụi khi vừa tiếp đất
        if (!prevGround && isGround && groundCheck != null)
        {
            CombatVFX.SpawnFootDust(groundCheck.position, 7, false);
        }
        wasGrounded = isGround;

        // Coyote Time: vừa rời mép vực vẫn nhảy được thêm 0.12s
        if (isGround)
        {
            coyoteTimer = coyoteTime;
            jumpCount = 0;
        }
        else
        {
            coyoteTimer -= Time.deltaTime;
        }

        bool jumpDown = Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
        bool jumpUp = Input.GetKeyUp(KeyCode.W) || Input.GetKeyUp(KeyCode.UpArrow);

        // Nhấn [S + W] khi đang ĐỨNG TRÊN BỆ MỎNG -> Nhảy xuyên xuống dưới (Drop-Through Platform)
        bool downHeld = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
        if (isGround && downHeld && jumpDown)
        {
            if (TryDropThroughPlatform())
            {
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
                return;
            }
        }

        // Jump Buffering: bấm W sớm trước khi chạm đất vẫn ăn phím ngay khi đáp
        if (jumpDown)
        {
            jumpBufferTimer = jumpBufferTime;
        }
        else
        {
            jumpBufferTimer -= Time.deltaTime;
        }

        // Ưu tiên 1: Bật tường (Wall Jump) khi đang trượt tường
        if (jumpBufferTimer > 0f && isWallSliding)
        {
            wallJumpPressed = true;
            wallJumpKickDir = -wallDirection;
            wallJumpLockTimer = 0.14f;
            jumpBufferTimer = 0f;
            isWallSliding = false;
            jumpCount = 1; // Cho phép Double Jump sau khi Wall Jump!

            // Xoay mặt sang hướng bật tường
            facingRight = wallJumpKickDir > 0;
            transform.eulerAngles = new Vector3(0f, facingRight ? 0f : -180f, 0f);

            animator.ResetTrigger("Attack1");
            animator.SetBool("Jump", true);
            CombatVFX.SpawnFootDust(transform.position + new Vector3(wallDirection * 0.4f, 0f, 0f), 6, true);
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_Jump();
            return;
        }

        // Ưu tiên 2: Nhảy từ mặt đất / Coyote Time
        if (jumpBufferTimer > 0f && coyoteTimer > 0f && !downHeld)
        {
            jumpPressed = true;
            jumpCount = 1;
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            animator.ResetTrigger("Attack1");
            if (groundCheck != null) CombatVFX.SpawnFootDust(groundCheck.position, 5, false);
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_Jump();
        }
        // Ưu tiên 3: Nhảy đúp trên không (Double Jump)
        else if (jumpDown && !isGround && !downHeld && jumpCount <= 1)
        {
            doubleJumpPressed = true;
            jumpCount = 2;
            jumpBufferTimer = 0f;
            animator.ResetTrigger("Attack1");
            animator.SetBool("Jump", true);
            CombatVFX.SpawnFootDust(groundCheck != null ? groundCheck.position : transform.position, 8, isDoubleJump: true);
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_Jump();
        }

        // Variable Jump Height: Nhả phím W sớm khi đang bay lên -> cắt bớt lực nhảy để nhảy thấp linh hoạt
        if (jumpUp && rb != null && rb.linearVelocity.y > 0.5f)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * variableJumpCut);
        }
    }

    private bool TryDropThroughPlatform()
    {
        if (groundCheck == null || ownColliders == null) return false;
        Collider2D[] hits = Physics2D.OverlapCircleAll(groundCheck.position, 0.35f, groundLayer);
        var platforms = new List<Collider2D>();

        foreach (var h in hits)
        {
            if (h != null && h.GetComponent<PlatformEffector2D>() != null)
            {
                platforms.Add(h);
            }
        }

        if (platforms.Count == 0) return false;
        StartCoroutine(DropThroughRoutine(platforms));
        return true;
    }

    private IEnumerator DropThroughRoutine(List<Collider2D> platforms)
    {
        foreach (var plat in platforms)
        {
            if (plat == null) continue;
            foreach (var pCol in ownColliders)
            {
                if (pCol != null && !pCol.isTrigger) Physics2D.IgnoreCollision(pCol, plat, true);
            }
        }
        if (rb != null) rb.linearVelocity = new Vector2(rb.linearVelocity.x, -4f);

        yield return new WaitForSeconds(0.28f);

        foreach (var plat in platforms)
        {
            if (plat == null) continue;
            foreach (var pCol in ownColliders)
            {
                if (pCol != null) Physics2D.IgnoreCollision(pCol, plat, false);
            }
        }
    }

    private void Animation()
    {
        if (isAttackingTimer > 0f)
        {
            isAttackingTimer -= Time.deltaTime;
        }

        bool isJumping = !isGround;

        if (isAttackingTimer > 0f)
        {
            animator.SetBool("Jump", false);
            animator.SetFloat("Run", 0f);
        }
        else
        {
            animator.SetBool("Jump", isJumping);
            if (Mathf.Abs(moveMent) > 0.1f)
            {
                animator.SetFloat("Run", 1f);
            }
            else
            {
                animator.SetFloat("Run", 0f);
            }
        }

        if (fireKnight == null && Input.GetKeyDown(KeyCode.J) && Time.time >= nextAttackTime)
        {
            nextAttackTime = Time.time + (weapons != null ? weapons.Cooldown : attackCooldown) * MutationSystem.GetAttackCooldownMultiplier();
            isAttackingTimer = 0.35f;
            canDealDamage = true;

            // Xử lý chuỗi combo 3 đòn kiểu Dead Cells
            if (Time.time - lastAttackTime > ComboResetTime)
            {
                comboStep = 1;
            }
            else
            {
                comboStep = (comboStep % 3) + 1;
            }
            lastAttackTime = Time.time;

            // Đòn combo 2 & 3 hơi bước tới trước nhẹ tạo lực chém
            if (comboStep == 2 || comboStep == 3)
            {
                transform.position += (facingRight ? Vector3.right : Vector3.left) * (comboStep == 3 ? 0.32f : 0.22f);
            }

            // Vệt chém lưỡi liềm VFX ngay tại attackPoint
            Vector3 slashPos = attackPoint != null ? attackPoint.position : transform.position + (facingRight ? Vector3.right : Vector3.left) * 0.9f;
            CombatVFX.SpawnSlashArc(slashPos, facingRight, comboStep, comboStep == 3);

            animator.ResetTrigger("Attack1");
            animator.SetTrigger("Attack1");
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
            Attack();
        }
    }

    private void HandleRunSFX()
    {
        bool isRunning = Mathf.Abs(moveMent) > 0.1f && isGround;

        if (!isRunning)
        {
            runSfxTimer = 0f;
            return;
        }

        runSfxTimer -= Time.deltaTime;
        if (runSfxTimer <= 0f)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(AudioManager.Instance.run, runSfxVolume);
            runSfxTimer = runSfxInterval;
        }
    }

    public void DealFireKnightHit(int comboTier, float damageMult, float extraRange, bool applyBurn, float burnDuration = 5.0f)
    {
        comboStep = Mathf.Clamp(comboTier, 1, 3);
        float rawDmg = Mathf.Max(4f, weapons != null ? weapons.Damage : damageP);
        float baseDmg = rawDmg
                        * damageMult
                        * MetaUpgrades.DamageMultiplier
                        * ScrollUpgradeUI.BrutalityDamageMultiplier
                        * MutationSystem.GetDamageMultiplier(this);
        float radius = (weapons != null ? weapons.Range : attackRadius) + extraRange;

        Vector2 origin = attackPoint != null
            ? (Vector2)attackPoint.position
            : (Vector2)transform.position + new Vector2((facingRight ? 1f : -1f) * 1.15f, 1.0f);

        Collider2D[] layerHits = Physics2D.OverlapCircleAll(origin, radius, LayerPlayer);
        // Also scan all layers for Map 2 Fantasy Monsters / Flying Eyes / Minotaur Boss so layer mismatch never blocks melee hits
        Collider2D[] allHits = Physics2D.OverlapCircleAll(origin, radius + 0.45f);
        var hits = new List<Collider2D>(layerHits.Length + 4);
        hits.AddRange(layerHits);
        for (int i = 0; i < allHits.Length; i++)
        {
            var c = allHits[i];
            if (c == null) continue;
            if (c.GetComponentInParent<Map2MinotaurBoss>() != null ||
                c.GetComponentInParent<Map2FantasyMonster>() != null ||
                c.GetComponentInParent<Map2FlyingEye>() != null)
            {
                hits.Add(c);
            }
        }
        var done = new HashSet<GameObject>();

        foreach (var h in hits)
        {
            GameObject root = h.attachedRigidbody != null ? h.attachedRigidbody.gameObject : h.gameObject;
            if (root == gameObject || !done.Add(root)) continue;

            bool isBackstab = false;
            bool isStunned = false;
            bool hasSynergy = false;

            var telegraph = root.GetComponent<EnemyTelegraph>();
            if (telegraph != null) isStunned = telegraph.IsStunned;

            var status = root.GetComponent<StatusEffectController>();
            if (status != null && status.HasAnyAffliction) hasSynergy = true;

            var e1 = root.GetComponent<PatrolEnemy1>();
            if (e1 != null) isBackstab = (facingRight == e1.IsFacingRight);

            bool isCrit = (comboStep == 3) || isBackstab || isStunned || MutationSystem.IsBerserkerCritActive(this);
            float finalDmg = baseDmg * (isCrit ? 1.75f : 1f);
            if (hasSynergy)
            {
                finalDmg *= 1.4f;
                DamagePopup.SpawnText(root.transform.position + Vector3.up * 1.15f, "SYNERGY!", new Color(1f, 0.55f, 0.95f), 5.6f);
            }

            bool dealt = false;
            if (e1 != null && !e1.IsDead)
            {
                e1.takeDamageE(finalDmg, isCrit, transform.position, bypassShield: comboStep == 3);
                dealt = true;
            }
            else
            {
                var boss = root.GetComponent<PatrolBoss>();
                if (boss != null && boss.IsAlive)
                {
                    boss.takeDamageE(finalDmg, isCrit);
                    dealt = true;
                }
                else
                {
                    var fm = root.GetComponent<Map2FantasyMonster>();
                    if (fm != null && fm.IsAlive)
                    {
                        fm.TakeDamageDirect(finalDmg, isCrit, fromPassive: false);
                        dealt = true;
                    }
                    else
                    {
                        var mino = root.GetComponent<Map2MinotaurBoss>();
                        if (mino != null && mino.IsAlive)
                        {
                            mino.TakeDamageDirect(finalDmg, isCrit, fromPassive: false);
                            dealt = true;
                        }
                        else
                        {
                            var fe = root.GetComponent<Map2FlyingEye>();
                            if (fe != null && fe.IsAlive)
                            {
                                fe.TakeDamageDirect(finalDmg, isCrit, fromPassive: false);
                                dealt = true;
                            }
                            else
                            {
                                var dmgable = root.GetComponent<IDamageable>();
                                if (dmgable != null)
                                {
                                    dmgable.TakeDamage(finalDmg, root.transform.position);
                                    DamagePopup.Spawn(root.transform.position + Vector3.up * 0.7f, finalDmg, isCrit ? new Color(1f, 0.85f, 0.2f) : Color.white, isCrit);
                                    dealt = true;
                                }
                            }
                        }
                    }
                }
            }

            if (dealt)
            {
                if (applyBurn)
                {
                    var st = StatusEffectController.GetOrAdd(root);
                    if (st != null) st.Apply(StatusType.Burn, burnDuration, 0.75f);
                }
                NotifyDamageDealt(finalDmg);
                MutationSystem.OnPlayerHitTarget(this, root, finalDmg, isCrit);
                HitStop.Do(isCrit ? 0.05f : 0.025f);
                CameraShake.Shake(isCrit ? 0.22f : 0.10f);
                CombatVFX.SpawnBurst(root.transform.position + Vector3.up * 0.8f, new Color(1f, 0.55f, 0.15f, 0.95f), isCrit ? 10 : 6, 2f, 5.5f, 0.15f, 0.28f, 3f);
            }
        }
    }

    private void Attack()
    {
        if (!canDealDamage) return;
        canDealDamage = false;

        float baseDmg = (weapons != null ? weapons.Damage : damageP)
                        * MetaUpgrades.DamageMultiplier
                        * ScrollUpgradeUI.BrutalityDamageMultiplier
                        * MutationSystem.GetDamageMultiplier(this);
        float radius = weapons != null ? weapons.Range : attackRadius;

        Vector2 origin = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
        Collider2D[] layerHits = Physics2D.OverlapCircleAll(origin, radius, LayerPlayer);
        // Also scan all layers for Map 2 Fantasy Monsters / Flying Eyes / Minotaur Boss so layer mismatch never blocks melee hits
        Collider2D[] allHits = Physics2D.OverlapCircleAll(origin, radius + 0.45f);
        var hits = new List<Collider2D>(layerHits.Length + 4);
        hits.AddRange(layerHits);
        for (int i = 0; i < allHits.Length; i++)
        {
            var c = allHits[i];
            if (c == null) continue;
            if (c.GetComponentInParent<Map2MinotaurBoss>() != null ||
                c.GetComponentInParent<Map2FantasyMonster>() != null ||
                c.GetComponentInParent<Map2FlyingEye>() != null)
            {
                hits.Add(c);
            }
        }
        var done = new HashSet<GameObject>();

        foreach (var h in hits)
        {
            GameObject root = h.attachedRigidbody != null ? h.attachedRigidbody.gameObject : h.gameObject;
            if (root == gameObject || !done.Add(root)) continue;

            bool isBackstab = false;
            bool isStunned = false;
            bool hasSynergy = false;

            var telegraph = root.GetComponent<EnemyTelegraph>();
            if (telegraph != null) isStunned = telegraph.IsStunned;

            var status = root.GetComponent<StatusEffectController>();
            if (status != null && status.HasAnyAffliction) hasSynergy = true;

            var e1 = root.GetComponent<PatrolEnemy1>();
            if (e1 != null)
            {
                // Đánh lén sau lưng khi Player và Quái cùng nhìn về một hướng
                isBackstab = (facingRight == e1.IsFacingRight);
            }

            // Điều kiện chí mạng: Đòn Finisher thứ 3 HOẶC đánh sau lưng HOẶC đánh quái Stun HOẶC Mutation Berserker!
            bool isCrit = (comboStep == 3) || isBackstab || isStunned || MutationSystem.IsBerserkerCritActive(this);
            float finalDmg = baseDmg * (isCrit ? 1.75f : 1f);

            // Dead Cells Synergy: +40% sát thương khi đánh mục tiêu đang dính Bleed / Burn / Poison / Frost
            if (hasSynergy)
            {
                finalDmg *= 1.4f;
                DamagePopup.SpawnText(root.transform.position + Vector3.up * 1.15f, "SYNERGY!", new Color(1f, 0.55f, 0.95f), 5.6f);
            }

            if (comboStep == 3)
            {
                CameraShake.Shake(0.24f);
            }

            // Tia lửa bắn ra khi đánh trúng
            CombatVFX.SpawnBurst(root.transform.position, isCrit ? new Color(1f, 0.85f, 0.15f, 1f) : new Color(0.95f, 0.3f, 0.25f, 0.9f), isCrit ? 10 : 5, 2.5f, 6.5f, 0.16f, 0.28f, 6f);

            if (e1 != null)
            {
                bool landed = e1.takeDamageE(finalDmg, isCrit, transform.position, bypassShield: false);
                if (landed)
                {
                    if (comboStep == 3)
                    {
                        var st = StatusEffectController.GetOrAdd(root);
                        if (st != null) st.Apply(StatusType.Bleed, 3.0f, 0.55f);
                    }
                    MutationSystem.OnPlayerHitTarget(this, root, finalDmg, isCrit);
                    NotifyDamageDealt(finalDmg);
                }
                continue;
            }

            var boss = root.GetComponent<PatrolBoss>();
            if (boss != null)
            {
                boss.takeDamageE(finalDmg, isCrit);
                if (comboStep == 3)
                {
                    var st = StatusEffectController.GetOrAdd(root);
                    if (st != null) st.Apply(StatusType.Bleed, 3.0f, 0.65f);
                }
                MutationSystem.OnPlayerHitTarget(this, root, finalDmg, isCrit);
                NotifyDamageDealt(finalDmg);
                continue;
            }

            var d = root.GetComponent<IDamageable>();
            if (d != null)
            {
                d.TakeDamage(finalDmg, root.transform.position);
                DamagePopup.Spawn(root.transform.position, finalDmg, Color.white, isCrit);
                if (comboStep == 3)
                {
                    var st = StatusEffectController.GetOrAdd(root);
                    if (st != null) st.Apply(StatusType.Bleed, 3.0f, 0.55f);
                }
                MutationSystem.OnPlayerHitTarget(this, root, finalDmg, isCrit);
                NotifyDamageDealt(finalDmg);
            }
        }
    }

    public void TakeDamageP(float damage)
    {
        TakeDamageP(damage, transform.position, null);
    }

    public void TakeDamageP(float damage, Vector2 attackerPosition, GameObject attacker)
    {
        if (isDead) return;
        if (dash != null && dash.IsInvulnerable) return;
        if (groundSlam != null && groundSlam.IsSlamming) return;

        // Fire Knight Defend [U]: đỡ trọn 100% sát thương từ mọi quái vật và Boss ngay lập tức!
        if ((fireKnight != null && fireKnight.IsDefending) || Input.GetKey(KeyCode.U))
        {
            hurtInvulnerableUntil = Time.time + 0.18f;
            CombatVFX.SpawnBurst(transform.position + new Vector3(facingRight ? 0.8f : -0.8f, 1.1f, 0f), new Color(1f, 0.82f, 0.28f, 1f), 10, 2f, 5.5f, 0.15f, 0.25f, 2f);
            DamagePopup.SpawnText(transform.position + Vector3.up * 2.2f, GameLocalization.IsVietnamese ? "ĐỠ ĐÒN!" : "BLOCKED!", new Color(1f, 0.88f, 0.35f), 6.0f);
            CameraShake.Shake(0.14f);
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();
            KillStreakManager.Get().RegisterParry();
            return;
        }
        if (Time.time < hurtInvulnerableUntil) return; // Khung bất tử ngắn sau khi trúng đòn tránh bị quái đánh cộng dồn

        // Kiểm tra Parry trước khi nhận sát thương!
        if (parryShield != null && parryShield.TryInterceptDamage(damage, attacker))
        {
            return;
        }

        // Nếu đang dính Lời Nguyền từ Rương Nguyền Rủa: nhận x2.5 sát thương (không còn lỗi 1 đòn chết ngay từ đầy máu!)
        if (CurseSystem.IsCursed)
        {
            damage *= CurseSystem.DamageTakenMultiplier;
            DamagePopup.SpawnText(transform.position + Vector3.up * 1.25f, "CURSED x2.5!", new Color(0.95f, 0.25f, 1f), 6.2f);
        }

        hurtInvulnerableUntil = Time.time + PostHitInvulnDuration;

        GameFeel.OnHit(transform.position, damage, gameObject);
        animator.SetTrigger("Hurt");
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();

        float prevHp = currentHp;
        currentHp -= damage;
        currentHp = Mathf.Max(currentHp, 0);

        float actualLost = prevHp - currentHp;
        if (actualLost > 0f)
        {
            if (rallyAndFlask != null) rallyAndFlask.OnPlayerDamaged(actualLost);
            KillStreakManager.Get().OnPlayerHit();
        }

        if (currentHp <= 0) Die();
        else if (fireKnight != null && actualLost > 0f) fireKnight.PlayTakeHit();
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        CurseSystem.ResetCurse();
        if (rb != null) rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, rb.linearVelocity.y));
        if (fireKnight != null) fireKnight.PlayDeath();
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Die();

        StartCoroutine(DeathFadeAndGameOverRoutine());
    }

    private IEnumerator DeathFadeAndGameOverRoutine()
    {
        // Tạo lớp phủ đen toàn màn hình mờ dần trong 2 giây (nằm trên toàn bộ asset/map, dưới UI Game Over)
        var fadeCanvasGo = new GameObject("DeathScreenFadeCanvas");
        var canvas = fadeCanvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 550;

        var imgGo = new GameObject("FadeOverlay");
        imgGo.transform.SetParent(fadeCanvasGo.transform, false);
        var fadeImg = imgGo.AddComponent<Image>();
        fadeImg.color = new Color(0f, 0f, 0f, 0f);
        fadeImg.raycastTarget = false;
        var rt = fadeImg.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        // Chạy animation Death 13 frame của Fire Knight đồng thời làm tối dần màn hình trong đúng 2 giây
        const float fadeDuration = 2.0f;
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            // Bắt đầu tối nhẹ từ 0.25s để thấy rõ đầu animation Death rồi tối sâu dần về cuối
            float fadeT = Mathf.Clamp01((t - 0.12f) / 0.88f);
            fadeImg.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 0.78f, fadeT));
            yield return null;
        }

        // Sau 2 giây mới hiển thị bảng UI Game Over / Replay
        if (gameManager != null) gameManager.GameOver();
    }

    private void UpdateHpBar()
    {
        if (hpBar != null)
        {
            hpBar.fillAmount = maxHealth > 0f ? currentHp / maxHealth : 0f;
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (attackPoint == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, attackRadius);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Coin"))
        {
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_TakeCoin();
            DamagePopup.SpawnCoin(transform.position, 5);
            Destroy(collision.gameObject);
            if (gameManager != null) gameManager.AddScore(1);
        }
        if (collision.CompareTag("Key"))
        {
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_Win();
            Destroy(collision.gameObject);
            if (gameManager != null) gameManager.GameWin();
        }
        if (collision.CompareTag("checkroi"))
        {
            animator.SetTrigger("Hurt");
            currentHp -= 10f;
            currentHp = Mathf.Max(currentHp, 0);
            KillStreakManager.Get().OnPlayerHit();
            if (currentHp <= 0) Die();
            transform.position = startPos;
        }
        if (collision.CompareTag("File"))
        {
            Heal(10f);
            Destroy(collision.gameObject);
        }
    }

    public void RestoreSavedState(Vector3 pos, float savedHp)
    {
        if (isDead) return;
        transform.position = pos;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (savedHp > 0f)
            currentHp = Mathf.Clamp(savedHp, 1f, maxHealth);
    }
}
