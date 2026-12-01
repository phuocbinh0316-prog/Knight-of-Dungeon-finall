using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Quản lý điểm hồi sinh Checkpoint theo từng màn chơi (không lưu đè scene .unity).
/// Khi người chơi chết và bấm Replay trong cùng màn, sẽ hồi sinh ngay tại tượng Checkpoint!
/// </summary>
public static class CheckpointManager
{
    private static bool hasCheckpoint;
    private static string savedSceneName;
    private static Vector3 savedRespawnPos;

    public static bool HasCheckpointFor(string sceneName)
    {
        return hasCheckpoint && !string.IsNullOrEmpty(savedSceneName) &&
               savedSceneName.Equals(sceneName, System.StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryGetCheckpoint(string sceneName, out Vector3 respawnPos)
    {
        if (HasCheckpointFor(sceneName))
        {
            respawnPos = savedRespawnPos;
            return true;
        }
        respawnPos = Vector3.zero;
        return false;
    }

    public static void SetCheckpoint(string sceneName, Vector3 respawnPos)
    {
        hasCheckpoint = true;
        savedSceneName = sceneName;
        savedRespawnPos = respawnPos;
    }

    public static bool IsNearSavedCheckpoint(string sceneName, Vector3 statuePos, float maxDist = 2.5f)
    {
        if (!HasCheckpointFor(sceneName)) return false;
        return Vector2.Distance(savedRespawnPos, statuePos) <= maxDist;
    }

    public static void Clear()
    {
        hasCheckpoint = false;
        savedSceneName = null;
        savedRespawnPos = Vector3.zero;
    }
}

/// <summary>
/// Tượng Thiên Thần Đá Checkpoint (từ bộ Angel Stone Statue Pixel Art):
/// - Chưa kích hoạt: Tượng đá tối áo choàng đen, nhãn "CHECKPOINT".
/// - Khi nhân vật đi ngang qua hoặc bấm [F]: Bật mắt đỏ phát sáng, lưu điểm hồi sinh giữa map,
///   hồi đầy HP + nạp đầy bình máu Flask, tạo sóng hào quang đỏ-vàng và chữ nổi "CHECKPOINT SAVED!".
/// - Đặt trên Layer 2 (Ignore Raycast) để quái vật đi xuyên qua không bị kẹt.
/// </summary>
public class CheckpointStatue : MonoBehaviour
{
    [SerializeField] private float autoActivateRange = 1.65f;
    [SerializeField] private float interactRange = 2.6f;

    private SpriteRenderer statueSr;
    private SpriteRenderer auraSr;
    private Sprite idleSprite;
    private Sprite activeSprite;
    private TextMeshPro labelTxt;
    private Player player;

    private bool activated;
    private float emberTimer;
    private float pulseTimer;

    private void Awake()
    {
        // Đảm bảo quái vật đi xuyên qua tượng Checkpoint không bị chặn
        gameObject.layer = 2;

        idleSprite = Resources.Load<Sprite>("Checkpoint/checkpoint_angel_idle");
        activeSprite = Resources.Load<Sprite>("Checkpoint/checkpoint_angel_active");

        statueSr = GetComponent<SpriteRenderer>();
        if (statueSr == null) statueSr = gameObject.AddComponent<SpriteRenderer>();
        statueSr.sprite = idleSprite != null ? idleSprite : activeSprite;
        statueSr.color = Color.white;
        statueSr.sortingOrder = 4;

        // Hào quang phía sau tượng (mờ nhẹ khi chưa kích hoạt, sáng đỏ-vàng khi đã kích hoạt)
        var auraGo = new GameObject("CheckpointAura");
        auraGo.layer = 2;
        auraGo.transform.SetParent(transform, false);
        auraGo.transform.localPosition = new Vector3(0f, 1.45f, 0f);
        auraGo.transform.localScale = new Vector3(2.4f, 2.8f, 1f);
        auraSr = auraGo.AddComponent<SpriteRenderer>();
        auraSr.sprite = CombatVFX.GetCircleSprite();
        auraSr.color = new Color(0.55f, 0.55f, 0.65f, 0.14f);
        auraSr.sortingOrder = 3;

        // Collider trigger nhẹ để phát hiện tương tác
        var col = GetComponent<BoxCollider2D>();
        if (col == null) col = gameObject.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(2.2f, 2.8f);
        col.offset = new Vector2(0f, 1.4f);

        BuildWorldLabel();
    }

    private void Start()
    {
        player = FindAnyObjectByType<Player>();
        string sceneName = SceneManager.GetActiveScene().name;

        // Nếu vừa hồi sinh lại từ Checkpoint này thì hiển thị sẵn trạng thái đã kích hoạt (mắt đỏ)
        if (CheckpointManager.IsNearSavedCheckpoint(sceneName, transform.position))
        {
            ApplyActivatedVisuals(playBurst: false);
        }
    }

    private void BuildWorldLabel()
    {
        var labelGo = new GameObject("CheckpointLabel");
        labelGo.layer = 2;
        labelGo.transform.SetParent(transform, false);
        labelGo.transform.localPosition = new Vector3(0f, 3.25f, 0f);

        labelTxt = labelGo.AddComponent<TextMeshPro>();
        labelTxt.text = "CHECKPOINT";
        labelTxt.fontSize = 3.2f;
        labelTxt.fontStyle = FontStyles.Bold;
        labelTxt.alignment = TextAlignmentOptions.Center;
        labelTxt.color = new Color(0.85f, 0.85f, 0.92f, 0.9f);
        labelTxt.sortingOrder = 25;
        var rt = labelTxt.rectTransform;
        rt.sizeDelta = new Vector2(6f, 1f);
    }

    private void Update()
    {
        pulseTimer += Time.deltaTime;

        if (player == null)
        {
            player = FindAnyObjectByType<Player>();
            if (player == null) return;
        }

        float dist = Vector2.Distance(player.transform.position, transform.position + Vector3.up * 1.1f);

        if (!activated)
        {
            // Nhấp nháy nhẹ hào quang chờ kích hoạt
            if (auraSr != null)
            {
                float p = 0.12f + 0.06f * Mathf.Sin(pulseTimer * 2.5f);
                auraSr.color = new Color(0.65f, 0.65f, 0.78f, p);
            }

            if (labelTxt != null)
            {
                labelTxt.text = dist <= interactRange ? "[F] CHECKPOINT" : "CHECKPOINT";
                labelTxt.color = dist <= interactRange
                    ? new Color(1f, 0.88f, 0.45f, 1f)
                    : new Color(0.82f, 0.82f, 0.90f, 0.85f);
            }

            // Tự động kích hoạt khi đi qua gần tượng hoặc nhấn phím F
            if (dist <= autoActivateRange || (dist <= interactRange && Input.GetKeyDown(KeyCode.F)))
            {
                ActivateCheckpoint();
            }
        }
        else
        {
            // Hào quang đỏ-vàng đập nhịp khi Checkpoint đang hoạt động
            if (auraSr != null)
            {
                float p = 0.28f + 0.12f * Mathf.Sin(pulseTimer * 3.4f);
                auraSr.color = new Color(0.95f, 0.16f, 0.18f, p);
            }

            emberTimer += Time.deltaTime;
            if (emberTimer >= 0.42f)
            {
                emberTimer = 0f;
                Vector3 sparkPos = transform.position + new Vector3(Random.Range(-0.75f, 0.75f), Random.Range(0.4f, 2.3f), 0f);
                CombatVFX.SpawnBurst(sparkPos, new Color(1f, 0.28f, 0.22f, 0.85f), 1, 0.3f, 1.2f, 0.35f, 0.55f, -1.8f);
            }
        }
    }

    private void ActivateCheckpoint()
    {
        if (activated) return;

        string sceneName = SceneManager.GetActiveScene().name;
        Vector3 respawnPos = transform.position + new Vector3(0f, 0.85f, 0f);
        CheckpointManager.SetCheckpoint(sceneName, respawnPos);

        if (player != null)
        {
            player.SetCheckpointPosition(respawnPos);
            player.Heal(player.MaxHealth);

            var flask = player.GetComponent<RallyAndFlask>();
            if (flask != null) flask.RefillAllFlasks();
        }

        ApplyActivatedVisuals(playBurst: true);
    }

    private void ApplyActivatedVisuals(bool playBurst)
    {
        activated = true;
        if (statueSr != null && activeSprite != null)
        {
            statueSr.sprite = activeSprite;
        }
        if (labelTxt != null)
        {
            labelTxt.text = "CHECKPOINT";
            labelTxt.color = new Color(1f, 0.38f, 0.34f, 1f);
        }

        if (playBurst)
        {
            Vector3 center = transform.position + Vector3.up * 1.4f;
            CombatVFX.SpawnShockwave(center, new Color(1f, 0.22f, 0.2f, 0.95f), 0.35f, 3.6f, 0.45f);
            CombatVFX.SpawnBurst(center, new Color(1f, 0.32f, 0.2f, 1f), 18, 2.2f, 6.8f, 0.32f, 0.55f, -2.5f);
            CombatVFX.SpawnBurst(center, new Color(1f, 0.85f, 0.35f, 0.95f), 10, 1.5f, 5.0f, 0.28f, 0.45f, -2.0f);
            CameraShake.Shake(0.22f);
            DamagePopup.SpawnText(transform.position + Vector3.up * 3.6f, "CHECKPOINT SAVED!", new Color(1f, 0.38f, 0.32f), 7.5f);
            if (AudioManager.Instance != null) AudioManager.Instance.SFX_Win();
        }
    }
}
