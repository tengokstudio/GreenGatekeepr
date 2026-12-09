using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [FPS] Viewmodel dan umpan balik visual untuk senjata semprotan.
/// Dipasang di kamera first-person. Model semprotan harus menjadi child kamera
/// (bukan child Player). Air dipancarkan dari ujung nozzle ke arah crosshair
/// setiap kali event MobileAttackInput.onAttack dipanggil.
/// </summary>
[DisallowMultipleComponent]
// Setelah kamera dipindahkan di LateUpdate, supaya air tidak tertinggal satu frame.
[DefaultExecutionOrder(1000)]
public class SprayWeapon : MonoBehaviour
{
    [Header("References")]
    public CameraSwitcher switcher;
    public GameObject viewModel;
    [Tooltip("Partikel lama; diganti WaterSpray saat runtime.")]
    public ParticleSystem sprayEffect;
    public Transform muzzle;
    public GameObject crosshair;

    [Header("Reload UI")]
    public MobileAttackInput attackInput;
    public GameObject reloadBarRoot;
    public Image reloadFill;

    [Header("Pose")]
    [Tooltip("Posisi botol relatif kamera.")]
    public Vector3 holdPosition = new Vector3(0.2f, -0.33f, 0.5f);

    const float NozzleYawInModel = 135.3f;
    static readonly Vector3 NozzleTip = new Vector3(-0.004f, 0.208f, 0.097f);

    [Header("Recoil & Sway")]
    public float recoilKick = 0.055f;
    public float recoilRecovery = 9f;
    public float swayAmount = 0.004f;
    public float swaySpeed = 1.7f;

    static SprayWeapon active;

    MobileCameraRig rig;
    WaterSpray water;
    Camera cachedCamera;
    float recoil;

    void Awake()
    {
        active = this;
        if (switcher == null) switcher = FindFirstObjectByType<CameraSwitcher>();
        if (attackInput == null) attackInput = FindFirstObjectByType<MobileAttackInput>();
        rig = FindFirstObjectByType<MobileCameraRig>();

        if (viewModel != null)
        {
            // Putar model sehingga nozzle menghadap +Z viewmodel.
            Quaternion turn = Quaternion.AngleAxis(-NozzleYawInModel, Vector3.up);
            foreach (Transform model in viewModel.transform)
            {
                model.localPosition = turn * model.localPosition;
                model.localRotation = turn * model.localRotation;
            }
        }
    }

    void Update()
    {
        if (viewModel == null) return;

        // Viewmodel baru muncul setelah kamera sampai di mata.
        bool fps = (switcher == null || switcher.CurrentMode == CameraSwitcher.Mode.FirstPerson) &&
                   (rig == null || !rig.IsTransitioning);
        if (viewModel.activeSelf != fps) viewModel.SetActive(fps);
        if (crosshair != null && crosshair.activeSelf != fps) crosshair.SetActive(fps);
        if (reloadBarRoot != null && reloadBarRoot.activeSelf != fps) reloadBarRoot.SetActive(fps);
        if (!fps) return;

        bool reloading = attackInput != null && attackInput.IsReloading;
        if (reloadBarRoot != null && reloadBarRoot.activeSelf != reloading)
            reloadBarRoot.SetActive(reloading);
        if (reloadFill != null)
            reloadFill.fillAmount = attackInput != null ? attackInput.ReloadProgress : 0f;

        recoil = Mathf.MoveTowards(recoil, 0f, Mathf.Max(0.01f, recoilRecovery) * Time.deltaTime);

        float sway = Mathf.Sin(Time.time * swaySpeed) * swayAmount;
        float swayY = Mathf.Cos(Time.time * swaySpeed * 1.3f) * swayAmount;

        viewModel.transform.localPosition = holdPosition +
            new Vector3(sway, swayY - recoil * 0.25f, -recoil);
    }

    void LateUpdate()
    {
        // Kamera yang dipakai pemain (hasil Cinemachine), bukan transform vcam.
        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled) cachedCamera = Camera.main;
        Camera view = cachedCamera;
        if (view == null || viewModel == null || !viewModel.activeInHierarchy) return;

        Transform bottle = viewModel.transform;
        Vector3 target = AimPoint(view.transform);

        // Nozzle diarahkan ke titik bidik crosshair (plus lambungan air).
        Vector3 aim = WaterSpray.Lofted(bottle.TransformPoint(NozzleTip), target);
        bottle.rotation = Quaternion.LookRotation(
            aim - bottle.TransformPoint(Vector3.up * NozzleTip.y), view.transform.up);

        if (water != null) water.Aim(bottle.TransformPoint(NozzleTip), target);
    }

    Vector3 AimPoint(Transform view)
    {
        Ray ray = new Ray(view.position, view.forward);
        float distance = WaterSpray.Range;
        Transform self = attackInput != null ? attackInput.transform.root : null;

        foreach (RaycastHit hit in Physics.RaycastAll(ray, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (self != null && hit.collider.transform.IsChildOf(self)) continue;
            PestEnemy pest = hit.collider.GetComponentInParent<PestEnemy>();
            if (pest != null && !pest.IsAlive) continue;
            distance = Mathf.Min(distance, hit.distance);
        }

        return ray.GetPoint(Mathf.Max(1.5f, distance));
    }

    void Start()
    {
        ApplySkin();
    }

    void OnDestroy()
    {
        if (active == this) active = null;
        if (water != null) Destroy(water.gameObject);
    }

    /// <summary>Warnai viewmodel sesuai skin pilihan di Pengaturan.</summary>
    public void ApplySkin()
    {
        if (viewModel == null) return;

        int skin = GameSettings.Skin;
        MaterialPropertyBlock block = null;
        if (skin > 0)
        {
            block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", GameSettings.SkinColors[skin]);
        }

        // Blok null mengembalikan warna material asli.
        foreach (Renderer part in viewModel.GetComponentsInChildren<Renderer>(true))
            if (!(part is ParticleSystemRenderer)) part.SetPropertyBlock(block);
    }

    /// <summary>Posisi ujung nozzle semprotan aktif di dunia (atau fallback jika FPS viewmodel nonaktif).</summary>
    public static Vector3 GetNozzleOrigin(Vector3 fallback)
    {
        return (active != null && active.viewModel != null && active.viewModel.activeInHierarchy)
            ? active.viewModel.transform.TransformPoint(NozzleTip)
            : fallback;
    }

    /// <summary>Percikan air di titik yang kena semprotan.</summary>
    public static void SplashAt(Vector3 point, Vector3 normal)
    {
        if (active != null && active.water != null) active.water.Splash(point, normal);
    }

    /// <summary>Dipanggil lewat MobileAttackInput.onAttack setiap kali menyemprot.</summary>
    public void OnFire()
    {
        recoil = Mathf.Min(recoilKick * 1.8f, recoil + recoilKick);

        if (water == null) water = WaterSpray.Create();

        // Sedikit lebih lama dari jeda tembak, supaya pancaran tersambung saat ditahan.
        float cooldown = attackInput != null ? attackInput.cooldown : 0.1f;
        water.Spray(cooldown + 0.07f);
    }
}
