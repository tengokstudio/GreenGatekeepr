using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Tombol attack untuk mode first-person.
/// Tombol hanya tampil saat mode FPS. Saat ditekan, peluru di-instantiate dari
/// FirePoint (child kamera FPS) sehingga arah tembakan mengikuti pandangan.
/// onAttack tetap tersedia sebagai hook tambahan (misal suara / animasi).
/// </summary>
[DisallowMultipleComponent]
public class MobileAttackInput : MonoBehaviour
{
    [Header("References")]
    public CameraSwitcher switcher;

    [Tooltip("Root tombol attack yang ditampilkan/disembunyikan otomatis.")]
    public GameObject buttonRoot;

    [Tooltip("Titik munculnya peluru. Biasanya child dari kamera FPS.")]
    public Transform firePoint;

    [Tooltip("Prefab peluru. Kalau kosong, dibuat bola sederhana saat runtime.")]
    public GameObject bulletPrefab;

    public Animator animator;

    [Header("Attack")]
    [Tooltip("Nama trigger Animator. Kosongkan kalau tidak dipakai (biar tidak ada warning).")]
    public string animatorTrigger = "";

    [Tooltip("Jeda minimum antar tembakan (detik).")]
    [Range(0f, 2f)] public float cooldown = 0.25f;

    [Tooltip("Saat kapak aktif, tombol ATK dipakai untuk menebang (peluru di-suppress).")]
    public bool suppressBullets;

    [Header("Bullet")]
    public float bulletSpeed = 60f;
    public float bulletLifetime = 3f;
    public LayerMask hitMask = ~0;

    [Tooltip("Dipanggil setiap kali tombol attack ditekan (setelah lolos cooldown).")]
    public UnityEvent onAttack;

    [Tooltip("Aktifkan tembakan terus-menerus saat tombol ATK ditahan (semprotan).")]
    public bool holdToFire = true;

    [Header("Magasin / Reload")]
    [Tooltip("Jumlah tembakan sebelum harus reload.")]
    public int magazineSize = 5;

    [Tooltip("Lama reload dalam detik.")]
    public float reloadDuration = 1.5f;

    [Header("Upgrade Kapasitas Peluru")]
    [Tooltip("Level semprotan saat ini (mulai 1).")]
    public int weaponLevel = 1;
    public const float Damage = 25f;
    static readonly int[] LevelMagazine = { 5, 9, 15, 20 };
    [Tooltip("Harga naik ke level 2, level 3, dst.")]
    static readonly int[] UpgradePrices = { 40, 90, 160 };

    public int MaxLevel => LevelMagazine.Length;
    public int Level => Mathf.Clamp(weaponLevel, 1, MaxLevel);
    public bool CanUpgrade => Level < MaxLevel;
    public int NextUpgradePrice => CanUpgrade ? UpgradePrices[Level - 1] : 0;
    public int NextMagazine => CanUpgrade ? LevelMagazine[Level] : magazineSize;

    public void SetLevel(int level)
    {
        weaponLevel = Mathf.Clamp(level, 1, MaxLevel);
        magazineSize = LevelMagazine[Level - 1];
        AmmoRemaining = magazineSize;
        IsReloading = false;
        reloadTimer = 0f;
        shownAmmo = int.MinValue;
    }

    public int AmmoRemaining { get; private set; }
    public bool IsReloading { get; private set; }
    public float ReloadProgress => IsReloading
        ? Mathf.Clamp01(reloadTimer / Mathf.Max(0.01f, reloadDuration))
        : 0f;

    float nextAttackTime;
    float reloadTimer;
    bool? buttonVisible;
    bool firing;
    [SerializeField] TextMeshProUGUI ammoText;
    int shownAmmo = int.MinValue;

    void Awake()
    {
        SetLevel(weaponLevel);

        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (switcher == null) switcher = FindFirstObjectByType<CameraSwitcher>();
        RefreshButton();
    }

    void Update()
    {
        if (IsReloading)
        {
            reloadTimer += Time.deltaTime;
            if (reloadTimer >= Mathf.Max(0.01f, reloadDuration))
            {
                IsReloading = false;
                reloadTimer = 0f;
                AmmoRemaining = Mathf.Max(1, magazineSize);
            }
        }

        if (firing && holdToFire && switcher != null &&
            switcher.CurrentMode == CameraSwitcher.Mode.FirstPerson)
            Attack();
    }

    void LateUpdate()
    {
        RefreshButton();
        RefreshAmmo();
    }

    /// <summary>
    /// Teks peluru di atas tombol ATK. Menjadi child tombol, jadi otomatis ikut
    /// tampil hanya di mode FPS dan berada di dalam safe area.
    /// </summary>
    void RefreshAmmo()
    {
        if (buttonRoot == null) return;

        if (ammoText == null) return;

        int value = IsReloading ? -1 : AmmoRemaining;
        if (value == shownAmmo) return;

        shownAmmo = value;
        ammoText.text = value < 0 ? "ISI ULANG" : "AMMO " + value + "/" + Mathf.Max(1, magazineSize);
    }

    /// <summary>Dipanggil HoldAttackButton saat tombol ATK ditekan.</summary>
    public void StartFire()
    {
        firing = true;
        Attack();
    }

    /// <summary>Dipanggil HoldAttackButton saat tombol ATK dilepas.</summary>
    public void StopFire()
    {
        firing = false;
    }

    void RefreshButton()
    {
        if (buttonRoot == null || switcher == null) return;

        bool show = switcher.CurrentMode == CameraSwitcher.Mode.FirstPerson;
        if (buttonVisible.HasValue && buttonVisible.Value == show) return;

        buttonVisible = show;
        buttonRoot.SetActive(show);
    }

    /// <summary>Dipanggil oleh Button.onClick.</summary>
    public void Attack()
    {
        if (Time.timeScale <= 0f) return;
        if (IsReloading) return;
        if (Time.time < nextAttackTime) return;

        if (AmmoRemaining <= 0)
        {
            StartReload();
            return;
        }

        nextAttackTime = Time.time + Mathf.Max(0f, cooldown);
        AmmoRemaining--;

        if (animator != null && !string.IsNullOrEmpty(animatorTrigger))
            animator.SetTrigger(animatorTrigger);

        if (suppressBullets)
        {
            onAttack?.Invoke();
            if (AmmoRemaining <= 0) StartReload();
            return;
        }

        Fire();
        AudioManager.Play(AudioManager.SprayShoot, 0.65f, 0.08f, 0.09f);

        onAttack?.Invoke();
        if (AmmoRemaining <= 0) StartReload();
    }

    /// <summary>Mulai jeda isi ulang. Dipanggil otomatis saat magasin habis.</summary>
    public void StartReload()
    {
        if (IsReloading) return;
        IsReloading = true;
        reloadTimer = 0f;
        AudioManager.Play(AudioManager.SprayReload, 0.8f, 0.04f, 0.25f);
    }

    void Fire()
    {
        if (firePoint == null) return;

        Vector3 origin = SprayWeapon.GetNozzleOrigin(firePoint.position);
        Vector3 target = AimPoint();
        Vector3 lofted = WaterSpray.Lofted(origin, target) - origin;
        Vector3 direction = lofted.sqrMagnitude > 0.0001f ? lofted.normalized : firePoint.forward;

        GameObject bullet = bulletPrefab != null
            ? Instantiate(bulletPrefab, origin, Quaternion.LookRotation(direction))
            : CreateFallbackBullet();

        if (bullet == null) return;

        if (bulletPrefab == null)
            bullet.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));

        MobileBullet projectile = bullet.GetComponent<MobileBullet>();
        if (projectile != null)
        {
            projectile.damage = Damage;
            // Damage sampai bersamaan dengan air, dan mengikuti lengkungan WaterSpray.
            projectile.Launch(direction * WaterSpray.StreamSpeed, transform.root,
                WaterSpray.MaxFlightTime, hitMask, WaterSpray.StreamGravity);
        }
    }

    /// <summary>
    /// Titik bidik crosshair di ruang dunia, dengan prioritas mengunci hama hidup agar
    /// air dan peluru menembak tepat ke badan hama meski dekat batang pohon.
    /// </summary>
    Camera cachedCamera;
    static readonly RaycastHit[] aimHitBuffer = new RaycastHit[16];

    Vector3 AimPoint()
    {
        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled) cachedCamera = Camera.main;
        Camera view = cachedCamera;
        if (view == null) return firePoint.position + firePoint.forward * WaterSpray.Range;

        Ray ray = new Ray(view.transform.position, view.transform.forward);
        float bestPestDist = float.MaxValue;
        Vector3 bestPestPoint = Vector3.zero;
        int sphereCount = Physics.SphereCastNonAlloc(ray, 0.14f, aimHitBuffer, WaterSpray.Range,
            hitMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < sphereCount; i++)
        {
            RaycastHit hit = aimHitBuffer[i];
            Collider col = hit.collider;
            if (col == null || col.transform.IsChildOf(transform.root)) continue;
            PestEnemy pest = col.GetComponentInParent<PestEnemy>();
            if (pest == null || !pest.IsAlive) continue;
            if (hit.distance < bestPestDist)
            {
                bestPestDist = hit.distance;
                bestPestPoint = col.bounds.center;
            }
        }
        if (bestPestDist < float.MaxValue) return bestPestPoint;

        float distance = WaterSpray.Range;
        int hitCount = Physics.RaycastNonAlloc(ray, aimHitBuffer, distance, hitMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = aimHitBuffer[i].collider;
            if (col == null || col.transform.IsChildOf(transform.root)) continue;
            PestEnemy pest = col.GetComponentInParent<PestEnemy>();
            if (pest != null && !pest.IsAlive) continue;
            distance = Mathf.Min(distance, aimHitBuffer[i].distance);
        }

        return ray.GetPoint(Mathf.Max(1.5f, distance));
    }

    GameObject CreateFallbackBullet()
    {
        GameObject bullet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bullet.name = "Bullet (runtime)";
        bullet.transform.localScale = Vector3.one * 0.12f;

        Collider collider = bullet.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        bullet.transform.SetPositionAndRotation(firePoint.position, Quaternion.LookRotation(firePoint.forward));
        bullet.AddComponent<MobileBullet>();
        return bullet;
    }
}
