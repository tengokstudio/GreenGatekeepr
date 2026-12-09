using UnityEngine;

/// <summary>
/// [UI] Menyiapkan latar dunia Main Menu dari save: pohon dewasa hidup tampil
/// pada posisi aslinya, kabut polusi dan mist tanah mengikuti progress save.
/// Pohon hiasan diorama disembunyikan supaya jumlah pohon menu tidak menipu.
/// </summary>
[DisallowMultipleComponent]
public class MenuWorldPreview : MonoBehaviour
{
    [Header("Kabut")]
    [SerializeField] PollutionFogController pollution;

    [Tooltip("Jumlah pohon dewasa hidup yang membuat kabut menu hilang total.")]
    [SerializeField, Min(1)] int clearAtTrees = 50;

    [Header("Diorama")]
    [Tooltip("Pohon hiasan yang diganti pohon dari save.")]
    [SerializeField] GameObject[] decorativeTrees;
    [SerializeField] Renderer[] groundMist;
    [Tooltip("Pusat kabut tanah (XZ). Harus sama dengan posisi objek Ground Mist.")]
    [SerializeField] Vector2 mistCenter = new Vector2(0f, -22.89f);

    static readonly int CenterId = Shader.PropertyToID("_Center");
    static readonly int OpacityId = Shader.PropertyToID("_Opacity");

    Material mistMaterial;
    float baseMistOpacity = 0.42f;
    float lastMistProgress = -1f;

    void Awake()
    {
        HideDecorations();

        SaveData data = SaveSystem.Peek();
        int mature = SpawnSavedTrees(data);

        if (pollution == null) pollution = FindFirstObjectByType<PollutionFogController>();
        if (pollution != null) pollution.SetManualTreeCount(mature, clearAtTrees);

        SetupMist();
    }

    void Update()
    {
        if (mistMaterial == null) return;

        float progress = pollution != null ? pollution.Progress : 0f;
        if (Mathf.Abs(progress - lastMistProgress) < 0.001f) return;

        lastMistProgress = progress;
        mistMaterial.SetFloat(OpacityId, baseMistOpacity * (1f - progress));
    }

    void OnDestroy()
    {
        if (mistMaterial != null) Destroy(mistMaterial);
    }

    void HideDecorations()
    {
        if (decorativeTrees == null) return;

        for (int i = 0; i < decorativeTrees.Length; i++)
            if (decorativeTrees[i] != null) decorativeTrees[i].SetActive(false);
    }

    /// <summary>Tampilkan pohon save di posisi aslinya. Mengembalikan jumlah pohon dewasa hidup.</summary>
    int SpawnSavedTrees(SaveData data)
    {
        if (data == null || data.plantedTrees == null || data.plantedTrees.Count == 0) return 0;

        TreeVariant[] variants = TreeVariant.CreateDefaults();
        Transform root = new GameObject("Saved Trees").transform;
        root.SetParent(transform, false);

        int mature = 0;
        for (int i = 0; i < data.plantedTrees.Count; i++)
        {
            TreeSave saved = data.plantedTrees[i];
            if (saved == null || string.IsNullOrEmpty(saved.variantId)) continue;

            if (IsMatureAlive(saved)) mature++;

            TreeVariant variant = FindVariant(variants, saved.variantId);
            string family = variant != null ? variant.ResolveModelFamily() : "pohon";
            GameObject prefab = ModelLibrary.Load(ModelLibrary.TreeKey(family, saved.stage + 1));
            if (prefab == null) continue;

            GameObject tree = Instantiate(prefab, root);
            tree.name = saved.variantId + "_Preview";
            tree.transform.localPosition = new Vector3(saved.x, saved.y, saved.z);
            tree.transform.localRotation = Quaternion.Euler(0f, saved.yaw, 0f);

            // Preview tidak ikut gameplay: tanpa collider, health bar, atau skrip pohon.
            Collider[] colliders = tree.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < colliders.Length; c++) Destroy(colliders[c]);
        }

        return mature;
    }

    /// <summary>Bibit, pohon remaja, dan pohon mati tidak dihitung.</summary>
    static bool IsMatureAlive(TreeSave saved)
    {
        return !saved.rotten && saved.healthRatio > 0f && saved.stage >= TreeGrowth.MatureStage;
    }

    static TreeVariant FindVariant(TreeVariant[] variants, string id)
    {
        for (int i = 0; i < variants.Length; i++)
            if (variants[i] != null && variants[i].id == id) return variants[i];

        return null;
    }

    void SetupMist()
    {
        if (groundMist == null || groundMist.Length == 0) return;

        Material source = groundMist[0] != null ? groundMist[0].sharedMaterial : null;
        if (source == null) return;

        if (source.HasProperty(OpacityId)) baseMistOpacity = source.GetFloat(OpacityId);

        mistMaterial = new Material(source);
        mistMaterial.SetVector(CenterId, new Vector4(mistCenter.x, mistCenter.y, 0f, 0f));

        for (int i = 0; i < groundMist.Length; i++)
            if (groundMist[i] != null) groundMist[i].sharedMaterial = mistMaterial;

        lastMistProgress = pollution != null ? pollution.Progress : 0f;
        mistMaterial.SetFloat(OpacityId, baseMistOpacity * (1f - lastMistProgress));
    }
}
