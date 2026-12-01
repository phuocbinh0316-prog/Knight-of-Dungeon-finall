using System.Collections;
using UnityEngine;

/// <summary>
/// Four readable ice attacks adapted from the PixelFX effect timings:
/// Frost Nova, Ice Spikes, Icicle Fall and Blizzard Vortex.
/// </summary>
[DisallowMultipleComponent]
public sealed class FrostGuardianIceSkills : MonoBehaviour
{
    private PatrolBoss owner;
    private Transform player;
    private SpriteRenderer bossRenderer;
    private float damage;
    private int previousSkill = -1;

    public void Configure(PatrolBoss boss, Transform target, float baseDamage)
    {
        owner = boss;
        player = target;
        damage = baseDamage;
        bossRenderer = GetComponent<SpriteRenderer>();
    }

    public IEnumerator CastRandomSkill()
    {
        if (player == null) yield break;
        int skill = Random.Range(0, 4);
        if (skill == previousSkill) skill = (skill + 1) % 4;
        previousSkill = skill;

        switch (skill)
        {
            case 0: yield return FrostNova(); break;
            case 1: yield return IceSpikes(); break;
            case 2: yield return IcicleFall(); break;
            default: yield return BlizzardVortex(); break;
        }
    }

    private Vector3 SnapToGround(Vector3 pos)
    {
        Vector2 rayStart = new Vector2(pos.x, pos.y + 1.8f);
        RaycastHit2D[] hits = Physics2D.RaycastAll(rayStart, Vector2.down, 14f);
        foreach (var h in hits)
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.collider.GetComponentInParent<Player>() != null) continue;
            if (h.collider.GetComponentInParent<PatrolBoss>() != null) continue;
            if (h.collider.GetComponentInParent<PatrolEnemy1>() != null) continue;
            if (h.normal.y < 0.7f) continue;
            return new Vector3(pos.x, h.point.y, 0f);
        }
        // Fallback nếu không bắt được collider bên dưới: hạ xuống tầm chân Boss
        return new Vector3(pos.x, pos.y - 2.0f, 0f);
    }

    private bool HasGroundAhead(Vector3 groundPos, float dir)
    {
        Vector2 check = new Vector2(groundPos.x + dir * 1.0f, groundPos.y + 0.6f);
        bool hasFloor = false;
        foreach (var h in Physics2D.RaycastAll(check, Vector2.down, 1.6f))
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.collider.GetComponentInParent<Player>() != null || h.collider.GetComponentInParent<PatrolBoss>() != null) continue;
            hasFloor = true;
            break;
        }
        bool hitWall = false;
        foreach (var h in Physics2D.RaycastAll(new Vector2(groundPos.x, groundPos.y + 1.0f), new Vector2(dir, 0f), 1.1f))
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.collider.GetComponentInParent<Player>() != null || h.collider.GetComponentInParent<PatrolBoss>() != null) continue;
            hitWall = true;
            break;
        }
        return hasFloor && !hitWall;
    }

    private IEnumerator FrostNova()
    {
        // Ảnh 2: Cọc băng trồi từ dưới đất lên quanh Boss, phóng to (scale 1.55) — không hiện tên skill
        const float radius = 6.2f;
        const float scale = 1.55f;
        Vector3 groundOrigin = SnapToGround(transform.position);

        CombatVFX.SpawnShockwave(groundOrigin + Vector3.up * 0.2f, new Color(0.3f, 0.78f, 1f, 0.8f), 0.25f, radius * 2f, 0.45f);
        yield return new WaitForSeconds(0.45f);
        if (!CanContinue()) yield break;

        BossIceFxPlayer.Spawn("frost-nova", groundOrigin, bossRenderer, false, -1f, scale);
        CameraShake.Shake(0.32f);
        if (Mathf.Abs(player.position.x - groundOrigin.x) <= radius && Mathf.Abs(player.position.y - groundOrigin.y) <= 3.2f)
            DamagePlayer(damage * 1.15f, groundOrigin);
        yield return new WaitForSeconds(1.0f);
    }

    private IEnumerator IceSpikes()
    {
        // Ảnh 4: Hàng cọc băng trồi từ dưới đất lên, cao cỡ bằng nhân vật (scale 1.35) — không hiện tên skill
        bool left = player.position.x < transform.position.x;
        float direction = left ? -1f : 1f;
        const float scale = 1.35f;
        Vector3 origin = SnapToGround(transform.position + Vector3.right * direction * 0.85f);

        CombatVFX.SpawnShockwave(origin + Vector3.up * 0.2f, new Color(0.45f, 0.9f, 1f, 0.75f), 0.2f, 3.6f, 0.38f);
        yield return new WaitForSeconds(0.38f);
        if (!CanContinue()) yield break;

        BossIceFxPlayer.Spawn("ice-spikes", origin, bossRenderer, left, -1f, scale);
        Vector2 delta = player.position - origin;
        bool insideLane = Mathf.Sign(delta.x) == direction && Mathf.Abs(delta.x) <= 9.6f && Mathf.Abs(delta.y) <= 3.2f;
        if (insideLane) DamagePlayer(damage * 1.25f, origin);
        yield return new WaitForSeconds(1.0f);
    }

    private IEnumerator IcicleFall()
    {
        // Thả 1 lần 3 cột băng từ trên cao (qua đầu Boss), rơi TUẦN TỰ từng cái một (cách nhau 0.38s) — không hiện tên skill
        const float icicleScale = 1.35f;
        for (int i = 0; i < 3; i++)
        {
            if (!CanContinue()) yield break;
            float spread = (i - 1) * 1.6f; // hơi giãn nhẹ hoặc bám theo vị trí người chơi từng nhịp
            Vector3 groundTarget = SnapToGround(new Vector3(player.position.x + spread * 0.45f, player.position.y, 0f));
            StartCoroutine(DropSingleIcicle(groundTarget, icicleScale));
            yield return new WaitForSeconds(0.38f);
        }
        yield return new WaitForSeconds(1.15f);
    }

    private IEnumerator DropSingleIcicle(Vector3 groundTarget, float scale)
    {
        // Vòng cảnh báo nhỏ trên mặt sàn + sinh hiệu ứng băng trên cao (GetOriginOffset đẩy lên cao qua đầu Boss)
        CombatVFX.SpawnShockwave(groundTarget + Vector3.up * 0.15f, new Color(0.55f, 0.92f, 1f, 0.8f), 0.16f, 2.4f, 0.52f);
        BossIceFxPlayer.Spawn("icicle-fall", groundTarget, bossRenderer, false, -1f, scale);

        yield return new WaitForSeconds(0.95f);
        if (!CanContinue()) yield break;
        if (Mathf.Abs(player.position.x - groundTarget.x) <= 1.45f && Mathf.Abs(player.position.y - groundTarget.y) <= 4.2f)
        {
            DamagePlayer(damage * 1.1f, groundTarget);
        }
        CameraShake.Shake(0.22f);
    }

    private IEnumerator BlizzardVortex()
    {
        // Ảnh 3: Lốc xoáy tuyết to (scale 1.65), chân chạm SÁT mặt sàn băng, di chuyển qua lại tốc độ vừa phải — không hiện tên skill
        Vector3 startGround = SnapToGround(new Vector3(player.position.x, player.position.y, 0f));
        const float duration = 5.0f;
        const float scale = 1.65f;
        const float moveSpeed = 4.2f;
        const float patrolHalfSpan = 6.5f;

        CombatVFX.SpawnShockwave(startGround + Vector3.up * 0.15f, new Color(0.3f, 0.72f, 1f, 0.75f), 0.2f, 4.8f, 0.55f);
        yield return new WaitForSeconds(0.50f);
        if (!CanContinue()) yield break;

        BossIceFxPlayer vortexFx = BossIceFxPlayer.Spawn("blizzard-vortex", startGround, bossRenderer, false, duration, scale);
        Vector3 fxOffset = BossIceFxPlayer.GetOriginOffset("blizzard-vortex", false, scale);

        Vector3 curGround = startGround;
        float moveDir = (player != null && player.position.x < startGround.x) ? -1f : 1f;
        float timer = duration;
        float tick = 0f;

        while (timer > 0f && CanContinue())
        {
            float dt = Time.deltaTime;
            timer -= dt;
            tick -= dt;

            // Di chuyển lốc xoáy qua lại tốc độ vừa phải, tự đảo chiều khi tới biên hoặc gặp tường/mép sàn
            float nextX = curGround.x + moveDir * moveSpeed * dt;
            bool outOfSpan = Mathf.Abs(nextX - startGround.x) >= patrolHalfSpan;
            if (outOfSpan || !HasGroundAhead(curGround, moveDir))
            {
                moveDir = -moveDir;
            }
            else
            {
                curGround.x = nextX;
            }

            if (vortexFx != null)
            {
                vortexFx.transform.position = curGround + fxOffset;
            }

            if (tick <= 0f)
            {
                tick = 0.68f;
                if (Mathf.Abs(player.position.x - curGround.x) <= 2.4f && Mathf.Abs(player.position.y - curGround.y) <= 4.2f)
                    DamagePlayer(damage * 0.45f, curGround);
            }
            yield return null;
        }
    }

    private bool CanContinue() => owner != null && owner.IsAlive && player != null;

    private void DamagePlayer(float amount, Vector3 source)
    {
        var playerComponent = player != null ? player.GetComponent<Player>() : null;
        if (playerComponent != null) playerComponent.TakeDamageP(amount, source, gameObject);
    }
}
