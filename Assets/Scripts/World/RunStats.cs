using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [General] Statistik satu run: total pohon tanam (net), jumlah per jenis,
/// hama yang dibasmi, dan pohon yang hancur karena hama.
///
/// "Net" artinya pohon yang dihapus manual di edit mode (bibit dikembalikan)
/// ikut dikurangi. Pohon yang dimakan hama tetap dihitung pernah ditanam,
/// dan dicatat terpisah di <see cref="treesDestroyedByPests"/>.
/// </summary>
[DisallowMultipleComponent]
public class RunStats : MonoBehaviour
{
    public static RunStats Instance { get; private set; }

    [Serializable]
    public class SpeciesCount
    {
        public string variantId;
        public string displayName;
        public int count;

        public SpeciesCount() { }

        public SpeciesCount(string id, string name, int amount)
        {
            variantId = id;
            displayName = name;
            count = amount;
        }
    }

    [Header("Statistik (jangan diubah manual)")]
    public int plantedTotal;
    public int pestsKilled;
    public int treesDestroyedByPests;

    [Tooltip("Jumlah pohon tanam per jenis. Diisi otomatis dari TreeCatalog.")]
    public List<SpeciesCount> species = new List<SpeciesCount>();

    void Awake()
    {
        Instance = this;
        EnsureSpeciesFromCatalog();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Isi daftar jenis pohon dari katalog supaya panel tetap menampilkan 0.</summary>
    public void EnsureSpeciesFromCatalog()
    {
        TreeCatalog catalog = FindFirstObjectByType<TreeCatalog>();
        if (catalog == null) return;
        catalog.EnsureDefaults();

        for (int i = 0; i < catalog.variants.Length; i++)
        {
            TreeVariant variant = catalog.variants[i];
            if (variant == null || string.IsNullOrEmpty(variant.id)) continue;

            SpeciesCount existing = FindSpecies(variant.id);
            if (existing == null)
                species.Add(new SpeciesCount(variant.id, variant.displayName, 0));
            else existing.displayName = variant.displayName;
        }
    }

    public void RegisterPlant(TreeVariant variant)
    {
        if (variant == null) return;

        plantedTotal = Mathf.Max(0, plantedTotal + 1);
        SpeciesCount entry = FindSpecies(variant.id);
        if (entry == null)
        {
            entry = new SpeciesCount(variant.id, variant.displayName, 0);
            species.Add(entry);
        }

        entry.count = Mathf.Max(0, entry.count + 1);
    }

    /// <summary>Pohon tanam dihapus manual (bibit dikembalikan) -> kurangi statistik net.</summary>
    public void UnregisterPlant(TreeDurability tree)
    {
        if (tree == null || string.IsNullOrEmpty(tree.variantId)) return;

        plantedTotal = Mathf.Max(0, plantedTotal - 1);
        SpeciesCount entry = FindSpecies(tree.variantId);
        if (entry != null) entry.count = Mathf.Max(0, entry.count - 1);
    }

    public void NotifyPestKilled()
    {
        pestsKilled++;
    }

    /// <summary>Dipanggil TreeDurability saat pohon roboh karena hama.</summary>
    public void NotifyTreeDestroyedByPest(TreeDurability tree)
    {
        treesDestroyedByPests++;
    }

    public void ResetRun()
    {
        plantedTotal = 0;
        pestsKilled = 0;
        treesDestroyedByPests = 0;

        for (int i = 0; i < species.Count; i++)
            if (species[i] != null) species[i].count = 0;
    }

    public int GetSpeciesCount(string variantId)
    {
        SpeciesCount entry = FindSpecies(variantId);
        return entry != null ? entry.count : 0;
    }

    public void Apply(int planted, int kills, int destroyed, SpeciesCount[] savedSpecies)
    {
        plantedTotal = Mathf.Max(0, planted);
        pestsKilled = Mathf.Max(0, kills);
        treesDestroyedByPests = Mathf.Max(0, destroyed);

        EnsureSpeciesFromCatalog();
        foreach (SpeciesCount entry in species)
            if (entry != null) entry.count = 0;
        if (savedSpecies == null) return;

        for (int i = 0; i < savedSpecies.Length; i++)
        {
            SpeciesCount saved = savedSpecies[i];
            if (saved == null || string.IsNullOrEmpty(saved.variantId)) continue;

            SpeciesCount entry = FindSpecies(saved.variantId);
            if (entry == null)
            {
                entry = new SpeciesCount(saved.variantId, saved.displayName, 0);
                species.Add(entry);
            }

            entry.count = Mathf.Max(0, saved.count);
            if (string.IsNullOrEmpty(entry.displayName)) entry.displayName = saved.displayName;
        }
    }

    SpeciesCount FindSpecies(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        for (int i = 0; i < species.Count; i++)
            if (species[i] != null && species[i].variantId == id) return species[i];

        return null;
    }
}
