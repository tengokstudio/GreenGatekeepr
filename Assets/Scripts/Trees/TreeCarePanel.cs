using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [General] Panel perawatan pohon. Terbuka saat bibit/tunas di-tap.
/// Dua tombol: Siram (wajib, memakai Penyiram permanen) dan Pupuk (opsional,
/// mempercepat tumbuh + menambah HP, hanya saat belum dewasa).
/// Panel tidak memakai layar dim; ada blocker transparan full screen supaya tap
/// di luar panel menutup panel dan tidak tembus ke dunia.
/// </summary>
[DisallowMultipleComponent]
public class TreeCarePanel : MonoBehaviour
{
    public static TreeCarePanel Instance { get; private set; }

    [Header("Root")]
    public GameObject root;
    public GameObject blocker;

    [Header("Text")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI stageText;
    public TextMeshProUGUI toolsText;
    public TextMeshProUGUI messageText;

    [Header("Buttons")]
    public Button fertilizerButton;
    public Button waterButton;
    public Button closeButton;
    public Button blockerButton;
    public Button harvestButton;
    public Sprite harvestMarkerSprite;

    [Header("Button Labels")]
    public TextMeshProUGUI fertilizerLabel;
    public TextMeshProUGUI waterLabel;

    public TreeGrowth CurrentTree { get; private set; }
    public bool IsOpen => root != null && root.activeSelf;

    float messageUntil;

    void Awake()
    {
        Instance = this;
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

    public static bool AnyOpen => Instance != null && Instance.IsOpen;

    // ------------------------------------------------------------------
    // Buka / tutup
    // ------------------------------------------------------------------
    public void Open(TreeGrowth growth)
    {
        if (growth == null) return;

        if (ShopPanel.Instance != null) ShopPanel.Instance.Close();
        if (DecomposerPanel.Instance != null) DecomposerPanel.Instance.Close();

        CurrentTree = growth;
        SetVisible(true);
        AudioManager.PlayPanelOpen();
        ShowMessage(growth.IsMature
            ? "Pupuk membuat pohon kebal hama " + Mathf.RoundToInt(TreeGrowth.ImmunityDuration) + " detik."
            : "Siram untuk mulai tumbuh. Pupuk: kebal hama, +30% cepat, +25% HP.",
            new Color(0.13f, 0.30f, 0.46f, 1f));
        Refresh();
    }

    public void Close()
    {
        bool wasOpen = IsOpen;
        CurrentTree = null;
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

        if (CurrentTree == null || CurrentTree.tree == null || !CurrentTree.tree.IsAlive)
        {
            Close();
            return;
        }

        Refresh();

        if (messageText != null && messageUntil > 0f && Time.unscaledTime >= messageUntil)
        {
            messageUntil = 0f;
            messageText.text = "";
        }
    }

    // ------------------------------------------------------------------
    // Tombol
    // ------------------------------------------------------------------
    public void ApplyFertilizer() => Apply(TreeCareType.Fertilizer);
    public void ApplyWater() => Apply(TreeCareType.Water);

    public void Harvest()
    {
        if (CurrentTree == null) return;
        TreeCareResult result = CurrentTree.Harvest();
        if (!result.success) AudioManager.PlayError();
        ShowMessage(result.message, result.success
            ? new Color(0.11f, 0.44f, 0.20f, 1f)
            : new Color(0.66f, 0.18f, 0.14f, 1f));
        Refresh();
    }

    void Apply(TreeCareType type)
    {
        if (CurrentTree == null) return;

        TreeCareResult result = CurrentTree.ApplyCare(type);
        if (result.success)
        {
            if (type == TreeCareType.Water) AudioManager.Play(AudioManager.TreeWater, 0.85f);
            else if (type == TreeCareType.Fertilizer) AudioManager.Play(AudioManager.TreeFertilize, 0.85f);
        }
        else
        {
            AudioManager.PlayError();
        }
        ShowMessage(result.message, result.success
            ? new Color(0.11f, 0.44f, 0.20f, 1f)
            : new Color(0.66f, 0.18f, 0.14f, 1f));

        Refresh();
    }

    // ------------------------------------------------------------------
    // Refresh
    // ------------------------------------------------------------------
    void Refresh()
    {
        if (CurrentTree == null) return;

        TreeGrowth growth = CurrentTree;
        TreeVariant variant = growth.variant;

        if (titleText != null)
        {
            string title = variant == null ? "Tree" :
                variant.id == "tree_pohon" && variant.displayName == "Pohon"
                    ? "Oak Tree" : Localization.ToEnglish(variant.displayName);
            if (growth.tree != null && growth.tree.IsImmune)
                title += " (pest immune " + FormatSeconds(growth.tree.immuneTimer) + ")";
            titleText.text = title;
        }

        if (stageText != null)
        {
            if (growth.IsMature)
            {
                stageText.text = growth.CanProduce
                    ? "Mature tree - " + Localization.ToEnglish(variant.commodityName) + " in " +
                      FormatSeconds(Mathf.Max(1f, growth.commodityInterval) - growth.commodityTimer)
                    : "Mature tree";
            }
            else if (growth.IsGrowing)
            {
                stageText.text = growth.StageName + "  -  tumbuh " +
                                 Mathf.CeilToInt(growth.RemainingTime) + " detik lagi";
            }
            else
            {
                stageText.text = growth.StageName + "  (tahap " +
                                 (growth.stageIndex + 1) + "/" + TreeGrowth.MatureStage +
                                 ")  -  wajib disiram, pupuk opsional";
            }
        }

        InventorySystem inventory = InventorySystem.Instance;

        if (toolsText != null)
        {
            int fertilizer = inventory != null ? inventory.CountItem(GameItems.Fertilizer) : 0;
            bool can = inventory != null && inventory.CountItem(GameItems.WateringCan) > 0;

            WateringCanSupply supply = WateringCanSupply.Ensure();
            bool showHarvest = growth.CanProduce && variant.HarvestItem.Id != null;
            string water = supply != null ? supply.Label : "tidak diketahui";
            if (supply != null && !showHarvest) water += " air";
            string separator = showHarvest ? " | " : "   |   ";

            toolsText.text = "Penyiram: " + (can ? water : "TIDAK ADA") +
                             separator + "Pupuk: " + fertilizer;
            if (showHarvest)
            {
                toolsText.text += separator + "Harvest " + variant.HarvestItem.Name +
                                  (growth.HarvestReady ? " ready" : " in " +
                                   FormatSeconds(TreeGrowth.HarvestInterval - growth.harvestTimer));
            }
            else if (!growth.IsMature)
            {
                toolsText.text += "   |   Isi air: tap kolam";
            }
        }

        WateringCanSupply waterSupply = WateringCanSupply.Ensure();
        bool hasWater = waterSupply != null && waterSupply.HasWater;

        // Siram hanya bisa sebelum timer berjalan. Pupuk boleh dipakai kapan saja
        // selama pohon tidak sedang kebal.
        SetButton(waterButton, waterLabel, hasWater ? "SIRAM" : "ISI AIR",
            growth.waterApplied, growth.IsGrowing || growth.IsMature || !hasWater);
        SetButton(fertilizerButton, fertilizerLabel, "PUPUK",
            growth.tree != null && growth.tree.IsImmune, false);
        if (harvestButton != null)
        {
            harvestButton.gameObject.SetActive(growth.IsMature && !growth.IsRotten);
            harvestButton.interactable = growth.HarvestReady;
        }
    }

    static string FormatSeconds(float remaining)
    {
        int seconds = Mathf.Max(0, Mathf.CeilToInt(remaining));
        return seconds + (seconds == 1 ? " second" : " seconds");
    }

    static void SetButton(Button button, TMP_Text label, string baseLabel, bool applied, bool locked)
    {
        if (label != null) label.text = applied ? baseLabel + " (OK)" : baseLabel;
        if (button == null) return;
        button.interactable = !applied && !locked;
        Transform icon = button.transform.Find("Image");
        if (icon != null && icon.TryGetComponent(out Image image))
            image.canvasRenderer.SetColor(button.interactable ? Color.white : button.colors.disabledColor);
    }

    void ShowMessage(string message, Color color)
    {
        if (messageText == null) return;

        messageText.text = message;
        messageText.color = color;
        messageUntil = Time.unscaledTime + 3f;
    }
}
