using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 2 Ô Kỹ năng chủ động (Active Skills) kiểu Dead Cells với hồi chiêu độc lập:
/// - Phím [Q] (hoặc [U] / Click ô FIRE): Fireball Throw — Ném cầu lửa bốc cháy (dùng bộ hiệu ứng Free Projectile Effects: release + flight + impact + expiry), nổ diện rộng gây Thiêu đốt (Burn) + Choáng 0.85s + Phá khiên.
/// - Phím [E] (hoặc Click ô WAVE): Frost/Blood Wave — Phóng kiếm khí xuyên thấu nhiều kẻ địch, gây Chảy máu (Bleed) + Làm chậm (Frost).
/// </summary>
public class ActiveSkills : MonoBehaviour
{
    [Header("Skill Q: Fireball Throw")]
    [SerializeField] private float grenadeCooldown = 5.5f;
    [SerializeField] private float grenadeDamageMult = 2.1f;
    [SerializeField] private float grenadeExplosionRadius = 3.5f;

    [Header("Skill E: Frost/Blood Wave")]
    [SerializeField] private float waveCooldown = 4.5f;
    [SerializeField] private float waveDamageMult = 1.6f;
    [SerializeField] private float waveSpeed = 16f;

    private Player player;
    private float nextGrenadeTime;
    private float nextWaveTime;

    public float GrenadeCooldownRemaining => Mathf.Max(0f, nextGrenadeTime - Time.time);
    public float GrenadeCooldownNormalized
    {
        get
        {
            float eff = grenadeCooldown * ScrollUpgradeUI.TacticsCooldownMultiplier;
            return eff > 0f ? Mathf.Clamp01(1f - GrenadeCooldownRemaining / eff) : 1f;
        }
    }

    public float WaveCooldownRemaining => Mathf.Max(0f, nextWaveTime - Time.time);
    public float WaveCooldownNormalized
    {
        get
        {
            float eff = waveCooldown * ScrollUpgradeUI.TacticsCooldownMultiplier;
            return eff > 0f ? Mathf.Clamp01(1f - WaveCooldownRemaining / eff) : 1f;
        }
    }

    private void Awake()
    {
        player = GetComponent<Player>();
    }

    private void Update()
    {
        if (Time.timeScale <= 0f || player == null) return;

        if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.U))
        {
            TryCastBomb();
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            TryCastWave();
        }
    }

    public bool TryCastBomb()
    {
        if (Time.timeScale <= 0f || player == null || Time.time < nextGrenadeTime) return false;
        CastFireGrenade();
        return true;
    }

    public bool TryCastWave()
    {
        if (Time.timeScale <= 0f || player == null || Time.time < nextWaveTime) return false;
        CastFrostBloodWave();
        return true;
    }

    private Vector3 GetTorsoSpawnPosition(float dir, float forwardOffset = 0.75f)
    {
        // Tìm Collider thân nhân vật lớn nhất (không phải trigger) để lấy đúng cao độ ngực/thân
        Collider2D bestCol = null;
        float bestHeight = 0f;
        var cols = GetComponentsInChildren<Collider2D>();
        for (int i = 0; i < cols.Length; i++)
        {
            var c = cols[i];
            if (c == null || !c.enabled || c.isTrigger) continue;
            float h = c.bounds.size.y;
            if (h > bestHeight)
            {
                bestHeight = h;
                bestCol = c;
            }
        }

        if (bestCol != null && bestHeight > 0.2f)
        {
            Bounds b = bestCol.bounds;
            float torsoY = Mathf.Lerp(b.min.y, b.max.y, 0.56f);
            return new Vector3(b.center.x + dir * (b.extents.x + forwardOffset), torsoY, 0f);
        }

        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            Bounds b = sr.bounds;
            float torsoY = Mathf.Lerp(b.min.y, b.max.y, 0.54f);
            return new Vector3(b.center.x + dir * (b.extents.x * 0.45f + forwardOffset), torsoY, 0f);
        }

        return transform.position + new Vector3(dir * forwardOffset, 1.35f, 0f);
    }

    private void CastFireGrenade()
    {
        nextGrenadeTime = Time.time + grenadeCooldown * ScrollUpgradeUI.TacticsCooldownMultiplier;

        float dir = player.IsFacingRight ? 1f : -1f;
        float dmg = player.GetBaseDamage() * grenadeDamageMult * MetaUpgrades.DamageMultiplier * ScrollUpgradeUI.TacticsSkillDamageMultiplier;
        Vector3 spawnPos = GetTorsoSpawnPosition(dir, 0.75f);

        // Hiệu ứng bùng lửa khi phóng từ tay (fire_release)
        FireSkillVfxLibrary.SpawnOneShot(FireSkillVfxLibrary.ReleaseFrames, spawnPos, 20f, 0.95f, flipX: dir < 0f, sortingOrder: 64);

        var go = new GameObject("Skill_FireballThrow");
        go.transform.position = spawnPos;

        var sr = go.AddComponent<SpriteRenderer>();
        var flightFrames = FireSkillVfxLibrary.FlightFrames;
        sr.sprite = (flightFrames != null && flightFrames.Length > 0) ? flightFrames[0] : CombatVFX.GetBombSprite();
        sr.color = Color.white;
        CombatVFX.ApplyVfxLayer(sr, 62);
        go.transform.localScale = Vector3.one * 1.15f;

        var fireball = go.AddComponent<FireGrenadeProjectile>();
        fireball.Init(player, new Vector2(dir * 14.5f, 1.8f), dmg, grenadeExplosionRadius, sr, flightFrames);

        CombatVFX.SpawnBurst(spawnPos, new Color(1f, 0.72f, 0.18f, 0.9f), 6, 1.8f, 4.2f, 0.14f, 0.24f, 2f);
        CameraShake.Shake(0.12f);
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
    }

    private void CastFrostBloodWave()
    {
        nextWaveTime = Time.time + waveCooldown * ScrollUpgradeUI.TacticsCooldownMultiplier;

        float dir = player.IsFacingRight ? 1f : -1f;
        float dmg = player.GetBaseDamage() * waveDamageMult * MetaUpgrades.DamageMultiplier * ScrollUpgradeUI.TacticsSkillDamageMultiplier;

        var go = new GameObject("Skill_FrostBloodWave");
        go.transform.position = transform.position + new Vector3(dir * 0.9f, 0.2f, 0f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = CombatVFX.GetSlashSprite();
        sr.color = new Color(0.45f, 0.92f, 1f, 0.95f);
        sr.flipX = dir < 0f;
        CombatVFX.ApplyVfxLayer(sr, 60);
        go.transform.localScale = new Vector3(1.5f, 1.8f, 1f);

        var wave = go.AddComponent<FrostWaveProjectile>();
        wave.Init(player, dir, waveSpeed, dmg);

        CameraShake.Shake(0.18f);
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
    }
}

/// <summary>
/// Nạp & lưu cache toàn bộ frame hiệu ứng lửa từ bộ Free Projectile Effects (Resources/FireSkillVFX).
/// </summary>
public static class FireSkillVfxLibrary
{
    private static Sprite[] flightFrames;
    private static Sprite[] releaseFrames;
    private static Sprite[] impactFrames;
    private static Sprite[] expiryFrames;

    public static Sprite[] FlightFrames => flightFrames ?? (flightFrames = LoadSeq("FireSkillVFX/fire_flight_", 6));
    public static Sprite[] ReleaseFrames => releaseFrames ?? (releaseFrames = LoadSeq("FireSkillVFX/fire_release_", 6));
    public static Sprite[] ImpactFrames => impactFrames ?? (impactFrames = LoadSeq("FireSkillVFX/fire_impact_", 6));
    public static Sprite[] ExpiryFrames => expiryFrames ?? (expiryFrames = LoadSeq("FireSkillVFX/fire_expiry_", 3));

    private static Sprite[] LoadSeq(string prefix, int count)
    {
        var list = new List<Sprite>(count);
        for (int i = 0; i < count; i++)
        {
            var s = Resources.Load<Sprite>(prefix + i);
            if (s != null) list.Add(s);
        }
        return list.ToArray();
    }

    public static void SpawnOneShot(Sprite[] frames, Vector3 pos, float fps, float scale, bool flipX = false, int sortingOrder = 65)
    {
        if (frames == null || frames.Length == 0) return;
        var go = new GameObject("FireVfx_OneShot");
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * scale;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        sr.color = Color.white;
        sr.flipX = flipX;
        CombatVFX.ApplyVfxLayer(sr, sortingOrder);

        var anim = go.AddComponent<FireSpriteOneShot>();
        anim.Init(sr, frames, fps);
    }
}

public class FireSpriteOneShot : MonoBehaviour
{
    private SpriteRenderer sr;
    private Sprite[] frames;
    private float fps = 18f;
    private float timer;
    private int index;

    public void Init(SpriteRenderer renderer, Sprite[] seq, float playFps)
    {
        sr = renderer;
        frames = seq;
        fps = Mathf.Max(1f, playFps);
        index = 0;
        timer = 0f;
    }

    private void Update()
    {
        if (frames == null || frames.Length == 0 || sr == null)
        {
            Destroy(gameObject);
            return;
        }

        timer += Time.deltaTime;
        float frameDur = 1f / fps;
        while (timer >= frameDur)
        {
            timer -= frameDur;
            index++;
            if (index >= frames.Length)
            {
                Destroy(gameObject);
                return;
            }
            sr.sprite = frames[index];
        }
    }
}

/// <summary>
/// Cầu lửa ném (Fireball Throw) dùng hiệu ứng lửa động từ Free Projectile Effects:
/// - Bay nhanh về phía trước theo quỹ đạo cầu lửa mượt mà, tự xoay hướng đầu lửa theo vector vận tốc.
/// - Chạm quái vật hoặc tường/sàn sẽ bùng nổ diện rộng với hiệu ứng fire_impact + Thiêu đốt + Choáng + Phá khiên.
/// </summary>
public class FireGrenadeProjectile : MonoBehaviour
{
    private Player owner;
    private Vector2 velocity;
    private float damage;
    private float radius;
    private float elapsed;
    private bool exploded;

    private SpriteRenderer sr;
    private Sprite[] flightFrames;
    private float animTimer;
    private int animIndex;

    private const float Gravity = 4.2f;
    private const float ArmDelay = 0.04f;
    private const float MaxLifetime = 1.6f;
    private const float HitCheckRadius = 0.45f;
    private const float FlightFps = 16f;

    public void Init(Player p, Vector2 initialVelocity, float dmg, float rad, SpriteRenderer renderer = null, Sprite[] frames = null)
    {
        owner = p;
        velocity = initialVelocity;
        damage = dmg;
        radius = rad;
        sr = renderer != null ? renderer : GetComponent<SpriteRenderer>();
        flightFrames = frames;
        UpdateRotation();
    }

    private void UpdateRotation()
    {
        if (velocity.sqrMagnitude > 0.001f)
        {
            float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            if (sr != null) sr.flipY = velocity.x < 0f;
        }
    }

    private void Update()
    {
        if (exploded) return;

        float dt = Time.deltaTime;
        elapsed += dt;

        // Di chuyển cầu lửa mượt mà và xoay đầu lửa theo đúng hướng bay
        velocity.y -= Gravity * dt;
        transform.position += (Vector3)(velocity * dt);
        UpdateRotation();

        // Hoạt ảnh lửa bốc cháy liên tục (6 frame từ effects/fire/frames/flight/E)
        if (sr != null && flightFrames != null && flightFrames.Length > 0)
        {
            animTimer += dt;
            float frameDur = 1f / FlightFps;
            if (animTimer >= frameDur)
            {
                animTimer -= frameDur;
                animIndex = (animIndex + 1) % flightFrames.Length;
                sr.sprite = flightFrames[animIndex];
            }
        }

        // Tàn lửa nhỏ bay theo đuôi cầu lửa
        if (Random.value < 0.45f)
        {
            CombatVFX.SpawnBurst(transform.position, new Color(1f, 0.58f, 0.12f, 0.85f), 1, 0.5f, 1.6f, 0.14f, 0.22f, 0.5f);
        }

        if (elapsed >= MaxLifetime)
        {
            Expire();
            return;
        }

        // Sau 0.04s kích hoạt cảm biến chạm Quái hoặc Tường/Sàn
        if (elapsed >= ArmDelay)
        {
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, HitCheckRadius);
            foreach (var h in hits)
            {
                if (h == null) continue;
                GameObject root = h.attachedRigidbody != null ? h.attachedRigidbody.gameObject : h.gameObject;
                if (owner != null && (root == owner.gameObject || h.transform.IsChildOf(owner.transform))) continue;

                bool isEnemy = root.GetComponent<PatrolEnemy1>() != null
                            || root.GetComponent<PatrolBoss>() != null
                            || root.GetComponent<RangedEnemy>() != null
                            || root.GetComponent<IDamageable>() != null;

                if (isEnemy || !h.isTrigger)
                {
                    Explode();
                    return;
                }
            }
        }
    }

    private void Expire()
    {
        if (exploded) return;
        exploded = true;
        FireSkillVfxLibrary.SpawnOneShot(FireSkillVfxLibrary.ExpiryFrames, transform.position, 12f, 1.05f, sortingOrder: 64);
        Destroy(gameObject);
    }

    private void Explode()
    {
        if (exploded) return;
        exploded = true;

        CameraShake.Shake(0.38f);
        HitStop.Do(0.05f);
        // Hiệu ứng nổ lửa trung tâm từ bộ Free Projectile Effects (fire_impact)
        FireSkillVfxLibrary.SpawnOneShot(FireSkillVfxLibrary.ImpactFrames, transform.position, 20f, Mathf.Max(1.4f, radius * 0.62f), sortingOrder: 66);
        CombatVFX.SpawnShockwave(transform.position, new Color(1f, 0.48f, 0.1f, 0.85f), 0.35f, radius * 1.25f, 0.28f);
        CombatVFX.SpawnBurst(transform.position, new Color(1f, 0.45f, 0.1f, 1f), 14, 2.5f, 8.5f, 0.24f, 0.40f, 5f);
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, radius);
        var done = new HashSet<GameObject>();

        foreach (var h in hits)
        {
            if (h == null) continue;
            GameObject root = h.attachedRigidbody != null ? h.attachedRigidbody.gameObject : h.gameObject;
            if (owner != null && root == owner.gameObject) continue;
            if (!done.Add(root)) continue;

            bool isEnemy = false;

            var shield = root.GetComponent<ShieldedEnemy>();
            if (shield != null) shield.BreakGuard(0.8f);

            var e1 = root.GetComponent<PatrolEnemy1>();
            if (e1 != null && !e1.IsDead)
            {
                isEnemy = true;
                e1.Stun(0.85f);
                e1.takeDamageE(damage, true, transform.position, bypassShield: true);
            }
            else
            {
                var boss = root.GetComponent<PatrolBoss>();
                if (boss != null && boss.IsAlive)
                {
                    isEnemy = true;
                    boss.takeDamageE(damage, true);
                }
                else
                {
                    var d = root.GetComponent<IDamageable>();
                    if (d != null)
                    {
                        isEnemy = true;
                        d.TakeDamage(damage, root.transform.position);
                        DamagePopup.Spawn(root.transform.position, damage, new Color(1f, 0.55f, 0.1f), true);
                    }
                }
            }

            if (isEnemy)
            {
                var status = StatusEffectController.GetOrAdd(root);
                if (status != null) status.Apply(StatusType.Burn, 4.0f, 0.85f);
                if (owner != null) owner.NotifyDamageDealt(damage);
            }
        }

        Destroy(gameObject);
    }
}

public class FrostWaveProjectile : MonoBehaviour
{
    private Player owner;
    private float direction;
    private float speed;
    private float damage;
    private float lifetime = 0.75f;
    private float elapsed;
    private readonly HashSet<GameObject> hitTargets = new HashSet<GameObject>();

    public void Init(Player p, float dir, float spd, float dmg)
    {
        owner = p;
        direction = dir;
        speed = spd;
        damage = dmg;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        elapsed += dt;
        transform.position += new Vector3(direction * speed * dt, 0f, 0f);

        if (Random.value < 0.55f)
        {
            CombatVFX.SpawnBurst(transform.position, new Color(0.5f, 0.92f, 1f, 0.8f), 1, 0.5f, 2f, 0.16f, 0.22f, 1f);
        }

        // Quét va chạm chủ động từng frame (không phụ thuộc OnTriggerEnter2D)
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, 0.95f);
        foreach (var h in hits)
        {
            if (h == null) continue;
            GameObject root = h.attachedRigidbody != null ? h.attachedRigidbody.gameObject : h.gameObject;
            if (owner != null && root == owner.gameObject) continue;
            if (!hitTargets.Add(root)) continue;

            HitTarget(root);
        }

        if (elapsed >= lifetime) Destroy(gameObject);
    }

    private void HitTarget(GameObject root)
    {
        bool hitEnemy = false;

        var e1 = root.GetComponent<PatrolEnemy1>();
        if (e1 != null && !e1.IsDead)
        {
            hitEnemy = true;
            e1.takeDamageE(damage, false, transform.position, bypassShield: true);
        }
        else
        {
            var boss = root.GetComponent<PatrolBoss>();
            if (boss != null && boss.IsAlive)
            {
                hitEnemy = true;
                boss.takeDamageE(damage, false);
            }
            else
            {
                var d = root.GetComponent<IDamageable>();
                if (d != null)
                {
                    hitEnemy = true;
                    d.TakeDamage(damage, root.transform.position);
                    DamagePopup.Spawn(root.transform.position, damage, new Color(0.45f, 0.92f, 1f), false);
                }
            }
        }

        if (hitEnemy)
        {
            var status = StatusEffectController.GetOrAdd(root);
            if (status != null)
            {
                status.Apply(StatusType.Frost, 3.5f);
                status.Apply(StatusType.Bleed, 3.5f, 0.65f);
            }
            CombatVFX.SpawnBurst(root.transform.position, new Color(0.45f, 0.92f, 1f, 0.95f), 8, 2f, 5f, 0.18f, 0.3f, 3f);
            if (owner != null) owner.NotifyDamageDealt(damage);
        }
    }
}
