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
    public int magazineSize = 12;

    [Tooltip("Lama reload dalam detik.")]
    public float reloadDuration = 1.5f;

    [Header("Upgrade Pestisida")]
    [Tooltip("Level semprotan saat ini (mulai 1).")]
    public int weaponLevel = 1;
    public float[] levelDamage = { 20f, 30f, 45f };
    public int[] levelMagazine = { 12, 16, 20 };
    [Tooltip("Harga naik ke level 2, level 3, dst.")]
    public int[] upgradePrices = { 60, 120 };

    public int MaxLevel => Mathf.Min(levelDamage.Length,
        Mathf.Min(levelMagazine.Length, upgradePrices.Length + 1));
    public int Level => Mathf.Clamp(weaponLevel, 1, MaxLevel);
    public bool CanUpgrade => Level < MaxLevel;
    public int NextUpgradePrice => CanUpgrade ? upgradePrices[Level - 1] : 0;
    public float Damage => levelDamage[Level - 1];

    /// <summary>Dipakai toko (upgrade) dan SaveLoader. Magasin langsung terisi penuh.</summary>
    public void SetLevel(int level)
    {
        weaponLevel = Mathf.Clamp(level, 1, MaxLevel);
        magazineSize = levelMagazine[Level - 1];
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
    UnityEngine.UI.Text ammoText;
    int shownAmmo;

    void Awake()
    {
        AmmoRemaining = Mathf.Max(1, magazineSize);
        IsReloading = false;
        reloadTimer = 0f;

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

        if (ammoText == null)
        {
            ammoText = RuntimeUI.CreateText(buttonRoot.transform, "Ammo", "", 32,
                Color.white, TextAnchor.MiddleCenter);
            ammoText.fontStyle = FontStyle.Bold;
            RuntimeUI.SetRect(ammoText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0f), new Vector2(260f, 48f), new Vector2(0f, 10f));
            shownAmmo = int.MinValue;
        }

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

        onAttack?.Invoke();
        if (AmmoRemaining <= 0) StartReload();
    }

    /// <summary>Mulai jeda isi ulang. Dipanggil otomatis saat magasin habis.</summary>
    public void StartReload()
    {
        if (IsReloading) return;
        IsReloading = true;
        reloadTimer = 0f;
    }

    void Fire()
    {
        if (firePoint == null) return;

        Vector3 direction = AimDirection();
        GameObject bullet = bulletPrefab != null
            ? Instantiate(bulletPrefab, firePoint.position, Quaternion.LookRotation(direction))
            : CreateFallbackBullet();

        if (bullet == null) return;

        MobileBullet projectile = bullet.GetComponent<MobileBullet>();
        if (projectile != null)
        {
            projectile.damage = Damage;
            // Damage sampai bersamaan dengan air, dan tidak lebih jauh dari semburan.
            projectile.Launch(direction, transform.root, WaterSpray.StreamSpeed,
                WaterSpray.MaxFlightTime, hitMask);
        }
    }

    /// <summary>
    /// FirePoint berada di samping kamera, jadi peluru diarahkan ke titik yang
    /// ditunjuk crosshair (tengah layar), bukan sejajar dengan pandangan.
    /// </summary>
    Vector3 AimDirection()
    {
        Camera view = Camera.main;
        if (view == null) return firePoint.forward;

        Ray ray = new Ray(view.transform.position, view.transform.forward);
        float distance = 50f;
        RaycastHit[] hits = Physics.RaycastAll(ray, distance, hitMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider.transform.IsChildOf(transform.root)) continue;
            distance = Mathf.Min(distance, hits[i].distance);
        }

        Vector3 toTarget = ray.GetPoint(distance) - firePoint.position;

        // Target menempel atau di belakang FirePoint: tembak lurus saja.
        return Vector3.Dot(toTarget, ray.direction) > 0.5f ? toTarget.normalized : firePoint.forward;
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
