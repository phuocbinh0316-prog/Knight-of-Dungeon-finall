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

    private IEnumerator FrostNova()
    {
        const float radius = 5.4f;
        DamagePopup.SpawnText(transform.position + Vector3.up * 2f, "FROST NOVA", new Color(0.55f, 0.92f, 1f), 6f);
        CombatVFX.SpawnShockwave(transform.position, new Color(0.3f, 0.78f, 1f, 0.8f), 0.25f, radius * 2f, 0.48f);
        yield return new WaitForSeconds(0.45f);
        if (!CanContinue()) yield break;
        BossIceFxPlayer.Spawn("frost-nova", transform.position, bossRenderer);
        CameraShake.Shake(0.3f);
        if (Vector2.Distance(transform.position, player.position) <= radius)
            DamagePlayer(damage * 1.15f, transform.position);
        yield return new WaitForSeconds(1.05f);
    }

    private IEnumerator IceSpikes()
    {
        bool left = player.position.x < transform.position.x;
        float direction = left ? -1f : 1f;
        Vector3 origin = transform.position + Vector3.right * direction * 0.9f;
        DamagePopup.SpawnText(transform.position + Vector3.up * 2f, "ICE SPIKES", new Color(0.45f, 0.82f, 1f), 6f);
        CombatVFX.SpawnShockwave(origin, new Color(0.45f, 0.9f, 1f, 0.75f), 0.2f, 3.2f, 0.4f);
        yield return new WaitForSeconds(0.38f);
        if (!CanContinue()) yield break;
        BossIceFxPlayer.Spawn("ice-spikes", origin, bossRenderer, left);
        Vector2 delta = player.position - origin;
        bool insideLane = Mathf.Sign(delta.x) == direction && Mathf.Abs(delta.x) <= 8.4f && Mathf.Abs(delta.y) <= 2.2f;
        if (insideLane) DamagePlayer(damage * 1.25f, origin);
        yield return new WaitForSeconds(1.05f);
    }

    private IEnumerator IcicleFall()
    {
        Vector3 target = new Vector3(player.position.x, player.position.y, 0f);
        DamagePopup.SpawnText(target + Vector3.up * 2.2f, "ICICLE!", new Color(0.72f, 0.96f, 1f), 5.8f);
        CombatVFX.SpawnShockwave(target, new Color(0.55f, 0.92f, 1f, 0.8f), 0.16f, 2.2f, 0.52f);
        BossIceFxPlayer.Spawn("icicle-fall", target, bossRenderer);
        yield return new WaitForSeconds(1.2f);
        if (!CanContinue()) yield break;
        if (Mathf.Abs(player.position.x - target.x) <= 1.25f && Mathf.Abs(player.position.y - target.y) <= 3.8f)
            DamagePlayer(damage * 1.35f, target);
        CameraShake.Shake(0.28f);
        yield return new WaitForSeconds(0.55f);
    }

    private IEnumerator BlizzardVortex()
    {
        Vector3 target = new Vector3(player.position.x, player.position.y, 0f);
        const float duration = 4f;
        DamagePopup.SpawnText(target + Vector3.up * 2.2f, "BLIZZARD", new Color(0.62f, 0.88f, 1f), 6f);
        CombatVFX.SpawnShockwave(target, new Color(0.3f, 0.72f, 1f, 0.75f), 0.2f, 4.4f, 0.62f);
        yield return new WaitForSeconds(0.55f);
        if (!CanContinue()) yield break;
        BossIceFxPlayer.Spawn("blizzard-vortex", target, bossRenderer, false, duration);

        float timer = duration;
        float tick = 0f;
        while (timer > 0f && CanContinue())
        {
            timer -= Time.deltaTime;
            tick -= Time.deltaTime;
            if (tick <= 0f)
            {
                tick = 0.72f;
                if (Vector2.Distance(player.position, target) <= 2.35f)
                    DamagePlayer(damage * 0.42f, target);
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
