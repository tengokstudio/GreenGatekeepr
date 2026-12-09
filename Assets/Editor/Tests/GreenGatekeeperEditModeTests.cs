using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GreenGatekeeperEditModeTests
{
    readonly List<GameObject> spawned = new List<GameObject>();
    bool hadSavedRun;
    string savedRunJson;
    bool prevPendingLoad;

    [SetUp]
    public void SetUp()
    {
        hadSavedRun = PlayerPrefs.HasKey(SaveSystem.SaveKey);
        savedRunJson = hadSavedRun ? PlayerPrefs.GetString(SaveSystem.SaveKey, string.Empty) : string.Empty;
        prevPendingLoad = SaveSystem.PendingLoad;
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < spawned.Count; i++)
        {
            if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
        }
        spawned.Clear();

        if (hadSavedRun) PlayerPrefs.SetString(SaveSystem.SaveKey, savedRunJson);
        else if (PlayerPrefs.HasKey(SaveSystem.SaveKey)) PlayerPrefs.DeleteKey(SaveSystem.SaveKey);
        PlayerPrefs.Save();
        SaveSystem.PendingLoad = prevPendingLoad;
    }

    T SpawnComponent<T>(string name) where T : Component
    {
        var go = new GameObject(name);
        spawned.Add(go);
        return go.AddComponent<T>();
    }

    [Test]
    public void Localization_ToEnglish_BoundaryAndIdempotency()
    {
        Assert.IsNull(Localization.ToEnglish(null));
        Assert.AreEqual(string.Empty, Localization.ToEnglish(string.Empty));
        Assert.AreEqual("PAUSED", Localization.ToEnglish("JEDA"));

        // Word-boundary check: "air" translates to "water", while "cairan" must not become "cwateran".
        Assert.AreEqual("water", Localization.ToEnglish("air"));
        Assert.AreEqual("cairan", Localization.ToEnglish("cairan"));

        string once = Localization.ToEnglish("TOKO KEBUN");
        Assert.AreEqual("GARDEN SHOP", once);
        Assert.AreEqual(once, Localization.ToEnglish(once));
    }

    [Test]
    public void Localization_ApplyNow_NoBlinkOnPerFrameWritesAndRevertsInactive()
    {
        var loc = SpawnComponent<Localization>("TestLocalization");
        var tmp = SpawnComponent<TextMeshProUGUI>("TestLocalizedText");

        for (int frame = 0; frame < 3; frame++)
        {
            tmp.text = "PERINGATAN HAMA";
            loc.ApplyNow(true);
            Assert.AreEqual("PEST WARNING", tmp.text, "Frame " + frame);
        }

        tmp.gameObject.SetActive(false);
        loc.ApplyNow(false);
        Assert.AreEqual("PERINGATAN HAMA", tmp.text);
    }

    [Test]
    public void CurrencySystem_AddSpendOverflowAndNegativeGuards()
    {
        var currency = SpawnComponent<CurrencySystem>("TestCurrency");
        currency.maxCoins = 500;
        currency.Set(30);

        Assert.AreEqual(30, currency.coins);
        Assert.IsTrue(currency.CanAfford(30));
        Assert.IsFalse(currency.CanAfford(-5));
        Assert.IsFalse(currency.TrySpend(-10));
        Assert.IsFalse(currency.TrySpend(31));

        Assert.IsTrue(currency.TrySpend(12));
        Assert.AreEqual(18, currency.coins);

        // Overflow guard: adding int.MaxValue must clamp to maxCoins without wrapping negative.
        currency.Add(int.MaxValue);
        Assert.AreEqual(500, currency.coins);

        currency.Add(-100);
        Assert.AreEqual(500, currency.coins);

        currency.Set(-50);
        Assert.AreEqual(0, currency.coins);
    }

    [Test]
    public void InventorySystem_StackingCapacityRemoveAndClear()
    {
        var inv = SpawnComponent<InventorySystem>("TestInventory");
        inv.columns = 2;
        inv.rows = 1; // 2 slots total
        inv.itemDefinitions = new[]
        {
            new InventoryItemDefinition { id = "seed_a", displayName = "Seed A", maxStack = 3 }
        };
        inv.EnsureSlots();

        Assert.IsFalse(inv.AddItem("unknown_item", 1));
        Assert.IsFalse(inv.AddItem("seed_a", 0));
        Assert.IsFalse(inv.AddItem("seed_a", -2));

        Assert.IsTrue(inv.AddItem("seed_a", 5)); // fills slot0=3, slot1=2
        Assert.AreEqual(5, inv.CountItem("seed_a"));
        Assert.AreEqual(2, inv.UsedSlots);

        // Capacity cap: only 1 free space left in slot1, extra items rejected cleanly.
        Assert.IsTrue(inv.AddItem("seed_a", 4));
        Assert.AreEqual(6, inv.CountItem("seed_a"));
        Assert.IsFalse(inv.AddItem("seed_a", 1));

        Assert.IsFalse(inv.RemoveItem("seed_a", -1));
        Assert.IsFalse(inv.RemoveItem("seed_a", 7));
        Assert.IsTrue(inv.RemoveItem("seed_a", 4));
        Assert.AreEqual(2, inv.CountItem("seed_a"));

        inv.ClearAll();
        Assert.AreEqual(0, inv.CountItem("seed_a"));
        Assert.AreEqual(0, inv.UsedSlots);
    }

    [Test]
    public void DayCycleManager_FormatHourAmPm_Boundaries()
    {
        Assert.AreEqual("12 AM", DayCycleManager.FormatHourAmPm(0));
        Assert.AreEqual("6 AM", DayCycleManager.FormatHourAmPm(6));
        Assert.AreEqual("12 PM", DayCycleManager.FormatHourAmPm(12));
        Assert.AreEqual("1 PM", DayCycleManager.FormatHourAmPm(13));
        Assert.AreEqual("10 PM", DayCycleManager.FormatHourAmPm(22));
        Assert.AreEqual("12 AM", DayCycleManager.FormatHourAmPm(24));
        Assert.AreEqual("11 PM", DayCycleManager.FormatHourAmPm(-1));
    }

    [Test]
    public void WateringCanSupply_ConsumeRefillAndUpgrade()
    {
        var water = SpawnComponent<WateringCanSupply>("TestWater");
        water.SetLevel(1);
        Assert.AreEqual(WateringCanSupply.DefaultMaxCharges, water.charges);
        Assert.IsTrue(water.IsFull);
        Assert.IsFalse(water.Refill());

        Assert.IsTrue(water.Consume(5));
        Assert.AreEqual(4, water.charges);
        Assert.IsFalse(water.Consume(5));
        Assert.AreEqual(4, water.charges);
        Assert.IsTrue(water.Refill());
        Assert.AreEqual(water.MaxCharges, water.charges);

        water.SetLevel(2);
        Assert.AreEqual(15, water.MaxCharges);
        Assert.AreEqual(15, water.charges);
    }

    [Test]
    public void SaveSystem_JsonRoundTripAndCorruptSafety()
    {
        var data = new SaveData { version = 2, day = 3, coins = 123, plantedTotal = 7 };
        PlayerPrefs.SetString(SaveSystem.SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();

        SaveData loaded = SaveSystem.Peek();
        Assert.IsNotNull(loaded);
        Assert.AreEqual(3, loaded.day);
        Assert.AreEqual(123, loaded.coins);
        Assert.AreEqual(7, loaded.plantedTotal);

        PlayerPrefs.SetString(SaveSystem.SaveKey, "{invalid_json");
        PlayerPrefs.Save();
        Assert.IsNull(SaveSystem.Peek());

        SaveSystem.DeleteSave();
        Assert.IsFalse(SaveSystem.HasSave);
    }

    [Test]
    public void SceneAndBuildSettings_Integrity()
    {
        var scenes = EditorBuildSettings.scenes;
        Assert.AreEqual(2, scenes.Length);
        Assert.IsTrue(scenes[0].enabled && scenes[0].path.EndsWith("MAIN MENU.unity"));
        Assert.IsTrue(scenes[1].enabled && scenes[1].path.EndsWith("BaseMechanic.unity"));

        if (SceneManager.GetActiveScene().name == "BaseMechanic")
        {
            string audit = AuthoredUIValidation.AuditScene();
            Assert.IsTrue(audit.Contains("issues=0"), audit);
        }
    }

    [Test]
    public void SunLampAndItemIcons_DefaultsAndAssetsExist()
    {
        Assert.AreEqual(1.5f, SunLampPlacer.DefaultModelScale, 0.001f);

        string[] iconIds =
        {
            GameItems.GetahPohon, GameItems.GetahPinus, GameItems.NiraSawit,
            GameItems.PestCorpse, GameItems.Wood, GameItems.Twig, GameItems.RottenWood
        };
        for (int i = 0; i < iconIds.Length; i++)
        {
            Sprite sprite = Resources.Load<Sprite>("ItemIcons/" + iconIds[i]);
            Assert.IsNotNull(sprite, "Missing sprite for Resources/ItemIcons/" + iconIds[i]);
        }
    }

    [Test]
    public void DialogueBox_LinesAvatarsAndDayBoundsValid()
    {
        string[] introEn = DialogueBoxUI.GetIntroLines(true);
        string[] introId = DialogueBoxUI.GetIntroLines(false);
        Assert.AreEqual(5, introEn.Length);
        Assert.AreEqual(5, introId.Length);

        for (int i = 0; i < introEn.Length; i++)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(introEn[i]));
            Assert.IsFalse(string.IsNullOrWhiteSpace(introId[i]));
            Assert.IsFalse(introEn[i].Contains("\u2014") || introEn[i].Contains("\u2013"));
            Assert.IsFalse(introId[i].Contains("\u2014") || introId[i].Contains("\u2013"));
            Assert.AreEqual(introEn[i], Localization.ToEnglish(introEn[i]),
                "EN intro line collided with Localization table: " + introEn[i]);
        }

        Assert.AreEqual(0, DialogueBoxUI.GetDayEndLines(0, true).Length);
        Assert.AreEqual(0, DialogueBoxUI.GetDayEndLines(5, true).Length);
        Assert.AreEqual(0, DialogueBoxUI.GetDayEndLines(5, false).Length);

        for (int day = 1; day <= 4; day++)
        {
            string[] en = DialogueBoxUI.GetDayEndLines(day, true);
            string[] id = DialogueBoxUI.GetDayEndLines(day, false);
            Assert.AreEqual(1, en.Length);
            Assert.AreEqual(1, id.Length);
            Assert.IsFalse(string.IsNullOrWhiteSpace(en[0]));
            Assert.IsFalse(string.IsNullOrWhiteSpace(id[0]));
            Assert.IsFalse(en[0].Contains("\u2014") || en[0].Contains("\u2013"));
            Assert.IsFalse(id[0].Contains("\u2014") || id[0].Contains("\u2013"));
            Assert.AreEqual(en[0], Localization.ToEnglish(en[0]),
                "EN day-end line collided with Localization table: " + en[0]);
        }

        Assert.IsNotNull(Resources.Load<Sprite>("UI/Avatars/avatar_intro"),
            "Missing Resources/UI/Avatars/avatar_intro");
        Assert.IsNotNull(Resources.Load<Sprite>("UI/Avatars/avatar_day_end"),
            "Missing Resources/UI/Avatars/avatar_day_end");
    }

    [Test]
    public void DialogueSfxAndSunLampInterior_Valid()
    {
        AudioClip typeClip = Resources.Load<AudioClip>("Audio/SFX/" + AudioManager.DialogueType);
        Assert.IsNotNull(typeClip, "Missing Audio/SFX/" + AudioManager.DialogueType);
        Assert.Greater(typeClip.length, 0.01f);

        GameObject prefab = Resources.Load<GameObject>("Models/prop_lamp");
        Assert.IsNotNull(prefab, "Missing Resources/Models/prop_lamp");

        GameObject instance = Object.Instantiate(prefab);
        try
        {
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            Transform interior = instance.transform.Find("SunLampInterior");
            Assert.IsNotNull(interior, "Missing SunLampInterior child on prop_lamp");
            Assert.AreEqual(0, interior.GetComponentsInChildren<Collider>(true).Length,
                "SunLampInterior must not contain Collider components");

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            Assert.Greater(renderers.Length, 1);

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            Assert.That(bounds.size.x, Is.InRange(0.55f, 0.60f), "Outer X size changed: " + bounds.size);
            Assert.That(bounds.size.y, Is.InRange(0.63f, 0.68f), "Outer Y size changed: " + bounds.size);
            Assert.That(bounds.size.z, Is.InRange(0.41f, 0.46f), "Outer Z size changed: " + bounds.size);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
}
