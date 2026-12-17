using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [General] Panel toko dengan dua tab: BELI BIBIT dan JUAL HASIL.
/// Baris dibuat otomatis saat runtime supaya harga &amp; stok selalu sinkron.
/// Panel memakai blocker transparan (tanpa layar dim) untuk menutup saat tap luar.
/// </summary>
[DisallowMultipleComponent]
public class ShopPanel : MonoBehaviour
{
    public static ShopPanel Instance { get; private set; }

    [Header("Root")]
    public GameObject root;
    public GameObject blocker;

    [Header("Header")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI coinsText;
    public TextMeshProUGUI hintText;

    [Header("Tabs")]
    public Button buyTabButton;
    public Button sellTabButton;
    public TextMeshProUGUI buyTabLabel;
    public TextMeshProUGUI sellTabLabel;
    public GameObject buyPage;
    public GameObject sellPage;

    [Header("Lists")]
    public RectTransform buyContent;
    public RectTransform sellContent;
    [SerializeField] GameObject rowPrefab;
    [SerializeField] Sprite sellButtonSprite;
    [SerializeField] Sprite cardFrameSprite;

    [Header("Footer")]
    public TextMeshProUGUI messageText;

    [Header("Buttons")]
    public Button closeButton;
    public Button blockerButton;

    [Header("References")]
    public ShopStation station;
    public TreeCatalog catalog;
    public InventorySystem inventory;
    public CurrencySystem currency;

    public bool IsOpen => root != null && root.activeSelf;
    public static bool AnyOpen => Instance != null && Instance.IsOpen;

    public static event System.Action OnShopOpened;
    public static event System.Action<string, bool> OnTransactionCompleted;

    const string SkipConfirmPrefKey = "GG.Shop.SkipConfirm";

    public static bool SkipConfirm
    {
        get => PlayerPrefs.GetInt(SkipConfirmPrefKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(SkipConfirmPrefKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    class Row
    {
        public string itemId;
        public int price;
        public bool buy;
        public TextMeshProUGUI name;
        public TextMeshProUGUI detail;
        public TextMeshProUGUI buttonLabel;
        public GameObject coin;
        public Button button;
        public Image accent;
    }

    const string AmmoUpgradeId = "upgrade_ammo";
    const string WaterUpgradeId = "upgrade_water";
    const int HarvestSaleBatch = 10;

    MobileAttackInput weapon;

    MobileAttackInput Weapon => weapon != null
        ? weapon
        : weapon = FindFirstObjectByType<MobileAttackInput>(FindObjectsInactive.Include);

    static bool IsUpgrade(Row row) => row.itemId == AmmoUpgradeId || row.itemId == WaterUpgradeId;

    int UpgradePrice(Row row) => row.itemId == AmmoUpgradeId
        ? Weapon != null ? Weapon.NextUpgradePrice : 0
        : WateringCanSupply.Ensure().NextUpgradePrice;

    void BuyUpgrade(Row row)
    {
        if (currency == null) currency = CurrencySystem.Instance;
        if (currency == null) return;
        if (row.itemId == AmmoUpgradeId && Weapon == null) return;

        int price = UpgradePrice(row);
        if (price <= 0) return;
        if (!currency.TrySpend(price))
        {
            AudioManager.PlayError();
            ShowMessage("Koin tidak cukup.", new Color(0.66f, 0.18f, 0.14f, 1f));
            return;
        }

        if (row.itemId == AmmoUpgradeId) Weapon.SetLevel(Weapon.Level + 1);
        else
        {
            var water = WateringCanSupply.Ensure();
            water.SetLevel(water.Level + 1);
        }
        if (inventory != null) inventory.NotifyEquipmentChanged();
        AudioManager.Play(AudioManager.ShopCoin, 0.85f);
        ShowMessage("Kapasitas meningkat (-" + price + " koin).",
            new Color(0.11f, 0.44f, 0.20f, 1f));
        OnTransactionCompleted?.Invoke(row.itemId, true);
        Refresh();
    }

    void RefreshUpgradeRow(Row row)
    {
        bool ammo = row.itemId == AmmoUpgradeId;
        if (ammo && Weapon == null) { row.button.interactable = false; return; }
        var water = WateringCanSupply.Ensure();
        int price = UpgradePrice(row);
        int current = ammo ? Weapon.magazineSize : water.MaxCharges;
        int next = ammo ? Weapon.NextMagazine : water.NextCapacity;
        bool can = price > 0;
        if (row.name != null) row.name.text = ammo ? "Upgrade Peluru" : "Upgrade Penyiram";
        if (row.detail != null)
            row.detail.text = can
                ? "Kapasitas " + current + " → " + next
                : "Kapasitas maksimum: " + current;
        if (row.buttonLabel != null)
            row.buttonLabel.text = can ? "BELI " + price : "MAKS";
        if (row.coin != null) row.coin.SetActive(can);
        if (row.button != null)
            row.button.interactable = can && currency != null &&
                                      currency.CanAfford(price);
    }

    static readonly Color RowColor = new Color(0.10f, 0.13f, 0.16f, 0.96f);
    static readonly Color RowColorAlt = new Color(0.13f, 0.17f, 0.20f, 0.96f);
    static readonly Color RowSpriteColor = Color.white;
    static readonly Color RowSpriteColorAlt = new Color(0.95f, 0.96f, 0.98f, 1f);
    static readonly Color BuyColor = new Color(0.16f, 0.45f, 0.26f, 1f);
    static readonly Color SellColor = new Color(0.52f, 0.37f, 0.12f, 1f);
    static readonly Color TabActive = new Color(0.20f, 0.55f, 0.32f, 1f);
    static readonly Color TabIdle = new Color(0.14f, 0.17f, 0.20f, 1f);

    readonly List<Row> rows = new List<Row>();
    bool built;
    bool showingBuy = true;
    float messageUntil;
    float nextRefresh;

    [Header("Confirmation (Authored UI)")]
    [SerializeField] GameObject confirmOverlay;
    [SerializeField] Button confirmDimButton;
    [SerializeField] TextMeshProUGUI confirmTitle;
    [SerializeField] TextMeshProUGUI confirmBody;
    [SerializeField] Button dontAskToggleButton;
    [SerializeField] Image dontAskBoxImage;
    [SerializeField] TextMeshProUGUI dontAskMark;
    [SerializeField] Button confirmCancelButton;
    [SerializeField] Button confirmYesButton;
    [SerializeField] Image confirmYesImage;
    [SerializeField] TextMeshProUGUI confirmYesLabel;
    [SerializeField] Button resetConfirmButton;

    Row pendingRow;
    int pendingSaleQuantity;
    bool dontAskChecked;
    bool confirmListenersWired;
    bool resetListenerWired;

    void Awake()
    {
        Instance = this;
        if (catalog == null) catalog = FindFirstObjectByType<TreeCatalog>();
        if (inventory == null) inventory = InventorySystem.Instance;
        if (currency == null) currency = CurrencySystem.Instance;
        EnsureBlockerBehind();
        SetVisible(false);
    }

    /// <summary>
    /// Blocker harus berada di belakang panel. Kalau tidak, blocker menelan
    /// semua klik tombol dan panel terasa "tidak bisa dipencet".
    /// </summary>
    void EnsureBlockerBehind()
    {
        if (blocker == null) return;
        blocker.transform.SetAsFirstSibling();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Open(ShopStation shopStation)
    {
        station = shopStation;

        if (TreeCarePanel.Instance != null) TreeCarePanel.Instance.Close();
        if (DecomposerPanel.Instance != null) DecomposerPanel.Instance.Close();

        if (catalog == null) catalog = FindFirstObjectByType<TreeCatalog>();
        if (inventory == null) inventory = InventorySystem.Instance;
        if (currency == null) currency = CurrencySystem.Instance;

        SetVisible(true);
        AudioManager.PlayPanelOpen();
        CloseConfirm();
        BuildRows();
        EnsureResetConfirmButton();
        ShowPage(true);
        ShowMessage("Pilih bibit untuk ditanam, atau jual hasil panen.", new Color(0.13f, 0.30f, 0.46f, 1f));
        Refresh();
        OnShopOpened?.Invoke();
    }

    public bool IsConfirmOpen => confirmOverlay != null && confirmOverlay.activeSelf;

    public RectTransform GetTutorialTargetButtonRect()
    {
        if (IsConfirmOpen)
        {
            Transform yes = confirmOverlay.transform.Find("Card/ConfirmButton");
            if (yes != null) return (RectTransform)yes;
        }

        if (!showingBuy && buyTabButton != null)
            return (RectTransform)buyTabButton.transform;

        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            if (r != null && r.buy && r.button != null && r.button.interactable && GameItems.IsSeed(r.itemId))
                return (RectTransform)r.button.transform;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            if (r != null && r.buy && r.button != null && r.button.interactable)
                return (RectTransform)r.button.transform;
        }

        return null;
    }

    public void Close()
    {
        bool wasOpen = IsOpen;
        CloseConfirm();
        SetVisible(false);
        if (wasOpen) AudioManager.PlayPanelClose();
    }

    void SetVisible(bool visible)
    {
        if (root != null) root.SetActive(visible);
        if (blocker != null) blocker.SetActive(visible);
    }

    void Update()
    {
        if (!IsOpen) return;

        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.2f;
            Refresh();
        }

        if (messageText != null && messageUntil > 0f && Time.unscaledTime >= messageUntil)
        {
            messageUntil = 0f;
            messageText.text = "";
        }
    }

    // ------------------------------------------------------------------
    // Tab
    // ------------------------------------------------------------------
    public void ShowBuy() { AudioManager.PlayTap(); ShowPage(true); }
    public void ShowSell() { AudioManager.PlayTap(); ShowPage(false); }

    void ShowPage(bool buy)
    {
        showingBuy = buy;

        if (buyPage != null) buyPage.SetActive(buy);
        if (sellPage != null) sellPage.SetActive(!buy);

        if (buyTabButton != null)
            buyTabButton.image.color = buyTabButton.image.sprite != null
                ? (buy ? Color.white : new Color(.72f, .72f, .72f, 1f)) : (buy ? TabActive : TabIdle);
        if (sellTabButton != null)
            sellTabButton.image.color = sellTabButton.image.sprite != null
                ? (buy ? new Color(.72f, .72f, .72f, 1f) : Color.white) : (buy ? TabIdle : TabActive);

        if (buyTabLabel != null) buyTabLabel.color = buy ? Color.white : new Color(0.92f, 0.94f, 0.96f, 0.90f);
        if (sellTabLabel != null) sellTabLabel.color = buy ? new Color(0.92f, 0.94f, 0.96f, 0.90f) : Color.white;

        if (hintText != null)
            hintText.text = buy
                ? "Bibit ditanam lewat tombol EDIT di mode isometrik."
                : "Jual pupuk & komoditas hasil pohon dewasa.";
    }

    // ------------------------------------------------------------------
    // Bangun baris
    // ------------------------------------------------------------------
    void BuildRows()
    {
        if (built || buyContent == null || sellContent == null) return;

        ClearChildren(buyContent);
        ClearChildren(sellContent);
        rows.Clear();

        int index = 0;

        if (catalog != null && catalog.variants != null)
        {
            for (int i = 0; i < catalog.variants.Length; i++)
            {
                TreeVariant variant = catalog.variants[i];
                if (variant == null) continue;

                Row row = AddRow(buyContent, variant.seedItemId, variant.seedPrice, true, index++);
                if (row != null && row.name != null)
                    row.name.text = "Bibit " + ShortTreeName(variant);
            }
        }

        // Pupuk dibeli lebih mahal daripada harga jualnya (beli 12, jual 6).
        Row fertilizer = AddRow(buyContent, GameItems.Fertilizer, 12, true, index++);
        if (fertilizer != null && fertilizer.name != null)
            fertilizer.name.text = "Pupuk (kebal hama)";

        Row lamp = AddRow(buyContent, GameItems.SunLamp, 24, true, index++);
        if (lamp != null && lamp.name != null)
            lamp.name.text = "Lampu Matahari";

        AddRow(buyContent, AmmoUpgradeId, 0, true, index++);
        AddRow(buyContent, WaterUpgradeId, 0, true, index++);

        index = 0;

        AddSellRow(GameItems.Fertilizer, "Pupuk", 6, index++);

        if (catalog != null && catalog.variants != null)
        {
            for (int i = 0; i < catalog.variants.Length; i++)
            {
                TreeVariant variant = catalog.variants[i];
                if (variant == null) continue;

                AddSellRow(variant.commodityItemId, variant.commodityName, variant.commodityPrice, index++);
            }
        }

        AddSellRow(GameItems.OakHarvest.Id, GameItems.OakHarvest.Name, GameItems.OakHarvest.Price, index++);
        AddSellRow(GameItems.PineHarvest.Id, GameItems.PineHarvest.Name, GameItems.PineHarvest.Price, index++);
        AddSellRow(GameItems.PalmHarvest.Id, GameItems.PalmHarvest.Name, GameItems.PalmHarvest.Price, index++);
        AddSellRow(GameItems.Wood, "Wood", 12, index);

        built = true;
    }

    static void ClearChildren(RectTransform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
            Destroy(parent.GetChild(i).gameObject);
    }

    static string ShortTreeName(TreeVariant variant)
    {
        if (variant == null) return "Pohon";

        string name = variant.displayName;
        if (name.StartsWith("Pohon ")) name = name.Substring(6);
        return name;
    }

    void AddSellRow(string itemId, string label, int price, int index)
    {
        Row row = AddRow(sellContent, itemId, price, false, index);
        if (row != null && row.name != null) row.name.text = label;
    }

    Row AddRow(RectTransform parent, string itemId, int price, bool buy, int index)
    {
        if (string.IsNullOrEmpty(itemId)) return null;
        var prefab = rowPrefab != null ? rowPrefab : Resources.Load<GameObject>("UI/ShopRow");
        var go = Instantiate(prefab, parent, false);
        go.name = "Row_" + itemId;
        var bg = go.GetComponent<Image>();
        bg.color = bg.sprite != null
            ? (index % 2 == 0 ? RowSpriteColor : RowSpriteColorAlt)
            : (index % 2 == 0 ? RowColor : RowColorAlt);
        var row = new Row { itemId = itemId, price = price, buy = buy,
            name = go.transform.Find("Name").GetComponent<TextMeshProUGUI>(),
            detail = go.transform.Find("Detail").GetComponent<TextMeshProUGUI>(),
            button = go.transform.Find("Action").GetComponent<Button>(),
            buttonLabel = go.transform.Find("Action/Label").GetComponent<TextMeshProUGUI>(),
            coin = go.transform.Find("Action/Coin").gameObject,
            accent = go.transform.Find("Accent").GetComponent<Image>() };
        row.accent.color = ItemColor(itemId);
        var icon = go.transform.Find("Icon").GetComponent<Image>();
        string iconItemId = itemId == AmmoUpgradeId ? GameItems.Sprayer
            : itemId == WaterUpgradeId ? GameItems.WateringCan : itemId;
        var definition = inventory != null ? inventory.GetDefinition(iconItemId) : null;
        icon.sprite = definition != null ? definition.icon : null;
        if (IsUpgrade(row)) icon.preserveAspect = true;
        icon.color = icon.sprite != null ? Color.white : ItemColor(itemId);
        if (!buy && sellButtonSprite != null) row.button.image.sprite = sellButtonSprite;
        row.button.image.color = row.button.image.sprite != null ? Color.white : (buy ? BuyColor : SellColor);
        row.buttonLabel.text = (buy ? "BELI " : "JUAL ") + price;
        if (row.coin != null) row.coin.SetActive(price > 0);
        row.button.onClick.AddListener(() => HandleRow(row));
        rows.Add(row);
        return row;
    }

#if UNITY_EDITOR
    Row BuildRowForEditor(RectTransform parent, string itemId, int price, bool buy, int index)
    {
        if (string.IsNullOrEmpty(itemId)) return null;

        Row row = new Row { itemId = itemId, price = price, buy = buy };

        GameObject rowObject = new GameObject("Row_" + itemId, typeof(RectTransform), typeof(LayoutElement));
        rowObject.transform.SetParent(parent, false);

        RectTransform rowRect = (RectTransform)rowObject.transform;
        // 74: tujuh baris beli harus muat tanpa terpotong.
        rowRect.sizeDelta = new Vector2(0f, 74f);

        LayoutElement layout = rowObject.GetComponent<LayoutElement>();
        layout.preferredHeight = 74f;

        Image background = rowObject.AddComponent<Image>();
        background.color = index % 2 == 0 ? RowColor : RowColorAlt;

        Color itemColor = ItemColor(itemId);

        // Strip warna item di sisi kiri.
        RectTransform accentRect = MakeRect("Accent", rowObject.transform);
        accentRect.anchorMin = new Vector2(0f, 0f);
        accentRect.anchorMax = new Vector2(0f, 1f);
        accentRect.pivot = new Vector2(0f, 0.5f);
        accentRect.sizeDelta = new Vector2(8f, 0f);
        accentRect.anchoredPosition = Vector2.zero;
        row.accent = accentRect.gameObject.AddComponent<Image>();
        row.accent.color = itemColor;
        row.accent.raycastTarget = false;

        // Kotak ikon.
        RectTransform iconRect = MakeRect("Icon", rowObject.transform);
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.sizeDelta = new Vector2(56f, 56f);
        iconRect.anchoredPosition = new Vector2(24f, 0f);

        Image icon = iconRect.gameObject.AddComponent<Image>();
        icon.color = itemColor;
        icon.raycastTarget = false;

        // Nama item.
        RectTransform nameRect = MakeRect("Name", rowObject.transform);
        nameRect.anchorMin = new Vector2(0f, 0.5f);
        nameRect.anchorMax = new Vector2(0f, 0.5f);
        nameRect.pivot = new Vector2(0f, 0.5f);
        nameRect.sizeDelta = new Vector2(430f, 34f);
        nameRect.anchoredPosition = new Vector2(96f, 16f);

        row.name = nameRect.gameObject.AddComponent<TextMeshProUGUI>();
        row.name.font = UIFonts.Bold;
        row.name.fontSize = 26;
        row.name.fontStyle = FontStyles.Normal;
        row.name.alignment = TextAlignmentOptions.Left;
        row.name.color = new Color(0.94f, 0.96f, 0.98f);
        row.name.raycastTarget = false;

        // Keterangan harga / stok.
        RectTransform detailRect = MakeRect("Detail", rowObject.transform);
        detailRect.anchorMin = new Vector2(0f, 0.5f);
        detailRect.anchorMax = new Vector2(0f, 0.5f);
        detailRect.pivot = new Vector2(0f, 0.5f);
        detailRect.sizeDelta = new Vector2(430f, 28f);
        detailRect.anchoredPosition = new Vector2(96f, -18f);

        row.detail = detailRect.gameObject.AddComponent<TextMeshProUGUI>();
        row.detail.font = UIFonts.Body;
        row.detail.fontSize = 20;
        row.detail.alignment = TextAlignmentOptions.Left;
        row.detail.color = new Color(0.68f, 0.76f, 0.82f);
        row.detail.raycastTarget = false;

        // Tombol aksi.
        GameObject buttonObject = new GameObject("Action", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(rowObject.transform, false);

        RectTransform buttonRect = (RectTransform)buttonObject.transform;
        buttonRect.anchorMin = new Vector2(1f, 0.5f);
        buttonRect.anchorMax = new Vector2(1f, 0.5f);
        buttonRect.pivot = new Vector2(1f, 0.5f);
        buttonRect.sizeDelta = new Vector2(210f, 64f);
        buttonRect.anchoredPosition = new Vector2(-16f, 0f);

        Image buttonImage = buttonObject.GetComponent<Image>();
        buttonImage.color = buy ? BuyColor : SellColor;

        row.button = buttonObject.GetComponent<Button>();
        row.button.targetGraphic = buttonImage;
        row.button.transition = Selectable.Transition.ColorTint;

        ColorBlock colors = row.button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.85f, 1f, 0.9f);
        colors.pressedColor = new Color(0.7f, 0.88f, 0.76f);
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.55f);
        row.button.colors = colors;

        RectTransform labelRect = MakeRect("Label", buttonObject.transform);
        Stretch(labelRect);

        row.buttonLabel = labelRect.gameObject.AddComponent<TextMeshProUGUI>();
        row.buttonLabel.font = UIFonts.Bold;
        row.buttonLabel.text = (buy ? "BELI " : "JUAL ") + price;
        row.buttonLabel.fontSize = 23;
        row.buttonLabel.fontStyle = FontStyles.Normal;
        row.buttonLabel.alignment = TextAlignmentOptions.Center;
        row.buttonLabel.color = Color.white;
        row.buttonLabel.margin = new Vector4(60f, 0f, 0f, 0f);
        row.buttonLabel.raycastTarget = false;

        RectTransform coinRect = MakeRect("Coin", buttonObject.transform);
        coinRect.SetSiblingIndex(0);
        coinRect.anchorMin = new Vector2(0f, 0.5f);
        coinRect.anchorMax = new Vector2(0f, 0.5f);
        coinRect.pivot = new Vector2(0f, 0.5f);
        coinRect.anchoredPosition = new Vector2(12f, 0f);
        coinRect.sizeDelta = new Vector2(40f, 40f);

        Image coinImage = coinRect.gameObject.AddComponent<Image>();
        coinImage.sprite = CoinSprite();
        coinImage.color = new Color(1f, 0.8627451f, 0.43529412f, 1f);
        coinImage.raycastTarget = false;
        coinImage.gameObject.SetActive(price > 0);
        row.coin = coinImage.gameObject;

        Row captured = row;
        row.button.onClick.AddListener(() => HandleRow(captured));

        rows.Add(row);
        return row;
    }

    static Sprite coinSprite;

    /// <summary>Sprite koin emas: CircleRed dari sheet button.png (sama seperti ikon koin HUD).</summary>
    static Sprite CoinSprite()
    {
        if (coinSprite != null) return coinSprite;

        UnityEngine.Object[] assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/2dAssets/button.png");
        for (int i = 0; i < assets.Length; i++)
            if (assets[i] is Sprite sprite && sprite.name == "CircleRed")
            {
                coinSprite = sprite;
                break;
            }

        return coinSprite;
    }

    // ------------------------------------------------------------------
    // Aksi
    // ------------------------------------------------------------------
#endif

    void HandleRow(Row row)
    {
        if (row == null) return;

        if (inventory == null) inventory = InventorySystem.Instance;
        if (currency == null) currency = CurrencySystem.Instance;
        if (inventory == null || currency == null) return;

        // Pre-validate before showing confirmation so impossible clicks fail immediately.
        if (!CanExecuteRow(row, out string failMessage))
        {
            if (!string.IsNullOrEmpty(failMessage))
                ShowMessage(failMessage, new Color(0.66f, 0.18f, 0.14f, 1f));
            return;
        }

        if (SkipConfirm)
        {
            ExecuteRow(row);
            return;
        }

        OpenConfirm(row);
    }

    int SaleQuantity(Row row) => Mathf.Min(row.itemId == GameItems.Fertilizer ? 1 : HarvestSaleBatch, inventory.CountItem(row.itemId));

    bool CanExecuteRow(Row row, out string failMessage)
    {
        failMessage = null;
        if (IsUpgrade(row))
        {
            int price = UpgradePrice(row);
            if (price <= 0) return false;
            if (!currency.CanAfford(price))
            {
                failMessage = "Koin tidak cukup.";
                return false;
            }
            return true;
        }

        if (row.buy)
        {
            if (!currency.CanAfford(row.price))
            {
                failMessage = "Koin tidak cukup.";
                return false;
            }
            return true;
        }

        if (inventory.CountItem(row.itemId) <= 0)
        {
            failMessage = "Tidak ada " + ItemName(row.itemId) + " untuk dijual.";
            return false;
        }

        return true;
    }

    void ExecuteRow(Row row, int confirmedSaleQuantity = 0)
    {
        if (row == null) return;

        if (IsUpgrade(row))
        {
            BuyUpgrade(row);
            return;
        }

        if (row.buy)
        {
            if (!currency.TrySpend(row.price))
            {
                AudioManager.PlayError();
                ShowMessage("Koin tidak cukup.", new Color(0.66f, 0.18f, 0.14f, 1f));
                return;
            }

            if (!inventory.AddItem(row.itemId, 1))
            {
                currency.Add(row.price);
                AudioManager.PlayError();
                ShowMessage("Inventory penuh.", new Color(0.66f, 0.18f, 0.14f, 1f));
                return;
            }

            AudioManager.Play(AudioManager.ShopCoin, 0.82f);
            ShowMessage("Membeli 1 " + ItemName(row.itemId) + " (-" + row.price + " koin).",
                new Color(0.11f, 0.44f, 0.20f, 1f));
            OnTransactionCompleted?.Invoke(row.itemId, true);
        }
        else
        {
            int quantity = confirmedSaleQuantity > 0 ? confirmedSaleQuantity : SaleQuantity(row);
            if (quantity <= 0 || inventory.CountItem(row.itemId) < quantity)
            {
                AudioManager.PlayError();
                ShowMessage("Tidak ada " + ItemName(row.itemId) + " untuk dijual.",
                    new Color(0.66f, 0.18f, 0.14f, 1f));
                return;
            }

            if (!inventory.RemoveItem(row.itemId, quantity)) return;

            int total = row.price * quantity;
            currency.Add(total);
            AudioManager.Play(AudioManager.ShopCoin, 0.82f);
            ShowMessage("Menjual " + quantity + " " + ItemName(row.itemId) + " (+" + total + " koin).",
                new Color(0.11f, 0.44f, 0.20f, 1f));
            OnTransactionCompleted?.Invoke(row.itemId, false);
        }

        Refresh();
    }

    // ------------------------------------------------------------------
    // Confirmation Card (Buy / Sell + "Don't ask again")
    // ------------------------------------------------------------------
    void OpenConfirm(Row row)
    {
        EnsureConfirmCard();
        if (confirmOverlay == null)
        {
            ExecuteRow(row);
            return;
        }

        pendingRow = row;
        pendingSaleQuantity = row.buy ? 0 : SaleQuantity(row);
        dontAskChecked = false;
        RefreshDontAskVisual();

        int price = IsUpgrade(row) ? UpgradePrice(row) : row.price * (row.buy ? 1 : pendingSaleQuantity);
        string displayName = row.name != null && !string.IsNullOrEmpty(row.name.text) ? row.name.text : ItemName(row.itemId);
        if (!row.buy) displayName += " x" + pendingSaleQuantity;

        int currentCoins = currency != null ? currency.coins : 0;
        int nextCoins = row.buy ? currentCoins - price : currentCoins + price;

        if (confirmTitle != null)
            confirmTitle.text = row.buy ? "CONFIRM PURCHASE" : "CONFIRM SALE";

        if (confirmBody != null)
        {
            string sign = row.buy ? "-" : "+";
            confirmBody.text = displayName + "\n" +
                               "Price: " + sign + price + " coins\n" +
                               "Coins: " + currentCoins + " -> " + nextCoins;
        }

        if (confirmYesLabel != null)
            confirmYesLabel.text = row.buy ? "YES, BUY" : "YES, SELL";

        if (confirmYesImage != null)
        {
            Sprite yesSprite = row.buy
                ? (buyTabButton != null && buyTabButton.image != null ? buyTabButton.image.sprite : null)
                : sellButtonSprite;
            confirmYesImage.sprite = yesSprite;
            confirmYesImage.type = yesSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            confirmYesImage.pixelsPerUnitMultiplier = 6.5f;
            confirmYesImage.color = yesSprite != null ? Color.white : (row.buy ? BuyColor : SellColor);
        }

        confirmOverlay.transform.SetAsLastSibling();
        confirmOverlay.SetActive(true);
    }

    void CloseConfirm()
    {
        pendingRow = null;
        pendingSaleQuantity = 0;
        if (confirmOverlay != null) confirmOverlay.SetActive(false);
    }

    void ConfirmPending()
    {
        Row row = pendingRow;
        int quantity = pendingSaleQuantity;
        if (dontAskChecked) SkipConfirm = true;
        CloseConfirm();
        RefreshResetConfirmButton();
        if (row != null) ExecuteRow(row, quantity);
    }

    void ToggleDontAsk()
    {
        dontAskChecked = !dontAskChecked;
        RefreshDontAskVisual();
    }

    void RefreshDontAskVisual()
    {
        if (dontAskBoxImage != null)
            dontAskBoxImage.color = dontAskChecked
                ? new Color(0.18f, 0.58f, 0.28f, 1f)
                : new Color(0.32f, 0.36f, 0.42f, 0.32f);
        if (dontAskMark != null)
            dontAskMark.text = dontAskChecked ? "V" : "";
    }

    void EnsureConfirmCard()
    {
        if (confirmOverlay != null)
        {
            WireConfirmListeners();
            return;
        }
        if (root == null) return;

        Transform parent = root.transform.parent != null ? root.transform.parent : root.transform;
        confirmOverlay = new GameObject("ShopConfirmOverlay", typeof(RectTransform), typeof(Image), typeof(Button));
        confirmOverlay.layer = LayerMask.NameToLayer("UI");
        RectTransform overlayRect = (RectTransform)confirmOverlay.transform;
        overlayRect.SetParent(parent, false);
        RuntimeUI.Stretch(overlayRect, -200f);

        Image dim = confirmOverlay.GetComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.62f);
        Button dimBtn = confirmOverlay.GetComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        confirmDimButton = dimBtn;
        dimBtn.onClick.AddListener(CloseConfirm);

        // Card container (game-themed FrameCream 9-slice)
        Sprite frameSprite = cardFrameSprite;
        if (frameSprite == null && root != null)
        {
            Image rootImg = root.GetComponent<Image>();
            if (rootImg != null) frameSprite = rootImg.sprite;
        }

        RectTransform cardRect = MakeRect("Card", confirmOverlay.transform);
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(660f, 440f);
        Image cardBg = cardRect.gameObject.AddComponent<Image>();
        cardBg.sprite = frameSprite;
        cardBg.type = frameSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        cardBg.pixelsPerUnitMultiplier = 5.5f;
        cardBg.color = frameSprite != null ? Color.white : new Color(0.92f, 0.89f, 0.84f, 0.99f);

        // Title
        RectTransform titleRect = MakeRect("Title", cardRect);
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.sizeDelta = new Vector2(-88f, 48f);
        titleRect.anchoredPosition = new Vector2(0f, -38f);
        confirmTitle = titleRect.gameObject.AddComponent<TextMeshProUGUI>();
        confirmTitle.font = UIFonts.Headline != null ? UIFonts.Headline : UIFonts.Bold;
        confirmTitle.fontSize = 34;
        confirmTitle.alignment = TextAlignmentOptions.Center;
        confirmTitle.color = new Color32(26, 56, 36, 255);
        confirmTitle.raycastTarget = false;

        // Body
        RectTransform bodyRect = MakeRect("Body", cardRect);
        bodyRect.anchorMin = new Vector2(0f, 1f);
        bodyRect.anchorMax = new Vector2(1f, 1f);
        bodyRect.pivot = new Vector2(0.5f, 1f);
        bodyRect.sizeDelta = new Vector2(-96f, 128f);
        bodyRect.anchoredPosition = new Vector2(0f, -100f);
        confirmBody = bodyRect.gameObject.AddComponent<TextMeshProUGUI>();
        confirmBody.font = UIFonts.Bold != null ? UIFonts.Bold : UIFonts.Body;
        confirmBody.fontSize = 25;
        confirmBody.lineSpacing = 8f;
        confirmBody.alignment = TextAlignmentOptions.Center;
        confirmBody.color = new Color32(34, 38, 48, 255);
        confirmBody.raycastTarget = false;

        // "Don't ask again" touch-friendly toggle row
        RectTransform toggleRect = MakeRect("DontAskRow", cardRect);
        toggleRect.anchorMin = new Vector2(0.5f, 0f);
        toggleRect.anchorMax = new Vector2(0.5f, 0f);
        toggleRect.pivot = new Vector2(0.5f, 0f);
        toggleRect.sizeDelta = new Vector2(540f, 54f);
        toggleRect.anchoredPosition = new Vector2(0f, 134f);
        Image toggleBg = toggleRect.gameObject.AddComponent<Image>();
        toggleBg.color = new Color(0.14f, 0.18f, 0.22f, 0.10f);
        Button toggleBtn = toggleRect.gameObject.AddComponent<Button>();
        toggleBtn.transition = Selectable.Transition.ColorTint;
        dontAskToggleButton = toggleBtn;
        toggleBtn.onClick.AddListener(ToggleDontAsk);

        RectTransform boxRect = MakeRect("CheckBox", toggleRect);
        boxRect.anchorMin = new Vector2(0f, 0.5f);
        boxRect.anchorMax = new Vector2(0f, 0.5f);
        boxRect.pivot = new Vector2(0f, 0.5f);
        boxRect.sizeDelta = new Vector2(36f, 36f);
        boxRect.anchoredPosition = new Vector2(18f, 0f);
        dontAskBoxImage = boxRect.gameObject.AddComponent<Image>();
        dontAskBoxImage.raycastTarget = false;

        RectTransform markRect = MakeRect("Mark", boxRect);
        Stretch(markRect);
        dontAskMark = markRect.gameObject.AddComponent<TextMeshProUGUI>();
        dontAskMark.font = UIFonts.Bold;
        dontAskMark.fontSize = 24;
        dontAskMark.alignment = TextAlignmentOptions.Center;
        dontAskMark.color = Color.white;
        dontAskMark.raycastTarget = false;

        RectTransform toggleLblRect = MakeRect("Label", toggleRect);
        toggleLblRect.anchorMin = new Vector2(0f, 0f);
        toggleLblRect.anchorMax = new Vector2(1f, 1f);
        toggleLblRect.offsetMin = new Vector2(68f, 0f);
        toggleLblRect.offsetMax = new Vector2(-16f, 0f);
        TextMeshProUGUI toggleLbl = toggleLblRect.gameObject.AddComponent<TextMeshProUGUI>();
        toggleLbl.font = UIFonts.Bold != null ? UIFonts.Bold : UIFonts.Body;
        toggleLbl.fontSize = 21;
        toggleLbl.alignment = TextAlignmentOptions.MidlineLeft;
        toggleLbl.color = new Color32(34, 38, 48, 255);
        toggleLbl.text = "Don't ask again";
        toggleLbl.raycastTarget = false;

        // Cancel button
        Sprite redSprite = closeButton != null && closeButton.image != null ? closeButton.image.sprite : null;
        confirmCancelButton = CreateConfirmButton(cardRect, "CancelButton", "CANCEL", new Vector2(-146f, 48f),
            redSprite, new Color(0.62f, 0.22f, 0.22f, 1f), CloseConfirm, out _, out _);

        // Confirm button
        Sprite greenSprite = buyTabButton != null && buyTabButton.image != null ? buyTabButton.image.sprite : null;
        confirmYesButton = CreateConfirmButton(cardRect, "ConfirmButton", "YES, BUY", new Vector2(146f, 48f),
            greenSprite, BuyColor, ConfirmPending, out confirmYesImage, out confirmYesLabel);

        confirmListenersWired = true;
        confirmOverlay.SetActive(false);
    }

    void WireConfirmListeners()
    {
        if (confirmListenersWired) return;
        confirmListenersWired = true;
        if (confirmDimButton != null) confirmDimButton.onClick.AddListener(CloseConfirm);
        if (dontAskToggleButton != null) dontAskToggleButton.onClick.AddListener(ToggleDontAsk);
        if (confirmCancelButton != null) confirmCancelButton.onClick.AddListener(CloseConfirm);
        if (confirmYesButton != null) confirmYesButton.onClick.AddListener(ConfirmPending);
    }

    Button CreateConfirmButton(Transform parent, string name, string text, Vector2 pos,
        Sprite sprite, Color fallbackColor, UnityEngine.Events.UnityAction onClick,
        out Image imgOut, out TextMeshProUGUI labelOut)
    {
        RectTransform rect = MakeRect(name, parent);
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(256f, 68f);
        rect.anchoredPosition = pos;

        imgOut = rect.gameObject.AddComponent<Image>();
        imgOut.sprite = sprite;
        imgOut.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
        imgOut.pixelsPerUnitMultiplier = 6.5f;
        imgOut.color = sprite != null ? Color.white : fallbackColor;

        Button btn = rect.gameObject.AddComponent<Button>();
        btn.targetGraphic = imgOut;
        btn.onClick.AddListener(onClick);

        RectTransform lblRect = MakeRect("Label", rect);
        lblRect.anchorMin = Vector2.zero;
        lblRect.anchorMax = Vector2.one;
        lblRect.offsetMin = new Vector2(12f, 12f);
        lblRect.offsetMax = new Vector2(-12f, -4f);

        labelOut = lblRect.gameObject.AddComponent<TextMeshProUGUI>();
        labelOut.font = UIFonts.Bold;
        labelOut.fontSize = 23;
        labelOut.alignment = TextAlignmentOptions.Center;
        labelOut.color = Color.white;
        labelOut.text = text;
        labelOut.raycastTarget = false;
        return btn;
    }

    void EnsureResetConfirmButton()
    {
        if (resetConfirmButton != null)
        {
            if (!resetListenerWired)
            {
                resetListenerWired = true;
                resetConfirmButton.onClick.AddListener(HandleResetConfirm);
            }
            RefreshResetConfirmButton();
            return;
        }
        if (root == null) return;

        RectTransform rect = MakeRect("ResetConfirmButton", root.transform);
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.sizeDelta = new Vector2(228f, 44f);
        rect.anchoredPosition = new Vector2(-56f, 46f);

        Image bg = rect.gameObject.AddComponent<Image>();
        Sprite amberSprite = sellButtonSprite;
        bg.sprite = amberSprite;
        bg.type = amberSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        bg.pixelsPerUnitMultiplier = 7.5f;
        bg.color = amberSprite != null ? Color.white : new Color(0.52f, 0.37f, 0.12f, 0.95f);

        resetConfirmButton = rect.gameObject.AddComponent<Button>();
        resetConfirmButton.targetGraphic = bg;
        resetListenerWired = true;
        resetConfirmButton.onClick.AddListener(HandleResetConfirm);

        RectTransform lblRect = MakeRect("Label", rect);
        lblRect.anchorMin = Vector2.zero;
        lblRect.anchorMax = Vector2.one;
        lblRect.offsetMin = new Vector2(10f, 8f);
        lblRect.offsetMax = new Vector2(-10f, -4f);
        TextMeshProUGUI lbl = lblRect.gameObject.AddComponent<TextMeshProUGUI>();
        lbl.font = UIFonts.Bold;
        lbl.fontSize = 20;
        lbl.alignment = TextAlignmentOptions.Center;
        lbl.color = Color.white;
        lbl.text = "Re-enable Confirm";
        lbl.raycastTarget = false;

        RefreshResetConfirmButton();
    }

    void HandleResetConfirm()
    {
        SkipConfirm = false;
        RefreshResetConfirmButton();
        ShowMessage("Buy/sell confirmation re-enabled.", new Color(0.13f, 0.30f, 0.46f, 1f));
    }

    void RefreshResetConfirmButton()
    {
        if (resetConfirmButton != null)
            resetConfirmButton.gameObject.SetActive(SkipConfirm);
    }

    string ItemName(string itemId)
    {
        if (inventory != null)
        {
            InventoryItemDefinition definition = inventory.GetDefinition(itemId);
            if (definition != null) return definition.displayName;
        }

        return itemId;
    }

    Color ItemColor(string itemId)
    {
        if (inventory != null)
        {
            InventoryItemDefinition definition = inventory.GetDefinition(itemId);
            if (definition != null) return definition.color;
        }

        return new Color(0.6f, 0.7f, 0.6f);
    }

    // ------------------------------------------------------------------
    // Refresh
    // ------------------------------------------------------------------
    void Refresh()
    {
        if (inventory == null) inventory = InventorySystem.Instance;
        if (currency == null) currency = CurrencySystem.Instance;

        if (coinsText != null)
            coinsText.text = (currency != null ? currency.coins : 0) + " koin";

        RefreshResetConfirmButton();

        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            if (IsUpgrade(row))
            {
                RefreshUpgradeRow(row);
                continue;
            }

            int owned = inventory != null ? inventory.CountItem(row.itemId) : 0;
            int saleQuantity = row.buy || inventory == null ? 0 : SaleQuantity(row);

            if (row.detail != null)
            {
                row.detail.text = row.buy
                    ? "Harga " + row.price + " koin   -   punya " + owned
                    : "Laku " + row.price + " koin   -   punya " + owned;
            }

            if (row.button != null)
            {
                row.button.interactable = row.buy
                    ? currency != null && currency.CanAfford(row.price)
                    : owned > 0;
            }
            if (!row.buy && row.buttonLabel != null)
                row.buttonLabel.text = saleQuantity > 0 ? "JUAL x" + saleQuantity : "JUAL";

            if (row.accent != null && row.buy)
                row.accent.color = ItemColor(row.itemId);
        }
    }

    void ShowMessage(string message, Color color)
    {
        if (messageText == null) return;

        messageText.text = message;
        messageText.color = color;
        messageUntil = Time.unscaledTime + 3f;
    }

    // ------------------------------------------------------------------
    // Helper
    // ------------------------------------------------------------------
    static RectTransform MakeRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");

        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
