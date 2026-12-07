using System.Collections;
using UnityEngine;

/// <summary>
/// [General] Menunggu satu frame setelah semua Start() scene selesai, lalu
/// memulihkan save lengkap (Continue dari Main Menu).
/// </summary>
[DisallowMultipleComponent]
public class SaveLoader : MonoBehaviour
{
    void Start()
    {
        StartCoroutine(RestoreNextFrame());
    }

    IEnumerator RestoreNextFrame()
    {
        // InventorySystem mengisi startingItems di Start(); ForestGenerator juga
        // membuat hutan di Start(). Tunggu keduanya selesai dulu.
        yield return null;

        if (SaveSystem.PendingLoad)
        {
            SaveData data = SaveSystem.Load();
            if (data != null) Apply(data);
        }

        Time.timeScale = 1f;

        if (GameFlowManager.Instance != null)
            GameFlowManager.Instance.EnableAutosave();
    }

    void Apply(SaveData data)
    {
        DayCycleManager day = DayCycleManager.Instance;
        if (day != null)
        {
            int savedDay = data.completed && data.version < 2 ? Mathf.Max(data.day, day.totalDays + 1) : data.day;
            day.Restore(savedDay, savedDay != data.day ? 0f : data.dayElapsed);
        }

        CurrencySystem currency = CurrencySystem.Instance;
        if (currency != null) currency.Set(data.coins);

        InventorySystem inventory = InventorySystem.Instance;
        if (inventory != null)
        {
            inventory.ClearAll();
            if (data.inventory != null)
            {
                for (int i = 0; i < data.inventory.Count; i++)
                {
                    InventoryItemSave item = data.inventory[i];
                if (item == null || string.IsNullOrEmpty(item.id) || item.amount <= 0 || item.id == "special_spray") continue;
                    inventory.AddItem(item.id, item.amount);
                }
            }
        }

        WateringCanSupply water = WateringCanSupply.Ensure();
        if (water != null)
        {
            water.SetLevel(data.waterLevel);
            water.charges = Mathf.Clamp(data.waterCharges, 0, water.MaxCharges);
        }

        RunStats stats = RunStats.Instance;
        if (stats != null)
        {
            stats.Apply(data.plantedTotal, data.pestsKilled, data.treesDestroyedByPests,
                data.species != null ? data.species.ToArray() : null);
        }

        RestoreLamps(data);
        RestoreBoxes(data);

        MobileAttackInput weapon = Object.FindFirstObjectByType<MobileAttackInput>(FindObjectsInactive.Include);
        if (weapon != null) weapon.SetLevel(data.version < 2 && data.weaponLevel >= 2 ? data.weaponLevel + 1 : data.weaponLevel);

        PestDefenseGame game = PestDefenseGame.Instance;
        if (game != null) game.SetSessionKills(data.pestsKilled);

        RestorePlantedTrees(data, game);

        TutorialQuestManager tutorial = TutorialQuestManager.Instance;
        if (tutorial == null) tutorial = Object.FindFirstObjectByType<TutorialQuestManager>(FindObjectsInactive.Include);
        if (tutorial != null) tutorial.RestoreStep(data.tutorialStep);

        if (GameFlowManager.Instance != null)
            GameFlowManager.Instance.HandleSaveLoaded(data);

        Debug.Log("[SaveLoader] Save dimuat: Hari " + data.day + ", " + data.plantedTotal +
                  " pohon, " + data.coins + " koin.");
    }

    static void RestoreBoxes(SaveData data)
    {
        DecomposerStation station = Object.FindFirstObjectByType<DecomposerStation>(FindObjectsInactive.Include);
        if (station == null || station.boxes == null || data.boxes == null) return;

        int count = Mathf.Min(station.boxes.Length, data.boxes.Count);
        for (int i = 0; i < count; i++)
        {
            DecomposerBox box = station.boxes[i];
            BoxSave saved = data.boxes[i];
            if (box != null && saved != null)
                box.Restore(saved.storedPests, saved.processTimer, saved.processing, saved.readyFertilizer);
        }
    }

    static void RestoreLamps(SaveData data)
    {
        SunLampPlacer placer = SunLampPlacer.Instance;
        if (placer == null) return;

        placer.ClearLamps(false);
        if (data.lamps == null) return;

        for (int i = 0; i < data.lamps.Count; i++)
        {
            LampSave lamp = data.lamps[i];
            if (lamp == null) continue;
            placer.RestoreLamp(new Vector3(lamp.x, lamp.y, lamp.z), lamp.yaw);
        }
    }

    static void RestorePlantedTrees(SaveData data, PestDefenseGame game)
    {
        if (data.plantedTrees == null || data.plantedTrees.Count == 0) return;

        TreeCatalog catalog = Object.FindFirstObjectByType<TreeCatalog>(FindObjectsInactive.Include);
        if (catalog == null)
        {
            Debug.LogWarning("[SaveLoader] TreeCatalog tidak ditemukan; pohon tanam tidak dipulihkan.");
            return;
        }

        Transform parent = null;
        GameObject treesParent = GameObject.Find("PestDefense/Trees");
        if (treesParent != null) parent = treesParent.transform;

        for (int i = 0; i < data.plantedTrees.Count; i++)
        {
            TreeSave saved = data.plantedTrees[i];
            if (saved == null || string.IsNullOrEmpty(saved.variantId)) continue;

            TreeVariant variant = catalog.Get(saved.variantId);
            if (variant == null) continue;

            Vector3 position = new Vector3(saved.x, saved.y, saved.z);
            TreeDurability tree = TreeFactory.Create(variant, position, parent, false, 1f, saved.yaw);
            if (tree == null) continue;

            tree.name = "Planted_" + variant.id;
            tree.plantedByPlayer = true;
            tree.variantId = variant.id;
            tree.speciesName = variant.displayName;

            TreeGrowth growth = tree.gameObject.AddComponent<TreeGrowth>();
            growth.Initialize(tree, variant);
            growth.RestoreState(saved.stage, saved.stageTimer, saved.watered, saved.fertilized, saved.healthRatio);
            tree.immuneTimer = Mathf.Max(0f, saved.immuneTimer);
            growth.neglectTimer = Mathf.Max(0f, saved.neglectTimer);
            growth.commodityTimer = Mathf.Max(0f, saved.commodityTimer);
            if (saved.rotten) growth.Rot();

            if (game != null) game.RegisterTree(tree);
        }
    }
}
