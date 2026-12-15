using System.Collections;
using System.Collections.Generic;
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

        bool loadedSave = false;
        if (SaveSystem.PendingLoad)
        {
            SaveData data = SaveSystem.Load();
            if (data != null)
            {
                Apply(data);
                loadedSave = true;
            }
        }

        Time.timeScale = 1f;

        if (GameFlowManager.Instance != null)
            GameFlowManager.Instance.EnableAutosave();

        if (!loadedSave && !DialogueBoxUI.IntroSeen)
            DialogueBoxUI.ShowIntro();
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
                    if (item.id == GameItems.Sprayer) continue;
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
        if (inventory != null) inventory.EnsureSprayer();

        PestDefenseGame game = PestDefenseGame.Instance;
        if (game != null) game.SetSessionKills(data.pestsKilled);

        RestorePlantedTrees(data, game);

        foreach (PestSpawner spawner in Object.FindObjectsByType<PestSpawner>(FindObjectsSortMode.None))
        {
            NestSave saved = data.nests?.Find(n => n != null && n.id == spawner.SaveId);
            spawner.Restore(day != null ? day.currentDay : data.day,
                day != null ? day.dayElapsed : data.dayElapsed, saved);
        }

        TutorialQuestManager tutorial = TutorialQuestManager.Instance;
        if (tutorial == null) tutorial = Object.FindFirstObjectByType<TutorialQuestManager>(FindObjectsInactive.Include);
        if (tutorial != null) tutorial.RestoreProgress(data);
        if (data.introDialogueSeen || data.day > 1 || data.tutorialStep > 0)
            DialogueBoxUI.MarkIntroSeen();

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
            growth.harvestTimer = Mathf.Clamp(saved.harvestTimer, 0f, TreeGrowth.HarvestInterval);
            growth.contagionTimer = Mathf.Clamp(saved.contagionTimer, 0f, TreeGrowth.ContagionInterval);

            if (game != null) game.RegisterTree(tree);
        }
    }
}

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
    public float commodityTimer;
    public float harvestTimer;
    public float contagionTimer;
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
public class PestSave
{
    public int variantIndex = -1;
    public Vector3 position;
    public Quaternion rotation;
    public float health;
    public float age;
    public int treesEaten;
    public float attackDelay;
    public bool corpse;
    public float corpseAge;
}

[System.Serializable]
public class NestSave
{
    public string id;
    public PestSpawner.Phase phase;
    public float phaseTimer;
    public float nextSpawnTimer;
    public int spawnedCount;
    public List<PestSave> pests = new List<PestSave>();
}

[System.Serializable]
public class SaveData
{
    public List<BoxSave> boxes = new List<BoxSave>();
    public int version = 1;
    public int weaponLevel = 1;
    public int level;
    public bool completed;
    public bool challengeWon;
    public int waterLevel = 1;
    public int day = 1;
    public float dayElapsed;
    public int coins;
    public int waterCharges;
    public int plantedTotal;
    public int pestsKilled;
    public int treesDestroyedByPests;
    public int tutorialStep;
    public bool introDialogueSeen;
    public bool tutorialPestsSpawned;
    public bool hasTutorialTree;
    public Vector3 tutorialTreePosition;
    public List<PestSave> tutorialPests = new List<PestSave>();
    public List<NestSave> nests = new List<NestSave>();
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
    }

    /// <summary>Main Menu > Mulai Baru, Retry, atau game over.</summary>
    public static void RequestNewGame()
    {
        DeleteSave();
        ShopPanel.SkipConfirm = false;
        PendingLoad = false;
        ForestGenerator.RequestNewLayout();
        DialogueBoxUI.ResetSessionState();
    }

    public static SaveData Load()
    {
        PendingLoad = false;
        return Peek();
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
        data.version = 3;
        data.challengeWon = completed && GameFlowManager.Instance != null && GameFlowManager.Instance.won;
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
                if (slot == null || slot.IsEmpty || slot.itemId == GameItems.Sprayer) continue;
                data.inventory.Add(new InventoryItemSave { id = slot.itemId, amount = slot.amount });
            }
        }

        WateringCanSupply water = WateringCanSupply.Instance;
        if (water == null) water = Object.FindFirstObjectByType<WateringCanSupply>(FindObjectsInactive.Include);
        if (water != null)
        {
            data.waterCharges = water.charges;
            data.waterLevel = water.Level;
        }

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
                    healthRatio = growth != null ? growth.SaveHealthRatio : tree.HealthRatio,
                    immuneTimer = tree.immuneTimer,
                    rotten = tree.rotten,
                    neglectTimer = growth != null ? growth.neglectTimer : 0f,
                    commodityTimer = growth != null ? growth.commodityTimer : 0f,
                    harvestTimer = growth != null ? growth.harvestTimer : 0f,
                    contagionTimer = growth != null ? growth.contagionTimer : 0f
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
        if (tutorial != null) tutorial.CaptureProgress(data);
        foreach (PestSpawner spawner in Object.FindObjectsByType<PestSpawner>(FindObjectsSortMode.None))
            data.nests.Add(spawner.Capture(data.day));
        data.introDialogueSeen = DialogueBoxUI.IntroSeen;

        return data;
    }
}
