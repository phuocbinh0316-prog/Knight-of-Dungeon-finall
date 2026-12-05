using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Rương Nguyền Rủa Mimic (Cursed Chest) đặt trong màn chơi:
/// - Trước khi mở: Rương Mimic thở/nhấp nháy hàm răng (mimic_idle_0..1).
/// - Đứng gần nhấn [F]: Chạy animation Mimic há ngoạm (mimic_attack_0..3), sau đó tối màu lại,
///   nhận ngay Vàng + Cells + Kỹ Năng Bị Động Nguyền Rủa và dính Lời Nguyền!
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class CursedChest : MonoBehaviour
{
    private static Sprite[] cachedIdleFrames;
    private static Sprite[] cachedAttackFrames;

    [SerializeField] private int curseKills = 5;
    [SerializeField] private int bonusGold = 25;
    [SerializeField] private int bonusCells = 10;

    private bool opened;
    private bool playerNear;
    private GameObject promptObj;
    private SpriteRenderer chestSr;
    private Transform playerTransform;
    private float idleAnimTimer;
    private int idleFrameIndex;

    private void Start()
    {
        // Tự động tăng thưởng Vàng & Cells cho Rương Nguyền Rủa ở Map 2 và Map 3
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.ToLowerInvariant();
        if (sceneName.Contains("map 3") || sceneName.Contains("map3"))
        {
            bonusGold = Mathf.Max(bonusGold, 50);
            bonusCells = Mathf.Max(bonusCells, 20);
        }
        else if (sceneName.Contains("map 2") || sceneName.Contains("map2"))
        {
            bonusGold = Mathf.Max(bonusGold, 35);
            bonusCells = Mathf.Max(bonusCells, 15);
        }

        gameObject.layer = 2;
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        chestSr = GetComponent<SpriteRenderer>();
        if (chestSr == null)
        {
            var res = Resources.Load<Sprite>("Roguelite/cursed_chest");
            if (res != null)
            {
                chestSr = gameObject.AddComponent<SpriteRenderer>();
                chestSr.sprite = res;
                CombatVFX.ApplyVfxLayer(chestSr, 22, useWorldLayer: true);
            }
            else
            {
                BuildProceduralChestVisual();
            }
        }

        if (cachedIdleFrames == null)
        {
            var idleList = new List<Sprite>(2);
            for (int i = 0; i < 2; i++)
            {
                var s = Resources.Load<Sprite>("Roguelite/Mimic/mimic_idle_" + i);
                if (s != null) idleList.Add(s);
            }
            cachedIdleFrames = idleList.ToArray();

            var atkList = new List<Sprite>(4);
            for (int i = 0; i < 4; i++)
            {
                var s = Resources.Load<Sprite>("Roguelite/Mimic/mimic_attack_" + i);
                if (s != null) atkList.Add(s);
            }
            cachedAttackFrames = atkList.ToArray();
        }

        var p = FindAnyObjectByType<Player>();
        if (p != null) playerTransform = p.transform;

        promptObj = new GameObject("CursedChestPrompt");
        promptObj.transform.SetParent(transform);
        promptObj.transform.localPosition = new Vector3(0f, 2.45f, 0f);

        bool vi = GameLocalization.IsVietnamese;

        var bgObj = new GameObject("PromptBg");
        bgObj.transform.SetParent(promptObj.transform);
        bgObj.transform.localPosition = Vector3.zero;
        bgObj.transform.localScale = vi ? new Vector3(0.56f, 0.76f, 1f) : new Vector3(0.76f, 0.74f, 1f);
        var bgSr = bgObj.AddComponent<SpriteRenderer>();
        bgSr.sprite = GetPromptBadge();
        CombatVFX.ApplyVfxLayer(bgSr, 114);

        var tmp = promptObj.AddComponent<TextMeshPro>();
        GameFontManager.Apply(tmp);
        tmp.text = vi
            ? $"<color=#FF2A6D><b>[F]</b></color> <color=#FFFFFF><b>RƯƠNG BỊ NGUYỀN</b></color>\n<size=80%><color=#FFB2D9><b>(Kỹ Năng Bị Động + {bonusGold}G)</b></color></size>"
            : $"<color=#FF2A6D><b>[F]</b></color> <color=#FFFFFF><b>CURSED CHEST</b></color>\n<size=80%><color=#FFB2D9><b>(Cursed Passive Skill + {bonusGold}G)</b></color></size>";
        tmp.fontSize = vi ? 4.9f : 3.2f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        CombatVFX.ApplyVfxLayer(tmp.renderer, 115);
        promptObj.SetActive(false);
    }

    private static Sprite cachedPromptBadge;

    private static Sprite GetPromptBadge()
    {
        if (cachedPromptBadge != null) return cachedPromptBadge;
        const int bw = 152, bh = 34;
        var tex = new Texture2D(bw, bh, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color border = new Color(0.95f, 0.2f, 0.45f, 0.95f);
        Color inner = new Color(0.08f, 0.04f, 0.12f, 0.92f);
        for (int y = 0; y < bh; y++)
        {
            for (int x = 0; x < bw; x++)
            {
                bool isBorder = x == 0 || x == bw - 1 || y == 0 || y == bh - 1;
                tex.SetPixel(x, y, isBorder ? border : inner);
            }
        }
        tex.Apply();
        cachedPromptBadge = Sprite.Create(tex, new Rect(0, 0, bw, bh), new Vector2(0.5f, 0.5f), 16f);
        return cachedPromptBadge;
    }

    private void BuildProceduralChestVisual()
    {
        const int w = 24, h = 18;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color clear = new Color(0, 0, 0, 0);
        Color dark = new Color(0.12f, 0.05f, 0.18f, 1f);
        Color body = new Color(0.28f, 0.1f, 0.38f, 1f);
        Color trim = new Color(0.88f, 0.2f, 0.42f, 1f);
        Color glow = new Color(1f, 0.35f, 0.95f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool border = x <= 1 || x >= w - 2 || y <= 1 || y >= h - 2;
                bool lidLine = y == 10 || y == 11;
                bool eye = (y >= 12 && y <= 14) && ((x >= 6 && x <= 8) || (x >= 15 && x <= 17));
                bool lockCenter = (y >= 7 && y <= 11) && (x >= 10 && x <= 13);

                if ((y == h - 1) && (x < 3 || x > w - 4)) tex.SetPixel(x, y, clear);
                else if (eye) tex.SetPixel(x, y, glow);
                else if (lockCenter) tex.SetPixel(x, y, trim);
                else if (border || lidLine) tex.SetPixel(x, y, dark);
                else tex.SetPixel(x, y, body);
            }
        }
        tex.Apply();

        chestSr = gameObject.AddComponent<SpriteRenderer>();
        chestSr.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 16f);
        CombatVFX.ApplyVfxLayer(chestSr, 22, useWorldLayer: true);
    }

    private void Update()
    {
        if (opened) return;

        // Hoạt ảnh Mimic thở/nhấp nháy hàm răng chậm rãi, rùng rợn khi chưa mở
        if (chestSr != null && cachedIdleFrames != null && cachedIdleFrames.Length > 0)
        {
            idleAnimTimer += Time.deltaTime;
            if (idleAnimTimer >= 0.60f)
            {
                idleAnimTimer -= 0.60f;
                idleFrameIndex = (idleFrameIndex + 1) % cachedIdleFrames.Length;
                chestSr.sprite = cachedIdleFrames[idleFrameIndex];
            }
        }

        if (playerTransform == null)
        {
            var p = FindAnyObjectByType<Player>();
            if (p != null) playerTransform = p.transform;
        }

        // Tự động kiểm tra khoảng cách người chơi (2.2m)
        if (playerTransform != null)
        {
            float dist = Vector2.Distance(transform.position, playerTransform.position);
            bool isNear = dist <= 2.2f;
            if (isNear != playerNear)
            {
                playerNear = isNear;
                if (promptObj != null) promptObj.SetActive(isNear);
            }
        }

        if (UnityEngine.Random.value < 0.08f)
        {
            CombatVFX.SpawnBurst(transform.position + Vector3.up * 0.55f, new Color(0.85f, 0.2f, 1f, 0.75f), 1, 0.5f, 1.5f, 0.14f, 0.4f, -1.5f);
        }

        if (playerNear && Input.GetKeyDown(KeyCode.F) && !ScrollUpgradeUI.IsOpen && !MutationSystem.IsPickerOpen && !CursedSkillUI.IsOpen)
        {
            StartCoroutine(OpenMimicChestRoutine());
        }
    }

    private IEnumerator OpenMimicChestRoutine()
    {
        opened = true;
        playerNear = false;
        if (promptObj != null) promptObj.SetActive(false);

        Vector3 origScale = transform.localScale;
        if (AudioManager.Instance != null) AudioManager.Instance.SFX_Attack();

        // Chạy chuỗi animation Mimic há hàm tấn công (mimic_attack_0..3) chậm rõ ràng (~0.96s)
        if (chestSr != null && cachedAttackFrames != null && cachedAttackFrames.Length > 0)
        {
            for (int i = 0; i < cachedAttackFrames.Length; i++)
            {
                chestSr.sprite = cachedAttackFrames[i];
                float pop = (i == 1 || i == 2) ? 1.18f : 1.0f;
                transform.localScale = new Vector3(origScale.x * pop, origScale.y * pop, origScale.z);
                if (i == 1)
                {
                    CameraShake.Shake(0.18f);
                    CombatVFX.SpawnBurst(transform.position + Vector3.up * 0.6f, new Color(0.95f, 0.25f, 1f, 1f), 16, 2.5f, 7f, 0.2f, 0.45f, 4f);
                }
                yield return new WaitForSeconds(0.24f);
            }
        }

        transform.localScale = origScale;
        if (chestSr != null)
        {
            if (cachedAttackFrames != null && cachedAttackFrames.Length >= 2)
                chestSr.sprite = cachedAttackFrames[1]; // giữ trạng thái mở hàm đã ăn
            chestSr.color = new Color(0.42f, 0.36f, 0.46f, 0.85f);
        }

        RunManager.Get().AddGold(bonusGold);
        RunManager.Get().AddCells(bonusCells);
        CurseSystem.ApplyCurse(curseKills);

        DamagePopup.SpawnCoin(playerTransform != null ? (Vector2)playerTransform.position : (Vector2)transform.position, bonusGold);
        DamagePopup.SpawnText(transform.position + Vector3.up * 1.1f, $"+{bonusGold}G  +{bonusCells} CELLS!", new Color(1f, 0.85f, 0.2f), 6.2f);
        CursedSkillUI.ShowSkillChoice("CURSED CHEST - CHOOSE A PASSIVE SKILL!");
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (opened) return;
        if (other.GetComponentInParent<Player>() != null)
        {
            playerNear = true;
            if (promptObj != null) promptObj.SetActive(true);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (opened) return;
        if (other.GetComponentInParent<Player>() != null)
        {
            playerNear = true;
            if (promptObj != null) promptObj.SetActive(true);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<Player>() != null)
        {
            playerNear = false;
            if (promptObj != null) promptObj.SetActive(false);
        }
    }
}
