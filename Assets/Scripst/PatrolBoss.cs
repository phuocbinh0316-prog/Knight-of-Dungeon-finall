using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Frost Guardian boss for the final Map1 arena. It remains dormant until the
/// player approaches, rises by reversing its death frames, then uses melee and
/// four telegraphed ice skills across two phases.
/// </summary>
public class PatrolBoss : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private Transform checkPoint;
    [SerializeField] private float distance = 1f;
    [SerializeField] private LayerMask layerMask;
    [SerializeField] private Transform player;
    [SerializeField] private float attackRange = 12f;
    [SerializeField] private float retrieveDistance = 2.7f;
    [SerializeField] private float chaseSpeed = 3.1f;

    [Header("Combat")]
    [SerializeField] private Transform attackPoint;
    [SerializeField] private float attackRadius = 1.6f;
    [SerializeField] private LayerMask LayerPlayer;
    [SerializeField] private float damageE = 3.5f;
    [SerializeField] private float maxHealth = 160f;
    [SerializeField] private Image hpBar;
    [SerializeField] private float meleeCooldown = 2.05f;
    public GameObject coinPrefab;

    [Header("Frost Guardian Encounter")]
    [SerializeField] private string bossTitle = "FROST GUARDIAN";
    [SerializeField] private float awakeningDistance = 14f;
    [SerializeField] private float phase1SkillCooldown = 7.2f;
    [SerializeField] private float phase2SkillCooldown = 4.8f;

    public string BossTitle => bossTitle;
    public float CurrentHp => currentHp;
    public float MaxHealth => maxHealth;
    public bool IsPhase2 { get; private set; }
    public bool IsAlive => alive && currentHp > 0f;

    private float currentHp;
    private bool alive = true;
    private bool facingRight;
    private bool bossAwake;
    private bool isAwakening;
    private bool bossEngaged;
    private bool isPerformingAction;
    private float nextMeleeTime;
    private float nextIceSkillTime;
    private float stunImmunityUntil;

    private EnemyTelegraph telegraph;
    private StatusEffectController status;
    private SpriteRenderer[] sprites;
    private FrostGuardianAnimator frostAnimator;
    private FrostGuardianIceSkills iceSkills;
    private Rigidbody2D body;
    private Collider2D bodyCollider;

    private void Awake()
    {
        sprites = GetComponentsInChildren<SpriteRenderer>();
        telegraph = GetComponent<EnemyTelegraph>() ?? gameObject.AddComponent<EnemyTelegraph>();
        status = GetComponent<StatusEffectController>();
        body = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<Collider2D>();
        frostAnimator = GetComponent<FrostGuardianAnimator>() ?? gameObject.AddComponent<FrostGuardianAnimator>();
        iceSkills = GetComponent<FrostGuardianIceSkills>() ?? gameObject.AddComponent<FrostGuardianIceSkills>();
    }

    private void Start()
    {
        // Cap serialized scene values so Frost Guardian stays fair & balanced (then scale up in Hard Mode)
        maxHealth = Mathf.Min(maxHealth, 160f) * GameDifficulty.EnemyHpMult;
        damageE = Mathf.Min(damageE, 3.5f) * GameDifficulty.EnemyDamageMult;
        chaseSpeed = Mathf.Min(chaseSpeed, 3.1f) * GameDifficulty.EnemySpeedMult;
        meleeCooldown = Mathf.Max(meleeCooldown, 2.05f) * GameDifficulty.EnemyCooldownMult;
        phase1SkillCooldown = Mathf.Max(phase1SkillCooldown, 7.2f) * GameDifficulty.EnemyCooldownMult;
        phase2SkillCooldown = Mathf.Max(phase2SkillCooldown, 4.8f) * GameDifficulty.EnemyCooldownMult;

        currentHp = maxHealth;
        if (player == null)
        {
            var foundPlayer = FindAnyObjectByType<Player>();
            if (foundPlayer != null) player = foundPlayer.transform;
        }

        if (hpBar != null)
        {
            Transform legacyBarRoot = hpBar.transform;
            while (legacyBarRoot.parent != null && legacyBarRoot.parent != transform)
                legacyBarRoot = legacyBarRoot.parent;
            if (legacyBarRoot != transform) legacyBarRoot.gameObject.SetActive(false);
            else hpBar.gameObject.SetActive(false);
        }
        frostAnimator.SetDormantPose();
        iceSkills.Configure(this, player, damageE);
        if (body != null) body.constraints = RigidbodyConstraints2D.FreezeAll;
    }

    private void Update()
    {
        if (!alive || player == null) return;
        UpdateHpBar();

        float horizDist = Mathf.Abs(player.position.x - transform.position.x);
        float vertDist = Mathf.Abs(player.position.y - transform.position.y);
        float playerDistance = Vector2.Distance(transform.position, player.position);
        float meleeRange = Mathf.Max(retrieveDistance, 3.8f);

        if (!bossAwake)
        {
            if (!isAwakening && playerDistance <= awakeningDistance)
                StartCoroutine(AwakeningRoutine());
            return;
        }

        if (telegraph != null && telegraph.IsStunned)
        {
            frostAnimator.SetMoving(false);
            return;
        }
        if (isPerformingAction) return;

        // Khi người chơi ở gần trong tầm cận chiến -> dừng lại và tự động tung đòn đánh thường 1_atk (không đi qua đi lại!)
        if (horizDist <= meleeRange && vertDist <= 4.5f)
        {
            FacePlayer();
            frostAnimator.SetMoving(false);
            if (Time.time >= nextMeleeTime)
            {
                StartCoroutine(MeleeRoutine());
            }
            return;
        }

        // Chỉ dùng skill băng khi người chơi ở tầm trung/xa ngoài tầm đánh thường
        if (playerDistance <= attackRange && Time.time >= nextIceSkillTime && horizDist > meleeRange * 0.95f)
        {
            StartCoroutine(IceSkillRoutine());
            return;
        }

        if (playerDistance <= attackRange) Chase(meleeRange);
        else Patrol();
    }

    private IEnumerator AwakeningRoutine()
    {
        isAwakening = true;
        if (bodyCollider != null) bodyCollider.enabled = false;
        DamagePopup.SpawnText(transform.position + Vector3.up * 2.2f, "THE ICE AWAKENS", new Color(0.65f, 0.92f, 1f), 7f);
        CombatVFX.SpawnShockwave(transform.position, new Color(0.35f, 0.8f, 1f, 0.9f), 0.3f, 4.8f, 0.8f);
        CameraShake.Shake(0.4f);

        bool animationComplete = false;
        frostAnimator.PlaySpawn(() => animationComplete = true);
        while (!animationComplete && alive) yield return null;
        if (!alive) yield break;

        if (bodyCollider != null) bodyCollider.enabled = true;
        if (body != null) body.constraints = RigidbodyConstraints2D.FreezeRotation;
        bossAwake = true;
        isAwakening = false;
        bossEngaged = true;
        nextIceSkillTime = Time.time + 1.8f;
        ProCombatHUD.RegisterActiveBoss(this);
        DamagePopup.SpawnText(transform.position + Vector3.up * 2.5f, bossTitle, new Color(0.75f, 0.96f, 1f), 8f);
    }

    private float SpeedScale()
    {
        if (status == null) status = GetComponent<StatusEffectController>();
        float frostMultiplier = status != null ? status.SpeedMultiplier : 1f;
        return frostMultiplier * (IsPhase2 ? 1.25f : 1f);
    }

    private void Chase(float meleeRange)
    {
        FacePlayer();
        float horizDist = Mathf.Abs(player.position.x - transform.position.x);
        float vertDist = Mathf.Abs(player.position.y - transform.position.y);

        if (horizDist > meleeRange)
        {
            if (telegraph != null) telegraph.CancelWarning();
            bool hasGround = checkPoint == null || Physics2D.Raycast(checkPoint.position, Vector2.down, distance, layerMask);
            if (hasGround)
            {
                // Chỉ tiến theo trục X để không bị kéo lệch Y hay đi vượt qua nhân vật
                Vector2 targetPos = new Vector2(player.position.x, transform.position.y);
                transform.position = Vector2.MoveTowards(transform.position, targetPos, chaseSpeed * SpeedScale() * Time.deltaTime);
            }
            frostAnimator.SetMoving(hasGround);
            return;
        }

        frostAnimator.SetMoving(false);
        if (vertDist <= 4.5f && Time.time >= nextMeleeTime)
            StartCoroutine(MeleeRoutine());
    }

    private IEnumerator MeleeRoutine()
    {
        isPerformingAction = true;
        nextMeleeTime = Time.time + meleeCooldown;
        FacePlayer();
        if (telegraph != null) telegraph.ShowWarning(IsPhase2 ? 0.24f : 0.34f, null);
        yield return new WaitForSeconds(IsPhase2 ? 0.24f : 0.34f);
        if (!alive || (telegraph != null && telegraph.IsStunned))
        {
            isPerformingAction = false;
            yield break;
        }

        bool complete = false;
        frostAnimator.PlayAttack(Attack, () => complete = true);
        while (!complete && alive && (telegraph == null || !telegraph.IsStunned)) yield return null;
        isPerformingAction = false;
    }

    private IEnumerator IceSkillRoutine()
    {
        isPerformingAction = true;
        frostAnimator.SetMoving(false);
        FacePlayer();
        nextIceSkillTime = Time.time + (IsPhase2 ? phase2SkillCooldown : phase1SkillCooldown);
        yield return iceSkills.CastRandomSkill();
        isPerformingAction = false;
    }

    private void FacePlayer()
    {
        if (player == null) return;
        bool shouldFaceRight = player.position.x > transform.position.x;
        if (shouldFaceRight == facingRight) return;
        facingRight = shouldFaceRight;
        transform.eulerAngles = new Vector3(0f, facingRight ? -180f : 0f, 0f);
    }

    private void Patrol()
    {
        float direction = facingRight ? 1f : -1f;
        transform.position += Vector3.right * direction * moveSpeed * SpeedScale() * Time.deltaTime;
        frostAnimator.SetMoving(true);

        bool hasGround = checkPoint == null || Physics2D.Raycast(checkPoint.position, Vector2.down, distance, layerMask);
        Collider2D wall = attackPoint == null ? null : Physics2D.OverlapCircle(attackPoint.position, 0.2f, layerMask);
        if (!hasGround || (wall != null && !wall.isTrigger))
        {
            facingRight = !facingRight;
            transform.eulerAngles = new Vector3(0f, facingRight ? -180f : 0f, 0f);
        }
    }

    private void Attack()
    {
        if (!alive) return;
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();

        Player hitPlayer = null;
        if (attackPoint != null)
        {
            Collider2D target = Physics2D.OverlapCircle(attackPoint.position, Mathf.Max(attackRadius, 2.2f), LayerPlayer);
            if (target != null) hitPlayer = target.GetComponentInParent<Player>();
        }

        // Fallback kiểm tra tầm cận chiến phía trước mặt Boss (tránh lỗi lệch Layer hoặc attackPoint)
        if (hitPlayer == null && player != null)
        {
            float dx = player.position.x - transform.position.x;
            float dy = Mathf.Abs(player.position.y - transform.position.y);
            bool inFront = facingRight ? (dx >= -0.8f && dx <= 4.6f) : (dx <= 0.8f && dx >= -4.6f);
            if (inFront && dy <= 3.8f)
                hitPlayer = player.GetComponent<Player>();
        }

        if (hitPlayer != null)
        {
            hitPlayer.TakeDamageP(damageE * (IsPhase2 ? 1.25f : 1f), transform.position, gameObject);
            CameraShake.Shake(0.24f);
        }
    }

    public void Stun(float duration = 0.85f)
    {
        if (!alive || !bossAwake || Time.time < stunImmunityUntil) return;
        stunImmunityUntil = Time.time + duration + 3.5f;
        if (telegraph != null) telegraph.Stun(duration);
        frostAnimator.PlayHurt(true);
    }

    public void takeDamageE(float damage) => takeDamageE(damage, false);

    public void takeDamageE(float damage, bool isCritical)
    {
        if (!alive || !bossAwake) return;
        if (!bossEngaged)
        {
            bossEngaged = true;
            ProCombatHUD.RegisterActiveBoss(this);
        }
        GameFeel.OnHit(transform.position, damage, gameObject, isCritical);
        frostAnimator.PlayHurt();
        ApplyDamage(damage);
    }

    public void TakeDotDamage(float damage, Color popupColor)
    {
        if (!alive || !bossAwake) return;
        DamagePopup.Spawn(transform.position, damage, popupColor, false);
        ApplyDamage(damage);
    }

    private void ApplyDamage(float damage)
    {
        currentHp = Mathf.Max(0f, currentHp - damage);
        if (!IsPhase2 && currentHp > 0f && currentHp <= maxHealth * 0.5f) EnterPhase2();
        if (currentHp <= 0f) Die();
    }

    private void EnterPhase2()
    {
        IsPhase2 = true;
        nextIceSkillTime = Time.time + 0.8f;
        HitStop.Do(0.12f);
        CameraShake.Shake(0.55f);
        DamagePopup.SpawnText(transform.position + Vector3.up * 2f, "PHASE II — ABSOLUTE ZERO", new Color(0.55f, 0.9f, 1f), 8.2f);
        CombatVFX.SpawnShockwave(transform.position, new Color(0.35f, 0.78f, 1f, 0.95f), 0.4f, 5f, 0.5f);
        CombatVFX.SpawnBurst(transform.position, new Color(0.6f, 0.94f, 1f, 1f), 24, 3f, 9f, 0.26f, 0.55f, 4f);
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();
        foreach (var sprite in sprites)
            if (sprite != null) sprite.color = new Color(0.78f, 0.94f, 1f, sprite.color.a);
    }

    private void Die()
    {
        if (!alive) return;
        alive = false;
        StopAllCoroutines();
        frostAnimator.SetMoving(false);
        if (telegraph != null) telegraph.CancelWarning();
        if (bodyCollider != null) bodyCollider.enabled = false;
        if (body != null) body.constraints = RigidbodyConstraints2D.FreezeAll;
        ProCombatHUD.UnregisterBoss(this);

        RunManager.Get().AddCells(15);
        RunManager.Get().AddGold(35);
        CurseSystem.OnEnemyKilled();
        MutationSystem.OnEnemyKilled(true, transform.position);
        KillStreakManager.Get().RegisterKill(transform.position);
        CombatVFX.SpawnShockwave(transform.position, new Color(0.55f, 0.92f, 1f, 0.95f), 0.4f, 5f, 0.45f);
        if (coinPrefab != null) Instantiate(coinPrefab, transform.position + Vector3.up, Quaternion.identity);
        frostAnimator.PlayDeath(OnDieAnimationEnd);
    }

    private void OnDieAnimationEnd() => Destroy(gameObject);

    private void UpdateHpBar()
    {
        if (hpBar != null) hpBar.fillAmount = maxHealth > 0f ? currentHp / maxHealth : 0f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, awakeningDistance);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
        if (checkPoint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(checkPoint.position, Vector2.down * distance);
        }
        if (attackPoint != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(attackPoint.position, attackRadius);
        }
    }
}
