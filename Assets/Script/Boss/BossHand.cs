
using System.Collections;
using UnityEngine;

public class BossHand : MonoBehaviour
{
    [Header("Hand Health")]
    public int maxHealth = 100;
    public int currentHealth;

    [Header("References")]
    public BossController bossController;
    public SpriteRenderer spriteRenderer;
    public Collider2D handCollider;

    [Header("Hand Sprites")]
    public Sprite defaultSprite;
    public Sprite groundSlamSprite;

    [Header("White Hit Sprites")]
    public Sprite defaultHitSprite;
    public Sprite groundSlamHitSprite;

    [Header("Hit Reaction")]
    public Color hitColor = Color.white;
    public float flashDuration = 0.08f;
    public float knockbackDistance = 0.2f;
    public float knockbackDuration = 0.08f;
    public float fadeOutDuration = 0.15f;

    [Header("Missile Recoil")]
    public Transform handRoot;
    public float recoilDistance = 0.25f;
    public float recoilDuration = 0.08f;
    public float recoilReturnDuration = 0.18f;

    [Header("Recovery")]
    public bool IsSlamRecovery { get; private set; }
    public bool IsDefeated { get; private set; }

    [Header("Defeat VFX")]
    public GameObject defeatVFXPrefab;
    public Transform defeatVFXSpawnPoint;
    public Vector3 defeatVFXOffset;

    [Header("Defeat Fall")]
    public float fallDuration = 0.6f;
    public float fallRaycastDistance = 100f;
    public float fallGroundOffset = 0f;
    public float fallRotationAngle = 12f;
    public int deadSortingOrder = -1;

    private bool fallStarted;

    private Color originalColor;
    private Vector3 originalLocalPosition;
    private Vector3 originalHandRootPosition;

    private Sprite currentBaseSprite;
    private bool isGroundSlamSprite;

    private Coroutine hitRoutine;
    private Coroutine recoilRoutine;

    void Awake()
    {
        currentHealth = maxHealth;

        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        if (handCollider == null)
            handCollider = GetComponent<Collider2D>();

        // Parent LeftHand / RightHand menjadi target animasi.
        if (handRoot == null)
            handRoot = transform.parent;

        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;

            currentBaseSprite = defaultSprite != null
                ? defaultSprite
                : spriteRenderer.sprite;

            spriteRenderer.sprite = currentBaseSprite;
        }

        // Posisi awal sprite child.
        originalLocalPosition = transform.localPosition;

        // Posisi awal parent tangan.
        if (handRoot != null)
            originalHandRootPosition = handRoot.localPosition;
    }

    // =========================================
    // HAND SPRITE
    // =========================================

    public void SetGroundSlamSprite(bool active)
    {
        if (spriteRenderer == null)
            return;

        isGroundSlamSprite = active;

        currentBaseSprite = active
            ? groundSlamSprite
            : defaultSprite;

        // Jangan mengganti white hit sprite ketika sedang terkena damage.
        if (hitRoutine == null && currentBaseSprite != null)
            spriteRenderer.sprite = currentBaseSprite;
    }

    // =========================================
    // MISSILE RECOIL
    // =========================================

    public void PlayMissileRecoil()
    {
        if (IsDefeated || handRoot == null)
            return;

        // Jika recoil sebelumnya belum selesai, hentikan dahulu.
        if (recoilRoutine != null)
        {
            StopCoroutine(recoilRoutine);

            handRoot.localPosition = originalHandRootPosition;
        }

        recoilRoutine = StartCoroutine(MissileRecoilRoutine());
    }

    IEnumerator MissileRecoilRoutine()
    {
        // Tentukan arah recoil berdasarkan posisi tangan.
        // Tangan kiri mundur ke kiri, tangan kanan mundur ke kanan.
        float direction = -1f;

        if (bossController != null)
        {
            direction = handRoot.position.x <
                        bossController.transform.position.x
                ? -1f : 1f;
        }

        Vector3 startPosition = originalHandRootPosition;

        Vector3 recoilPosition = startPosition +
            new Vector3(direction * recoilDistance, 0f, 0f);

        // 1. Tangan bergerak mundur dengan cepat.
        float elapsed = 0f;

        while (elapsed < recoilDuration)
        {
            float t = elapsed / recoilDuration;
            t = Mathf.SmoothStep(0f, 1f, t);

            handRoot.localPosition = Vector3.Lerp(
                startPosition,
                recoilPosition,
                t
            );

            elapsed += Time.deltaTime;
            yield return null;
        }

        handRoot.localPosition = recoilPosition;

        // 2. Tangan kembali ke posisi awal.
        elapsed = 0f;

        while (elapsed < recoilReturnDuration)
        {
            float t = elapsed / recoilReturnDuration;
            t = Mathf.SmoothStep(0f, 1f, t);

            handRoot.localPosition = Vector3.Lerp(
                recoilPosition,
                startPosition,
                t
            );

            elapsed += Time.deltaTime;
            yield return null;
        }

        handRoot.localPosition = startPosition;
        recoilRoutine = null;
    }

    // =========================================
    // DEFEAT VFX
    // =========================================

    private void SpawnDefeatVFX()
    {
        if (defeatVFXPrefab == null)
            return;

        Vector3 spawnPosition = defeatVFXSpawnPoint != null
            ? defeatVFXSpawnPoint.position
            : transform.position;

        // lokasi spawn vfx
        spawnPosition += defeatVFXOffset;

        Instantiate(
            defeatVFXPrefab,
            spawnPosition,
            Quaternion.identity
        );
    }

    // =========================================
    // DAMAGE
    // =========================================

    public void TakeDamage(int damage)
    {
        if (IsDefeated || damage <= 0)
            return;

        currentHealth = Mathf.Max(0, currentHealth - damage);

        Debug.Log(
            name + " terkena " + damage +
            " damage. HP: " + currentHealth + "/" + maxHealth
        );

        if (IsSlamRecovery && bossController != null)
            bossController.EndHandRecovery(this);

        if (hitRoutine != null)
            StopCoroutine(hitRoutine);

        hitRoutine = StartCoroutine(HitReactionRoutine());

        if (currentHealth <= 0)
        {
            IsDefeated = true;

            if (handCollider != null)
                handCollider.enabled = false;

            SpawnDefeatVFX();

            // Tangan jatuh ke tanah dan berubah menjadi background.
            BeginDefeatFall();

            Debug.Log(name + " berhasil dikalahkan!");

            if (bossController != null)
                bossController.OnHandDefeated(this);
        }
    }

    // =========================================
    // DEFEAT FALL
    // =========================================

    void BeginDefeatFall()
    {
        if (fallStarted)
            return;

        fallStarted = true;

        // Hentikan animasi yang masih memegang tangan.
        if (hitRoutine != null)
        {
            StopCoroutine(hitRoutine);
            hitRoutine = null;
        }

        if (recoilRoutine != null)
        {
            StopCoroutine(recoilRoutine);
            recoilRoutine = null;
        }

        // Kembalikan tampilan ke sprite dan warna aslinya.
        if (spriteRenderer != null)
        {
            spriteRenderer.color = originalColor;

            if (currentBaseSprite != null)
                spriteRenderer.sprite = currentBaseSprite;
        }

        StartCoroutine(FallToGroundRoutine());
    }

    IEnumerator FallToGroundRoutine()
    {
        // Tunggu sampai animasi slam selesai agar posisi tangan
        // tidak berebut dengan BossController.
        while (bossController != null &&
               bossController.currentState == BossController.BossState.SlamAttack)
        {
            yield return null;
        }

        if (handRoot == null)
            yield break;

        // Lepaskan tangan dari boss agar tidak ikut bergerak.
        handRoot.SetParent(null, true);

        // Matikan semua collider agar tidak bisa diapa-apakan lagi.
        Collider2D[] colliders =
            handRoot.GetComponentsInChildren<Collider2D>(true);

        foreach (Collider2D col in colliders)
            col.enabled = false;

        Vector3 startPosition = handRoot.position;
        Vector3 targetPosition = GetDefeatGroundPosition(startPosition);

        float direction = 1f;

        if (bossController != null)
        {
            direction = startPosition.x <
                        bossController.transform.position.x ? -1f : 1f;
        }

        Quaternion startRotation = handRoot.rotation;
        Quaternion targetRotation = startRotation *
            Quaternion.Euler(0f, 0f, direction * fallRotationAngle);

        float elapsed = 0f;

        while (elapsed < fallDuration)
        {
            elapsed += Time.deltaTime;

            float t = fallDuration > 0f
                ? Mathf.Clamp01(elapsed / fallDuration)
                : 1f;

            // Gerak dipercepat supaya terlihat seperti jatuh karena gravitasi.
            float fallT = t * t;

            handRoot.position = Vector3.Lerp(
                startPosition,
                targetPosition,
                fallT
            );

            handRoot.rotation = Quaternion.Slerp(
                startRotation,
                targetRotation,
                t
            );

            yield return null;
        }

        handRoot.position = targetPosition;
        handRoot.rotation = targetRotation;

        // Jadikan background: render di belakang karakter,
        // tetapi masih di atas tanah.
        SpriteRenderer[] renderers =
            handRoot.GetComponentsInChildren<SpriteRenderer>(true);

        foreach (SpriteRenderer renderer in renderers)
            renderer.sortingOrder = deadSortingOrder;
    }

    Vector3 GetDefeatGroundPosition(Vector3 origin)
    {
        RaycastHit2D[] hits = Physics2D.RaycastAll(
            origin,
            Vector2.down,
            fallRaycastDistance
        );

        System.Array.Sort(
            hits,
            (a, b) => a.distance.CompareTo(b.distance)
        );

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null)
                continue;

            // Abaikan collider tangan sendiri.
            if (handRoot != null &&
                (hit.collider.transform == handRoot ||
                 hit.collider.transform.IsChildOf(handRoot)))
            {
                continue;
            }

            if (hit.collider.CompareTag("Ground"))
            {
                return new Vector3(
                    origin.x,
                    hit.point.y + fallGroundOffset,
                    origin.z
                );
            }
        }

        Debug.LogWarning(
            name + ": Ground tidak ditemukan untuk jatuh. " +
            "Tangan tetap di posisi sekarang."
        );

        return origin;
    }

    IEnumerator HitReactionRoutine()
    {
        // 1. Ganti sprite menjadi white hit sprite.
        if (spriteRenderer != null)
        {
            Sprite whiteSprite = isGroundSlamSprite
                ? groundSlamHitSprite
                : defaultHitSprite;

            if (whiteSprite != null)
                spriteRenderer.sprite = whiteSprite;

            spriteRenderer.color = hitColor;
        }

        float direction = 1f;

        if (bossController != null && bossController.player != null)
        {
            direction = transform.position.x <
                        bossController.player.position.x ? -1f : 1f;
        }

        Vector3 startPosition = transform.localPosition;

        Vector3 targetPosition = startPosition +
            new Vector3(direction * knockbackDistance, 0f, 0f);

        // 2. Knockback
        float elapsed = 0f;

        while (elapsed < knockbackDuration)
        {
            float t = elapsed / knockbackDuration;

            transform.localPosition = Vector3.Lerp(
                startPosition,
                targetPosition,
                t
            );

            elapsed += Time.deltaTime;
            yield return null;
        }

        transform.localPosition = targetPosition;

        // 3. Menunggu flash sebentar.
        yield return new WaitForSeconds(flashDuration);

        // 4. Mengembalikan posisi tangan.
        elapsed = 0f;

        while (elapsed < knockbackDuration)
        {
            float t = elapsed / knockbackDuration;
            t = Mathf.SmoothStep(0f, 1f, t);

            transform.localPosition = Vector3.Lerp(
                targetPosition,
                originalLocalPosition,
                t
            );

            elapsed += Time.deltaTime;
            yield return null;
        }

        transform.localPosition = originalLocalPosition;

        // 5. Smooth fade dari putih ke warna asli.
        elapsed = 0f;

        while (elapsed < fadeOutDuration)
        {
            float t = elapsed / fadeOutDuration;
            t = Mathf.SmoothStep(0f, 1f, t);

            if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.Lerp(
                    hitColor,
                    originalColor,
                    t
                );
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        // 6. Kembalikan warna dan sprite asli.
        if (spriteRenderer != null)
        {
            spriteRenderer.color = originalColor;

            if (currentBaseSprite != null)
                spriteRenderer.sprite = currentBaseSprite;
        }

        hitRoutine = null;
    }

    public void SetSlamRecovery(bool value)
    {
        if (IsDefeated)
            return;

        IsSlamRecovery = value;
    }
}
