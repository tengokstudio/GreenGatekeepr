using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [Isometric] Lampu Matahari sebagai item yang bisa dipasang di grid.
///
/// - Dipilih dari inventory saat edit mode, lalu tap tengah sel untuk memasang.
/// - Sel dalam radius <see cref="radius"/> dari lampu dianggap "tersinari" dan
///   boleh ditanami bibit. Di luar radius, penanaman ditolak.
/// - Menampilkan cahaya lembut di tanah + garis hijau tipis untuk sel grid yang
///   bisa ditanami di sekitar lampu.
/// - Lampu permanen; tap lampu untuk memindah, memutar, atau mengambil lagi.
/// </summary>
[DisallowMultipleComponent]
public class SunLampPlacer : MonoBehaviour
{
    public const float DefaultRadius = 10f;
    public const float DefaultModelScale = 1.65f;

    public static SunLampPlacer Instance { get; private set; }

    [Header("Referensi")]
    public Transform visualParent;

    [Header("Penerangan")]
    [Tooltip("Jarak maksimum dari lampu supaya sebuah sel boleh ditanami.")]
    public float radius = DefaultRadius;

    [Tooltip("Skala model lampu di dunia.")]
    public float modelScale = DefaultModelScale;

    [Tooltip("Kecepatan denyut cahaya.")]
    public float pulseSpeed = 2.0f;

    [Header("VFX & Indikator Grid")]
    public float gridLineWidth = 0.045f;
    public Color plantGridColor = new Color(0.18f, 0.94f, 0.38f, 0.62f);
    public Color lightPoolColor = new Color(1f, 0.92f, 0.62f, 0.24f);

    public Material glowMaterial;

    readonly List<Vector3> lamps = new List<Vector3>();
    readonly List<float> yaws = new List<float>();
    readonly List<GameObject> visuals = new List<GameObject>();
    readonly List<GameObject> plantGrids = new List<GameObject>();
    readonly List<GameObject> lightPools = new List<GameObject>();
    readonly List<GameObject> halos = new List<GameObject>();
    readonly List<Light> lights = new List<Light>();

    Material plantGridMaterial;
    Material lightPoolMaterial;
    Material haloMaterial;
    Texture2D radialTexture;
    CameraSwitcher cachedSwitcher;
    int highlightedLampIndex = -1;

    public IReadOnlyList<Vector3> Lamps => lamps;
    public int LampCount => lamps.Count;
    public int HighlightedLampIndex => highlightedLampIndex;

    public float GetYaw(int index) => index >= 0 && index < yaws.Count ? yaws[index] : 0f;
    public Vector3 GetLampPosition(int index) => index >= 0 && index < lamps.Count ? lamps[index] : Vector3.zero;
    public int FindLampAt(Vector3 snappedCell) => FindLamp(snappedCell);

    void Awake()
    {
        Instance = this;
        if (visualParent == null) visualParent = transform;
        cachedSwitcher = FindFirstObjectByType<CameraSwitcher>();
        EnsureMaterials();
    }

    void OnDestroy()
    {
        if (plantGridMaterial != null) Destroy(plantGridMaterial);
        if (lightPoolMaterial != null) Destroy(lightPoolMaterial);
        if (haloMaterial != null) Destroy(haloMaterial);
        if (radialTexture != null) Destroy(radialTexture);
        if (Instance == this) Instance = null;
    }

    void EnsureMaterials()
    {
        if (radialTexture == null) radialTexture = CreateRadialTexture(64);
        if (plantGridMaterial == null) plantGridMaterial = CreatePlantGridMaterial(plantGridColor);
        if (lightPoolMaterial == null) lightPoolMaterial = CreateLightPoolMaterial(lightPoolColor, radialTexture);
        if (haloMaterial == null) haloMaterial = CreateHaloMaterial();
        if (glowMaterial == null) glowMaterial = plantGridMaterial;
    }

    bool IsIsometricMode()
    {
        if (cachedSwitcher == null) cachedSwitcher = FindFirstObjectByType<CameraSwitcher>();
        return cachedSwitcher == null || cachedSwitcher.CurrentMode == CameraSwitcher.Mode.Isometric;
    }

    /// <summary>
    /// Tampilkan garis hijau tipis hanya untuk satu Sun Lamp yang diklik/dipilih
    /// (khusus mode isometrik). Kirim -1 untuk menyembunyikan semuanya.
    /// </summary>
    public void SetHighlightedLamp(int index)
    {
        if (index < 0 || index >= plantGrids.Count || !IsIsometricMode())
            index = -1;

        highlightedLampIndex = index;
        for (int i = 0; i < plantGrids.Count; i++)
        {
            if (plantGrids[i] != null)
                plantGrids[i].SetActive(i == highlightedLampIndex);
        }
    }

    public void ClearHighlightedLamp()
    {
        SetHighlightedLamp(-1);
    }

    /// <summary>
    /// [Isometric] Tap langsung pada Sun Lamp di luar Edit Mode untuk toggle
    /// indikator grid hijau tipis di sekitar lampu tersebut.
    /// </summary>
    public static bool TryHandleTapFromScreen(Vector2 screenPosition, Camera camera)
    {
        SunLampPlacer placer = Instance;
        if (placer == null || placer.lamps.Count == 0 || camera == null) return false;
        if (!placer.IsIsometricMode())
        {
            placer.ClearHighlightedLamp();
            return false;
        }

        Ray ray = camera.ScreenPointToRay(screenPosition);
        Vector3 hitPoint;
        if (Physics.Raycast(ray, out RaycastHit hit, 500f, ~0, QueryTriggerInteraction.Ignore))
        {
            hitPoint = hit.point;
        }
        else
        {
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            if (!groundPlane.Raycast(ray, out float enter)) return false;
            hitPoint = ray.GetPoint(enter);
        }

        int hitIndex = placer.FindLampNear(hitPoint, 1.35f);
        if (hitIndex >= 0)
        {
            placer.SetHighlightedLamp(placer.highlightedLampIndex == hitIndex ? -1 : hitIndex);
            return true;
        }

        if (placer.highlightedLampIndex >= 0)
            placer.ClearHighlightedLamp();

        return false;
    }

    void Update()
    {
        if (highlightedLampIndex >= 0 && !IsIsometricMode())
            ClearHighlightedLamp();

        float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);

        if (lightPoolMaterial != null)
        {
            Color c = lightPoolColor;
            c.a = lightPoolColor.a * Mathf.Lerp(0.80f, 1.15f, wave);
            SetMaterialColor(lightPoolMaterial, c);
        }

        if (plantGridMaterial != null)
        {
            Color c = plantGridColor;
            c.a = plantGridColor.a * Mathf.Lerp(0.88f, 1.08f, wave);
            SetMaterialColor(plantGridMaterial, c);
        }

        float lightWave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed + 0.6f);
        for (int i = 0; i < lights.Count; i++)
            if (lights[i] != null) lights[i].intensity = Mathf.Lerp(2.6f, 3.4f, lightWave);

        if (haloMaterial != null)
        {
            Color halo = new Color(1f, 0.90f, 0.58f, Mathf.Lerp(0.12f, 0.24f, lightWave));
            SetMaterialColor(haloMaterial, halo);
        }
    }

    /// <summary>Sel berada dalam jangkauan lampu mana pun?</summary>
    public bool IsIlluminated(Vector3 worldPosition)
    {
        float maxSqr = Mathf.Max(0.01f, radius) * Mathf.Max(0.01f, radius);

        for (int i = 0; i < lamps.Count; i++)
        {
            Vector3 delta = lamps[i] - worldPosition;
            delta.y = 0f;
            if (delta.sqrMagnitude <= maxSqr) return true;
        }

        return false;
    }

    public bool HasLampAt(Vector3 snappedCell)
    {
        return FindLamp(snappedCell) >= 0;
    }

    public bool HasLampAt(Vector3 snappedCell, int excludeIndex)
    {
        int found = FindLamp(snappedCell);
        return found >= 0 && found != excludeIndex;
    }

    /// <summary>
    /// Pasang lampu di sel atau ambil lagi kalau sudah ada lampu di sel itu.
    /// </summary>
    public bool ToggleAt(Vector3 snappedCell, out string message)
    {
        int index = FindLamp(snappedCell);
        if (index >= 0) return RemoveAt(index, out message);
        return PlaceAt(snappedCell, 0f, out message);
    }

    public bool PlaceAt(Vector3 snappedCell, float yaw, out string message)
    {
        if (FindLamp(snappedCell) >= 0)
        {
            message = "A Sun Lamp is already on this cell.";
            return false;
        }

        InventorySystem inventory = InventorySystem.Instance;
        if (inventory == null || inventory.CountItem(GameItems.SunLamp) <= 0)
        {
            message = "Out of Sun Lamps.";
            return false;
        }

        if (!inventory.RemoveItem(GameItems.SunLamp, 1))
        {
            message = "Could not take Sun Lamp from inventory.";
            return false;
        }

        GameObject lamp = ModelLibrary.Spawn(ModelLibrary.LampModel, visualParent,
            snappedCell, yaw, modelScale);
        if (lamp == null)
        {
            inventory.AddItem(GameItems.SunLamp, 1);
            message = "Lamp model not found.";
            return false;
        }

        BuildLampVisual(lamp, snappedCell, yaw);

        message = "Sun Lamp placed. It lights the area around it.";
        return true;
    }

    public bool RemoveAt(int index, out string message)
    {
        if (index < 0 || index >= lamps.Count)
        {
            message = "";
            return false;
        }

        if (visuals.Count > index && visuals[index] != null) Destroy(visuals[index]);
        if (plantGrids.Count > index && plantGrids[index] != null) Destroy(plantGrids[index]);
        if (lightPools.Count > index && lightPools[index] != null) Destroy(lightPools[index]);
        if (halos.Count > index && halos[index] != null) Destroy(halos[index]);

        if (visuals.Count > index) visuals.RemoveAt(index);
        if (plantGrids.Count > index) plantGrids.RemoveAt(index);
        if (lightPools.Count > index) lightPools.RemoveAt(index);
        if (halos.Count > index) halos.RemoveAt(index);
        if (index < lights.Count) lights.RemoveAt(index);
        if (index < yaws.Count) yaws.RemoveAt(index);
        lamps.RemoveAt(index);

        if (highlightedLampIndex == index) highlightedLampIndex = -1;
        else if (highlightedLampIndex > index) highlightedLampIndex--;

        if (InventorySystem.Instance != null)
            InventorySystem.Instance.AddItem(GameItems.SunLamp, 1);

        message = "Sun Lamp picked up.";
        return true;
    }

    public bool MoveLamp(int index, Vector3 newSnappedCell, float yaw)
    {
        if (index < 0 || index >= lamps.Count) return false;

        lamps[index] = newSnappedCell;
        yaws[index] = yaw;

        Vector3 headPos = newSnappedCell + Vector3.up * 0.65f;
        if (index < visuals.Count && visuals[index] != null)
        {
            GroundLampTransform(visuals[index], newSnappedCell, yaw);
            headPos = GetLampHeadWorldPosition(visuals[index], newSnappedCell);
        }

        if (index < plantGrids.Count && plantGrids[index] != null)
            UpdatePlantGridObject(plantGrids[index], newSnappedCell);

        if (index < lightPools.Count && lightPools[index] != null)
            UpdateLightPoolObject(lightPools[index], newSnappedCell);

        if (index < halos.Count && halos[index] != null)
            halos[index].transform.position = headPos;

        if (index < lights.Count && lights[index] != null)
            lights[index].transform.position = headPos + Vector3.up * 0.25f;

        return true;
    }

    public void RotateLamp(int index, float yaw)
    {
        if (index < 0 || index >= lamps.Count) return;
        yaws[index] = yaw;
        if (index < visuals.Count && visuals[index] != null)
            GroundLampTransform(visuals[index], lamps[index], yaw);
    }

    public GameObject CreatePreviewRing(Transform parent, Vector3 worldPos)
    {
        EnsureMaterials();
        GameObject holder = new GameObject("LampPreviewArea");
        holder.transform.SetParent(parent, false);
        holder.transform.position = Vector3.zero;

        GameObject gridObj = CreatePlantGridObject(holder.transform, worldPos);
        gridObj.name = "PreviewPlantGrid";
        GameObject poolObj = CreateLightPoolObject(holder.transform, worldPos);
        poolObj.name = "PreviewLightPool";
        return holder;
    }

    public void UpdatePreviewRing(GameObject ring, Vector3 worldPos)
    {
        if (ring == null) return;
        Transform gridTr = ring.transform.Find("PreviewPlantGrid");
        if (gridTr != null) UpdatePlantGridObject(gridTr.gameObject, worldPos);
        Transform poolTr = ring.transform.Find("PreviewLightPool");
        if (poolTr != null) UpdateLightPoolObject(poolTr.gameObject, worldPos);
    }

    /// <summary>Pasang lampu tanpa memakai inventory (dipakai SaveLoader).</summary>
    public bool RestoreLamp(Vector3 snappedCell, float yaw = 0f)
    {
        GameObject lamp = ModelLibrary.Spawn(ModelLibrary.LampModel, visualParent,
            snappedCell, yaw, modelScale);
        if (lamp == null) return false;

        BuildLampVisual(lamp, snappedCell, yaw);
        return true;
    }

    /// <summary>Hapus semua lampu. refund=true mengembalikan tiap lampu ke inventory.</summary>
    public void ClearLamps(bool refund)
    {
        int count = lamps.Count;

        for (int i = 0; i < visuals.Count; i++) if (visuals[i] != null) Destroy(visuals[i]);
        for (int i = 0; i < plantGrids.Count; i++) if (plantGrids[i] != null) Destroy(plantGrids[i]);
        for (int i = 0; i < lightPools.Count; i++) if (lightPools[i] != null) Destroy(lightPools[i]);
        for (int i = 0; i < halos.Count; i++) if (halos[i] != null) Destroy(halos[i]);

        lamps.Clear();
        yaws.Clear();
        visuals.Clear();
        plantGrids.Clear();
        lightPools.Clear();
        halos.Clear();
        lights.Clear();
        highlightedLampIndex = -1;

        if (refund && count > 0 && InventorySystem.Instance != null)
            InventorySystem.Instance.AddItem(GameItems.SunLamp, count);
    }

    /// <summary>
    /// Prefab prop_lamp sudah berdiri tegak di atas kedua kakinya pada rotasi (0,0,0),
    /// jadi cukup diputar di sumbu Y.
    /// </summary>
    public static Quaternion LampRotation(float yaw)
    {
        return Quaternion.Euler(0f, yaw, 0f);
    }

    /// <summary>
    /// Posisikan lampu berdiri tegak di tengah sel dengan dasar kaki menempel
    /// rata pada permukaan tanah (tanpa melayang atau tenggelam).
    /// </summary>
    public static void GroundLampTransform(GameObject lamp, Vector3 snappedCell, float yaw)
    {
        if (lamp == null) return;

        float groundY = GridOverlay.SampleGroundHeight(snappedCell, snappedCell.y);
        lamp.transform.position = new Vector3(snappedCell.x, groundY, snappedCell.z);
        lamp.transform.rotation = LampRotation(yaw);

        Renderer[] renderers = lamp.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            if (renderers[i] != null) b.Encapsulate(renderers[i].bounds);

        // Sedikit embed -1 cm agar kedua kaki tetap napak di kontur tanah miring.
        float targetMinY = groundY - 0.01f;
        float deltaY = targetMinY - b.min.y;
        lamp.transform.position += new Vector3(0f, deltaY, 0f);
    }

    static Vector3 GetLampHeadWorldPosition(GameObject lamp, Vector3 fallbackCell)
    {
        if (lamp == null) return fallbackCell + Vector3.up * 0.65f;

        Renderer[] renderers = lamp.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return lamp.transform.position + Vector3.up * 0.65f;

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            if (renderers[i] != null) b.Encapsulate(renderers[i].bounds);

        return new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, 0.62f), b.center.z);
    }

    void BuildLampVisual(GameObject lamp, Vector3 snappedCell, float yaw)
    {
        EnsureMaterials();

        lamp.name = "SunLamp_" + (lamps.Count + 1);
        GroundLampTransform(lamp, snappedCell, yaw);
        Vector3 headPos = GetLampHeadWorldPosition(lamp, snappedCell);

        // Point light ditaruh tepat di atas kepala lampu supaya menyinari sekitar secara lembut.
        GameObject lightObj = new GameObject("LampPointLight");
        lightObj.transform.SetParent(lamp.transform, true);
        lightObj.transform.position = headPos + Vector3.up * 0.25f;

        Light pointLight = lightObj.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = new Color(1f, 0.91f, 0.66f);
        pointLight.intensity = 3.0f;
        pointLight.range = Mathf.Max(11f, radius * 1.4f);
        pointLight.shadows = LightShadows.None;

        // Emisi lembut pada badan lampu agar tampak menyala hangat.
        Renderer[] lampRenderers = lamp.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < lampRenderers.Length; i++)
        {
            if (lampRenderers[i] == null) continue;
            Material material = lampRenderers[i].material;
            if (material == null) continue;
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(0.65f, 0.56f, 0.28f));
            }
        }

        Collider[] colliders = lamp.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;

        GameObject plantGrid = CreatePlantGridObject(visualParent, snappedCell);
        // Sembunyikan grid hijau secara default; muncul hanya saat Sun Lamp diklik di mode isometrik.
        plantGrid.SetActive(false);
        GameObject lightPool = CreateLightPoolObject(visualParent, snappedCell);
        GameObject halo = CreateSoftHalo("LampGlowHalo", headPos, 0.62f, haloMaterial);

        lamps.Add(snappedCell);
        yaws.Add(yaw);
        visuals.Add(lamp);
        plantGrids.Add(plantGrid);
        lightPools.Add(lightPool);
        halos.Add(halo);
        lights.Add(pointLight);
    }

    GameObject CreateSoftHalo(string name, Vector3 worldPosition, float diameter, Material material)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = name;
        sphere.transform.SetParent(visualParent, false);
        sphere.transform.position = worldPosition;
        sphere.transform.localScale = Vector3.one * diameter;

        Collider collider = sphere.GetComponent<Collider>();
        if (collider != null)
        {
            collider.enabled = false;
            Destroy(collider);
        }

        MeshRenderer renderer = sphere.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        return sphere;
    }

    // ------------------------------------------------------------------
    // Indikator Grid Hijau Tipis (sel plantable di sekitar Sun Lamp)
    // ------------------------------------------------------------------
    GameObject CreatePlantGridObject(Transform parent, Vector3 lampCenter)
    {
        GameObject holder = new GameObject("LampPlantGrid", typeof(MeshFilter), typeof(MeshRenderer));
        holder.transform.SetParent(parent, false);
        holder.transform.position = Vector3.zero;

        MeshFilter filter = holder.GetComponent<MeshFilter>();
        filter.sharedMesh = BuildPlantableGridMesh(lampCenter, radius, ResolveCellSize(),
            ResolveAreaSize(), gridLineWidth);

        MeshRenderer renderer = holder.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = plantGridMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return holder;
    }

    void UpdatePlantGridObject(GameObject holder, Vector3 lampCenter)
    {
        if (holder == null) return;
        MeshFilter filter = holder.GetComponent<MeshFilter>();
        if (filter == null) return;

        if (filter.sharedMesh != null) Destroy(filter.sharedMesh);
        filter.sharedMesh = BuildPlantableGridMesh(lampCenter, radius, ResolveCellSize(),
            ResolveAreaSize(), gridLineWidth);
    }

    float ResolveCellSize()
    {
        if (TreeEditController.Instance != null && TreeEditController.Instance.cellSize > 0.1f)
            return TreeEditController.Instance.cellSize;
        return 2f;
    }

    float ResolveAreaSize()
    {
        if (TreeEditController.Instance != null && TreeEditController.Instance.areaSize > 1f)
            return TreeEditController.Instance.areaSize;
        return 48f;
    }

    /// <summary>
    /// Bangun mesh garis hijau tipis mengelilingi tiap sel grid plantable
    /// yang masuk radius Sun Lamp (mengecualikan sel lampu itu sendiri dan
    /// sel di luar area tanam / terlalu dekat bangunan).
    /// </summary>
    public static Mesh BuildPlantableGridMesh(Vector3 lampCenter, float radius, float cellSize,
        float areaSize, float lineWidth)
    {
        float cs = Mathf.Max(0.5f, cellSize);
        float halfExtent = Mathf.Max(cs, areaSize * 0.5f);
        float rSqr = Mathf.Max(0.1f, radius) * Mathf.Max(0.1f, radius);
        float halfCell = cs * 0.5f;
        float w = Mathf.Clamp(lineWidth, 0.015f, halfCell * 0.25f);
        const float lift = 0.075f;

        int minIx = Mathf.FloorToInt((lampCenter.x - radius) / cs);
        int maxIx = Mathf.FloorToInt((lampCenter.x + radius) / cs);
        int minIz = Mathf.FloorToInt((lampCenter.z - radius) / cs);
        int maxIz = Mathf.FloorToInt((lampCenter.z + radius) / cs);

        List<Vector3> verts = new List<Vector3>();
        List<int> tris = new List<int>();

        for (int ix = minIx; ix <= maxIx; ix++)
        {
            float cx = ix * cs + halfCell;
            if (Mathf.Abs(cx) > halfExtent) continue;

            for (int iz = minIz; iz <= maxIz; iz++)
            {
                float cz = iz * cs + halfCell;
                if (Mathf.Abs(cz) > halfExtent) continue;

                float dx = cx - lampCenter.x;
                float dz = cz - lampCenter.z;
                float distSqr = dx * dx + dz * dz;

                // Lewati sel di luar radius dan sel tempat lampu berdiri sendiri.
                if (distSqr > rSqr) continue;
                if (distSqr < 0.25f) continue;

                Vector3 cellWorld = new Vector3(cx, lampCenter.y, cz);
                if (PlacementRules.IsTooCloseToBuilding(cellWorld, cs, out _)) continue;

                float x0 = cx - halfCell;
                float x1 = cx + halfCell;
                float z0 = cz - halfCell;
                float z1 = cz + halfCell;

                float y00 = GridOverlay.SampleGroundHeight(new Vector3(x0, 0f, z0), lampCenter.y) + lift;
                float y01 = GridOverlay.SampleGroundHeight(new Vector3(x0, 0f, z1), lampCenter.y) + lift;
                float y11 = GridOverlay.SampleGroundHeight(new Vector3(x1, 0f, z1), lampCenter.y) + lift;
                float y10 = GridOverlay.SampleGroundHeight(new Vector3(x1, 0f, z0), lampCenter.y) + lift;

                // 4 sisi tipis pembentuk kotak sel (utara, selatan, barat, timur)
                AddBorderStrip(verts, tris, x0, z0, x1, z0 + w, y00, y00, y10, y10);
                AddBorderStrip(verts, tris, x0, z1 - w, x1, z1, y01, y01, y11, y11);
                AddBorderStrip(verts, tris, x0, z0 + w, x0 + w, z1 - w, y00, y01, y01, y00);
                AddBorderStrip(verts, tris, x1 - w, z0 + w, x1, z1 - w, y10, y11, y11, y10);
            }
        }

        Mesh mesh = new Mesh { name = "SunLamp_PlantableGrid" };
        mesh.hideFlags = HideFlags.DontSave;
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void AddBorderStrip(List<Vector3> verts, List<int> tris,
        float x0, float z0, float x1, float z1,
        float y00, float y01, float y11, float y10)
    {
        int i = verts.Count;
        verts.Add(new Vector3(x0, y00, z0));
        verts.Add(new Vector3(x0, y01, z1));
        verts.Add(new Vector3(x1, y11, z1));
        verts.Add(new Vector3(x1, y10, z0));

        // Winding CW dilihat dari +Y => normal +Y
        tris.Add(i);
        tris.Add(i + 1);
        tris.Add(i + 2);
        tris.Add(i);
        tris.Add(i + 2);
        tris.Add(i + 3);
    }

    // ------------------------------------------------------------------
    // Soft Radial Ground Light Pool (cahaya hangat lembut di tanah)
    // ------------------------------------------------------------------
    GameObject CreateLightPoolObject(Transform parent, Vector3 lampCenter)
    {
        GameObject holder = new GameObject("LampLightPool", typeof(MeshFilter), typeof(MeshRenderer));
        holder.transform.SetParent(parent, false);
        holder.transform.position = Vector3.zero;

        MeshFilter filter = holder.GetComponent<MeshFilter>();
        filter.sharedMesh = BuildLightPoolMesh(lampCenter, radius, 12);

        MeshRenderer renderer = holder.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = lightPoolMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return holder;
    }

    void UpdateLightPoolObject(GameObject holder, Vector3 lampCenter)
    {
        if (holder == null) return;
        MeshFilter filter = holder.GetComponent<MeshFilter>();
        if (filter == null) return;

        if (filter.sharedMesh != null) Destroy(filter.sharedMesh);
        filter.sharedMesh = BuildLightPoolMesh(lampCenter, radius, 12);
    }

    static Mesh BuildLightPoolMesh(Vector3 center, float radius, int gridResolution)
    {
        int res = Mathf.Max(4, gridResolution);
        int row = res + 1;
        Vector3[] verts = new Vector3[row * row];
        Vector2[] uvs = new Vector2[row * row];
        int[] tris = new int[res * res * 6];
        const float lift = 0.055f;

        for (int gz = 0; gz <= res; gz++)
        {
            float vz = gz / (float)res;
            float wz = center.z + (vz * 2f - 1f) * radius;
            for (int gx = 0; gx <= res; gx++)
            {
                float vx = gx / (float)res;
                float wx = center.x + (vx * 2f - 1f) * radius;
                float wy = GridOverlay.SampleGroundHeight(new Vector3(wx, 0f, wz), center.y) + lift;

                int idx = gz * row + gx;
                verts[idx] = new Vector3(wx, wy, wz);
                uvs[idx] = new Vector2(vx, vz);
            }
        }

        int t = 0;
        for (int gz = 0; gz < res; gz++)
        {
            for (int gx = 0; gx < res; gx++)
            {
                int a = gz * row + gx;
                int b = (gz + 1) * row + gx;
                int c = (gz + 1) * row + gx + 1;
                int d = gz * row + gx + 1;

                tris[t++] = a;
                tris[t++] = b;
                tris[t++] = c;
                tris[t++] = a;
                tris[t++] = c;
                tris[t++] = d;
            }
        }

        Mesh mesh = new Mesh { name = "SunLamp_LightPool" };
        mesh.hideFlags = HideFlags.DontSave;
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Texture2D CreateRadialTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };

        Color[] pixels = new Color[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                // Falloff halus (smoothstep^1.6) dari pusat terang lembut ke tepi transparan.
                float fade = 1f - d * d * (3f - 2f * d);
                float alpha = Mathf.Pow(Mathf.Clamp01(fade), 1.6f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, false);
        return tex;
    }

    static Material CreatePlantGridMaterial(Color color)
    {
        Material material = GridOverlay.CreateMaterial(color);
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)CullMode.Off);
        material.renderQueue = 3110;
        return material;
    }

    static Material CreateLightPoolMaterial(Color color, Texture2D radialTex)
    {
        Material material = GridOverlay.CreateMaterial(color);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", radialTex);
        material.mainTexture = radialTex;
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)CullMode.Off);
        material.renderQueue = 3090;
        return material;
    }

    static Material CreateHaloMaterial()
    {
        Shader shader = Shader.Find("GreenGatekeeper/UnlitNoFogTransparent");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return null;

        Material material = new Material(shader);
        material.hideFlags = HideFlags.DontSave;
        Color color = new Color(1f, 0.90f, 0.58f, 0.18f);
        SetMaterialColor(material, color);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = 3100;
        return material;
    }

    static void SetMaterialColor(Material material, Color color)
    {
        if (material == null) return;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        material.color = color;
    }

    int FindLamp(Vector3 snappedCell)
    {
        // Toleransi 0.5m (di dalam sel 2x2m) untuk mencegah duplikasi karena selisih presisi.
        return FindLampNear(snappedCell, 0.5f);
    }

    int FindLampNear(Vector3 worldPoint, float maxDistance)
    {
        float bestSqr = maxDistance * maxDistance;
        int best = -1;
        for (int i = 0; i < lamps.Count; i++)
        {
            Vector3 delta = lamps[i] - worldPoint;
            delta.y = 0f;
            float sqr = delta.sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = i;
            }
        }

        return best;
    }
}
