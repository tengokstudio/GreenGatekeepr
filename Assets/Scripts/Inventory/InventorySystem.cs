using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Satu slot inventory. Kosong kalau itemId null/amount 0.
/// </summary>
[System.Serializable]
public class InventorySlot
{
    public string itemId;
    public int amount;

    public bool IsEmpty => string.IsNullOrEmpty(itemId) || amount <= 0;

    public void Clear()
    {
        itemId = null;
        amount = 0;
    }
}

/// <summary>Item awal untuk testing (misal 2 pohon tiap variasi).</summary>
[System.Serializable]
public class StartingItem
{
    public string id;
    public int amount = 1;
}

/// <summary>
/// [General] Penyimpanan item dengan grid tetap 4x8 (32 slot).
/// Bisa dipakai di mode isometric maupun FPS karena tidak bergantung pada kamera.
/// </summary>
[DisallowMultipleComponent]
public class InventorySystem : MonoBehaviour
{
    public static InventorySystem Instance { get; private set; }

    [Header("Grid")]
    public int columns = 4;
    public int rows = 8;

    [Header("Item Catalog")]
    public InventoryItemDefinition[] itemDefinitions;
    [SerializeField] Sprite sprayerIcon;

    [Header("Starting Items (test)")]
    public StartingItem[] startingItems;

    [SerializeField] List<InventorySlot> slots = new List<InventorySlot>();

    /// <summary>Dipanggil setiap isi inventory berubah.</summary>
    public event Action OnChanged;

    public int SlotCount => Mathf.Max(1, columns * rows);
    public IReadOnlyList<InventorySlot> Slots => slots;

    public int UsedSlots
    {
        get
        {
            int count = 0;
            for (int i = 0; i < slots.Count; i++)
                if (!slots[i].IsEmpty) count++;
            return count;
        }
    }

    public int TotalItems
    {
        get
        {
            int count = 0;
            for (int i = 0; i < slots.Count; i++)
                if (!slots[i].IsEmpty) count += slots[i].amount;
            return count;
        }
    }

    void Awake()
    {
        Instance = this;
        EnsureSlots();
        AddBuiltinDefinitions();
    }

    // Item yang tidak ada di data scene didaftarkan di sini.
    void AddBuiltinDefinitions()
    {
        List<InventoryItemDefinition> list = new List<InventoryItemDefinition>(
            itemDefinitions ?? new InventoryItemDefinition[0]);

        AddIfMissing(list, GameItems.Twig, "Ranting", new Color(0.55f, 0.4f, 0.22f), 40);
        AddIfMissing(list, GameItems.RottenWood, "Kayu Busuk", new Color(0.35f, 0.27f, 0.16f), 30);
        AddIfMissing(list, GameItems.Sprayer, "Sprayer", new Color(0.42f, 0.62f, 0.42f), 1);
        AddHarvestDefinition(list, GameItems.GetahPohon, GameItems.OakHarvest, "IconAcorn");
        AddHarvestDefinition(list, GameItems.GetahPinus, GameItems.PineHarvest, "IconPineCone");
        AddHarvestDefinition(list, GameItems.NiraSawit, GameItems.PalmHarvest, "IconSeed");

        for (int i = 0; i < list.Count; i++)
        {
            InventoryItemDefinition item = list[i];
            if (item == null || string.IsNullOrEmpty(item.id)) continue;
            if (item.id == GameItems.Sprayer && sprayerIcon != null) item.icon = sprayerIcon;
            if (item.icon == null)
            {
                Sprite icon = Resources.Load<Sprite>("ItemIcons/" + item.id);
                if (icon != null) item.icon = icon;
            }
            item.displayName = Localization.ToEnglish(item.displayName);
        }

        itemDefinitions = list.ToArray();
    }

    static void AddHarvestDefinition(List<InventoryItemDefinition> list, string sapId,
        (string Id, string Name, int Price) harvest, string iconName)
    {
        var sap = list.Find(item => item != null && item.id == sapId);
        AddIfMissing(list, harvest.Id, harvest.Name, sap != null ? sap.color : Color.white, 40);
        var produce = list.Find(item => item != null && item.id == harvest.Id);

        // The original produce sprites are already serialized on the sap definitions.
        if (sap != null && sap.icon != null && sap.icon.name == iconName)
            produce.icon = sap.icon;

        Sprite sapIcon = Resources.Load<Sprite>("ItemIcons/" + sapId);
        if (sap != null && sapIcon != null) sap.icon = sapIcon;
    }

    static void AddIfMissing(List<InventoryItemDefinition> list, string id, string name,
        Color color, int maxStack)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i] != null && list[i].id == id) return;

        list.Add(new InventoryItemDefinition
        {
            id = id,
            displayName = name,
            color = color,
            maxStack = maxStack
        });
    }

    void Start()
    {
        ApplyStartingItems();
        EnsureSprayer();
    }

    internal bool EnsureSprayer()
    {
        return UsedSlots < SlotCount &&
            CountItem(GameItems.Sprayer) == 0 &&
            AddItem(GameItems.Sprayer);
    }

    internal void NotifyEquipmentChanged() => OnChanged?.Invoke();

    void ApplyStartingItems()
    {
        if (startingItems == null) return;

        for (int i = 0; i < startingItems.Length; i++)
        {
            StartingItem item = startingItems[i];
            if (item != null && !string.IsNullOrEmpty(item.id) && item.amount > 0)
                AddItem(item.id, item.amount);
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void EnsureSlots()
    {
        int count = SlotCount;

        while (slots.Count < count) slots.Add(new InventorySlot());
        if (slots.Count > count) slots.RemoveRange(count, slots.Count - count);
    }

    public InventoryItemDefinition GetDefinition(string id)
    {
        if (string.IsNullOrEmpty(id) || itemDefinitions == null) return null;

        for (int i = 0; i < itemDefinitions.Length; i++)
        {
            InventoryItemDefinition definition = itemDefinitions[i];
            if (definition != null && definition.id == id) return definition;
        }

        return null;
    }

    public int CountItem(string id)
    {
        int count = 0;
        for (int i = 0; i < slots.Count; i++)
            if (!slots[i].IsEmpty && slots[i].itemId == id) count += slots[i].amount;
        return count;
    }

    /// <summary>
    /// Menambah item: isi stack yang sudah ada dulu, lalu slot kosong.
    /// Return true kalau setidaknya sebagian item masuk.
    /// </summary>
    public bool AddItem(string id, int amount = 1)
    {
        if (amount <= 0) return false;

        InventoryItemDefinition definition = GetDefinition(id);
        if (definition == null)
        {
            Debug.LogWarning("[Inventory] Item id tidak dikenal: " + id);
            return false;
        }

        EnsureSlots();

        int remaining = AddToSlots(id, amount, definition);
        bool added = remaining < amount;
        if (added) OnChanged?.Invoke();

        if (remaining > 0)
            Debug.LogWarning("[Inventory] Penuh, " + remaining + " item '" + id + "' tidak masuk.");

        return added;
    }

    public bool TryAddOneOfEach(params string[] ids)
    {
        EnsureSlots();
        int freeSlots = slots.Count - UsedSlots;
        var definitions = new InventoryItemDefinition[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            string id = ids[i];
            InventoryItemDefinition definition = GetDefinition(id);
            if (definition == null || Array.IndexOf(ids, id) != i) return false;
            definitions[i] = definition;
            int maxStack = Mathf.Max(1, definition.maxStack);
            if (!slots.Exists(slot => !slot.IsEmpty && slot.itemId == id && slot.amount < maxStack) &&
                --freeSlots < 0) return false;
        }

        for (int i = 0; i < ids.Length; i++) AddToSlots(ids[i], 1, definitions[i]);
        OnChanged?.Invoke();
        return true;
    }

    int AddToSlots(string id, int amount, InventoryItemDefinition definition)
    {
        int remaining = amount;
        int maxStack = Mathf.Max(1, definition.maxStack);

        // 1) Tumpuk ke stack yang sudah ada.
        for (int i = 0; i < slots.Count && remaining > 0; i++)
        {
            InventorySlot slot = slots[i];
            if (slot.IsEmpty || slot.itemId != id || slot.amount >= maxStack) continue;

            int add = Mathf.Min(maxStack - slot.amount, remaining);
            slot.amount += add;
            remaining -= add;
        }

        // 2) Pakai slot kosong.
        for (int i = 0; i < slots.Count && remaining > 0; i++)
        {
            InventorySlot slot = slots[i];
            if (!slot.IsEmpty) continue;

            int add = Mathf.Min(maxStack, remaining);
            slot.itemId = id;
            slot.amount = add;
            remaining -= add;
        }

        return remaining;
    }

    public bool RemoveItem(string id, int amount = 1)
    {
        if (amount <= 0 || string.IsNullOrEmpty(id)) return false;
        if (CountItem(id) < amount) return false;

        int remaining = amount;
        for (int i = slots.Count - 1; i >= 0 && remaining > 0; i--)
        {
            InventorySlot slot = slots[i];
            if (slot.IsEmpty || slot.itemId != id) continue;

            int remove = Mathf.Min(slot.amount, remaining);
            slot.amount -= remove;
            remaining -= remove;

            if (slot.amount <= 0) slot.Clear();
        }

        if (!EnsureSprayer()) OnChanged?.Invoke();
        return true;
    }

    public void ClearAll()
    {
        for (int i = 0; i < slots.Count; i++) slots[i].Clear();
        OnChanged?.Invoke();
    }
}

/// <summary>
/// Definisi satu tipe item inventory. Cukup data ringan (bukan ScriptableObject)
/// supaya bisa ditambah langsung dari inspector InventorySystem.
/// </summary>
[System.Serializable]
public class InventoryItemDefinition
{
    public string id = "item";
    public string displayName = "Item";
    public Color color = Color.white;
    public Sprite icon;
    public int maxStack = 20;

    public string ShortLabel
    {
        get
        {
            if (string.IsNullOrEmpty(displayName)) return "?";

            string trimmed = displayName.Trim();
            int lastSpace = trimmed.LastIndexOf(' ');
            if (lastSpace >= 0 && lastSpace < trimmed.Length - 1)
                trimmed = trimmed.Substring(lastSpace + 1);

            return trimmed.Substring(0, 1).ToUpperInvariant();
        }
    }
}
