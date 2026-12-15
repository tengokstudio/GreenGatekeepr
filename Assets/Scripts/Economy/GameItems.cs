/// <summary>
/// [General] Kumpulan id item yang dipakai lintas sistem (inventory, toko,
/// dekomposer, perawatan pohon). Semua id harus sama dengan yang
/// didaftarkan di InventorySetup supaya tidak ada item "tidak dikenal".
/// </summary>
public static class GameItems
{
    // Bibit pohon. Satu id per famili model 3D di Assets/3dAssets/pohon.
    public const string SeedPohon = "seed_pohon";
    public const string SeedPine = "seed_pine";
    public const string SeedSawit = "seed_sawit";

    // Perawatan pohon.
    public const string Fertilizer = "fertilizer";
    public const string WateringCan = "watering_can";
    public const string SunLamp = "sun_lamp";
    public const string Sprayer = "sprayer";

    // Hasil panen / loot.
    public const string Wood = "wood";
    public const string PestCorpse = "pest_corpse";
    public const string GetahPohon = "getah_pohon";
    public const string GetahPinus = "getah_pinus";
    public const string NiraSawit = "nira_sawit";
    public const string Twig = "twig";
    public const string RottenWood = "rotten_wood";
    public const string OakAcorn = "oak_acorn";
    public const string PineCone = "pine_cone";
    public const string Sawit = "sawit";

    public static readonly (string Id, string Name, int Price) OakHarvest = (OakAcorn, "Oak Acorn", 7);
    public static readonly (string Id, string Name, int Price) PineHarvest = (PineCone, "Pine Cone", 8);
    public static readonly (string Id, string Name, int Price) PalmHarvest = (Sawit, "Sawit", 9);

    /// <summary>Bahan yang diterima dekomposer.</summary>
    public static readonly string[] CompostInputs = { PestCorpse, RottenWood, Twig };

    public static readonly string[] AllSeeds =
    {
        SeedPohon, SeedPine, SeedSawit
    };

    public static bool IsSeed(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;

        for (int i = 0; i < AllSeeds.Length; i++)
            if (AllSeeds[i] == id) return true;

        return false;
    }

    public static string GetUse(string id)
    {
        if (IsSeed(id)) return "Plant in a lit cell in Edit Mode.";

        switch (id)
        {
            case Fertilizer: return "Protects a tree for 90 seconds. Boosts young tree growth and health.";
            case WateringCan: return "Waters young trees. Tap the pond to refill.";
            case Sprayer: return "Sprays pests in first-person mode. Upgrade it to spray more before reloading.";
            case SunLamp: return "Lights nearby cells. Place it in Edit Mode.";
            case PestCorpse:
            case RottenWood:
            case Twig: return "Add to a composter box to make fertilizer.";
            case GetahPohon:
            case GetahPinus:
            case NiraSawit:
            case OakAcorn:
            case PineCone:
            case Sawit: return "Sell at the Garden Shop for coins.";
            case Wood: return "Remove a healthy mature tree to collect it. Sell at the Garden Shop.";
            default: return "No use listed.";
        }
    }
}
