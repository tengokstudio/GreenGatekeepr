using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class InventoryItemSave
{
    public string id;
    public int amount;
}

[System.Serializable]
public class TreeSave
{
    public string variantId;
    public float x;
    public float y;
    public float z;
    public float yaw;
    public int stage;
    public float stageTimer;
    public bool watered;
    public bool fertilized;
    public float healthRatio = 1f;
    public float immuneTimer;
    public bool rotten;
    public float neglectTimer;
}

[System.Serializable]
public class LampSave
{
    public float x;
    public float y;
    public float z;
    public float yaw;
}

[System.Serializable]
public class BoxSave
{
    public int storedPests;
    public float processTimer;
    public bool processing;
    public int readyFertilizer;
}

[System.Serializable]
public class SaveData
{
    public List<BoxSave> boxes = new List<BoxSave>();
    public int version = 1;
    public int weaponLevel = 1;
    public int level;
    public bool completed;
    public int day = 1;
    public float dayElapsed;
    public bool dayTimeUp;
    public int coins;
    public int waterCharges;
    public int plantedTotal;
    public int pestsKilled;
    public int treesDestroyedByPests;
    public int tutorialStep;
    public long savedAtTicks;

    public List<InventoryItemSave> inventory = new List<InventoryItemSave>();
    public List<TreeSave> plantedTrees = new List<TreeSave>();
    public List<LampSave> lamps = new List<LampSave>();
    public List<RunStats.SpeciesCount> species = new List<RunStats.SpeciesCount>();
}

/// <summary>
/// [General] Save/load lengkap satu run ke PlayerPrefs (JSON).
/// Disimpan: hari + jam, koin, inventory, statistik, pohon tanam (jenis, posisi,
/// tahap tumbuh), lampu matahari, dan sisa air penyiram.
/// </summary>
public static class SaveSystem
{
    public const string SaveKey = "GG.Save.v1";
    public const string SceneName = "BaseMechanic";
    public const string MenuSceneName = "MAIN MENU";

    /// <summary>True kalau scene berikutnya harus memuat save ini.</summary>
    public static bool PendingLoad { get; set; }

    /// <summary>Save yang dimuat sudah completed (pemain pernah menang).</summary>
    public static bool LoadedCompleted { get; set; }

    public static bool HasSave => PlayerPrefs.HasKey(SaveKey);

    public static SaveData Peek()
    {
        if (!HasSave) return null;

        string json = PlayerPrefs.GetString(SaveKey, string.Empty);
        if (string.IsNullOrEmpty(json)) return null;

        try
        {
            return JsonUtility.FromJson<SaveData>(json);
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning("[SaveSystem] Save rusak: " + exception.Message);
            return null;
        }
    }

    public static string DescribeSave()
    {
        SaveData data = Peek();
        if (data == null) return "Belum ada progress tersimpan.";

        return "Day " + data.day + "/5  |  " + data.plantedTotal + " pohon ditanam" +
               (data.completed ? "  |  SELESAI" : "");
    }

    /// <summary>Main Menu > Lanjutkan.</summary>
    public static void RequestContinue()
    {
        SaveData saved = Peek();
        if (saved != null) GameLevel.Current = saved.level;

        PendingLoad = true;
        LoadedCompleted = false;
    }

    /// <summary>Main Menu > Mulai Baru, Retry, atau game over.</summary>
    public static void RequestNewGame()
    {
        DeleteSave();
        ShopPanel.SkipConfirm = false;
        PendingLoad = false;
        LoadedCompleted = false;
        ForestGenerator.RequestNewLayout();
    }

    public static SaveData Load()
    {
        SaveData data = Peek();
        PendingLoad = false;
        LoadedCompleted = data != null && data.completed;
        return data;
    }

    public static void SaveRun(bool completed)
    {
        SaveData data = Build();
        if (data == null)
        {
            Debug.LogWarning("[SaveSystem] Tidak bisa menyimpan: sistem game belum siap.");
            return;
        }

        data.completed = completed;
        data.savedAtTicks = System.DateTime.UtcNow.Ticks;

        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
        Debug.Log("[SaveSystem] Progress disimpan (Hari " + data.day + ", " +
                  data.plantedTrees.Count + " pohon tanam, " + data.coins + " koin).");
    }

    public static void DeleteSave()
    {
        if (PlayerPrefs.HasKey(SaveKey))
            PlayerPrefs.DeleteKey(SaveKey);

        PlayerPrefs.Save();
        LoadedCompleted = false;
    }

    static SaveData Build()
    {
        PestDefenseGame game = PestDefenseGame.Instance;
        if (game == null) game = Object.FindFirstObjectByType<PestDefenseGame>(FindObjectsInactive.Include);

        DayCycleManager day = DayCycleManager.Instance;
        if (day == null) day = Object.FindFirstObjectByType<DayCycleManager>(FindObjectsInactive.Include);

        if (game == null && day == null) return null;

        SaveData data = new SaveData();
        data.level = GameLevel.Playing;

        if (day != null)
        {
            data.day = day.currentDay;
            data.dayElapsed = day.dayElapsed;
            data.dayTimeUp = day.finished;
        }

        CurrencySystem currency = CurrencySystem.Instance;
        if (currency == null) currency = Object.FindFirstObjectByType<CurrencySystem>(FindObjectsInactive.Include);
        if (currency != null) data.coins = currency.coins;

        InventorySystem inventory = InventorySystem.Instance;
        if (inventory == null) inventory = Object.FindFirstObjectByType<InventorySystem>(FindObjectsInactive.Include);
        if (inventory != null)
        {
            var slots = inventory.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                InventorySlot slot = slots[i];
                if (slot == null || slot.IsEmpty) continue;
                data.inventory.Add(new InventoryItemSave { id = slot.itemId, amount = slot.amount });
            }
        }

        WateringCanSupply water = WateringCanSupply.Instance;
        if (water == null) water = Object.FindFirstObjectByType<WateringCanSupply>(FindObjectsInactive.Include);
        if (water != null) data.waterCharges = water.charges;

        RunStats stats = RunStats.Instance;
        if (stats == null) stats = Object.FindFirstObjectByType<RunStats>(FindObjectsInactive.Include);
        if (stats != null)
        {
            data.plantedTotal = stats.plantedTotal;
            data.pestsKilled = stats.pestsKilled;
            data.treesDestroyedByPests = stats.treesDestroyedByPests;
            data.species = new List<RunStats.SpeciesCount>(stats.species);
        }

        if (game != null)
        {
            var trees = game.AllTrees;
            for (int i = 0; i < trees.Count; i++)
            {
                TreeDurability tree = trees[i];
                if (tree == null || !tree.plantedByPlayer || !tree.IsAlive) continue;

                TreeGrowth growth = tree.GetComponent<TreeGrowth>();
                Transform transform = tree.transform;

                data.plantedTrees.Add(new TreeSave
                {
                    variantId = tree.variantId,
                    x = transform.position.x,
                    y = transform.position.y,
                    z = transform.position.z,
                    yaw = transform.eulerAngles.y,
                    stage = growth != null ? growth.stageIndex : TreeGrowth.MatureStage,
                    stageTimer = growth != null ? growth.stageTimer : 0f,
                    watered = growth != null && growth.waterApplied,
                    fertilized = growth != null && growth.fertilizerApplied,
                    healthRatio = tree.HealthRatio,
                    immuneTimer = tree.immuneTimer,
                    rotten = tree.rotten,
                    neglectTimer = growth != null ? growth.neglectTimer : 0f
                });
            }
        }

        SunLampPlacer placer = SunLampPlacer.Instance;
        if (placer == null) placer = Object.FindFirstObjectByType<SunLampPlacer>(FindObjectsInactive.Include);
        if (placer != null)
        {
            var lamps = placer.Lamps;
            for (int i = 0; i < lamps.Count; i++)
            {
                Vector3 lamp = lamps[i];
                data.lamps.Add(new LampSave { x = lamp.x, y = lamp.y, z = lamp.z, yaw = placer.GetYaw(i) });
            }
        }

        MobileAttackInput weapon = Object.FindFirstObjectByType<MobileAttackInput>(FindObjectsInactive.Include);
        if (weapon != null) data.weaponLevel = weapon.Level;

        DecomposerStation station = Object.FindFirstObjectByType<DecomposerStation>(FindObjectsInactive.Include);
        if (station != null && station.boxes != null)
        {
            // Urutan sama dengan station.boxes; kotak kosong tetap disimpan sebagai slot.
            for (int i = 0; i < station.boxes.Length; i++)
            {
                DecomposerBox box = station.boxes[i];
                data.boxes.Add(box == null ? new BoxSave() : new BoxSave
                {
                    storedPests = box.storedPests,
                    processTimer = box.processTimer,
                    processing = box.processing,
                    readyFertilizer = box.readyFertilizer
                });
            }
        }

        TutorialQuestManager tutorial = TutorialQuestManager.Instance;
        if (tutorial == null) tutorial = Object.FindFirstObjectByType<TutorialQuestManager>(FindObjectsInactive.Include);
        if (tutorial != null) data.tutorialStep = tutorial.CurrentStep;

        return data;
    }
}
