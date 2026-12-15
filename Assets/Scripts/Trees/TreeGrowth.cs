using System.Collections;
using UnityEngine;

public enum TreeCareType
{
    Fertilizer,
    Water,
    Lamp
}

public struct TreeCareResult
{
    public bool success;
    public string message;

    public TreeCareResult(bool success, string message)
    {
        this.success = success;
        this.message = message;
    }
}

/// <summary>
/// [General] Pertumbuhan pohon tanam sesuai GDD:
/// Tunas (siram, 30 detik) -> Peninggian (siram, 15 detik) -> Penebalan (dewasa).
/// Satu-satunya syarat tumbuh adalah disiram memakai Penyiram (alat permanen).
/// Lama tiap tahap diatur di <see cref="stageDurations"/>.
/// Pupuk opsional: mempercepat 30% dan menambah HP maksimum 25%, hanya untuk
/// pohon yang belum dewasa. Lampu matahari bukan lagi perawatan — ia dipasang
/// di grid saat edit mode dan menentukan sel mana yang boleh ditanami.
/// Setelah dewasa, pohon otomatis menghasilkan komoditas tiap <see cref="commodityInterval"/> detik.
/// Komponen ini HANYA ada di pohon yang ditanam player. Pohon hutan / defense
/// tidak punya komponen ini dan dianggap sudah dewasa.
/// </summary>
[DisallowMultipleComponent]
public class TreeGrowth : MonoBehaviour
{
    public const int MatureStage = 2;

    // Pupuk: durasi tahap x0.7 dan HP maks +25%.
    public const float FertilizerSpeedFactor = 0.70f;
    public const float FertilizerHealthFactor = 1.25f;
    public const float ImmunityDuration = 90f;
    /// <summary>Detik tanpa air / cahaya sebelum pohon yang tumbuh membusuk.</summary>
    public const float NeglectLimit = 180f;
    public const float ContagionInterval = 30f;
    public const float ContagionRadius = 3f;

    [Header("Busuk")]
    public float neglectTimer;
    internal float contagionTimer;

    public bool IsRotten => tree != null && tree.rotten;

    [Header("Data")]
    public TreeDurability tree;
    public TreeVariant variant;

    [Header("Progress")]
    public int stageIndex;
    [Tooltip("Lama tumbuh (detik) setelah disiram: Tunas, Peninggian.")]
    public float[] stageDurations = { 24f, 26f };
    public float stageTimer;

    [Header("Perawatan tahap ini")]
    public bool fertilizerApplied;
    public bool waterApplied;

    [System.Obsolete("Lampu sekarang dipasang di grid, bukan dipakai saat rawat.")]
    public bool lampApplied;

    [Header("Hasil pohon dewasa")]
    [Tooltip("Pohon dewasa otomatis menambah 1 komoditas ke inventory tiap sekian detik.")]
    public float commodityInterval = 75f;

    [Tooltip("Timer internal, jangan diubah manual.")]
    public float commodityTimer;
    public const float HarvestInterval = 90f;
    internal float harvestTimer;
    internal bool CanProduce => IsMature && tree != null && tree.IsAlive && !IsRotten &&
                       variant != null && !string.IsNullOrEmpty(variant.commodityItemId);
    public bool HarvestReady => CanProduce && variant.HarvestItem.Id != null && harvestTimer >= HarvestInterval;

    [Tooltip("Tinggi teks popup hasil panen di atas pohon.")]
    public float popupHeight = 7.4f;

    [Header("Visual")]
    public float[] stageScales = { 0.45f, 0.72f, 1f };
    public float[] stageHealthRatio = { 0.35f, 0.65f, 1f };
    public float labelHeight = 6.4f;

    public string[] stageNames = { "Tunas", "Peninggian", "Penebalan" };

    TMPro.TextMeshPro label;
    GameObject labelObject;
    SpriteRenderer waterIcon;
    SpriteRenderer harvestMarker;
    float nextLabelRefresh;
    float matureAt = -1f;
    float baseMaxHealth;
    float unshadedMaxHealth;

    public float SaveHealthRatio => unshadedMaxHealth > 0f
        ? tree.HealthRatio * tree.maxHealth / unshadedMaxHealth
        : tree.HealthRatio;

    bool HasSunLamp => SunLampPlacer.Instance != null &&
                       SunLampPlacer.Instance.IsIlluminated(transform.position);

    void ApplyHealthLimit(bool illuminated, bool refill = false)
    {
        if (unshadedMaxHealth <= 0f) return;
        float limit = Mathf.Max(1f, unshadedMaxHealth * (illuminated ? 1f : 0.7f));
        if (refill || tree.maxHealth != limit)
            tree.SetMaxHealth(limit, refill);
    }

    public bool IsMature => stageIndex >= MatureStage;
    public bool IsGrowing => waterApplied && !IsMature;
    public bool CareComplete => waterApplied;

    /// <summary>Durasi tahap setelah memperhitungkan pupuk.</summary>
    public float EffectiveStageDuration =>
        stageDurations[Mathf.Clamp(stageIndex, 0, stageDurations.Length - 1)] *
        (fertilizerApplied ? FertilizerSpeedFactor : 1f);

    public string StageName
    {
        get
        {
            int index = Mathf.Clamp(stageIndex, 0, stageNames.Length - 1);
            return stageNames[index];
        }
    }

    public float RemainingTime => IsGrowing
        ? Mathf.Max(0f, EffectiveStageDuration - stageTimer)
        : EffectiveStageDuration;

    void Update()
    {
        if (tree == null) return;

        if (!tree.IsAlive)
        {
            DestroyLabel();
            return;
        }

        // Edit mode menghentikan waktu: tumbuh dan panen ikut berhenti.
        if (PestDefenseGame.Instance != null && PestDefenseGame.Instance.EditMode) return;

        bool illuminated = HasSunLamp;
        ApplyHealthLimit(illuminated);

        if (tree.rotten)
        {
            SpreadRot();
            if (Time.unscaledTime >= nextLabelRefresh) RefreshLabel();
            return;
        }

        // Diabaikan (tidak disiram saat tumbuh) -> lama-lama busuk.
        if (!IsMature && !waterApplied)
        {
            neglectTimer += Time.deltaTime * (illuminated ? 1f : 2f);
            if (neglectTimer >= NeglectLimit)
            {
                Rot();
                return;
            }
        }
        else neglectTimer = 0f;

        if (IsMature)
        {
            // Label pohon dewasa hanya bertahan selama imun, atau sesaat setelah dewasa.
            if (tree.IsImmune)
            {
                CreateLabel();
                RefreshLabel();
            }
            else if (labelObject != null && Time.time - matureAt > 4f)
                DestroyLabel();

            TickCommodity();
            if (CanProduce && harvestTimer < HarvestInterval)
                harvestTimer = Mathf.Min(HarvestInterval, harvestTimer + Time.deltaTime);
            return;
        }

        if (IsGrowing)
        {
            stageTimer += Time.deltaTime;
            if (stageTimer >= EffectiveStageDuration)
                AdvanceStage();
        }

        if (labelObject != null && Time.unscaledTime >= nextLabelRefresh)
        {
            nextLabelRefresh = Time.unscaledTime + 0.15f;
            RefreshLabel();
        }
    }

    void LateUpdate()
    {
        if (tree == null) return;
        UpdateHarvestMarker();
        if (labelObject == null) return;
        float bob = (!IsMature && !waterApplied) || IsRotten
            ? Mathf.Sin(Time.unscaledTime * 3.8f) * 0.16f
            : 0f;
        labelObject.transform.position = tree.transform.position + Vector3.up * (labelHeight + bob);
    }

    void UpdateHarvestMarker()
    {
        if (!HarvestReady)
        {
            if (harvestMarker != null) harvestMarker.enabled = false;
            return;
        }
        Camera camera = Camera.main;
        if (camera == null) return;

        if (harvestMarker == null)
        {
            TreeCarePanel panel = TreeCarePanel.Instance;
            if (panel == null || panel.harvestMarkerSprite == null) return;
            GameObject marker = new GameObject("HarvestReady");
            marker.transform.SetParent(transform, false);
            harvestMarker = marker.AddComponent<SpriteRenderer>();
            harvestMarker.sprite = panel.harvestMarkerSprite;
            harvestMarker.sortingOrder = 8;
            marker.transform.localScale = Vector3.one * 0.12f;
        }
        harvestMarker.enabled = true;
        harvestMarker.transform.SetPositionAndRotation(
            transform.position + Vector3.up * (labelHeight + 0.5f), camera.transform.rotation);
    }

    public TreeCareResult Harvest()
    {
        if (!HarvestReady) return new TreeCareResult(false, "Harvest is not ready.");
        var harvest = variant.HarvestItem;
        InventorySystem inventory = InventorySystem.Instance;
        if (inventory == null || !inventory.AddItem(harvest.Id))
            return new TreeCareResult(false, "Inventory full. Harvest is still ready.");

        harvestTimer = 0f;
        AudioManager.Play(AudioManager.PickupItem, 0.65f);
        return new TreeCareResult(true, "Harvested 1 " + harvest.Name + ".");
    }

    /// <summary>Dipanggil TreeEditController tepat setelah pohon dibuat.</summary>
    public void Initialize(TreeDurability owner, TreeVariant treeVariant)
    {
        tree = owner;
        variant = treeVariant;

        stageIndex = 0;
        stageTimer = 0f;
        fertilizerApplied = false;
        waterApplied = false;
        matureAt = -1f;
        baseMaxHealth = variant != null && variant.maxHealth > 0f
            ? variant.maxHealth
            : (tree != null ? tree.maxHealth : 150f);

        ApplyStageVisuals();
        CreateLabel();
        RefreshLabel();
    }

    /// <summary>Dipanggil SaveLoader setelah Initialize untuk memulihkan progres tumbuh.</summary>
    public void RestoreState(int savedStage, float savedTimer, bool watered, bool fertilized,
        float savedHealthRatio)
    {
        stageIndex = Mathf.Clamp(savedStage, 0, MatureStage);
        stageTimer = Mathf.Max(0f, savedTimer);
        fertilizerApplied = fertilized && stageIndex < MatureStage;
        waterApplied = watered && stageIndex < MatureStage;

        baseMaxHealth = variant != null && variant.maxHealth > 0f
            ? variant.maxHealth
            : (tree != null ? tree.maxHealth : 150f);

        ApplyStageVisuals();

        if (fertilizerApplied && tree != null)
        {
            unshadedMaxHealth = baseMaxHealth * FertilizerHealthFactor;
            ApplyHealthLimit(HasSunLamp, true);
        }

        if (IsMature)
        {
            // Jangan biarkan label "Pohon Dewasa" menumpuk lama setelah load.
            matureAt = Time.time - 5f;
            commodityTimer = 0f;
            DestroyLabel();
        }
        else
        {
            RefreshLabel();
        }

        if (tree != null && savedHealthRatio > 0f && savedHealthRatio < 1f)
            tree.RestoreHealth(Mathf.Clamp01(savedHealthRatio *
                (unshadedMaxHealth > 0f ? unshadedMaxHealth : tree.maxHealth) / tree.maxHealth));
    }

    public static event System.Action<TreeGrowth, TreeCareType> OnTreeCared;

    // ------------------------------------------------------------------
    // Perawatan
    // ------------------------------------------------------------------
    public TreeCareResult ApplyCare(TreeCareType type)
    {
        if (tree == null || !tree.IsAlive)
            return new TreeCareResult(false, "Pohon sudah tidak ada.");

        if (tree.rotten)
            return new TreeCareResult(false, "Pohon busuk. Tebang supaya tidak menular.");

        if (IsMature && type != TreeCareType.Fertilizer)
            return new TreeCareResult(false, "Pohon sudah dewasa. Tidak perlu disiram.");

        InventorySystem inventory = InventorySystem.Instance;

        switch (type)
        {
            case TreeCareType.Fertilizer:
                if (tree.IsImmune)
                    return new TreeCareResult(false, "Pohon masih kebal hama " +
                        Mathf.CeilToInt(tree.immuneTimer) + " detik.");
                if (inventory == null || inventory.CountItem(GameItems.Fertilizer) <= 0)
                    return new TreeCareResult(false, "Pupuk habis. Buat pupuk di dekomposer.");
                if (!inventory.RemoveItem(GameItems.Fertilizer, 1))
                    return new TreeCareResult(false, "Pupuk gagal dipakai.");

                tree.immuneTimer = ImmunityDuration;
                string immune = "Pupuk dipakai: kebal hama " +
                    Mathf.RoundToInt(ImmunityDuration) + " detik.";

                if (IsMature)
                {
                    CreateLabel();
                    RefreshLabel();
                    OnTreeCared?.Invoke(this, TreeCareType.Fertilizer);
                    return new TreeCareResult(true, immune);
                }

                fertilizerApplied = true;
                unshadedMaxHealth = baseMaxHealth * FertilizerHealthFactor;
                ApplyHealthLimit(HasSunLamp, true);
                RefreshLabel();
                OnTreeCared?.Invoke(this, TreeCareType.Fertilizer);
                return new TreeCareResult(true, immune + " Tumbuh 30% lebih cepat, " +
                    "HP maks +25%." + (waterApplied
                        ? " Sisa " + Mathf.CeilToInt(RemainingTime) + " detik."
                        : " Siram dengan Penyiram untuk mulai tumbuh."));

            case TreeCareType.Water:
                if (waterApplied)
                    return new TreeCareResult(false, "Pohon sudah disiram dan sedang tumbuh.");
                if (inventory == null || inventory.CountItem(GameItems.WateringCan) <= 0)
                    return new TreeCareResult(false, "Butuh Penyiram (watering can) di inventory.");

                WateringCanSupply supply = WateringCanSupply.Ensure();
                if (supply == null)
                    return new TreeCareResult(false, "Persediaan air Penyiram tidak ditemukan.");
                if (!supply.HasWater)
                    return new TreeCareResult(false,
                        "Air Penyiram habis. Isi ulang dengan men-tap kolam.");
                if (!supply.Consume(1))
                    return new TreeCareResult(false,
                        "Air Penyiram habis. Isi ulang dengan men-tap kolam.");

                if (!waterApplied) stageTimer = 0f;
                waterApplied = true;
                neglectTimer = 0f;
                RefreshLabel();
                OnTreeCared?.Invoke(this, TreeCareType.Water);
                return new TreeCareResult(true, StageName + " disiram! Tumbuh dalam " +
                    Mathf.RoundToInt(EffectiveStageDuration) + " detik. Air tersisa " +
                    supply.Label + ".");

            case TreeCareType.Lamp:
                return new TreeCareResult(false,
                    "Lampu Matahari dipasang di grid saat edit mode, bukan dipakai di sini.");
        }

        RefreshLabel();
        return new TreeCareResult(true, CareSummary());
    }

    // ------------------------------------------------------------------
    // Busuk
    // ------------------------------------------------------------------
    /// <summary>Pohon menjadi busuk: berhenti tumbuh, menular, harus ditebang.</summary>
    public void Rot()
    {
        if (tree == null || !tree.IsAlive || tree.rotten) return;

        tree.rotten = true;
        waterApplied = false;
        contagionTimer = 0f;
        harvestTimer = 0f;

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
        {
            if (tree.healthBarRoot != null && part.transform.IsChildOf(tree.healthBarRoot.transform))
                continue;

            part.GetPropertyBlock(block);
            block.SetColor("_BaseColor", new Color(0.42f, 0.28f, 0.16f));
            part.SetPropertyBlock(block);
        }

        CreateLabel();
        RefreshLabel();

        if (TreeEditController.Instance != null)
            TreeEditController.Instance.ShowHint("Ada pohon busuk! Tap untuk menebang.", 3f);
    }

    // Menulari pohon sehat terdekat. Pohon yang sedang imun (pupuk) tahan.
    void SpreadRot()
    {
        contagionTimer += Time.deltaTime;
        if (contagionTimer < ContagionInterval) return;
        contagionTimer = 0f;

        TreeGrowth victim = null;
        float best = ContagionRadius * ContagionRadius;
        if (PestDefenseGame.Instance != null)
        {
            var trees = PestDefenseGame.Instance.AllTrees;
            for (int i = 0; i < trees.Count; i++)
            {
                TreeDurability td = trees[i];
                if (td == null || !td.IsAlive || td.rotten || td.IsImmune) continue;
                if (!td.TryGetComponent<TreeGrowth>(out var other) || other == this) continue;
                float distance = HorizontalDistanceSquared(other.transform.position, transform.position);
                if (distance <= best) { best = distance; victim = other; }
            }
        }
        else
        {
            foreach (TreeGrowth other in FindObjectsByType<TreeGrowth>(FindObjectsSortMode.None))
            {
                if (other == this || other.tree == null || !other.tree.IsAlive) continue;
                if (other.tree.rotten || other.tree.IsImmune) continue;

                float distance = HorizontalDistanceSquared(other.transform.position, transform.position);
                if (distance > best) continue;

                best = distance;
                victim = other;
            }
        }

        if (victim != null) victim.Rot();
    }

    static float HorizontalDistanceSquared(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x;
        float z = a.z - b.z;
        return x * x + z * z;
    }

    /// <summary>Tebang pohon busuk: dapat Kayu Busuk dan Ranting untuk dekomposer.</summary>
    public string Cut()
    {
        if (!IsRotten) return "Hanya pohon busuk yang perlu ditebang.";

        InventorySystem inventory = InventorySystem.Instance;
        if (inventory == null || !inventory.AddItem(GameItems.RottenWood, 1))
        {
            AudioManager.PlayError();
            return "Inventory penuh. Pohon belum ditebang.";
        }

        bool twig = inventory.AddItem(GameItems.Twig, 1);
        AudioManager.Play(AudioManager.TreeChop, 0.85f);

        if (PestDefenseGame.Instance != null) PestDefenseGame.Instance.UnregisterTree(tree);
        tree.rotten = true;
        gameObject.SetActive(false);
        Destroy(gameObject);

        return "Pohon busuk ditebang: +1 Kayu Busuk" + (twig ? ", +1 Ranting." : ".");
    }

    /// <summary>Hujan menyiram pohon yang sedang menunggu air.</summary>
    public void WaterByRain()
    {
        if (tree == null || !tree.IsAlive || tree.rotten || IsMature || waterApplied) return;

        stageTimer = 0f;
        waterApplied = true;
        neglectTimer = 0f;
        RefreshLabel();
    }

    string CareSummary()
    {
        string water = waterApplied ? "Air:OK" : "Air:perlu disiram";
        string fertilizer = fertilizerApplied ? "Pupuk:OK (+30% cepat, +25% HP)" : "Pupuk:opsional";
        return StageName + "  " + water + "  " + fertilizer;
    }

    // ------------------------------------------------------------------
    // Tahap berikutnya
    // ------------------------------------------------------------------
    void AdvanceStage()
    {
        stageIndex = Mathf.Min(MatureStage, stageIndex + 1);
        stageTimer = 0f;
        fertilizerApplied = false;
        waterApplied = false;

        // Bonus pupuk tidak menumpuk antar tahap; ApplyStageVisuals mengembalikan
        // HP maksimum ke nilai dasar tahap ini.
        ApplyStageVisuals();
        AudioManager.Play(AudioManager.TreeGrow, IsMature ? 0.82f : 0.68f, 0.04f, 0.25f);

        if (IsMature)
        {
            matureAt = Time.time;
            commodityTimer = 0f;

            if (label != null) label.text = "Pohon Dewasa";

            if (TreeEditController.Instance != null)
            {
                string hasil = variant != null && !string.IsNullOrEmpty(variant.commodityName)
                    ? variant.commodityName
                    : "komoditas";

                TreeEditController.Instance.ShowHint("Pohon dewasa! Menghasilkan " + hasil +
                    " tiap " + Mathf.RoundToInt(commodityInterval) + " detik.", 3f);
            }

            return;
        }

        RefreshLabel();

        if (TreeEditController.Instance != null)
            TreeEditController.Instance.ShowHint("Tumbuh menjadi " + StageName + ". Siram lagi dengan Penyiram (pupuk opsional).", 3f);
    }

    void ApplyStageVisuals()
    {
        TreeModelStages modelStages = GetComponent<TreeModelStages>();

        if (modelStages != null && modelStages.IsReady)
        {
            // Model 3D: tiap tahap memakai ukuran mesh sendiri, jadi tidak perlu
            // menskalakan root secara berlebihan.
            modelStages.SetStage(stageIndex);
            transform.localScale = Vector3.one * modelStages.rootScale;

            float height = modelStages.HeightFor(stageIndex);
            if (tree != null && tree.healthBarRoot != null)
                tree.healthBarRoot.transform.localPosition = new Vector3(0f, height + 0.7f, 0f);

            labelHeight = height + 1.1f;

            // Collider mengikuti tinggi tahap, supaya bibit tidak menghalangi tap
            // dan peluru setinggi pohon dewasa. Rumus radius sama dengan TreeFactory.
            CapsuleCollider capsule = GetComponent<CapsuleCollider>();
            if (capsule != null)
            {
                capsule.radius = TreeFactory.ModelColliderRadius(height);
                capsule.height = Mathf.Max(1f, height);
                capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
            }
        }
        else
        {
            int index = Mathf.Clamp(stageIndex, 0, stageScales.Length - 1);
            float scale = stageScales[index];
            transform.localScale = Vector3.one * Mathf.Max(0.1f, scale);
        }

        if (tree != null && variant != null)
        {
            float ratio = stageHealthRatio[Mathf.Clamp(stageIndex, 0, stageHealthRatio.Length - 1)];
            unshadedMaxHealth = variant.maxHealth * ratio;
            ApplyHealthLimit(HasSunLamp, true);
        }
    }

    // ------------------------------------------------------------------
    // Hasil panen otomatis (pohon dewasa)
    // ------------------------------------------------------------------
    void TickCommodity()
    {
        if (variant == null || string.IsNullOrEmpty(variant.commodityItemId)) return;

        float interval = Mathf.Max(1f, commodityInterval);
        commodityTimer += Time.deltaTime;
        if (commodityTimer < interval) return;

        InventorySystem inventory = InventorySystem.Instance;
        if (inventory == null)
        {
            commodityTimer = 0f;
            return;
        }

        if (!inventory.AddItem(variant.commodityItemId, 1))
        {
            commodityTimer = 0f;
            SpawnPopup("Inventory penuh", new Color(1f, 0.68f, 0.55f));
            return;
        }

        commodityTimer = 0f;
        AudioManager.Play(AudioManager.PickupItem, 0.45f, 0.08f, 0.35f);

        string label = string.IsNullOrEmpty(variant.commodityName)
            ? variant.commodityItemId
            : variant.commodityName;

        SpawnPopup("+1 " + label, new Color(1f, 0.9f, 0.45f));
    }

    void SpawnPopup(string message, Color color)
    {
        if (tree == null) return;

        var text = WorldTextView.Spawn("GainPopup", tree.transform.parent,
            tree.transform.position + Vector3.up * popupHeight);
        if (text == null) return;
        GameObject popup = text.gameObject;
        text.text = message;
        text.color = color;

        MeshRenderer renderer = popup.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = 7;
        }

        StartCoroutine(AnimatePopup(popup, text));
    }

    IEnumerator AnimatePopup(GameObject popup, TMPro.TMP_Text text)
    {
        const float duration = 1.6f;
        float time = 0f;
        Vector3 start = popup != null ? popup.transform.position : Vector3.zero;
        Color baseColor = text != null ? text.color : Color.white;

        while (time < duration && popup != null)
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);

            popup.transform.position = start + Vector3.up * (1.1f * t);
            if (text != null)
                text.color = new Color(baseColor.r, baseColor.g, baseColor.b, 1f - t);

            yield return null;
        }

        if (popup != null) Destroy(popup);
    }

    // ------------------------------------------------------------------
    // Label dunia
    // ------------------------------------------------------------------
    void CreateLabel()
    {
        if (labelObject != null) return;

        label = WorldTextView.Spawn("GrowthLabel", tree.transform.parent,
            tree.transform.position + Vector3.up * labelHeight);
        if (label == null) return;
        labelObject = label.gameObject;
        waterIcon = label.GetComponentInChildren<SpriteRenderer>(true);
        label.text = StageName;
        label.color = new Color(0.78f, 1f, 0.82f);

        MeshRenderer renderer = labelObject.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = 6;
        }

    }

    void RefreshLabel()
    {
        if (label == null) return;

        bool thirsty = !IsRotten && !IsMature && !waterApplied;
        label.enabled = !thirsty;
        if (waterIcon != null) waterIcon.enabled = thirsty;

        if (IsRotten)
        {
            label.text = "[TAP TO CUT]\nROTTEN TREE!";
            label.color = new Color(1f, 0.48f, 0.22f);
            return;
        }

        if (IsMature)
        {
            label.text = "Mature Tree";
            label.color = new Color(1f, 0.92f, 0.45f);
        }
        else if (IsGrowing)
        {
            label.text = StageName + "  (" + Mathf.CeilToInt(RemainingTime) + "s)";
            label.color = new Color(0.72f, 0.92f, 1f);
        }

        if (tree != null && tree.IsImmune)
        {
            label.text += "  [IMMUNE " + Mathf.CeilToInt(tree.immuneTimer) + "s]";
        }
    }

    void DestroyLabel()
    {
        if (labelObject != null) Destroy(labelObject);
        labelObject = null;
        label = null;
        waterIcon = null;
    }

    void OnDestroy()
    {
        DestroyLabel();
    }
}
