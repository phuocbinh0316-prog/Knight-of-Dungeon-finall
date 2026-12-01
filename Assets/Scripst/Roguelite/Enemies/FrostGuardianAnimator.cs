using System;
using System.Collections;
using System.Linq;
using UnityEngine;

/// <summary>
/// Lightweight frame animator for the Frost Guardian art pack. Using the
/// individual source frames keeps the imported asset intact and lets the
/// awakening play the death sequence backwards exactly.
/// </summary>
[DisallowMultipleComponent]
public sealed class FrostGuardianAnimator : MonoBehaviour
{
    [SerializeField, Min(1f)] private float frameRate = 12f;

    private SpriteRenderer spriteRenderer;
    private Sprite[] idleFrames;
    private Sprite[] walkFrames;
    private Sprite[] attackFrames;
    private Sprite[] hurtFrames;
    private Sprite[] deathFrames;
    private Coroutine actionRoutine;
    private float loopTimer;
    private int loopIndex;
    private bool moving;
    private bool dormant = true;

    public float SpawnDuration => deathFrames == null ? 0f : deathFrames.Length / frameRate;
    public float AttackDuration => attackFrames == null ? 0f : attackFrames.Length / frameRate;
    public bool IsPlayingAction => actionRoutine != null;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        idleFrames = LoadFrames("Boss/FrostGuardian/idle");
        walkFrames = LoadFrames("Boss/FrostGuardian/walk");
        attackFrames = LoadFrames("Boss/FrostGuardian/1_atk");
        hurtFrames = LoadFrames("Boss/FrostGuardian/take_hit");
        deathFrames = LoadFrames("Boss/FrostGuardian/death");

        var legacyAnimator = GetComponent<Animator>();
        if (legacyAnimator != null) legacyAnimator.enabled = false;
    }

    private void Update()
    {
        if (dormant || actionRoutine != null || spriteRenderer == null) return;
        var frames = moving && walkFrames.Length > 0 ? walkFrames : idleFrames;
        if (frames.Length == 0) return;

        loopTimer += Time.deltaTime;
        if (loopTimer < 1f / frameRate) return;
        loopTimer -= 1f / frameRate;
        loopIndex = (loopIndex + 1) % frames.Length;
        spriteRenderer.sprite = frames[loopIndex];
    }

    public void SetDormantPose()
    {
        dormant = true;
        StopCurrentAction();
        if (deathFrames.Length > 0) spriteRenderer.sprite = deathFrames[^1];
    }

    public void SetMoving(bool value) => moving = value;

    public void PlaySpawn(Action completed)
    {
        dormant = false;
        PlayOneShot(deathFrames, true, -1f, null, completed);
    }

    public void PlayAttack(Action hit, Action completed) => PlayOneShot(attackFrames, false, 0.58f, hit, completed);

    public void PlayHurt(bool interruptCurrentAction = false)
    {
        // Ordinary hit reactions must not strand the boss's melee coroutine.
        // A real stun may interrupt safely because PatrolBoss observes IsStunned.
        if (actionRoutine != null && !interruptCurrentAction) return;
        PlayOneShot(hurtFrames, false, -1f, null, null);
    }

    public void PlayDeath(Action completed)
    {
        dormant = false;
        PlayOneShot(deathFrames, false, -1f, null, completed);
    }

    private void PlayOneShot(Sprite[] frames, bool reverse, float eventRatio, Action frameEvent, Action completed)
    {
        StopCurrentAction();
        if (frames == null || frames.Length == 0)
        {
            frameEvent?.Invoke();
            completed?.Invoke();
            return;
        }
        actionRoutine = StartCoroutine(OneShotRoutine(frames, reverse, eventRatio, frameEvent, completed));
    }

    private IEnumerator OneShotRoutine(Sprite[] frames, bool reverse, float eventRatio, Action frameEvent, Action completed)
    {
        bool eventSent = false;
        int eventFrame = eventRatio < 0f ? -1 : Mathf.Clamp(Mathf.RoundToInt((frames.Length - 1) * eventRatio), 0, frames.Length - 1);
        for (int i = 0; i < frames.Length; i++)
        {
            int frameIndex = reverse ? frames.Length - 1 - i : i;
            spriteRenderer.sprite = frames[frameIndex];
            if (!eventSent && i >= eventFrame && eventFrame >= 0)
            {
                eventSent = true;
                frameEvent?.Invoke();
            }
            yield return new WaitForSeconds(1f / frameRate);
        }

        if (!eventSent) frameEvent?.Invoke();
        actionRoutine = null;
        loopIndex = 0;
        loopTimer = 0f;
        if (!dormant && idleFrames.Length > 0) spriteRenderer.sprite = idleFrames[0];
        completed?.Invoke();
    }

    private void StopCurrentAction()
    {
        if (actionRoutine == null) return;
        StopCoroutine(actionRoutine);
        actionRoutine = null;
    }

    private static Sprite[] LoadFrames(string resourcesPath)
    {
        return Resources.LoadAll<Sprite>(resourcesPath)
            .OrderBy(sprite => TrailingNumber(sprite.name))
            .ThenBy(sprite => sprite.name, StringComparer.Ordinal)
            .ToArray();
    }

    private static int TrailingNumber(string value)
    {
        int end = value.Length - 1;
        while (end >= 0 && !char.IsDigit(value[end])) end--;
        if (end < 0) return int.MaxValue;
        int start = end;
        while (start > 0 && char.IsDigit(value[start - 1])) start--;
        return int.TryParse(value.Substring(start, end - start + 1), out int result) ? result : int.MaxValue;
    }
}
