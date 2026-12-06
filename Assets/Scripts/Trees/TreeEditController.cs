using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [Isometric] Edit mode untuk menata pohon.
///  - Tombol EDIT di kanan atas (hanya tampil di mode isometrik).
///  - Grid statis di tengah area tanam, garis tipis, tidak mengikuti kamera.
///  - Lampu Matahari dipilih dari inventory lalu dipasang di sel grid; bibit hanya
///    bisa ditanam di sel yang tersinari lampu (radius 10m).
///  - Pilih bibit di inventory, lalu tap sel grid untuk menanam (stok -1).
///    Bibit tidak akan tumbuh kalau belum disiram memakai Penyiram.
///  - Tap pohon dewasa untuk menghapusnya dan mengembalikan 1 bibit ke inventory.
///  - Selama edit mode panel rawat pohon dimatikan; hanya tanam & hapus.
///  - Selama edit mode, spawner & AI hama di-pause lewat <see cref="PestDefenseGame.EditMode"/>.
/// </summary>
[DisallowMultipleComponent]
public class TreeEditController : MonoBehaviour
{
    public static TreeEditController Instance { get; private set; }

    [Header("References")]
    public CameraSwitcher switcher;
    public MobileCameraRig rig;
    public InventoryUI inventoryUI;
    public InventorySystem inventory;
    public TreeCatalog catalog;
    public GridOverlay grid;
    public SunLampPlacer lampPlacer;
    public PestDefenseGame game;
    public Transform player;
    public Transform treesParent;

    [Header("UI")]
    public Button editButton;
    public TextMeshProUGUI buttonLabel;
    public GameObject hintRoot;
    public TextMeshProUGUI hintText;

    [Header("Placement")]
    [Tooltip("Ukuran area tanam (mengikuti grid 48x48).")]
    public float areaSize = 48f;
    public float cellSize = 2f;
    public float minTreeSpacing = 1.8f;
    public float minDistanceFromPlayer = 2f;

    [Tooltip("Lama pesan hint tampil (detik).")]
    public float hintDuration = 2.5f;

    enum EditAction { None, PlacingNew, SelectedTree, MovingTree, SelectedLamp, MovingLamp }

    const float RotateStep = 45f;

    bool editing;
    float hintUntil;
    float nextGridRefresh;
    string defaultHint = "Place a Sun Lamp first, then pick a seed and tap a lit cell. Tap a placed tree or lamp to move, rotate, or remove.";

    EditAction action = EditAction.None;
    string previewItemId;
    Vector3 previewCell;
    float previewYaw;
    bool previewValid;
    string previewInvalidReason;

    GameObject ghostRoot;
    GameObject lampPreviewRing;
    Renderer[] ghostRenderers;
    Material ghostValidMat;
    Material ghostInvalidMat;

    GameObject cellHighlight;
    MeshRenderer cellHighlightRenderer;
    Material highlightValidMat;
    Material highlightInvalidMat;
    Material highlightSelectedMat;

    TreeDurability selectedTree;
    int selectedLampIndex = -1;
    Vector3 originalPos;
    float originalYaw;

    GameObject actionBarRoot;
    Button confirmButton;
    Text confirmLabel;
    Button moveButton;
    Button rotateButton;
    Button removeButton;
    Button cancelButton;

    public bool IsEditing => editing;
    public Button ConfirmButton => confirmButton;
    public bool HasPlacementPreview => action == EditAction.PlacingNew && actionBarRoot != null && actionBarRoot.activeSelf;

    public static event System.Action<TreeDurability> OnTreePlanted;

    void Awake()
    {
        Instance = this;

        if (switcher == null) switcher = FindFirstObjectByType<CameraSwitcher>();
        if (rig == null) rig = FindFirstObjectByType<MobileCameraRig>();
        if (inventoryUI == null) inventoryUI = FindFirstObjectByType<InventoryUI>();
        if (inventory == null) inventory = InventorySystem.Instance;
        if (catalog == null) catalog = FindFirstObjectByType<TreeCatalog>();
        if (lampPlacer == null) lampPlacer = FindFirstObjectByType<SunLampPlacer>();
        if (game == null) game = PestDefenseGame.Instance;

        if (player == null)
        {
            GameObject playerObject = GameObject.FindWithTag("Player");
            if (playerObject != null) player = playerObject.transform;
        }

        if (treesParent == null)
        {
            GameObject parent = GameObject.Find("PestDefense/Trees");
            if (parent != null) treesParent = parent.transform;
        }
    }

    void OnDestroy()
    {
        CancelCurrentAction();
        DestroyPreviewResources();
        if (inventoryUI != null) inventoryUI.OnSelectionChanged -= HandleSelectionChanged;
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        if (inventory == null) inventory = InventorySystem.Instance;
        if (inventoryUI != null) inventoryUI.OnSelectionChanged += HandleSelectionChanged;

        SetHintVisible(false);
        UpdateButtonLabel();
        UpdateButtonVisibility();
    }

    void Update()
    {
        if (switcher == null) switcher = FindFirstObjectByType<CameraSwitcher>();

        // Edit mode hanya untuk isometrik: pindah ke FPS otomatis menutup edit mode.
        if (editing && switcher != null && switcher.CurrentMode != CameraSwitcher.Mode.Isometric)
            ExitEditMode();

        // [Isometric] Grid sengaja statis: tidak mengikuti fokus kamera.
        // Warna sel diperbarui saat edit mode supaya hijau/merah mengikuti lampu & pohon.
        if (editing && grid != null && Time.unscaledTime >= nextGridRefresh)
        {
            nextGridRefresh = Time.unscaledTime + 0.2f;
            grid.RefreshValidity();
        }

        if (hintRoot != null && hintRoot.activeSelf && Time.unscaledTime >= hintUntil)
            SetHintVisible(false);

        UpdateButtonVisibility();
    }

    // ------------------------------------------------------------------
    // Tombol EDIT
    // ------------------------------------------------------------------
    public void ToggleEditMode()
    {
        if (editing)
        {
            ExitEditMode();
            return;
        }

        if (switcher != null && switcher.CurrentMode != CameraSwitcher.Mode.Isometric)
        {
            ShowHint("Tree editing works only in isometric mode.", 2.5f);
            return;
        }

        EnterEditMode();
    }

    void EnterEditMode()
    {
        editing = true;

        if (game == null) game = PestDefenseGame.Instance;
        if (game != null) game.EditMode = true;

        // [Isometric] Kamera lepas dari player selama edit mode.
        if (rig == null) rig = FindFirstObjectByType<MobileCameraRig>();
        if (rig != null) rig.SetFreePan(true);

        if (grid != null)
        {
            grid.ignoredTree = null;
            grid.ignoredLampIndex = -1;
            grid.RefreshValidity(true);
            grid.SetVisible(true);
        }

        EnsureActionBar();
        UpdateActionBar();
        UpdateButtonLabel();
        ShowHint("EDIT MODE: pick a Sun Lamp or seed, or tap any placed tree/lamp to move or rotate.", 3.5f);

        // Langsung buka inventory supaya player tinggal memilih item.
        if (inventoryUI != null && !inventoryUI.IsOpen) inventoryUI.Open();
    }

    void ExitEditMode()
    {
        if (!editing) return;
        CancelCurrentAction();
        editing = false;

        if (game == null) game = PestDefenseGame.Instance;
        if (game != null) game.EditMode = false;

        if (rig != null) rig.SetFreePan(false);

        if (grid != null)
        {
            grid.ignoredTree = null;
            grid.ignoredLampIndex = -1;
            grid.lampMode = false;
            grid.SetVisible(false);
        }

        if (actionBarRoot != null) actionBarRoot.SetActive(false);
        if (inventoryUI != null && inventoryUI.IsOpen) inventoryUI.Close();

        UpdateButtonLabel();
        ShowHint("Edit mode finished.", 1.8f);
    }

    void UpdateButtonLabel()
    {
        if (buttonLabel != null) buttonLabel.text = editing ? "DONE" : "EDIT";
    }

    void UpdateButtonVisibility()
    {
        if (editButton == null || switcher == null) return;

        bool isometric = switcher.CurrentMode == CameraSwitcher.Mode.Isometric;
        if (editButton.gameObject.activeSelf != isometric)
            editButton.gameObject.SetActive(isometric);
    }

    // ------------------------------------------------------------------
    // Tap: preview ghost / select / move
    // ------------------------------------------------------------------
    public bool TryHandleTapFromScreen(Vector2 screenPosition)
    {
        if (!editing) return false;
        if (switcher != null && switcher.CurrentMode != CameraSwitcher.Mode.Isometric) return false;
        if (inventoryUI != null && inventoryUI.IsOpen) return false;

        if (!TryGetCell(screenPosition, out Vector3 cell)) return false;

        if (action == EditAction.PlacingNew || action == EditAction.MovingTree || action == EditAction.MovingLamp)
        {
            MovePreviewTo(cell);
            return true;
        }

        // Cek apakah sel berisi Lampu Matahari yang sudah terpasang.
        if (lampPlacer == null) lampPlacer = FindFirstObjectByType<SunLampPlacer>();
        if (lampPlacer != null)
        {
            int lampIdx = lampPlacer.FindLampAt(cell);
            if (lampIdx >= 0)
            {
                SelectLamp(lampIdx);
                return true;
            }
        }

        // Cek apakah sel berisi pohon tanam milik player (dewasa maupun masih tumbuh).
        TreeDurability occupant = FindPlantedTreeAtCell(cell);
        if (occupant == null && !GameItems.IsSeed(inventoryUI != null ? inventoryUI.SelectedItemId : null))
            occupant = FindPlantedTreeByRayOrScreen(screenPosition);

        if (occupant != null)
        {
            SelectTree(occupant);
            return true;
        }

        // Sel kosong: kalau ada item terpilih di inventory, langsung mulai Ghost Preview di sel ini.
        string selectedId = inventoryUI != null ? inventoryUI.SelectedItemId : null;
        if (IsPlaceableItem(selectedId))
        {
            StartPlacingNew(selectedId, cell);
            return true;
        }

        CancelCurrentAction();
        ShowHint("Pick a Sun Lamp or seed from inventory, or tap a placed tree/lamp.", 2.5f);
        return false;
    }

    bool IsPlaceableItem(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        if (itemId == GameItems.SunLamp) return true;
        if (catalog == null) catalog = FindFirstObjectByType<TreeCatalog>();
        return catalog != null && catalog.GetBySeed(itemId) != null;
    }

    // ------------------------------------------------------------------
    // State transitions: Place New / Select / Move / Rotate / Confirm / Cancel
    // ------------------------------------------------------------------
    void StartPlacingNew(string itemId, Vector3 initialCell)
    {
        CancelCurrentAction();

        if (inventory == null) inventory = InventorySystem.Instance;
        if (inventory == null || inventory.CountItem(itemId) <= 0)
        {
            ShowHint(itemId == GameItems.SunLamp ? "Out of Sun Lamps." : "Out of seeds.", 2f);
            return;
        }

        action = EditAction.PlacingNew;
        previewItemId = itemId;
        previewYaw = 0f;

        if (grid != null)
        {
            grid.ignoredTree = null;
            grid.ignoredLampIndex = -1;
            grid.lampMode = itemId == GameItems.SunLamp;
            grid.RefreshValidity(true);
        }

        BuildGhostVisual(itemId, initialCell);
        MovePreviewTo(initialCell);
        UpdateActionBar();
        ShowHint("Tap any cell to position, Rotate 45°, then tap PLACE.", 2.5f);
    }

    void SelectTree(TreeDurability tree)
    {
        CancelCurrentAction();
        selectedTree = tree;
        action = EditAction.SelectedTree;
        previewCell = SnapToGrid(tree.transform.position);
        previewYaw = tree.transform.eulerAngles.y;

        if (grid != null)
        {
            grid.lampMode = false;
            grid.ignoredTree = null;
            grid.ignoredLampIndex = -1;
            grid.RefreshValidity(true);
        }

        ShowCellHighlight(previewCell, highlightSelectedMat);
        UpdateActionBar();

        TreeGrowth growth = tree.GetComponent<TreeGrowth>();
        string status = growth != null && !growth.IsMature ? " (" + growth.StageName + ")" : "";
        ShowHint("Selected: " + tree.speciesName + status + ". Move, Rotate, or Remove.", 2.5f);
    }

    void SelectLamp(int lampIndex)
    {
        CancelCurrentAction();
        selectedLampIndex = lampIndex;
        action = EditAction.SelectedLamp;
        previewCell = lampPlacer.GetLampPosition(lampIndex);
        previewYaw = lampPlacer.GetYaw(lampIndex);

        if (grid != null)
        {
            grid.lampMode = true;
            grid.ignoredTree = null;
            grid.ignoredLampIndex = -1;
            grid.RefreshValidity(true);
        }

        ShowCellHighlight(previewCell, highlightSelectedMat);
        lampPlacer.SetHighlightedLamp(lampIndex);
        UpdateActionBar();
        ShowHint("Selected: Sun Lamp. Move, Rotate, or Remove.", 2.5f);
    }

    void BeginMoveSelected()
    {
        if (action == EditAction.SelectedTree && selectedTree != null)
        {
            action = EditAction.MovingTree;
            originalPos = selectedTree.transform.position;
            originalYaw = selectedTree.transform.eulerAngles.y;
            previewYaw = originalYaw;

            if (grid != null)
            {
                grid.lampMode = false;
                grid.ignoredTree = selectedTree;
                grid.ignoredLampIndex = -1;
                grid.RefreshValidity(true);
            }

            MovePreviewTo(SnapToGrid(originalPos));
            UpdateActionBar();
            ShowHint("Tap a green cell to move the tree, then tap CONFIRM.", 2.5f);
        }
        else if (action == EditAction.SelectedLamp && lampPlacer != null && selectedLampIndex >= 0)
        {
            action = EditAction.MovingLamp;
            originalPos = lampPlacer.GetLampPosition(selectedLampIndex);
            originalYaw = lampPlacer.GetYaw(selectedLampIndex);
            previewYaw = originalYaw;

            if (grid != null)
            {
                grid.lampMode = true;
                grid.ignoredTree = null;
                grid.ignoredLampIndex = selectedLampIndex;
                grid.RefreshValidity(true);
            }

            MovePreviewTo(originalPos);
            UpdateActionBar();
            ShowHint("Tap a cell to move the Sun Lamp, then tap CONFIRM.", 2.5f);
        }
    }

    void MovePreviewTo(Vector3 cell)
    {
        previewCell = cell;
        previewValid = EvaluatePlacement(cell, out previewInvalidReason);

        if (action == EditAction.PlacingNew)
        {
            if (ghostRoot != null)
            {
                if (previewItemId == GameItems.SunLamp)
                {
                    SunLampPlacer.GroundLampTransform(ghostRoot, cell, previewYaw);
                }
                else
                {
                    ghostRoot.transform.position = cell;
                    ghostRoot.transform.rotation = Quaternion.Euler(0f, previewYaw, 0f);
                }
                ApplyGhostTint(previewValid);
            }
            if (lampPreviewRing != null && lampPlacer != null)
                lampPlacer.UpdatePreviewRing(lampPreviewRing, cell);
        }
        else if (action == EditAction.MovingTree && selectedTree != null)
        {
            selectedTree.transform.position = cell;
            selectedTree.transform.rotation = Quaternion.Euler(0f, previewYaw, 0f);
        }
        else if (action == EditAction.MovingLamp && lampPlacer != null && selectedLampIndex >= 0)
        {
            lampPlacer.MoveLamp(selectedLampIndex, cell, previewYaw);
            if (grid != null) grid.RefreshValidity(true);
        }

        ShowCellHighlight(cell, previewValid ? highlightValidMat : highlightInvalidMat);
        if (confirmButton != null) confirmButton.interactable = previewValid;
        if (!previewValid && !string.IsNullOrEmpty(previewInvalidReason))
            ShowHint(previewInvalidReason, 1.8f);
    }

    void RotateActive()
    {
        AudioManager.PlayTap();
        previewYaw = Mathf.Repeat(previewYaw + RotateStep, 360f);

        if (action == EditAction.PlacingNew && ghostRoot != null)
        {
            if (previewItemId == GameItems.SunLamp)
                SunLampPlacer.GroundLampTransform(ghostRoot, previewCell, previewYaw);
            else
                ghostRoot.transform.rotation = Quaternion.Euler(0f, previewYaw, 0f);
        }
        else if ((action == EditAction.SelectedTree || action == EditAction.MovingTree) && selectedTree != null)
        {
            selectedTree.transform.rotation = Quaternion.Euler(0f, previewYaw, 0f);
        }
        else if ((action == EditAction.SelectedLamp || action == EditAction.MovingLamp) &&
                 lampPlacer != null && selectedLampIndex >= 0)
        {
            lampPlacer.RotateLamp(selectedLampIndex, previewYaw);
        }
    }

    void ConfirmActive()
    {
        previewValid = EvaluatePlacement(previewCell, out previewInvalidReason);
        if (!previewValid)
        {
            AudioManager.PlayError();
            if (!string.IsNullOrEmpty(previewInvalidReason)) ShowHint(previewInvalidReason, 2.2f);
            return;
        }

        if (action == EditAction.PlacingNew)
        {
            if (previewItemId == GameItems.SunLamp)
            {
                if (lampPlacer == null) lampPlacer = FindFirstObjectByType<SunLampPlacer>();
                if (lampPlacer == null) return;

                bool ok = lampPlacer.PlaceAt(previewCell, previewYaw, out string msg);
                ShowHint(msg, 2.5f);
                if (!ok) { AudioManager.PlayError(); return; }
                AudioManager.Play(AudioManager.LampPlace, 0.85f);
            }
            else
            {
                if (!PlantSeedAt(previewItemId, previewCell, previewYaw)) return;
            }

            if (grid != null) grid.RefreshValidity(true);

            // Jika stok masih ada, tetap di mode PlacingNew supaya mudah lanjut pasang.
            if (inventory != null && inventory.CountItem(previewItemId) > 0)
            {
                MovePreviewTo(previewCell);
            }
            else
            {
                ClearAction();
            }
            return;
        }

        if (action == EditAction.MovingTree && selectedTree != null)
        {
            selectedTree.transform.position = previewCell;
            selectedTree.transform.rotation = Quaternion.Euler(0f, previewYaw, 0f);
            TreeDurability moved = selectedTree;
            if (grid != null)
            {
                grid.ignoredTree = null;
                grid.RefreshValidity(true);
            }
            ShowHint("Tree moved.", 1.8f);
            AudioManager.Play(AudioManager.TreePlant, 0.78f);
            SelectTree(moved);
            return;
        }

        if (action == EditAction.MovingLamp && lampPlacer != null && selectedLampIndex >= 0)
        {
            lampPlacer.MoveLamp(selectedLampIndex, previewCell, previewYaw);
            int movedIndex = selectedLampIndex;
            if (grid != null)
            {
                grid.ignoredLampIndex = -1;
                grid.RefreshValidity(true);
            }
            ShowHint("Sun Lamp moved.", 1.8f);
            AudioManager.Play(AudioManager.LampPlace, 0.78f);
            SelectLamp(movedIndex);
        }
    }

    void RemoveSelected()
    {
        if (action == EditAction.SelectedTree && selectedTree != null)
        {
            TreeDurability target = selectedTree;
            ClearAction();
            AudioManager.Play(AudioManager.TreeChop, 0.8f);
            TapPlantedTree(target);
            if (grid != null) grid.RefreshValidity(true);
            return;
        }

        if (action == EditAction.SelectedLamp && lampPlacer != null && selectedLampIndex >= 0)
        {
            lampPlacer.RemoveAt(selectedLampIndex, out string msg);
            AudioManager.Play(AudioManager.PickupItem, 0.75f);
            ShowHint(msg, 2.2f);
            ClearAction();
            if (grid != null) grid.RefreshValidity(true);
        }
    }

    void CancelCurrentAction()
    {
        if (action == EditAction.MovingTree && selectedTree != null)
        {
            selectedTree.transform.position = originalPos;
            selectedTree.transform.rotation = Quaternion.Euler(0f, originalYaw, 0f);
        }
        else if (action == EditAction.MovingLamp && lampPlacer != null && selectedLampIndex >= 0)
        {
            lampPlacer.MoveLamp(selectedLampIndex, originalPos, originalYaw);
        }

        ClearAction();
        if (grid != null)
        {
            grid.ignoredTree = null;
            grid.ignoredLampIndex = -1;
            grid.RefreshValidity(true);
        }
    }

    void ClearAction()
    {
        action = EditAction.None;
        previewItemId = null;
        selectedTree = null;
        selectedLampIndex = -1;

        DestroyGhost();
        HideCellHighlight();
        if (lampPlacer != null) lampPlacer.ClearHighlightedLamp();
        UpdateActionBar();
    }

    bool EvaluatePlacement(Vector3 position, out string reason)
    {
        reason = "";

        if (!InsideArea(position))
        {
            reason = "Outside the planting area (" + Mathf.RoundToInt(areaSize) + "x" +
                     Mathf.RoundToInt(areaSize) + ").";
            return false;
        }

        if (PlacementRules.IsTooCloseToBuilding(position, cellSize, out string building))
        {
            reason = "Too close to " + building + ". Leave at least 1 cell.";
            return false;
        }

        bool isLamp = action == EditAction.MovingLamp ||
                      (action == EditAction.PlacingNew && previewItemId == GameItems.SunLamp);
        if (isLamp)
        {
            if (lampPlacer == null) lampPlacer = FindFirstObjectByType<SunLampPlacer>();
            int excludeIdx = action == EditAction.MovingLamp ? selectedLampIndex : -1;
            if (lampPlacer != null && lampPlacer.HasLampAt(position, excludeIdx))
            {
                reason = "A Sun Lamp is already on this cell.";
                return false;
            }
            if (HasTreeOnCell(position, null))
            {
                reason = "This cell already has a tree.";
                return false;
            }
            return true;
        }

        if (lampPlacer == null) lampPlacer = FindFirstObjectByType<SunLampPlacer>();
        if (lampPlacer != null && lampPlacer.HasLampAt(position))
        {
            reason = "This cell is occupied by a Sun Lamp.";
            return false;
        }

        if (lampPlacer != null && !lampPlacer.IsIlluminated(position))
        {
            reason = "This cell is not lit by a Sun Lamp. Place a lamp nearby first.";
            return false;
        }

        TreeDurability excludeTree = action == EditAction.MovingTree ? selectedTree : null;
        if (TooCloseToTree(position, excludeTree))
        {
            reason = "Too close to another tree.";
            return false;
        }

        if (player != null && HorizontalDistance(player.position, position) < minDistanceFromPlayer)
        {
            reason = "Too close to the player.";
            return false;
        }

        return true;
    }

    bool PlantSeedAt(string itemId, Vector3 position, float yaw)
    {
        if (inventory == null) inventory = InventorySystem.Instance;
        if (inventory == null) return false;

        if (catalog == null) catalog = FindFirstObjectByType<TreeCatalog>();
        TreeVariant variant = catalog != null ? catalog.GetBySeed(itemId) : null;
        if (variant == null)
        {
            ShowHint("That is not a seed. Pick a seed or a Sun Lamp.", 2.5f);
            return false;
        }

        if (!inventory.RemoveItem(itemId, 1))
        {
            ShowHint("Out of seeds.", 2f);
            return false;
        }

        if (treesParent == null)
        {
            GameObject parent = GameObject.Find("PestDefense/Trees");
            treesParent = parent != null ? parent.transform : transform;
        }

        TreeDurability tree = TreeFactory.Create(variant, position, treesParent, false, 1f, yaw);
        if (tree == null) return false;

        tree.name = "Planted_" + variant.id;
        tree.plantedByPlayer = true;

        TreeGrowth growth = tree.gameObject.AddComponent<TreeGrowth>();
        growth.Initialize(tree, variant);

        if (game == null) game = PestDefenseGame.Instance;
        if (game != null) game.RegisterTree(tree);

        if (RunStats.Instance != null) RunStats.Instance.RegisterPlant(variant);
        OnTreePlanted?.Invoke(tree);
        AudioManager.Play(AudioManager.TreePlant, 0.85f);

        int left = inventory.CountItem(itemId);
        ShowHint(left > 0
            ? "Planted: " + TreeLabel(variant) + " (" + left + " left). Water it so it grows."
            : "Planted: " + TreeLabel(variant) + ". Water it so it grows.", 3f);

        return true;
    }

    // ------------------------------------------------------------------
    // Ghost Preview & Cell Highlight visuals
    // ------------------------------------------------------------------
    void EnsurePreviewMaterials()
    {
        if (ghostValidMat == null) ghostValidMat = GridOverlay.CreateMaterial(new Color(0.18f, 0.92f, 0.34f, 0.55f));
        if (ghostInvalidMat == null) ghostInvalidMat = GridOverlay.CreateMaterial(new Color(0.95f, 0.22f, 0.22f, 0.55f));
        if (highlightValidMat == null) highlightValidMat = GridOverlay.CreateMaterial(new Color(0.25f, 1f, 0.45f, 0.65f));
        if (highlightInvalidMat == null) highlightInvalidMat = GridOverlay.CreateMaterial(new Color(1f, 0.25f, 0.25f, 0.65f));
        if (highlightSelectedMat == null) highlightSelectedMat = GridOverlay.CreateMaterial(new Color(1f, 0.90f, 0.30f, 0.65f));
    }

    void BuildGhostVisual(string itemId, Vector3 cell)
    {
        DestroyGhost();
        EnsurePreviewMaterials();

        if (itemId == GameItems.SunLamp)
        {
            float scale = lampPlacer != null ? lampPlacer.modelScale : SunLampPlacer.DefaultModelScale;
            ghostRoot = ModelLibrary.Spawn(ModelLibrary.LampModel, transform, cell, 0f, scale);
            if (ghostRoot == null)
            {
                ghostRoot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ghostRoot.transform.SetParent(transform, false);
                ghostRoot.transform.localScale = new Vector3(0.4f, 0.8f, 0.4f);
            }
            ghostRoot.name = "EditGhost_SunLamp";
            if (lampPlacer != null) lampPreviewRing = lampPlacer.CreatePreviewRing(transform, cell);
        }
        else
        {
            if (catalog == null) catalog = FindFirstObjectByType<TreeCatalog>();
            TreeVariant variant = catalog != null ? catalog.GetBySeed(itemId) : null;
            GameObject[] stages = variant != null ? ModelLibrary.GetTreeStages(variant.ResolveModelFamily()) : null;
            if (stages != null && stages.Length > 0 && stages[0] != null)
            {
                ghostRoot = Instantiate(stages[0], cell, Quaternion.identity, transform);
            }
            else
            {
                ghostRoot = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                ghostRoot.transform.SetParent(transform, false);
                ghostRoot.transform.localScale = new Vector3(0.6f, 1f, 0.6f);
            }
            ghostRoot.name = "EditGhost_Seed";
        }

        foreach (Collider c in ghostRoot.GetComponentsInChildren<Collider>(true))
            if (c != null) c.enabled = false;

        ghostRenderers = ghostRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < ghostRenderers.Length; i++)
        {
            if (ghostRenderers[i] == null) continue;
            ghostRenderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ghostRenderers[i].receiveShadows = false;
        }
    }

    void ApplyGhostTint(bool valid)
    {
        if (ghostRenderers == null) return;
        Material mat = valid ? ghostValidMat : ghostInvalidMat;
        for (int i = 0; i < ghostRenderers.Length; i++)
            if (ghostRenderers[i] != null) ghostRenderers[i].sharedMaterial = mat;
    }

    void DestroyGhost()
    {
        if (ghostRoot != null) { Destroy(ghostRoot); ghostRoot = null; }
        if (lampPreviewRing != null) { Destroy(lampPreviewRing); lampPreviewRing = null; }
        ghostRenderers = null;
    }

    void ShowCellHighlight(Vector3 cell, Material mat)
    {
        EnsurePreviewMaterials();
        if (cellHighlight == null)
        {
            cellHighlight = new GameObject("EditCellHighlight", typeof(MeshFilter), typeof(MeshRenderer));
            cellHighlight.transform.SetParent(transform, false);
            float half = Mathf.Max(0.2f, cellSize * 0.48f);
            Mesh mesh = new Mesh { name = "EditCellQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-half, 0f, -half),
                new Vector3(-half, 0f, half),
                new Vector3(half, 0f, half),
                new Vector3(half, 0f, -half)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            cellHighlight.GetComponent<MeshFilter>().sharedMesh = mesh;
            cellHighlightRenderer = cellHighlight.GetComponent<MeshRenderer>();
            cellHighlightRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cellHighlightRenderer.receiveShadows = false;
        }

        cellHighlight.transform.position = new Vector3(cell.x, cell.y + 0.14f, cell.z);
        cellHighlightRenderer.sharedMaterial = mat;
        cellHighlight.SetActive(true);
    }

    void HideCellHighlight()
    {
        if (cellHighlight != null) cellHighlight.SetActive(false);
    }

    void DestroyPreviewResources()
    {
        DestroyGhost();
        if (cellHighlight != null) { Destroy(cellHighlight); cellHighlight = null; }
        if (ghostValidMat != null) Destroy(ghostValidMat);
        if (ghostInvalidMat != null) Destroy(ghostInvalidMat);
        if (highlightValidMat != null) Destroy(highlightValidMat);
        if (highlightInvalidMat != null) Destroy(highlightInvalidMat);
        if (highlightSelectedMat != null) Destroy(highlightSelectedMat);
    }

    // ------------------------------------------------------------------
    // Floating Action Bar UI (Mobile One-Thumb)
    // ------------------------------------------------------------------
    void EnsureActionBar()
    {
        if (actionBarRoot != null) return;

        Canvas canvas = RuntimeUI.CreateCanvas(transform, "EditActionBarCanvas", 120);
        actionBarRoot = canvas.gameObject;

        RectTransform safe = RuntimeUI.CreateRect("SafeArea", canvas.transform);
        safe.gameObject.AddComponent<SafeAreaFitter>();

        RectTransform bar = RuntimeUI.CreateRect("ActionBar", safe);
        Vector2 bottomCenter = new Vector2(0.5f, 0f);
        RuntimeUI.SetRect(bar, bottomCenter, bottomCenter, bottomCenter,
            new Vector2(680f, 84f), new Vector2(0f, 26f));

        Image bg = bar.gameObject.AddComponent<Image>();
        bg.color = new Color(0.05f, 0.09f, 0.07f, 0.86f);

        HorizontalLayoutGroup layout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 12f;
        layout.padding = new RectOffset(14, 14, 10, 10);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;

        confirmButton = CreateBarButton(bar, "ConfirmButton", "PLACE", new Color(0.16f, 0.62f, 0.30f, 1f), ConfirmActive);
        confirmLabel = confirmButton.GetComponentInChildren<Text>();
        moveButton = CreateBarButton(bar, "MoveButton", "MOVE", new Color(0.14f, 0.48f, 0.58f, 1f), BeginMoveSelected);
        rotateButton = CreateBarButton(bar, "RotateButton", "ROTATE", new Color(0.24f, 0.36f, 0.56f, 1f), RotateActive);
        removeButton = CreateBarButton(bar, "RemoveButton", "REMOVE", new Color(0.68f, 0.20f, 0.20f, 1f), RemoveSelected);
        cancelButton = CreateBarButton(bar, "CancelButton", "CANCEL", new Color(0.28f, 0.30f, 0.32f, 1f), CancelCurrentAction);

        actionBarRoot.SetActive(false);
    }

    static Button CreateBarButton(Transform parent, string name, string label, Color fill,
        UnityEngine.Events.UnityAction onClick)
    {
        Button btn = RuntimeUI.CreateButton(parent, name, label, 24, fill, Color.white);
        btn.onClick.AddListener(onClick);
        return btn;
    }

    void UpdateActionBar()
    {
        if (actionBarRoot == null) return;

        bool visible = editing && action != EditAction.None;
        actionBarRoot.SetActive(visible);
        if (!visible) return;

        bool isPlacing = action == EditAction.PlacingNew;
        bool isMoving = action == EditAction.MovingTree || action == EditAction.MovingLamp;
        bool isSelected = action == EditAction.SelectedTree || action == EditAction.SelectedLamp;

        confirmButton.gameObject.SetActive(isPlacing || isMoving);
        if (confirmLabel != null) confirmLabel.text = isPlacing ? "PLACE" : "CONFIRM";
        confirmButton.interactable = previewValid;

        moveButton.gameObject.SetActive(isSelected);
        rotateButton.gameObject.SetActive(true);
        removeButton.gameObject.SetActive(isSelected);
        cancelButton.gameObject.SetActive(true);
    }

    // ------------------------------------------------------------------
    // Lookup & removal helpers
    // ------------------------------------------------------------------
    bool TryGetCell(Vector2 screenPosition, out Vector3 cell)
    {
        cell = Vector3.zero;

        Camera camera = Camera.main;
        if (camera == null) return false;

        Plane ground = new Plane(Vector3.up, Vector3.zero);
        Ray ray = camera.ScreenPointToRay(screenPosition);
        if (!ground.Raycast(ray, out float distance)) return false;

        cell = SnapToGrid(ray.GetPoint(distance));
        return true;
    }

    TreeDurability FindPlantedTreeAtCell(Vector3 cell)
    {
        if (game == null) game = PestDefenseGame.Instance;
        if (game == null) return null;

        var trees = game.AllTrees;
        for (int i = 0; i < trees.Count; i++)
        {
            TreeDurability tree = trees[i];
            if (tree == null || !tree.plantedByPlayer || !tree.IsAlive) continue;
            if (HorizontalDistance(tree.transform.position, cell) < cellSize * 0.5f) return tree;
        }

        return null;
    }

    TreeDurability FindPlantedTreeByRayOrScreen(Vector2 screenPosition)
    {
        Camera camera = Camera.main;
        if (camera == null) return null;

        Ray ray = camera.ScreenPointToRay(screenPosition);
        TreeDurability tree = null;

        if (Physics.Raycast(ray, out RaycastHit hit, 500f, ~0, QueryTriggerInteraction.Ignore))
            tree = hit.collider.GetComponentInParent<TreeDurability>();

        if (tree == null)
            tree = FindPlantedTreeNearScreen(camera, screenPosition, MaxPickPixels(camera));

        if (tree == null || !tree.plantedByPlayer || !tree.IsAlive) return null;
        return tree;
    }

    bool TapPlantedTree(TreeDurability tree)
    {
        TreeGrowth growth = tree.GetComponent<TreeGrowth>();

        if (growth != null && growth.IsRotten)
        {
            ShowHint(growth.Cut(), 3f);
            return true;
        }

        if (growth != null && !growth.IsMature)
        {
            ShowHint("Tree is still " + growth.StageName +
                     ". You can move or rotate it, or wait until mature to remove.", 2.8f);
            return true;
        }

        RemovePlantedTree(tree);
        return true;
    }

    static float MaxPickPixels(Camera camera)
    {
        if (camera != null && camera.orthographic)
        {
            float pixelsPerUnit = Screen.height / Mathf.Max(0.01f, 2f * camera.orthographicSize);
            return Mathf.Clamp(pixelsPerUnit * 0.9f, 10f, 160f);
        }

        return Mathf.Clamp(Screen.height * 0.05f, 20f, 160f);
    }

    TreeDurability FindPlantedTreeNearScreen(Camera camera, Vector2 screenPosition, float maxPixels)
    {
        if (game == null) game = PestDefenseGame.Instance;
        if (game == null) return null;

        float bestSqr = maxPixels * maxPixels;
        TreeDurability best = null;

        var trees = game.AllTrees;
        for (int i = 0; i < trees.Count; i++)
        {
            TreeDurability tree = trees[i];
            if (tree == null || !tree.plantedByPlayer || !tree.IsAlive) continue;

            Vector3 screenPoint = camera.WorldToScreenPoint(tree.transform.position + Vector3.up * 1.4f);
            if (screenPoint.z <= 0f) continue;

            float dx = screenPoint.x - screenPosition.x;
            float dy = screenPoint.y - screenPosition.y;
            float sqr = dx * dx + dy * dy;
            if (sqr > bestSqr) continue;

            bestSqr = sqr;
            best = tree;
        }

        return best;
    }

    void RemovePlantedTree(TreeDurability tree)
    {
        string itemId = !string.IsNullOrEmpty(tree.seedItemId) ? tree.seedItemId : tree.lootItemId;

        if (game == null) game = PestDefenseGame.Instance;
        if (game != null) game.UnregisterTree(tree);

        if (RunStats.Instance != null) RunStats.Instance.UnregisterPlant(tree);

        if (!string.IsNullOrEmpty(itemId))
        {
            if (inventory == null) inventory = InventorySystem.Instance;
            if (inventory != null) inventory.AddItem(itemId, 1);
        }

        if (catalog == null) catalog = FindFirstObjectByType<TreeCatalog>();
        TreeVariant variant = catalog != null ? catalog.GetBySeed(itemId) : null;
        string label = variant != null ? variant.displayName : itemId;

        ShowHint("Removed: " + label + " (seed returned to inventory).", 2f);

        StartCoroutine(ShrinkAndRemove(tree));
    }

    IEnumerator ShrinkAndRemove(TreeDurability tree)
    {
        if (tree == null) yield break;

        Collider[] colliders = tree.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null) colliders[i].enabled = false;

        Vector3 startScale = tree.transform.localScale;
        float time = 0f;
        const float duration = 0.18f;

        while (time < duration && tree != null)
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);
            tree.transform.localScale = Vector3.Lerp(startScale, startScale * 0.6f, t);
            yield return null;
        }

        if (tree != null) Destroy(tree.gameObject);
    }

    Vector3 SnapToGrid(Vector3 point)
    {
        // Titik tanam = TENGAH sel, bukan perpotongan garis grid.
        float size = cellSize > 0.01f ? cellSize : 2f;
        float x = Mathf.Floor(point.x / size) * size + size * 0.5f;
        float z = Mathf.Floor(point.z / size) * size + size * 0.5f;

        // Ikuti tinggi tanah supaya pohon / lampu tidak melayang atau tenggelam.
        float y = GridOverlay.SampleGroundHeight(new Vector3(x, 0f, z), 0f);
        return new Vector3(x, y, z);
    }

    bool InsideArea(Vector3 position)
    {
        if (player == null) return true;

        float half = Mathf.Max(1f, areaSize) * 0.5f;
        Vector3 center = grid != null ? grid.transform.position : player.position;

        return Mathf.Abs(position.x - center.x) <= half &&
               Mathf.Abs(position.z - center.z) <= half;
    }

    bool TooCloseToTree(Vector3 position, TreeDurability exclude = null)
    {
        if (game == null) game = PestDefenseGame.Instance;
        if (game == null) return false;

        float minSqr = minTreeSpacing * minTreeSpacing;
        var trees = game.AllTrees;
        for (int i = 0; i < trees.Count; i++)
        {
            TreeDurability tree = trees[i];
            if (tree == null || tree == exclude) continue;

            Vector3 delta = tree.transform.position - position;
            delta.y = 0f;
            if (delta.sqrMagnitude < minSqr) return true;
        }

        return false;
    }

    bool HasTreeOnCell(Vector3 position, TreeDurability exclude = null)
    {
        if (game == null) game = PestDefenseGame.Instance;
        if (game == null) return false;

        float halfSqr = Mathf.Pow((cellSize > 0.1f ? cellSize : 2f) * 0.45f, 2f);
        var trees = game.AllTrees;
        for (int i = 0; i < trees.Count; i++)
        {
            TreeDurability tree = trees[i];
            if (tree == null || tree == exclude) continue;

            Vector3 delta = tree.transform.position - position;
            delta.y = 0f;
            if (delta.sqrMagnitude <= halfSqr) return true;
        }

        return false;
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // ------------------------------------------------------------------
    // Hint / toast
    // ------------------------------------------------------------------
    void HandleSelectionChanged(string itemId)
    {
        if (!editing) return;

        if (string.IsNullOrEmpty(itemId))
        {
            CancelCurrentAction();
            if (grid != null) grid.lampMode = false;
            ShowHint(defaultHint, 2.5f);
            return;
        }

        if (!IsPlaceableItem(itemId))
        {
            CancelCurrentAction();
            ShowHint("That is not a seed. Pick a seed or a Sun Lamp.", 2.5f);
            return;
        }

        if (inventoryUI != null && inventoryUI.IsOpen) inventoryUI.Close();

        Vector3 startPoint = rig != null ? rig.FocusPoint : (player != null ? player.position : Vector3.zero);
        StartPlacingNew(itemId, SnapToGrid(startPoint));
    }

    static string TreeLabel(TreeVariant variant)
    {
        if (variant == null) return "Tree";

        string name = variant.displayName;
        if (name.StartsWith("Pohon ")) name = name.Substring(6);
        return name;
    }

    public void ShowHint(string message, float duration)
    {
        if (hintText != null) hintText.text = message;
        if (hintRoot != null) hintRoot.SetActive(true);
        hintUntil = Time.unscaledTime + Mathf.Max(0.5f, duration);
    }

    void SetHintVisible(bool visible)
    {
        if (hintRoot != null) hintRoot.SetActive(visible);
    }
}
