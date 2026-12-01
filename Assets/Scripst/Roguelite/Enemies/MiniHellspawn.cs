using System.Collections;
using UnityEngine;

/// <summary>
/// Quái Mini Địa Ngục — HELLSPAWN CULTIST (cùng concept với Infernal Abyssal Knight).
/// Gắn tự động lên quái thường (PatrolEnemy1 không phải Elite) ở Map 1.
///
/// Ngoại hình:
/// - Nếu có sprite trong Resources/HellMini/ (mini_idle, mini_walk, mini_attack, mini_hurt) -> thay toàn bộ ngoại hình.
/// - Nếu chưa có -> giữ sprite gốc nhưng nhuộm tông đen-đỏ địa ngục + tàn lửa bay quanh người.
///
/// Cơ chế mới:
/// 1. HELL LUNGE: người chơi ở tầm trung (3.2 - 6.5) -> dấu "!" cảnh báo 0.45s rồi lao giáo tới (2 damage). Hồi chiêu 4.5s.
/// 2. BLOOD FRENZY: dưới 35% máu -> nổi điên, tốc độ x1.45, thân đỏ rực.
/// 3. EMBER DEATH: khi chết để lại vòng cảnh báo rồi nổ lửa sau 0.6s (1 damage, bán kính 1.6) — đừng đứng sát xác!
/// </summary>
[DisallowMultipleComponent]
public class MiniHellspawn : MonoBehaviour
{
    private const float VisualScale = 1.0f;
    private const float AttackMinDist = 0.8f;
    private const float AttackMaxDist = 6.2f;
    private const float AttackCooldown = 2.7f;
    private const float NormalAttackDamage = 4f;
    private const float RollDamage = 5f;
    private const float RollKnockbackX = 9.5f;
    private const float RollKnockbackY = 4.6f;
    private const float FrenzyThreshold = 0.35f;
    private const float FrenzySpeed = 1.35f;
    private const float DeathBlastRadius = 1.6f;
    private const float DeathBlastDamage = 4f;

    private static Sprite sIdle, sWalk, sAttack, sHurt;
    private static Sprite[] idleFrames, walkFrames, trackFrames, rollFrames;
    private static bool spritesLoaded;

    private PatrolEnemy1 host;
    private EnemyTelegraph telegraph;
    private Animator hostAnimator;
    private Rigidbody2D rb;
    private Transform player;

    private GameObject visualObj;
    private SpriteRenderer visualSr;
    private SpriteRenderer[] tintedRenderers;
    private Color[] originalColors;
    private bool usingCustomSprites;

    private Vector3 lastPosition;
    private float animTimer;
    private int animIndex;
    private int currentAnimState = -1; // 0 = idle, 1 = walk, 2 = attack, 3 = roll
    private float nextLungeTime;
    private bool lunging;
    private bool rolling;
    private bool frenzied;
    private bool deathHandled;

    private static Sprite[] LoadSeq(string prefix, int count)
    {
        var list = new System.Collections.Generic.List<Sprite>(count);
        for (int i = 0; i < count; i++)
        {
            var s = Resources.Load<Sprite>(prefix + i);
            if (s != null) list.Add(s);
        }
        return list.ToArray();
    }

    private static void LoadSprites()
    {
        if (spritesLoaded) return;
        spritesLoaded = true;
        idleFrames = LoadSeq("HellMini/Ramses/ramses_idle_", 7);
        walkFrames = LoadSeq("HellMini/Ramses/ramses_walk_", 8);
        trackFrames = LoadSeq("HellMini/Ramses/ramses_track_", 4);
        rollFrames = LoadSeq("HellMini/Ramses/ramses_roll_", 4);

        sIdle = (idleFrames != null && idleFrames.Length > 0) ? idleFrames[0] : Resources.Load<Sprite>("HellMini/mini_idle");
        sWalk = (walkFrames != null && walkFrames.Length > 0) ? walkFrames[0] : Resources.Load<Sprite>("HellMini/mini_walk");
        sAttack = (trackFrames != null && trackFrames.Length > 0) ? trackFrames[0] : Resources.Load<Sprite>("HellMini/mini_attack");
        sHurt = (trackFrames != null && trackFrames.Length > 0) ? trackFrames[0] : Resources.Load<Sprite>("HellMini/mini_hurt");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        spritesLoaded = false;
        sIdle = sWalk = sAttack = sHurt = null;
        idleFrames = walkFrames = trackFrames = rollFrames = null;
    }

    private void Start()
    {
        host = GetComponent<PatrolEnemy1>();
        if (host == null || GetComponent<EliteEnemy>() != null)
        {
            Destroy(this);
            return;
        }

        telegraph = GetComponent<EnemyTelegraph>() ?? gameObject.AddComponent<EnemyTelegraph>();
        hostAnimator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();
        var p = FindAnyObjectByType<Player>();
        if (p != null) player = p.transform;

        lastPosition = transform.position;
        nextLungeTime = Time.time + UnityEngine.Random.Range(1.5f, 3.5f);

        LoadSprites();
        if (sIdle != null) InstallCustomVisual();
        else ApplyHellTint(new Color(0.78f, 0.42f, 0.42f));

        var hf = GetComponent<HitFlash>();
        if (hf != null) hf.RefreshRenderers();
    }

    // ───────────────────────── Ngoại hình ─────────────────────────

    private void InstallCustomVisual()
    {
        usingCustomSprites = true;
        int layerId = SortingLayer.NameToID("Enemy");
        foreach (var sr in GetComponentsInChildren<SpriteRenderer>())
        {
            if (sr == null) continue;
            if (sr.gameObject == gameObject || (sr.transform.parent == transform && sr.gameObject.name != "HellMiniVisual"))
            {
                if (sr.sortingLayerID != 0) layerId = sr.sortingLayerID;
                sr.enabled = false;
            }
        }

        var existingChild = transform.Find("HellMiniVisual");
        if (existingChild != null)
        {
            visualObj = existingChild.gameObject;
            visualSr = visualObj.GetComponent<SpriteRenderer>();
            if (visualSr != null)
            {
                visualSr.enabled = true;
                if (sIdle != null && visualSr.sprite == null) visualSr.sprite = sIdle;
            }
            tintedRenderers = new[] { visualSr };
            originalColors = new[] { Color.white };
            return;
        }

        visualObj = new GameObject("HellMiniVisual");
        visualObj.transform.SetParent(transform, false);
        visualObj.transform.localScale = Vector3.one * VisualScale;
        visualSr = visualObj.AddComponent<SpriteRenderer>();
        visualSr.sprite = sIdle;
        if (layerId != 0) visualSr.sortingLayerID = layerId;
        visualSr.sortingOrder = 5;
        tintedRenderers = new[] { visualSr };
        originalColors = new[] { Color.white };
    }

    private void ApplyHellTint(Color tint)
    {
        if (tintedRenderers == null)
        {
            var list = new System.Collections.Generic.List<SpriteRenderer>();
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>())
            {
                if (sr == null) continue;
                if (sr.gameObject == gameObject || sr.transform.parent == transform) list.Add(sr);
            }
            tintedRenderers = list.ToArray();
            originalColors = new Color[tintedRenderers.Length];
            for (int i = 0; i < tintedRenderers.Length; i++) originalColors[i] = tintedRenderers[i].color;
        }
        for (int i = 0; i < tintedRenderers.Length; i++)
        {
            if (tintedRenderers[i] == null) continue;
            Color c = originalColors[i] * tint;
            c.a = originalColors[i].a;
            tintedRenderers[i].color = c;
        }
    }

    // ───────────────────────── Vòng lặp ─────────────────────────

    private void Update()
    {
        if (host == null) return;

        if (host.IsDead)
        {
            if (!deathHandled) OnDeath();
            return;
        }

        // Hạt băng phát sáng quanh gai lưng Ramses (chuyển đỏ khi nổi điên Frenzy)
        if (UnityEngine.Random.value < (frenzied ? 0.14f : 0.05f))
        {
            Color spark = frenzied
                ? new Color(1f, 0.32f, 0.2f, 0.85f)
                : new Color(0.45f, 0.94f, 1f, 0.8f);
            Vector3 off = new Vector3(UnityEngine.Random.Range(-0.45f, 0.45f), UnityEngine.Random.Range(0.25f, 1.15f), 0f);
            CombatVFX.SpawnBurst(transform.position + off, spark, 1, 0.35f, 1.2f, 0.10f, 0.30f, -1.2f);
        }

        UpdateFrenzy();
        UpdateAnimation();
        TryStartLunge();
    }

    private void UpdateFrenzy()
    {
        if (frenzied || host.HpRatio > FrenzyThreshold || host.HpRatio <= 0f) return;
        frenzied = true;
        host.SpeedBonus = FrenzySpeed;
        DamagePopup.SpawnText(transform.position + Vector3.up * 1.6f, "FRENZY!", new Color(1f, 0.2f, 0.2f), 5.2f);
        CombatVFX.SpawnShockwave(transform.position + Vector3.up * 0.9f, new Color(1f, 0.2f, 0.15f, 0.85f), 0.2f, 1.8f, 0.25f);
        ApplyHellTint(usingCustomSprites ? new Color(1f, 0.6f, 0.55f) : new Color(1f, 0.32f, 0.3f));
    }

    private void PlayFrameSequence(int stateId, Sprite[] frames, float fps, Sprite fallback)
    {
        if (currentAnimState != stateId)
        {
            currentAnimState = stateId;
            animIndex = 0;
            animTimer = 0f;
        }

        if (frames != null && frames.Length > 0)
        {
            animTimer += Time.deltaTime;
            float frameDur = 1f / Mathf.Max(1f, fps);
            if (animTimer >= frameDur)
            {
                animTimer -= frameDur;
                animIndex = (animIndex + 1) % frames.Length;
            }
            visualSr.sprite = frames[animIndex % frames.Length];
        }
        else if (fallback != null)
        {
            visualSr.sprite = fallback;
        }
    }

    private void UpdateAnimation()
    {
        if (!usingCustomSprites || visualSr == null) return;

        float speedX = Mathf.Abs(transform.position.x - lastPosition.x) / Mathf.Max(Time.deltaTime, 0.0001f);
        lastPosition = transform.position;

        if (telegraph != null && telegraph.IsStunned)
        {
            visualSr.sprite = sHurt ?? sIdle;
            visualObj.transform.localPosition = new Vector3(Mathf.Sin(Time.time * 40f) * 0.04f, 0f, 0f);
            return;
        }

        if (rolling)
        {
            PlayFrameSequence(3, rollFrames, frenzied ? 22f : 18f, sAttack ?? sIdle);
            visualObj.transform.localPosition = Vector3.zero;
            visualObj.transform.localScale = Vector3.one * VisualScale;
            return;
        }

        if (lunging || (hostAnimator != null && hostAnimator.GetBool("Attack1")))
        {
            PlayFrameSequence(2, trackFrames, frenzied ? 13f : 10f, sAttack ?? sIdle);
            visualObj.transform.localPosition = new Vector3(0.06f, 0f, 0f);
            visualObj.transform.localScale = Vector3.one * VisualScale;
            return;
        }

        if (speedX > 0.25f)
        {
            PlayFrameSequence(1, walkFrames, frenzied ? 14f : 10f, sWalk ?? sIdle);
            visualObj.transform.localPosition = Vector3.zero;
            visualObj.transform.localScale = Vector3.one * VisualScale;
        }
        else
        {
            PlayFrameSequence(0, idleFrames, 8f, sIdle);
            visualObj.transform.localPosition = Vector3.zero;
            visualObj.transform.localScale = Vector3.one * VisualScale;
        }
    }

    // ───────────────────────── Cơ chế chiến đấu: 50% ATTACK / 50% ROLL (Đẩy văng) ─────────────────────────

    private void TryStartLunge()
    {
        if (lunging || rolling || player == null || Time.time < nextLungeTime) return;
        if (telegraph != null && (telegraph.IsStunned || telegraph.IsPreparingAttack)) return;

        float dx = player.position.x - transform.position.x;
        float dist = Mathf.Abs(dx);
        if (dist < AttackMinDist || dist > AttackMaxDist) return;
        if (Mathf.Abs(player.position.y - transform.position.y) > 1.6f) return;

        nextLungeTime = Time.time + AttackCooldown * (frenzied ? 0.72f : 1f);
        float dir = Mathf.Sign(dx);

        // Tỉ lệ chuyển đổi 50% đánh thường (Attack) - 50% cuộn tròn lăn (Roll đẩy văng)
        if (UnityEngine.Random.value < 0.5f)
        {
            StartCoroutine(NormalAttackRoutine(dir));
        }
        else
        {
            StartCoroutine(RollAttackRoutine(dir));
        }
    }

    /// <summary>Đòn 1 (50%): Đánh thường bằng animation Attack/Track (húc sừng tới trước).</summary>
    private IEnumerator NormalAttackRoutine(float dir)
    {
        lunging = true;
        rolling = false;
        host.ExternalControl = true;
        host.FaceDirection(dir);
        if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        bool warned = false;
        if (telegraph != null) telegraph.ShowWarning(0.32f, () => warned = true);
        float t = 0f;
        while (t < 0.36f && !warned)
        {
            if (host.IsDead || (telegraph != null && telegraph.IsStunned)) { EndLunge(); yield break; }
            t += Time.deltaTime;
            yield return null;
        }

        // Bước húc sừng ngắn tốc độ nhanh
        bool hit = false;
        float strikeTime = 0.22f;
        float strikeSpeed = frenzied ? 10.5f : 8.5f;
        float elapsed = 0f;
        while (elapsed < strikeTime)
        {
            if (host.IsDead || (telegraph != null && telegraph.IsStunned)) break;

            Vector3 next = transform.position + new Vector3(dir * strikeSpeed * Time.deltaTime, 0f, 0f);
            Vector2 ahead = (Vector2)next + new Vector2(dir * 0.4f, 0.5f);
            bool ground = Physics2D.Raycast(ahead, Vector2.down, 1.6f, host.GroundMask);
            bool wall = Physics2D.Raycast((Vector2)transform.position + Vector2.up * 0.6f, new Vector2(dir, 0f), 0.6f, host.GroundMask);
            if (ground && !wall) transform.position = next;

            if (!hit && player != null && Vector2.Distance(transform.position + new Vector3(dir * 0.7f, 0.7f, 0f), player.position + Vector3.up * 0.7f) < 1.15f)
            {
                hit = true;
                var pc = player.GetComponent<Player>();
                if (pc != null) pc.TakeDamageP(NormalAttackDamage, transform.position, gameObject);
                CombatVFX.SpawnBurst(player.position + Vector3.up * 0.7f, new Color(0.55f, 0.95f, 1f, 0.95f), 8, 2f, 5f, 0.16f, 0.25f, 2f);
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        yield return new WaitForSeconds(0.22f);
        EndLunge();
    }

    /// <summary>Đòn 2 (50%): Cuộn tròn lăn tốc độ cao (Roll) — trúng sẽ đẩy văng nhân vật ra một chút!</summary>
    private IEnumerator RollAttackRoutine(float dir)
    {
        lunging = true;
        rolling = true;
        host.ExternalControl = true;
        host.FaceDirection(dir);
        if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        // Cảnh báo dấu ! + tụ xoáy băng
        bool warned = false;
        if (telegraph != null) telegraph.ShowWarning(0.42f, () => warned = true);
        float t = 0f;
        while (t < 0.46f && !warned)
        {
            if (host.IsDead || (telegraph != null && telegraph.IsStunned)) { EndLunge(); yield break; }
            t += Time.deltaTime;
            if (UnityEngine.Random.value < 0.45f)
                CombatVFX.SpawnBurst(transform.position + new Vector3(0f, 0.6f, 0f), new Color(0.45f, 0.95f, 1f, 0.9f), 1, 0.8f, 2.2f, 0.12f, 0.22f, 0f);
            yield return null;
        }

        // Lăn tròn tốc độ cao
        bool hit = false;
        float rollTime = 0.42f;
        float rollSpeed = frenzied ? 16.5f : 13.5f;
        float elapsed = 0f;
        while (elapsed < rollTime)
        {
            if (host.IsDead || (telegraph != null && telegraph.IsStunned)) break;

            Vector3 next = transform.position + new Vector3(dir * rollSpeed * Time.deltaTime, 0f, 0f);
            Vector2 ahead = (Vector2)next + new Vector2(dir * 0.45f, 0.5f);
            bool ground = Physics2D.Raycast(ahead, Vector2.down, 1.6f, host.GroundMask);
            bool wall = Physics2D.Raycast((Vector2)transform.position + Vector2.up * 0.6f, new Vector2(dir, 0f), 0.6f, host.GroundMask);
            if (!ground || wall) break;

            transform.position = next;
            if (visualSr != null && UnityEngine.Random.value < 0.55f)
                CombatVFX.SpawnAfterimage(visualSr, new Color(0.45f, 0.92f, 1f, 0.55f), 0.16f);

            if (!hit && player != null && Vector2.Distance(transform.position + new Vector3(dir * 0.6f, 0.65f, 0f), player.position + Vector3.up * 0.7f) < 1.15f)
            {
                hit = true;
                var pc = player.GetComponent<Player>();
                if (pc != null) pc.TakeDamageP(RollDamage, transform.position, gameObject);

                // Hất văng nhân vật ra 1 chút theo hướng lăn!
                var pRb = player.GetComponent<Rigidbody2D>();
                if (pRb != null)
                {
                    pRb.linearVelocity = new Vector2(dir * RollKnockbackX, RollKnockbackY);
                }
                else
                {
                    player.position += new Vector3(dir * 1.1f, 0.25f, 0f);
                }

                CameraShake.Shake(0.22f);
                CombatVFX.SpawnShockwave(player.position + Vector3.up * 0.7f, new Color(0.5f, 0.95f, 1f, 0.9f), 0.2f, 1.8f, 0.24f);
                CombatVFX.SpawnBurst(player.position + Vector3.up * 0.7f, new Color(0.6f, 0.96f, 1f, 1f), 12, 2.5f, 6.5f, 0.16f, 0.30f, 3f);
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        CombatVFX.SpawnFootDust(transform.position, 6);
        rolling = false;
        yield return new WaitForSeconds(0.26f); // hở sơ hở sau cú lăn
        EndLunge();
    }

    private void EndLunge()
    {
        lunging = false;
        rolling = false;
        if (host != null) host.ExternalControl = false;
    }

    // ───────────────────────── Cơ chế 3: EMBER DEATH ─────────────────────────

    private void OnDeath()
    {
        deathHandled = true;
        StopAllCoroutines();
        EndLunge();
        if (visualSr != null) visualSr.sprite = sHurt ?? sIdle;
        DeathBlast.Spawn(transform.position + Vector3.up * 0.4f, DeathBlastRadius, DeathBlastDamage, 0.6f);
        if (visualObj != null) StartCoroutine(FadeVisual());
    }

    private IEnumerator FadeVisual()
    {
        float t = 0f;
        while (t < 0.5f && visualSr != null)
        {
            t += Time.deltaTime;
            visualSr.color = new Color(1f, 0.5f, 0.4f, 1f - t / 0.5f);
            yield return null;
        }
    }
}

/// <summary>Vòng cảnh báo + vụ nổ lửa khi quái mini chết. Tồn tại độc lập vì quái gốc sẽ bị Destroy.</summary>
public class DeathBlast : MonoBehaviour
{
    private float radius, damage, delay, timer;
    private SpriteRenderer ring;

    public static void Spawn(Vector3 pos, float radius, float damage, float delay)
    {
        var go = new GameObject("HellspawnDeathBlast");
        go.transform.position = pos;
        var b = go.AddComponent<DeathBlast>();
        b.radius = radius; b.damage = damage; b.delay = delay;
    }

    private void Start()
    {
        // Bỏ hoàn toàn vòng đỏ và hạt nổ đỏ cũ — chỉ dùng animation nổ trong asset
    }

    private void Update()
    {
        timer += Time.deltaTime;
        if (timer < delay) return;

        // Chỉ phát animation nổ 6 frame từ bộ asset FireSkillVFX — chậm hơn (10 FPS) & to hơn (scale ~2.35)
        FireSkillVfxLibrary.SpawnOneShot(FireSkillVfxLibrary.ImpactFrames, transform.position, 10f, Mathf.Max(2.25f, radius * 1.45f), sortingOrder: 66);
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();

        var p = FindAnyObjectByType<Player>();
        if (p != null && Vector2.Distance(p.transform.position + Vector3.up * 0.6f, transform.position) <= radius)
            p.TakeDamageP(damage, transform.position, gameObject);

        Destroy(gameObject);
    }
}
