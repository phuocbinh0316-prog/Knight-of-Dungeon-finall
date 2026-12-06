using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fire Knight Controller (13 animations from Elementals_fire_knight_FREE_v1.1):
/// - Idle (8f), Run (8f), JumpUp (3f), JumpDown (3f), Roll/Dash (8f - LeftShift)
/// - [J]: Combo Attack — 1 press = 05_1_atk (11f); press again = seamless chain into 06_2_atk (frames 7..18)
/// - [K]: Heavy Attack — 07_3_atk (28f)
/// - [L]: Special Attack — 08_sp_atk (18f, slow 6.5 FPS, inflicts 5s Burn)
/// - [U]: Defend — 09_defend (10f, blocks 100% on frames 5..9)
/// - Mid-air + [J/K]: Air Attack (8f)
/// - Hit: Take Hit (6f) | Death: Death (13f)
/// </summary>
[DisallowMultipleComponent]
public class FireKnightController : MonoBehaviour
{
    public enum AnimState
    {
        Idle,
        Run,
        JumpUp,
        JumpDown,
        Roll,
        Atk1,
        Atk2,
        Atk3,
        AirAtk,
        SpAtk,
        Defend,
        TakeHit,
        Death
    }

    private static bool loaded;
    private static Sprite[] sIdle, sRun, sJumpUp, sJumpDown, sRoll;
    private static Sprite[] sAtk1, sAtk2, sAtk3, sAirAtk, sSpAtk;
    private static Sprite[] sDefend, sTakeHit, sDeath;

    private Player player;
    private Rigidbody2D rb;
    private DashRoll dash;
    private SpriteRenderer sr;
    private Animator legacyAnimator;

    private AnimState state = AnimState.Idle;
    private int frameIndex;
    private float frameTimer;
    private bool actionLocked;
    private bool isDead;

    private float defendMinUntil;
    private bool defendHeld;
    private float nextAtkTime;
    private float nextSpAtkTime;

    // Combo buffer for [J] (05_1_atk -> 06_2_atk frames 7..18)
    private bool jComboQueued;
    private bool jLoopToAtk1;
    private float jComboWindowUntil;

    private readonly HashSet<int> firedHitFrames = new HashSet<int>();

    // Đỡ đòn kích hoạt ngay lập tức khi bấm/giữ phím U (không còn độ trễ 0.5s chờ frame 5)
    public bool IsDefending => !isDead && (state == AnimState.Defend || defendHeld);
    public bool IsActionLocked => actionLocked;
    public bool IsAttacking => state == AnimState.Atk1 || state == AnimState.Atk2 || state == AnimState.Atk3 || state == AnimState.AirAtk || state == AnimState.SpAtk;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        loaded = false;
        sIdle = sRun = sJumpUp = sJumpDown = sRoll = null;
        sAtk1 = sAtk2 = sAtk3 = sAirAtk = sSpAtk = null;
        sDefend = sTakeHit = sDeath = null;
    }

    private static Sprite[] LoadSeq(string prefix, int count)
    {
        var list = new List<Sprite>(count);
        for (int i = 0; i < count; i++)
        {
            var s = Resources.Load<Sprite>("FireKnight/" + prefix + "_" + i);
            if (s != null) list.Add(s);
        }
        return list.ToArray();
    }

    private static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        sIdle     = LoadSeq("idle", 8);
        sRun      = LoadSeq("run", 8);
        sJumpUp   = LoadSeq("jump_up", 3);
        sJumpDown = LoadSeq("jump_down", 3);
        sRoll     = LoadSeq("roll", 8);
        sAtk1     = LoadSeq("atk1", 11);
        sAtk2     = LoadSeq("atk2", 19);
        sAtk3     = LoadSeq("atk3", 28);
        sAirAtk   = LoadSeq("air_atk", 8);
        sSpAtk    = LoadSeq("sp_atk", 18);
        sDefend   = LoadSeq("defend", 10);
        sTakeHit  = LoadSeq("take_hit", 6);
        sDeath    = LoadSeq("death", 13);
    }

    private void Awake()
    {
        EnsureLoaded();
        player = GetComponent<Player>();
        rb = GetComponent<Rigidbody2D>();
        dash = GetComponent<DashRoll>();
        sr = GetComponent<SpriteRenderer>();
        legacyAnimator = GetComponent<Animator>();

        // Tắt Animator cũ của Knight để tránh ghi đè sprite Fire Knight
        if (legacyAnimator != null) legacyAnimator.enabled = false;

        if (sr != null && sIdle != null && sIdle.Length > 0)
        {
            sr.sprite = sIdle[0];
        }
    }

    private void Start()
    {
        if (dash == null) dash = GetComponent<DashRoll>();
        if (legacyAnimator != null) legacyAnimator.enabled = false;
    }

    private void Update()
    {
        if (isDead)
        {
            StepAnimation(unscaled: true);
            return;
        }

        if (Time.timeScale <= 0f) return;

        if (legacyAnimator != null && legacyAnimator.enabled)
        {
            legacyAnimator.enabled = false;
        }

        HandleCombatInput();
        UpdateLocomotionState();
        StepAnimation(unscaled: false);
    }

    private void HandleCombatInput()
    {
        if (player == null) return;
        if (ScrollUpgradeUI.IsOpen || MutationSystem.IsPickerOpen || CursedSkillUI.IsOpen) return;

        // [U] — DEFEND (bấm hoặc giữ phím U để đỡ trọn đòn đánh của quái & boss ngay lập tức)
        defendHeld = Input.GetKey(KeyCode.U);
        if (Input.GetKeyDown(KeyCode.U) || (defendHeld && state != AnimState.Defend && (dash == null || !dash.IsDashing)))
        {
            jComboQueued = false;
            jLoopToAtk1 = false;
            defendMinUntil = Time.time + 0.35f;
            EnterState(AnimState.Defend, lockAction: true);
            return;
        }

        if (state == AnimState.Defend && !defendHeld && Time.time >= defendMinUntil)
        {
            actionLocked = false;
        }

        // Đang lăn/dash thì không cắt ngang
        if (dash != null && dash.IsDashing) return;

        bool hitJ = Input.GetKeyDown(KeyCode.J);
        bool hitK = Input.GetKeyDown(KeyCode.K);
        bool hitL = Input.GetKeyDown(KeyCode.L);

        // Buffer đòn liên hoàn [J]: bấm J lần 2 trong lúc đang chém Atk1 sẽ nối mượt sang 06_2_atk (frame 7..18)
        if (hitJ && actionLocked)
        {
            if (state == AnimState.Atk1 && frameIndex >= 2)
            {
                jComboQueued = true;
            }
            else if (state == AnimState.Atk2 && frameIndex >= 12)
            {
                jLoopToAtk1 = true;
            }
            return;
        }

        if (actionLocked && state != AnimState.Defend) return;
        if (!hitJ && !hitK && !hitL) return;

        // [L] — SPECIAL ATTACK (08_sp_atk, animation chậm & gây Burn 5 giây)
        if (hitL)
        {
            if (Time.time < nextSpAtkTime) return;
            jComboQueued = false;
            jLoopToAtk1 = false;
            jComboWindowUntil = 0f;
            nextSpAtkTime = Time.time + 3.4f * MutationSystem.GetAttackCooldownMultiplier();
            nextAtkTime = Time.time + 0.4f;
            EnterState(AnimState.SpAtk, lockAction: true);
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
            return;
        }

        if (Time.time < nextAtkTime) return;

        // Nếu đang ở trên không -> dùng Air Attack (8 frames)
        if (!player.IsGround)
        {
            nextAtkTime = Time.time + 0.36f * MutationSystem.GetAttackCooldownMultiplier();
            EnterState(AnimState.AirAtk, lockAction: true);
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
            return;
        }

        // [J] — Đánh thường + Liên hoàn (bấm 1 lần = 05_1_atk; bấm liên tiếp = nối tiếp 06_2_atk)
        if (hitJ)
        {
            if (Time.time <= jComboWindowUntil)
            {
                jComboWindowUntil = 0f;
                nextAtkTime = Time.time + 0.35f * MutationSystem.GetAttackCooldownMultiplier();
                EnterState(AnimState.Atk2, lockAction: true, startFrame: 7);
                if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
            }
            else
            {
                nextAtkTime = Time.time + 0.30f * MutationSystem.GetAttackCooldownMultiplier();
                EnterState(AnimState.Atk1, lockAction: true, startFrame: 0);
                if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
            }
        }
        // [K] — Đòn tấn công nặng (07_3_atk)
        else if (hitK)
        {
            jComboQueued = false;
            jLoopToAtk1 = false;
            jComboWindowUntil = 0f;
            nextAtkTime = Time.time + 0.85f * MutationSystem.GetAttackCooldownMultiplier();
            EnterState(AnimState.Atk3, lockAction: true);
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
        }
    }

    private void UpdateLocomotionState()
    {
        if (dash != null && dash.IsDashing)
        {
            if (state != AnimState.Roll)
            {
                actionLocked = false;
                EnterState(AnimState.Roll, lockAction: false);
            }
            return;
        }

        if (state == AnimState.Roll)
        {
            actionLocked = false;
        }

        if (actionLocked) return;

        if (player != null && !player.IsGround)
        {
            float vy = rb != null ? rb.linearVelocity.y : 0f;
            AnimState airState = vy > 0.25f ? AnimState.JumpUp : AnimState.JumpDown;
            if (state != airState) EnterState(airState, lockAction: false);
            return;
        }

        float hInput = Mathf.Abs(Input.GetAxisRaw("Horizontal"));
        float vx = rb != null ? Mathf.Abs(rb.linearVelocity.x) : 0f;
        AnimState moveState = (hInput > 0.1f || vx > 0.35f) ? AnimState.Run : AnimState.Idle;
        if (state != moveState) EnterState(moveState, lockAction: false);
    }

    public void PlaySpecialAttack()
    {
        if (isDead) return;
        EnterState(AnimState.SpAtk, lockAction: true);
    }

    public void PlayTakeHit()
    {
        // Không bị ngắt đòn tấn công khi bị quái đánh trúng (và không ngắt khi đang Defend)
        if (isDead || IsDefending || IsAttacking) return;
        EnterState(AnimState.TakeHit, lockAction: true);
    }

    public void PlayDeath()
    {
        isDead = true;
        actionLocked = true;
        EnterState(AnimState.Death, lockAction: true);
    }

    private void EnterState(AnimState newState, bool lockAction, int startFrame = 0)
    {
        state = newState;
        var frames = GetFrames(state);
        frameIndex = (frames != null && frames.Length > 0) ? Mathf.Clamp(startFrame, 0, frames.Length - 1) : 0;
        frameTimer = 0f;
        actionLocked = lockAction;
        firedHitFrames.Clear();

        if (sr != null && frames != null && frames.Length > 0)
        {
            sr.sprite = frames[frameIndex];
        }
    }

    private Sprite[] GetFrames(AnimState st)
    {
        switch (st)
        {
            case AnimState.Run:      return sRun;
            case AnimState.JumpUp:   return sJumpUp;
            case AnimState.JumpDown: return sJumpDown;
            case AnimState.Roll:     return sRoll;
            case AnimState.Atk1:     return sAtk1;
            case AnimState.Atk2:     return sAtk2;
            case AnimState.Atk3:     return sAtk3;
            case AnimState.AirAtk:   return sAirAtk;
            case AnimState.SpAtk:    return sSpAtk;
            case AnimState.Defend:   return sDefend;
            case AnimState.TakeHit:  return sTakeHit;
            case AnimState.Death:    return sDeath;
            default:                 return sIdle;
        }
    }

    private float GetFps(AnimState st)
    {
        // Tốc độ chuẩn tác giả Elementals Fire Knight (100ms/frame = 10 FPS theo GIF gốc trên itch.io)
        switch (st)
        {
            case AnimState.Idle:     return 10f;
            case AnimState.Run:      return 11f;
            case AnimState.JumpUp:   return 10f;
            case AnimState.JumpDown: return 10f;
            case AnimState.Roll:     return 12f;
            case AnimState.Atk1:     return 10f;
            case AnimState.Atk2:     return 10f;
            case AnimState.Atk3:     return 10f;
            case AnimState.AirAtk:   return 10f;
            case AnimState.SpAtk:    return 6.5f; // Animation chiêu đặc biệt [L] chậm, uy lực (~2.77s)
            case AnimState.Defend:   return 18f;
            case AnimState.TakeHit:  return 10f;
            case AnimState.Death:    return 10f;
            default:                 return 10f;
        }
    }

    private void StepAnimation(bool unscaled)
    {
        var frames = GetFrames(state);
        if (frames == null || frames.Length == 0 || sr == null) return;

        float dt = unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
        frameTimer += dt;
        float frameDur = 1f / GetFps(state);

        while (frameTimer >= frameDur)
        {
            frameTimer -= frameDur;
            frameIndex++;

            // Nếu đã bấm J liên hoàn trong lúc chém Atk1 -> nối mượt ngay tại frame 7 sang 06_2_atk (frames 7..18)
            if (state == AnimState.Atk1 && jComboQueued && frameIndex >= 7)
            {
                jComboQueued = false;
                jComboWindowUntil = 0f;
                EnterState(AnimState.Atk2, lockAction: true, startFrame: 7);
                if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
                break;
            }

            // Nếu bấm J tiếp ở cuối Atk2 -> nối lại về Atk1 để combo liên tục
            if (state == AnimState.Atk2 && jLoopToAtk1 && frameIndex >= 16)
            {
                jLoopToAtk1 = false;
                EnterState(AnimState.Atk1, lockAction: true, startFrame: 0);
                if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
                break;
            }

            if (frameIndex >= frames.Length)
            {
                if (state == AnimState.Death)
                {
                    frameIndex = frames.Length - 1;
                    break;
                }
                else if (state == AnimState.Defend && (defendHeld || Time.time < defendMinUntil))
                {
                    // Giữ tư thế giơ kiếm phòng thủ ở khung cuối của defend khi người chơi đang giữ phím U
                    frameIndex = Mathf.Max(0, frames.Length - 3);
                }
                else if (actionLocked)
                {
                    if (state == AnimState.Atk1)
                    {
                        // Mở cửa sổ 0.40s sau khi Atk1 kết thúc để bấm J lần 2 vẫn nối sang 06_2_atk
                        jComboWindowUntil = Time.time + 0.40f;
                    }
                    actionLocked = false;
                    frameIndex = frames.Length - 1;
                    break;
                }
                else
                {
                    frameIndex = 0;
                }
            }

            sr.sprite = frames[frameIndex];
            CheckAttackHitFrame(state, frameIndex);
        }
    }

    private void CheckAttackHitFrame(AnimState st, int frame)
    {
        if (player == null) return;
        if (!firedHitFrames.Add(frame)) return;

        float dir = player.IsFacingRight ? 1f : -1f;

        if (st == AnimState.Atk1 && frame == 4)
        {
            // J (Nhấn 1) — 05_1_atk: Chém thường nhanh (không gây thiêu đốt)
            player.transform.position += Vector3.right * dir * 0.22f;
            player.DealFireKnightHit(comboTier: 1, damageMult: 1.0f, extraRange: 0.45f, applyBurn: false);
        }
        else if (st == AnimState.Atk2 && (frame == 11 || frame == 14))
        {
            // J (Liên hoàn) — 06_2_atk (frames 7..18): Xoay người chém liên hoàn 2 nhát (không gây thiêu đốt)
            player.transform.position += Vector3.right * dir * 0.24f;
            bool secondHit = frame == 14;
            player.DealFireKnightHit(comboTier: 2, damageMult: secondHit ? 1.05f : 0.85f, extraRange: 0.70f, applyBurn: false);
            if (secondHit && AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();
        }
        else if (st == AnimState.Atk3 && (frame == 4 || frame == 11 || frame == 21))
        {
            // K — 07_3_atk: Đại chiêu 3 nhát (chỉ gây sát thương, không gây thiêu đốt)
            player.transform.position += Vector3.right * dir * (frame == 21 ? 0.35f : 0.22f);
            bool finisher = frame == 21;
            player.DealFireKnightHit(comboTier: 3, damageMult: finisher ? 1.55f : 0.75f, extraRange: finisher ? 1.15f : 0.65f, applyBurn: false);
            if (finisher)
            {
                CameraShake.Shake(0.24f);
                if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();
            }
            else if (frame == 11 && AudioManager.Instance != null)
            {
                AudioManager.Instance.SFX_Attack();
            }
        }
        else if (st == AnimState.SpAtk && frame == 12)
        {
            // L — 08_sp_atk: Tấn công đặc biệt lửa bùng nổ, gây thiêu đốt (Burn) trong 5 giây!
            player.transform.position += Vector3.right * dir * 0.42f;
            player.DealFireKnightHit(comboTier: 3, damageMult: 2.0f, extraRange: 1.45f, applyBurn: true, burnDuration: 5.0f);
            CameraShake.Shake(0.32f);
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_Hit();
        }
        else if (st == AnimState.AirAtk && frame == 3)
        {
            // Air Attack trên không (không gây thiêu đốt)
            player.DealFireKnightHit(comboTier: 2, damageMult: 1.15f, extraRange: 0.55f, applyBurn: false);
        }
    }
}
