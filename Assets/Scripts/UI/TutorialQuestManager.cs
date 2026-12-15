using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// [UI/World] Guided quest-based tutorial bergaya tema game (FrameCream/Green/Amber)
/// dengan hierarki tipografi rapi, Coach Mark organik (rounded/circle soft-glow ring +
/// ripple wave + speech-bubble callout berpanah), panah tanah, dan 2 hama tutorial Day 1.
/// </summary>
[DisallowMultipleComponent]
public class TutorialQuestManager : MonoBehaviour
{
    public static TutorialQuestManager Instance { get; private set; }

    public const int StepOpenEdit = 0;
    public const int StepPlaceLamp = 1;
    public const int StepPlantTree = 2;
    public const int StepWaterTree = 3;
    public const int StepRefillWater = 4;
    public const int StepDefendPests = 5;
    public const int StepUseDecomposer = 6;
    public const int StepApplyFertilizer = 7;
    public const int StepBuyInShop = 8;
    public const int StepComplete = 9;

    [Header("Theme Sprites (auto-wired by GameplayUISkinSetup)")]
    [SerializeField] Sprite cardFrameSprite;
    [SerializeField] Sprite headerGreenSprite;
    [SerializeField] Sprite headerAmberSprite;
    [SerializeField] Sprite skipRedSprite;

    public int CurrentStep { get; private set; }
    public bool IsTutorialActive => CurrentStep < StepComplete;

    [Header("Authored Tutorial Card UI")]
    [SerializeField] GameObject cardCanvasObj;
    [SerializeField] RectTransform cardRect;
    [SerializeField] Image stepBadgeBg;
    [SerializeField] TextMeshProUGUI stepBadgeText;
    [SerializeField] TextMeshProUGUI headlineText;
    [SerializeField] TextMeshProUGUI bodyText;
    [SerializeField] LayoutElement bodyLayout;
    [SerializeField] Image progressBg;
    [SerializeField] Image progressFill;
    [SerializeField] Button skipButton;

    [Header("Authored Coach Mark UI")]
    [SerializeField] GameObject coachCanvasObj;
    [SerializeField] RectTransform coachCanvasRect;
    [SerializeField] RectTransform coachRoot;
    [SerializeField] Image glowRingImage;
    [SerializeField] Image rippleRingImage;
    [SerializeField] RectTransform calloutGroup;
    [SerializeField] Image calloutBg;
    [SerializeField] RectTransform calloutPointer;
    [SerializeField] Image calloutPointerImage;
    [SerializeField] TextMeshProUGUI calloutText;

    [Header("Tutorial UI Sprites (pre-baked assets)")]
    [SerializeField] Sprite roundedRingSprite;
    [SerializeField] Sprite circleRingSprite;
    [SerializeField] Sprite triangleSprite;
    [SerializeField] Sprite roundedFillSprite;

    // Fallback procedural textures (only created if sprites above are null)
    Texture2D roundedRingTex;
    Texture2D circleRingTex;
    Texture2D triangleTex;
    Texture2D roundedFillTex;

    // Ground directional guide arrow
    Transform arrowRoot;
    Mesh arrowMesh;
    Material arrowMaterial;

    // Cached scene references
    Transform player;
    CameraSwitcher cameraSwitcher;
    RectTransform cachedCameraBtn;
    RectTransform cachedAttackBtn;
    DecomposerStation cachedDecomposer;
    ShopStation cachedShop;
    PondRefillStation cachedPond;
    PestSpawner cachedSpawner;
    ShopPanel cachedShopPanel;

    DecomposerStation GetDecomposer() => cachedDecomposer != null ? cachedDecomposer : (cachedDecomposer = FindFirstObjectByType<DecomposerStation>());
    ShopStation GetShop() => cachedShop != null ? cachedShop : (cachedShop = FindFirstObjectByType<ShopStation>());
    PondRefillStation GetPond() => cachedPond != null ? cachedPond : (cachedPond = FindFirstObjectByType<PondRefillStation>());
    PestSpawner GetSpawner() => cachedSpawner != null ? cachedSpawner : (cachedSpawner = FindFirstObjectByType<PestSpawner>());

    // Tutorial runtime tracking
    TreeDurability tutorialTree;
    readonly List<PestEnemy> tutorialPests = new List<PestEnemy>();
    bool tutorialPestsSpawned;
    bool wateredAny;
    bool fertilizedAny;
    bool tappedPond;
    bool collectedFertilizer;
    bool boughtInShop;
    float flashUntil;
    float nextRefresh;

    // Warm botanical palette matching FrameCream / FrameGreen / FrameAmber
    static readonly Color HeadlineGreen = new Color(0.12f, 0.36f, 0.17f, 1f);
    static readonly Color HeadlineAmber = new Color(0.68f, 0.38f, 0.04f, 1f);
    static readonly Color BodyInk = new Color(0.24f, 0.18f, 0.12f, 1f);
    static readonly Color SkipInk = new Color(0.45f, 0.36f, 0.27f, 0.92f);
    static readonly Color SkipBg = new Color(0.42f, 0.33f, 0.24f, 0.12f);
    static readonly Color TrackBg = new Color(0.32f, 0.25f, 0.18f, 0.18f);
    static readonly Color ProgressGreen = new Color(0.26f, 0.68f, 0.30f, 1f);
    static readonly Color CoachGlowGold = new Color(1f, 0.80f, 0.18f, 1f);
    static readonly Color CoachPointerAmber = new Color(0.95f, 0.62f, 0.05f, 1f);
    static readonly Color GuideArrowColor = new Color(2f, 2f, 2f, 1f);

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    void OnEnable()
    {
        TreeEditController.OnTreePlanted += HandleTreePlanted;
        TreeGrowth.OnTreeCared += HandleTreeCared;
        PondRefillStation.OnPondTapped += HandlePondTapped;
        DecomposerPanel.OnFertilizerCollected += HandleFertilizerCollected;
        ShopPanel.OnShopOpened += HandleShopOpened;
        ShopPanel.OnTransactionCompleted += HandleShopTransaction;
    }

    void OnDisable()
    {
        TreeEditController.OnTreePlanted -= HandleTreePlanted;
        TreeGrowth.OnTreeCared -= HandleTreeCared;
        PondRefillStation.OnPondTapped -= HandlePondTapped;
        DecomposerPanel.OnFertilizerCollected -= HandleFertilizerCollected;
        ShopPanel.OnShopOpened -= HandleShopOpened;
        ShopPanel.OnTransactionCompleted -= HandleShopTransaction;
    }

    void Start()
    {
        ResolveFallbackSprites();
        CreateProceduralSprites();
        CacheMobileButtons();
        BuildCardUi();
        BuildCoachMarkUi();
        BuildGuideArrow();
        RefreshCard();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (cardCanvasObj != null && cardCanvasObj.transform.parent != transform) Destroy(cardCanvasObj);
        if (coachCanvasObj != null && coachCanvasObj.transform.parent != transform) Destroy(coachCanvasObj);
        if (arrowRoot != null) Destroy(arrowRoot.gameObject);
        if (arrowMesh != null) Destroy(arrowMesh);
        if (arrowMaterial != null) Destroy(arrowMaterial);
        if (roundedRingTex != null) { if (roundedRingSprite != null) Destroy(roundedRingSprite); Destroy(roundedRingTex); }
        if (circleRingTex != null) { if (circleRingSprite != null) Destroy(circleRingSprite); Destroy(circleRingTex); }
        if (triangleTex != null) { if (triangleSprite != null) Destroy(triangleSprite); Destroy(triangleTex); }
        if (roundedFillTex != null) { if (roundedFillSprite != null) Destroy(roundedFillSprite); Destroy(roundedFillTex); }
    }

    public void CaptureProgress(SaveData data)
    {
        data.tutorialStep = CurrentStep;
        data.tutorialPestsSpawned = tutorialPestsSpawned;
        data.hasTutorialTree = tutorialTree != null && tutorialTree.IsAlive;
        if (data.hasTutorialTree) data.tutorialTreePosition = tutorialTree.transform.position;
        foreach (PestEnemy pest in tutorialPests)
            if (pest != null && (pest.IsAlive || pest.IsCorpse))
                data.tutorialPests.Add(pest.Capture());
    }

    public void RestoreProgress(SaveData data)
    {
        CurrentStep = Mathf.Clamp(data.tutorialStep, StepOpenEdit, StepComplete);
        tutorialPestsSpawned = data.tutorialPestsSpawned || CurrentStep > StepDefendPests;
        if (data.hasTutorialTree && PestDefenseGame.Instance != null)
        {
            foreach (TreeDurability tree in PestDefenseGame.Instance.AllTrees)
            {
                if (tree == null || !tree.IsAlive || tree.transform.position != data.tutorialTreePosition) continue;
                tutorialTree = tree;
                break;
            }
        }
        if (tutorialTree == null) tutorialTree = FindBestTutorialTree();

        if (data.version >= 3 && data.tutorialPests != null)
        {
            foreach (PestSave pest in data.tutorialPests)
                if (pest != null) SpawnSingleTutorialPest(0, pest);
        }
        else if (CurrentStep == StepDefendPests)
        {
            tutorialPestsSpawned = true;
            // Day 1 only has tutorial pests. Recover missing loot without replaying those kills.
            int defeated = Mathf.Clamp(data.pestsKilled, 0, 2);
            int recovered = HasDecomposerActivity() ? defeated : Mathf.Min(defeated, CountCompostProgress());
            for (int i = recovered; i < defeated; i++) SpawnTutorialCorpse(i);
            for (int i = defeated; i < 2; i++) SpawnSingleTutorialPest(i);
        }
        RefreshCard();
    }

    public void SkipTutorial()
    {
        CurrentStep = StepComplete;
        SetCoachVisible(false);
        RefreshCard();
        if (GameFlowManager.Instance != null) GameFlowManager.Instance.Autosave();
    }

    void HandleTreePlanted(TreeDurability tree)
    {
        if (tree != null && tutorialTree == null)
            tutorialTree = tree;
    }

    void HandleTreeCared(TreeGrowth tree, TreeCareType type)
    {
        if (type == TreeCareType.Water) wateredAny = true;
        else if (type == TreeCareType.Fertilizer) fertilizedAny = true;
    }

    void HandlePondTapped() => tappedPond = true;
    void HandleFertilizerCollected() => collectedFertilizer = true;
    void HandleShopOpened() { }
    void HandleShopTransaction(string itemId, bool isBuy) => boughtInShop = true;

    void Update()
    {
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.18f;
            EvaluateProgress();
            RefreshCard();
        }
    }

    void LateUpdate()
    {
        UpdateVisibility();
        UpdateCoachMark();
        UpdateGuideArrow();
    }

    // ------------------------------------------------------------------
    // Step Progression & Tutorial Pest Spawner (Day 1)
    // ------------------------------------------------------------------
    void EvaluateProgress()
    {
        if (!IsTutorialActive) return;

        int prev = CurrentStep;
        switch (CurrentStep)
        {
            case StepOpenEdit:
                if (SunLampPlacer.Instance != null && SunLampPlacer.Instance.LampCount >= 1 &&
                    RunStats.Instance != null && RunStats.Instance.plantedTotal >= 1)
                    JumpToStep(StepWaterTree);
                else if (TreeEditController.Instance != null && TreeEditController.Instance.IsEditing)
                    AdvanceStep();
                break;

            case StepPlaceLamp:
                EnsureHasSunLampIfNeeded();
                if (SunLampPlacer.Instance != null && SunLampPlacer.Instance.LampCount >= 1)
                    AdvanceStep();
                break;

            case StepPlantTree:
                if (tutorialTree != null || (RunStats.Instance != null && RunStats.Instance.plantedTotal >= 1))
                {
                    if (tutorialTree == null) tutorialTree = FindBestTutorialTree();
                    AdvanceStep();
                }
                break;

            case StepWaterTree:
                if (wateredAny || HasAnyWateredTree())
                    AdvanceStep();
                break;

            case StepRefillWater:
                if (tappedPond)
                {
                    AdvanceStep();
                    SpawnDay1TutorialPests();
                }
                break;

            case StepDefendPests:
                if (!tutorialPestsSpawned) SpawnDay1TutorialPests();

                int aliveTut = CountAliveTutorialPests();
                int corpses = CountCorpseTutorialPests();
                int compost = CountCompostProgress();

                if (aliveTut == 0 && corpses == 0 && compost < 2 && !HasDecomposerActivity())
                    SpawnTutorialCorpse(0);

                if (aliveTut == 0 && (compost >= 2 || HasDecomposerActivity()))
                    AdvanceStep();
                break;

            case StepUseDecomposer:
                if (collectedFertilizer)
                    AdvanceStep();
                break;

            case StepApplyFertilizer:
                // Safety net: pastikan player punya minimal 1 pupuk supaya tidak stuck.
                if (InventorySystem.Instance != null && InventorySystem.Instance.CountItem(GameItems.Fertilizer) <= 0)
                    InventorySystem.Instance.AddItem(GameItems.Fertilizer, 1);
                if (fertilizedAny)
                    AdvanceStep();
                break;

            case StepBuyInShop:
                // Safety net: pastikan koin minimal 10 supaya selalu bisa beli bibit termurah.
                if (CurrencySystem.Instance != null && CurrencySystem.Instance.coins < 10 && !boughtInShop)
                    CurrencySystem.Instance.Add(10 - CurrencySystem.Instance.coins);
                if (boughtInShop)
                    AdvanceStep();
                break;
        }

        if (CurrentStep != prev && GameFlowManager.Instance != null)
            GameFlowManager.Instance.Autosave();
    }

    void AdvanceStep()
    {
        CurrentStep = Mathf.Min(StepComplete, CurrentStep + 1);
        flashUntil = Time.unscaledTime + 1.0f;
    }

    void JumpToStep(int step)
    {
        CurrentStep = Mathf.Clamp(step, StepOpenEdit, StepComplete);
        flashUntil = Time.unscaledTime + 1.0f;
    }

    void EnsureHasSunLampIfNeeded()
    {
        if (SunLampPlacer.Instance != null && SunLampPlacer.Instance.LampCount > 0) return;
        InventorySystem inv = InventorySystem.Instance;
        if (inv != null && inv.CountItem(GameItems.SunLamp) <= 0)
            inv.AddItem(GameItems.SunLamp, 1);
    }

    void SpawnDay1TutorialPests()
    {
        if (tutorialPestsSpawned) return;
        tutorialPestsSpawned = true;
        tutorialPests.Clear();

        if (tutorialTree == null || !tutorialTree.IsAlive)
            tutorialTree = FindBestTutorialTree();

        SpawnSingleTutorialPest(0);
        SpawnSingleTutorialPest(1);
    }

    void SpawnTutorialCorpse(int index)
    {
        SpawnSingleTutorialPest(index, recoverLoot: true);
    }

    void SpawnSingleTutorialPest(int index, PestSave state = null, bool recoverLoot = false)
    {
        PestSpawner spawner = GetSpawner();
        if (spawner == null) return;

        if (tutorialTree == null || !tutorialTree.IsAlive)
            tutorialTree = FindBestTutorialTree();

        Vector3 center = tutorialTree != null
            ? tutorialTree.transform.position
            : (player != null ? player.position : Vector3.zero);

        float angle = (index == 0 ? 35f : 145f) * Mathf.Deg2Rad;
        Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 7.5f;
        if (recoverLoot)
        {
            Vector3 position = center + offset;
            position.y = GridOverlay.SampleGroundHeight(position, position.y);
            state = new PestSave { position = position, rotation = Quaternion.identity, corpse = true };
        }
        PestEnemy pest = spawner.SpawnTutorialPest(tutorialTree, center + offset, state);
        if (pest != null) tutorialPests.Add(pest);
    }

    TreeDurability FindBestTutorialTree()
    {
        PestDefenseGame g = PestDefenseGame.Instance;
        if (g != null)
        {
            var trees = g.AllTrees;
            for (int i = trees.Count - 1; i >= 0; i--)
                if (trees[i] != null && trees[i].IsAlive && trees[i].plantedByPlayer)
                    return trees[i];
            if (player != null) return g.GetNearestTree(player.position);
        }
        return FindFirstObjectByType<TreeDurability>();
    }

    int CountAliveTutorialPests()
    {
        int n = 0;
        for (int i = 0; i < tutorialPests.Count; i++)
            if (tutorialPests[i] != null && tutorialPests[i].IsAlive) n++;
        return n;
    }

    int CountCorpseTutorialPests()
    {
        int n = 0;
        for (int i = 0; i < tutorialPests.Count; i++)
            if (tutorialPests[i] != null && tutorialPests[i].IsCorpse) n++;
        return n;
    }

    // ------------------------------------------------------------------
    // Card Typography, Copy & Right-Side Layout (Zero Overlap!)
    // ------------------------------------------------------------------
    InventoryUI cachedInvUi;

    void UpdateVisibility()
    {
        if (cardCanvasObj == null) return;

        bool ended = GameFlowManager.Instance != null && GameFlowManager.Instance.ended;
        bool transitioning = DayTransitionOverlay.Instance != null && DayTransitionOverlay.Instance.IsPlaying;
        bool paused = Time.timeScale <= 0.001f && !transitioning;
        bool hideShop = ShopPanel.AnyOpen && CurrentStep != StepBuyInShop;
        bool hideCard = ended || transitioning || paused || hideShop || DialogueBoxUI.IsOpen;

        if (cardCanvasObj.activeSelf == hideCard) cardCanvasObj.SetActive(!hideCard);
        if (hideCard || cardRect == null) return;

        if (cachedInvUi == null) cachedInvUi = FindFirstObjectByType<InventoryUI>();
        bool invOpen = cachedInvUi != null && cachedInvUi.IsOpen;
        bool editBtnVisible = TreeEditController.Instance != null &&
                              TreeEditController.Instance.editButton != null &&
                              TreeEditController.Instance.editButton.gameObject.activeInHierarchy;

        float targetX = invOpen ? -784f : -24f;
        float targetY = (!invOpen && editBtnVisible && !ShopPanel.AnyOpen) ? -194f : -92f;
        Vector2 targetPos = new Vector2(targetX, targetY);
        cardRect.anchoredPosition = Vector2.Lerp(cardRect.anchoredPosition, targetPos, Mathf.Min(1f, Time.unscaledDeltaTime * 16f));
    }

    void RefreshCard()
    {
        if (stepBadgeText == null || headlineText == null || bodyText == null) return;

        bool flashing = Time.unscaledTime < flashUntil && IsTutorialActive;
        if (skipButton != null) skipButton.gameObject.SetActive(IsTutorialActive);

        if (stepBadgeBg != null)
            stepBadgeBg.color = flashing ? CoachPointerAmber : ProgressGreen;

        if (flashing)
        {
            stepBadgeText.text = "COMPLETE!";
            headlineText.text = "Nice job!";
            headlineText.color = HeadlineAmber;
            bodyText.text = "Moving to the next task...";
            SetProgressBar(false, 0f);
            UpdateCardHeight(true);
            return;
        }

        headlineText.color = HeadlineGreen;
        UpdateCardHeight(IsTutorialActive);

        if (!IsTutorialActive)
        {
            DayCycleManager day = DayCycleManager.Instance;
            int alive = PestDefenseGame.Instance != null ? PestDefenseGame.Instance.PlantedAlive : 0;
            int target = day != null ? Mathf.Max(1, day.targetTrees) : 100;

            stepBadgeText.text = "FOREST GOAL";
             headlineText.text = alive + " / " + target + " Trees";
            bodyText.text = "Plant & protect trees before Day " + (day != null ? day.totalDays : 5) + " ends.";
            SetProgressBar(true, Mathf.Clamp01(alive / (float)target));
            return;
        }

        TreeEditController edit = TreeEditController.Instance;
        if (cachedInvUi == null) cachedInvUi = FindFirstObjectByType<InventoryUI>();
        bool isEditing = edit != null && edit.IsEditing;
        bool invOpen = cachedInvUi != null && cachedInvUi.IsOpen;
        string sel = cachedInvUi != null ? cachedInvUi.SelectedItemId : null;

        switch (CurrentStep)
        {
            case StepOpenEdit:
                stepBadgeText.text = "TASK  1 / 9";
                headlineText.text = "Open Edit Mode";
                bodyText.text = "Tap the <b>EDIT</b> button at the top right to start placing lamps and trees.";
                SetProgressBar(true, 0f);
                break;

            case StepPlaceLamp:
                stepBadgeText.text = "TASK  2 / 9";
                headlineText.text = "Place a Sun Lamp";
                if (!isEditing)
                    bodyText.text = "Tap <b>EDIT</b> at the top right to return to build mode.";
                else if (edit.HasPlacementPreview)
                    bodyText.text = "Tap <b>CONFIRM</b> at the bottom to place your Sun Lamp.";
                else if (sel == GameItems.SunLamp)
                    bodyText.text = "Tap an empty tile on the grid. Trees can only be planted near a Sun Lamp.";
                else if (invOpen)
                    bodyText.text = "Tap the <b>Sun Lamp</b> icon in your bag.";
                else
                    bodyText.text = "Open your bag (<b><</b>) on the right and pick a <b>Sun Lamp</b>.";
                SetProgressBar(true, 1f / 9f);
                break;

            case StepPlantTree:
                stepBadgeText.text = "TASK  3 / 9";
                headlineText.text = "Plant Your First Tree";
                if (!isEditing)
                    bodyText.text = "Tap <b>EDIT</b> at the top right to plant a seed.";
                else if (edit.HasSeedPlacementPreview)
                    bodyText.text = "Tap <b>CONFIRM</b> at the bottom to plant your first tree!";
                else if (GameItems.IsSeed(sel))
                    bodyText.text = "Tap any <b>green tile</b> near your Sun Lamp to plant the seed.";
                else if (invOpen)
                    bodyText.text = "Pick any <b>Tree Seed</b> from your bag.";
                else
                    bodyText.text = "Open your bag (<b><</b>) on the right and pick a <b>Tree Seed</b>.";
                SetProgressBar(true, 2f / 9f);
                break;

            case StepWaterTree:
                stepBadgeText.text = "TASK  4 / 9";
                headlineText.text = "Water Your Sprout";
                if (isEditing)
                    bodyText.text = "Tap <b>DONE</b> at the top right to exit Edit Mode.";
                else if (TreeCarePanel.AnyOpen)
                    bodyText.text = "Tap <b>WATER</b> so your sprout starts growing!";
                else
                    bodyText.text = "Tap the sprout with the <b>water icon</b> above it.";
                SetProgressBar(true, 3f / 9f);
                break;

            case StepRefillWater:
                stepBadgeText.text = "TASK  5 / 9";
                headlineText.text = "Refill at Water Station";
                bodyText.text = "Your watering can has limited charges. Follow the <b>arrow</b> to the Pond and tap it.";
                SetProgressBar(true, 4f / 9f);
                break;

            case StepDefendPests:
                bool inFps = IsFirstPerson();
                int aliveTut = CountAliveTutorialPests();
                int compost = Mathf.Min(2, CountCompostProgress());
                stepBadgeText.text = "TASK  6 / 9";
                if (isEditing)
                {
                    headlineText.text = "Defend Your Tree";
                    bodyText.text = "Exit Edit Mode first to fight the pests attacking your tree!";
                }
                else if (!inFps)
                {
                    headlineText.text = "Switch to FPS Camera";
                    bodyText.text = "2 pests are attacking your tree! Tap the <b>CAMERA</b> button on the bottom left.";
                }
                else if (aliveTut > 0)
                {
                    headlineText.text = "Defeat Pests (" + (2 - Mathf.Min(2, aliveTut)) + " / 2)";
                    bodyText.text = "Aim at the pests on your tree and hold the <b>SPRAY</b> button!";
                }
                else
                {
                    headlineText.text = "Collect Pest Corpses (" + compost + " / 2)";
                    bodyText.text = "Walk near the fallen pests and <b>tap their bodies</b> for compost materials.";
                }
                SetProgressBar(true, 5f / 9f);
                break;

            case StepUseDecomposer:
                stepBadgeText.text = "TASK  7 / 9";
                headlineText.text = "Use the Composter";
                bodyText.text = GetDecomposerCopy();
                SetProgressBar(true, 6f / 9f);
                break;

            case StepApplyFertilizer:
                stepBadgeText.text = "TASK  8 / 9";
                headlineText.text = "Fertilize Your Tree";
                if (DecomposerPanel.AnyOpen)
                    bodyText.text = "Fertilizer collected! Close the Composter panel first (tap <b>X</b>).";
                else if (TreeCarePanel.AnyOpen)
                    bodyText.text = "Tap <b>FERTILIZE</b> to grant 90s pest immunity & faster growth!";
                else
                    bodyText.text = "Return to your tree (follow the arrow), tap it, and apply <b>FERTILIZER</b>.";
                SetProgressBar(true, 7f / 9f);
                break;

            case StepBuyInShop:
                stepBadgeText.text = "TASK  9 / 9";
                headlineText.text = "Buy a Seed at the Shop";
                if (ShopPanel.AnyOpen && ShopPanel.Instance != null && ShopPanel.Instance.IsConfirmOpen)
                    bodyText.text = "Review the price, then tap <b>YES, BUY</b> to complete your purchase!";
                else if (ShopPanel.AnyOpen)
                    bodyText.text = "Tap <b>BUY</b> on any tree seed to restock your bag.";
                else
                    bodyText.text = "Last step! Follow the arrow to the <b>SHOP</b> and buy 1 tree seed.";
                SetProgressBar(true, 8f / 9f);
                break;
        }
    }

    void UpdateCardHeight(bool tutorialMode)
    {
        if (bodyLayout != null)
            bodyLayout.preferredHeight = tutorialMode ? 68f : 34f;
        if (cardRect != null)
            cardRect.sizeDelta = new Vector2(tutorialMode ? 500f : 440f, tutorialMode ? 248f : 206f);
    }

    string GetDecomposerCopy()
    {
        DecomposerStation station = GetDecomposer();
        bool panelOpen = DecomposerPanel.AnyOpen;
        bool hasHalfFilled = false;
        if (station != null && station.boxes != null)
        {
            for (int i = 0; i < station.boxes.Length; i++)
            {
                DecomposerBox b = station.boxes[i];
                if (b == null) continue;
                if (b.readyFertilizer > 0)
                    return panelOpen
                        ? "Fertilizer is ready! Tap <b>TAKE FERTILIZER</b> to collect it."
                        : "Fertilizer is ready at the <b>COMPOSTER</b>! Tap to collect it.";
                if (b.processing)
                    return "Processing fertilizer... wait <b>" + Mathf.CeilToInt(b.RemainingTime) +
                           " seconds</b> until it is ready.";
                if (b.storedPests > 0) hasHalfFilled = true;
            }
        }

        if (panelOpen)
            return hasHalfFilled
                ? "Great (1/2)! Tap <b>ADD MATERIAL</b> once more on the same box."
                : "Tap <b>ADD MATERIAL</b> twice on Box 1 to turn pests into fertilizer.";

        return "Follow the arrow to the <b>COMPOSTER</b> and tap it to craft free Fertilizer!";
    }

    void SetProgressBar(bool show, float ratio)
    {
        if (progressBg != null) progressBg.gameObject.SetActive(show);
        if (progressFill != null)
            progressFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
    }

    // ------------------------------------------------------------------
    // Organic Coach Mark (Soft Rounded/Circle Glow + Ripple + Pointer Pill)
    // ------------------------------------------------------------------
    void UpdateCoachMark()
    {
        if (coachRoot == null || coachCanvasRect == null) return;

        bool hideShop = ShopPanel.AnyOpen && CurrentStep != StepBuyInShop;
        bool blocked = !IsTutorialActive || Time.unscaledTime < flashUntil ||
                       (GameFlowManager.Instance != null && GameFlowManager.Instance.ended) ||
                       (DayTransitionOverlay.Instance != null && DayTransitionOverlay.Instance.IsPlaying) ||
                       DialogueBoxUI.IsOpen ||
                       Time.timeScale <= 0.001f || hideShop;

        if (blocked)
        {
            SetCoachVisible(false);
            return;
        }

        ResolveCoachTarget(out RectTransform targetRect, out string calloutLabel, out bool circular);
        if (targetRect == null || !targetRect.gameObject.activeInHierarchy)
        {
            SetCoachVisible(false);
            return;
        }

        Vector3[] corners = new Vector3[4];
        targetRect.GetWorldCorners(corners);

        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(null, corners[i]);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(coachCanvasRect, screenPt, null, out Vector2 local))
            {
                if (local.x < min.x) min.x = local.x;
                if (local.y < min.y) min.y = local.y;
                if (local.x > max.x) max.x = local.x;
                if (local.y > max.y) max.y = local.y;
            }
        }

        float w = max.x - min.x;
        float h = max.y - min.y;
        if (w < 8f || h < 8f)
        {
            SetCoachVisible(false);
            return;
        }

        SetCoachVisible(true);

        Vector2 center = (min + max) * 0.5f;
        coachRoot.anchoredPosition = center;
        coachRoot.sizeDelta = new Vector2(w, h);

        Sprite ringSpr = circular ? circleRingSprite : roundedRingSprite;
        Image.Type ringType = circular ? Image.Type.Simple : Image.Type.Sliced;

        float breathe = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
        if (glowRingImage != null)
        {
            glowRingImage.sprite = ringSpr;
            glowRingImage.type = ringType;
            glowRingImage.pixelsPerUnitMultiplier = 1.6f;
            float pad = Mathf.Lerp(10f, 16f, breathe);
            RectTransform gr = glowRingImage.rectTransform;
            gr.sizeDelta = new Vector2(w + pad * 2f, h + pad * 2f);
            Color c = CoachGlowGold;
            c.a = Mathf.Lerp(0.68f, 0.98f, breathe);
            glowRingImage.color = c;
        }

        if (rippleRingImage != null)
        {
            rippleRingImage.sprite = ringSpr;
            rippleRingImage.type = ringType;
            rippleRingImage.pixelsPerUnitMultiplier = 1.6f;
            float wave = (Time.unscaledTime * 0.85f) % 1f;
            float easeOut = 1f - (1f - wave) * (1f - wave);
            float expand = Mathf.Lerp(8f, 44f, easeOut);
            RectTransform rr = rippleRingImage.rectTransform;
            rr.sizeDelta = new Vector2(w + expand * 2f, h + expand * 2f);
            Color rc = CoachGlowGold;
            rc.a = (1f - easeOut) * 0.72f;
            rippleRingImage.color = rc;
        }

        if (calloutGroup != null && calloutText != null)
        {
            calloutText.text = calloutLabel;
            float bounce = Mathf.Sin(Time.unscaledTime * 5.6f) * 6f;
            float halfW = w * 0.5f;
            float halfH = h * 0.5f;
            float pillW = calloutGroup.sizeDelta.x;
            float pillH = calloutGroup.sizeDelta.y;
            float gap = 22f + bounce;

            if (center.x > 160f)
            {
                calloutGroup.anchoredPosition = new Vector2(-(halfW + pillW * 0.5f + gap), 0f);
                SetPointerSide(0);
            }
            else if (center.y < -160f)
            {
                calloutGroup.anchoredPosition = new Vector2(0f, halfH + pillH * 0.5f + gap);
                SetPointerSide(2);
            }
            else
            {
                calloutGroup.anchoredPosition = new Vector2(halfW + pillW * 0.5f + gap, 0f);
                SetPointerSide(1);
            }
        }
    }

    /// <summary>0 = right edge pointing right, 1 = left edge pointing left, 2 = bottom edge pointing down.</summary>
    void SetPointerSide(int side)
    {
        if (calloutPointer == null) return;
        switch (side)
        {
            case 0:
                calloutPointer.anchorMin = calloutPointer.anchorMax = new Vector2(1f, 0.5f);
                calloutPointer.anchoredPosition = new Vector2(8f, 0f);
                calloutPointer.localRotation = Quaternion.Euler(0f, 0f, -90f);
                break;
            case 1:
                calloutPointer.anchorMin = calloutPointer.anchorMax = new Vector2(0f, 0.5f);
                calloutPointer.anchoredPosition = new Vector2(-8f, 0f);
                calloutPointer.localRotation = Quaternion.Euler(0f, 0f, 90f);
                break;
            default:
                calloutPointer.anchorMin = calloutPointer.anchorMax = new Vector2(0.5f, 0f);
                calloutPointer.anchoredPosition = new Vector2(0f, -8f);
                calloutPointer.localRotation = Quaternion.Euler(0f, 0f, 180f);
                break;
        }
    }

    void ResolveCoachTarget(out RectTransform target, out string label, out bool circular)
    {
        target = null;
        label = "Tap here";
        circular = false;

        TreeEditController edit = TreeEditController.Instance;
        if (cachedInvUi == null) cachedInvUi = FindFirstObjectByType<InventoryUI>();
        bool isEditing = edit != null && edit.IsEditing;
        bool invOpen = cachedInvUi != null && cachedInvUi.IsOpen;
        string sel = cachedInvUi != null ? cachedInvUi.SelectedItemId : null;

        switch (CurrentStep)
        {
            case StepOpenEdit:
                if (edit != null && edit.editButton != null)
                {
                    target = (RectTransform)edit.editButton.transform;
                    label = "Tap EDIT";
                }
                break;

            case StepPlaceLamp:
                if (!isEditing && edit != null && edit.editButton != null)
                {
                    target = (RectTransform)edit.editButton.transform;
                    label = "Tap EDIT";
                }
                else if (edit != null && edit.HasPlacementPreview && edit.ConfirmButton != null)
                {
                    target = (RectTransform)(invOpen ? cachedInvUi.closeButton : edit.ConfirmButton).transform;
                    label = invOpen ? "Close Bag" : "Place";
                }
                else if (sel != GameItems.SunLamp && cachedInvUi != null)
                {
                    if (!invOpen && cachedInvUi.tabButton != null)
                    {
                        target = (RectTransform)cachedInvUi.tabButton.transform;
                        label = "Open Bag";
                    }
                    else if (invOpen)
                    {
                        target = cachedInvUi.GetSlotRect(GameItems.SunLamp);
                        label = "Pick Lamp";
                    }
                }
                break;

            case StepPlantTree:
                if (!isEditing && edit != null && edit.editButton != null)
                {
                    target = (RectTransform)edit.editButton.transform;
                    label = "Tap EDIT";
                }
                else if (edit != null && edit.HasSeedPlacementPreview && edit.ConfirmButton != null)
                {
                    target = (RectTransform)(invOpen ? cachedInvUi.closeButton : edit.ConfirmButton).transform;
                    label = invOpen ? "Close Bag" : "Plant";
                }
                else if (!GameItems.IsSeed(sel) && cachedInvUi != null)
                {
                    if (!invOpen && cachedInvUi.tabButton != null)
                    {
                        target = (RectTransform)cachedInvUi.tabButton.transform;
                        label = "Open Bag";
                    }
                    else if (invOpen)
                    {
                        target = cachedInvUi.GetFirstSeedSlotRect();
                        label = "Pick Seed";
                    }
                }
                break;

            case StepWaterTree:
                if (isEditing && edit != null && edit.editButton != null)
                {
                    target = (RectTransform)edit.editButton.transform;
                    label = "Done Editing";
                }
                else if (TreeCarePanel.AnyOpen && TreeCarePanel.Instance != null && TreeCarePanel.Instance.waterButton != null)
                {
                    target = (RectTransform)TreeCarePanel.Instance.waterButton.transform;
                    label = "Tap Water";
                }
                break;

            case StepDefendPests:
                if (isEditing && edit != null && edit.editButton != null)
                {
                    target = (RectTransform)edit.editButton.transform;
                    label = "Done Editing";
                }
                else if (!IsFirstPerson())
                {
                    CacheMobileButtons();
                    target = cachedCameraBtn;
                    label = "FPS Mode";
                }
                else if (CountAliveTutorialPests() > 0)
                {
                    CacheMobileButtons();
                    target = cachedAttackBtn;
                    label = "Hold Spray";
                    circular = true;
                }
                break;

            case StepUseDecomposer:
                if (DecomposerPanel.AnyOpen && DecomposerPanel.Instance != null)
                {
                    target = DecomposerPanel.Instance.GetFirstActionableButtonRect();
                    DecomposerStation st = FindFirstObjectByType<DecomposerStation>();
                    bool ready = false;
                    if (st != null && st.boxes != null)
                        for (int i = 0; i < st.boxes.Length; i++)
                            if (st.boxes[i] != null && st.boxes[i].readyFertilizer > 0) ready = true;
                    label = ready ? "Take Fertilizer" : "Add Material";
                }
                break;

            case StepApplyFertilizer:
                if (DecomposerPanel.AnyOpen && DecomposerPanel.Instance != null && DecomposerPanel.Instance.closeButton != null)
                {
                    target = (RectTransform)DecomposerPanel.Instance.closeButton.transform;
                    label = "Close Panel";
                }
                else if (TreeCarePanel.AnyOpen && TreeCarePanel.Instance != null && TreeCarePanel.Instance.fertilizerButton != null)
                {
                    target = (RectTransform)TreeCarePanel.Instance.fertilizerButton.transform;
                    label = "Tap Fertilize";
                }
                break;

            case StepBuyInShop:
                if (ShopPanel.AnyOpen && ShopPanel.Instance != null)
                {
                    target = ShopPanel.Instance.GetTutorialTargetButtonRect();
                    label = ShopPanel.Instance.IsConfirmOpen ? "Confirm" : "Tap Buy";
                }
                break;
        }
    }

    void SetCoachVisible(bool visible)
    {
        if (coachRoot != null && coachRoot.gameObject.activeSelf != visible)
            coachRoot.gameObject.SetActive(visible);
    }

    // ------------------------------------------------------------------
    // Ground Directional Guide Arrow
    // ------------------------------------------------------------------
    void UpdateGuideArrow()
    {
        if (arrowRoot == null) return;

        bool hide = !IsTutorialActive ||
                    ShopPanel.AnyOpen || DecomposerPanel.AnyOpen || TreeCarePanel.AnyOpen ||
                    (PestDefenseGame.Instance != null && PestDefenseGame.Instance.EditMode) ||
                    DialogueBoxUI.IsOpen ||
                    (GameFlowManager.Instance != null && GameFlowManager.Instance.ended);

        if (hide)
        {
            if (arrowRoot.gameObject.activeSelf) arrowRoot.gameObject.SetActive(false);
            return;
        }

        if (player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) player = p.transform;
        }
        if (player == null) return;

        Transform target = ResolveWorldTarget();
        if (target == null)
        {
            if (arrowRoot.gameObject.activeSelf) arrowRoot.gameObject.SetActive(false);
            return;
        }

        Vector3 toTarget = target.position - player.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 9f)
        {
            if (arrowRoot.gameObject.activeSelf) arrowRoot.gameObject.SetActive(false);
            return;
        }

        if (!arrowRoot.gameObject.activeSelf) arrowRoot.gameObject.SetActive(true);

        float groundY = GridOverlay.SampleGroundHeight(player.position, player.position.y);
        arrowRoot.position = new Vector3(player.position.x, groundY + 0.11f, player.position.z);
        arrowRoot.rotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4.5f) * 0.10f;
        arrowRoot.localScale = new Vector3(pulse, 1f, pulse);
    }

    Transform ResolveWorldTarget()
    {
        switch (CurrentStep)
        {
            case StepWaterTree:
                if (tutorialTree != null && tutorialTree.IsAlive) return tutorialTree.transform;
                if (PestDefenseGame.Instance != null)
                {
                    var trees = PestDefenseGame.Instance.AllTrees;
                    for (int i = 0; i < trees.Count; i++)
                    {
                        var td = trees[i];
                        if (td == null || !td.IsAlive) continue;
                        var tg = td.GetComponent<TreeGrowth>();
                        if (tg != null && !tg.IsMature && !tg.waterApplied && !tg.IsRotten)
                            return td.transform;
                    }
                }
                return null;

            case StepRefillWater:
                PondRefillStation pond = GetPond();
                return pond != null ? pond.transform : null;

            case StepDefendPests:
                for (int i = 0; i < tutorialPests.Count; i++)
                    if (tutorialPests[i] != null && tutorialPests[i].IsAlive)
                        return tutorialPests[i].transform;
                for (int i = 0; i < tutorialPests.Count; i++)
                    if (tutorialPests[i] != null && tutorialPests[i].IsCorpse)
                        return tutorialPests[i].transform;
                return null;

            case StepUseDecomposer:
                DecomposerStation dec = GetDecomposer();
                return dec != null ? dec.transform : null;

            case StepApplyFertilizer:
                if (tutorialTree != null && tutorialTree.IsAlive) return tutorialTree.transform;
                TreeDurability fallback = FindBestTutorialTree();
                return fallback != null ? fallback.transform : null;

            case StepBuyInShop:
                ShopStation shop = GetShop();
                return shop != null ? shop.transform : null;

            default:
                return null;
        }
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------
    bool IsFirstPerson()
    {
        if (cameraSwitcher == null) cameraSwitcher = FindFirstObjectByType<CameraSwitcher>();
        return cameraSwitcher != null && cameraSwitcher.CurrentMode == CameraSwitcher.Mode.FirstPerson;
    }

    void CacheMobileButtons()
    {
        if (cachedCameraBtn != null && cachedAttackBtn != null) return;
        foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b.name == "CameraModeButton") cachedCameraBtn = (RectTransform)b.transform;
            else if (b.name == "AttackButton") cachedAttackBtn = (RectTransform)b.transform;
        }
    }

    void ResolveFallbackSprites()
    {
        ShopPanel shop = cachedShopPanel != null ? cachedShopPanel : (cachedShopPanel = FindFirstObjectByType<ShopPanel>(FindObjectsInactive.Include));
        if (shop != null)
        {
            if (headerGreenSprite == null && shop.buyTabButton != null && shop.buyTabButton.image != null)
                headerGreenSprite = shop.buyTabButton.image.sprite;
            if (headerAmberSprite == null && shop.sellTabButton != null && shop.sellTabButton.image != null)
                headerAmberSprite = shop.sellTabButton.image.sprite;
            if (skipRedSprite == null && shop.closeButton != null && shop.closeButton.image != null)
                skipRedSprite = shop.closeButton.image.sprite;
        }
    }

    static bool HasAnyWateredTree()
    {
        if (PestDefenseGame.Instance != null)
        {
            var trees = PestDefenseGame.Instance.AllTrees;
            for (int i = 0; i < trees.Count; i++)
            {
                if (trees[i] == null) continue;
                var tg = trees[i].GetComponent<TreeGrowth>();
                if (tg != null && (tg.waterApplied || tg.IsMature)) return true;
            }
            return false;
        }
        foreach (TreeGrowth tg in FindObjectsByType<TreeGrowth>(FindObjectsSortMode.None))
            if (tg != null && (tg.waterApplied || tg.IsMature)) return true;
        return false;
    }

    int CountCompostProgress()
    {
        int total = 0;
        InventorySystem inv = InventorySystem.Instance;
        if (inv != null)
            for (int i = 0; i < GameItems.CompostInputs.Length; i++)
                total += inv.CountItem(GameItems.CompostInputs[i]);

        DecomposerStation dec = GetDecomposer();
        if (dec != null && dec.boxes != null)
            for (int i = 0; i < dec.boxes.Length; i++)
                if (dec.boxes[i] != null) total += dec.boxes[i].storedPests;

        return total;
    }

    bool HasDecomposerActivity()
    {
        DecomposerStation dec = GetDecomposer();
        if (dec == null || dec.boxes == null) return false;
        for (int i = 0; i < dec.boxes.Length; i++)
        {
            DecomposerBox b = dec.boxes[i];
            if (b != null && (b.storedPests > 0 || b.processing || b.readyFertilizer > 0))
                return true;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // Procedural Anti-Aliased Soft Glow & Rounded Pill Sprites
    // ------------------------------------------------------------------
    void CreateProceduralSprites()
    {
        if (roundedRingSprite != null && circleRingSprite != null && triangleSprite != null && roundedFillSprite != null)
            return;

        if (roundedRingSprite == null)
        {
            roundedRingTex = BuildSdfRingTexture(128, 28f, 8f, 9f, false);
            roundedRingSprite = Sprite.Create(roundedRingTex, new Rect(0, 0, 128, 128),
                Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, new Vector4(42, 42, 42, 42));
        }

        if (circleRingSprite == null)
        {
            circleRingTex = BuildSdfRingTexture(128, 52f, 8f, 9f, true);
            circleRingSprite = Sprite.Create(circleRingTex, new Rect(0, 0, 128, 128),
                Vector2.one * 0.5f, 100f);
        }

        if (triangleSprite == null)
        {
            triangleTex = BuildTriangleTexture(48);
            triangleSprite = Sprite.Create(triangleTex, new Rect(0, 0, 48, 48),
                Vector2.one * 0.5f, 100f);
        }

        if (roundedFillSprite == null)
        {
            roundedFillTex = BuildRoundedFillTexture(64, 16f);
            roundedFillSprite = Sprite.Create(roundedFillTex, new Rect(0, 0, 64, 64),
                Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, new Vector4(20, 20, 20, 20));
        }
    }

    static Texture2D BuildSdfRingTexture(int size, float cornerRadius, float strokeHalf, float glowFeather, bool circle)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        float boxHalf = half - strokeHalf - glowFeather - 2f;

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float px = x + 0.5f - half;
            float py = y + 0.5f - half;
            float sd;
            if (circle)
            {
                sd = Mathf.Sqrt(px * px + py * py) - boxHalf;
            }
            else
            {
                float qx = Mathf.Abs(px) - (boxHalf - cornerRadius);
                float qy = Mathf.Abs(py) - (boxHalf - cornerRadius);
                float ox = Mathf.Max(qx, 0f);
                float oy = Mathf.Max(qy, 0f);
                sd = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - cornerRadius;
            }

            float distFromStroke = Mathf.Abs(sd);
            float coreAlpha = Mathf.Clamp01(1f - (distFromStroke - (strokeHalf * 0.45f)) / 2.2f);
            float haloAlpha = Mathf.Clamp01(1f - distFromStroke / (strokeHalf + glowFeather)) * 0.55f;
            float a = Mathf.Clamp01(Mathf.Max(coreAlpha, haloAlpha));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    static Texture2D BuildTriangleTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + 0.5f) / size;
            float v = (y + 0.5f) / size;
            float halfWidthAtV = (1f - v) * 0.44f;
            float dx = Mathf.Abs(u - 0.5f) - halfWidthAtV;
            float alpha = v >= 0.08f && v <= 0.94f
                ? Mathf.Clamp01(0.5f - dx * size * 0.45f)
                : 0f;
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    static Texture2D BuildRoundedFillTexture(int size, float radius)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        float inner = half - radius - 1f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float px = Mathf.Abs(x + 0.5f - half) - inner;
            float py = Mathf.Abs(y + 0.5f - half) - inner;
            float ox = Mathf.Max(px, 0f);
            float oy = Mathf.Max(py, 0f);
            float sd = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(px, py), 0f) - radius;
            float a = Mathf.Clamp01(0.5f - sd);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    // ------------------------------------------------------------------
    // UI Construction (Right-Side + VerticalLayoutGroup -> Zero Overlap!)
    // ------------------------------------------------------------------
    void BuildCardUi()
    {
        if (cardCanvasObj != null && stepBadgeText != null && headlineText != null && bodyText != null)
        {
            if (stepBadgeBg != null && stepBadgeBg.sprite == null)
            {
                stepBadgeBg.sprite = roundedFillSprite;
                stepBadgeBg.type = Image.Type.Sliced;
                stepBadgeBg.pixelsPerUnitMultiplier = 2f;
            }
            if (skipButton != null)
            {
                if (skipButton.image != null && skipButton.image.sprite == null)
                {
                    skipButton.image.sprite = roundedFillSprite;
                    skipButton.image.type = Image.Type.Sliced;
                    skipButton.image.pixelsPerUnitMultiplier = 2f;
                }
                skipButton.onClick.RemoveListener(SkipTutorial);
                skipButton.onClick.AddListener(SkipTutorial);
            }
            if (progressBg != null && progressBg.sprite == null)
            {
                progressBg.sprite = roundedFillSprite;
                progressBg.type = Image.Type.Sliced;
                progressBg.pixelsPerUnitMultiplier = 2.5f;
            }
            if (progressFill != null && progressFill.sprite == null)
            {
                progressFill.sprite = roundedFillSprite;
                progressFill.type = Image.Type.Sliced;
                progressFill.pixelsPerUnitMultiplier = 2.5f;
            }
            return;
        }

        cardCanvasObj = new GameObject("TutorialObjectiveCanvas");
        Canvas canvas = cardCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 135;

        CanvasScaler scaler = cardCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        cardCanvasObj.AddComponent<GraphicRaycaster>();

        GameObject safeObj = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeAreaFitter));
        safeObj.transform.SetParent(cardCanvasObj.transform, false);
        RectTransform safeRect = (RectTransform)safeObj.transform;
        Stretch(safeRect);

        // Anchored TOP-RIGHT below EditButton (x=-28, y=-128)
        GameObject card = new GameObject("ObjectiveCard", typeof(RectTransform), typeof(Image));
        card.transform.SetParent(safeRect, false);
        cardRect = (RectTransform)card.transform;
        cardRect.anchorMin = new Vector2(1f, 1f);
        cardRect.anchorMax = new Vector2(1f, 1f);
        cardRect.pivot = new Vector2(1f, 1f);
        cardRect.sizeDelta = new Vector2(480f, 224f);
        cardRect.anchoredPosition = new Vector2(-28f, -128f);

        Image cardBg = card.GetComponent<Image>();
        if (cardFrameSprite != null)
        {
            cardBg.sprite = cardFrameSprite;
            cardBg.type = Image.Type.Sliced;
            cardBg.pixelsPerUnitMultiplier = 7.5f;
            cardBg.color = Color.white;
        }
        else
        {
            cardBg.color = new Color(0.95f, 0.91f, 0.80f, 0.96f);
        }
        cardBg.raycastTarget = false;

        // VerticalLayoutGroup inside safe inner box -> mathematically impossible for elements to overlap!
        GameObject innerObj = new GameObject("Inner", typeof(RectTransform), typeof(VerticalLayoutGroup));
        innerObj.transform.SetParent(cardRect, false);
        RectTransform inner = (RectTransform)innerObj.transform;
        inner.anchorMin = Vector2.zero;
        inner.anchorMax = Vector2.one;
        inner.offsetMin = new Vector2(26f, 26f);
        inner.offsetMax = new Vector2(-26f, -20f);

        VerticalLayoutGroup vlg = innerObj.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 6f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // Row 1: Top bar (Step Badge left + Skip button right)
        GameObject topRowObj = new GameObject("TopRow", typeof(RectTransform), typeof(LayoutElement));
        topRowObj.transform.SetParent(inner, false);
        topRowObj.GetComponent<LayoutElement>().preferredHeight = 38f;
        RectTransform topRow = (RectTransform)topRowObj.transform;

        GameObject badgeObj = new GameObject("StepBadge", typeof(RectTransform), typeof(Image));
        badgeObj.transform.SetParent(topRow, false);
        RectTransform badgeRect = (RectTransform)badgeObj.transform;
        badgeRect.anchorMin = new Vector2(0f, 0.5f);
        badgeRect.anchorMax = new Vector2(0f, 0.5f);
        badgeRect.pivot = new Vector2(0f, 0.5f);
        badgeRect.sizeDelta = new Vector2(186f, 36f);
        badgeRect.anchoredPosition = Vector2.zero;
        stepBadgeBg = badgeObj.GetComponent<Image>();
        // Clean rounded pill (no squished 3D bevel stripe across text!)
        stepBadgeBg.sprite = roundedFillSprite;
        stepBadgeBg.type = Image.Type.Sliced;
        stepBadgeBg.pixelsPerUnitMultiplier = 2f;
        stepBadgeBg.color = ProgressGreen;
        stepBadgeBg.raycastTarget = false;

        GameObject bLblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        bLblObj.transform.SetParent(badgeRect, false);
        Stretch((RectTransform)bLblObj.transform);
        stepBadgeText = bLblObj.GetComponent<TextMeshProUGUI>();
        stepBadgeText.font = UIFonts.Bold != null ? UIFonts.Bold : UIFonts.Body;
        stepBadgeText.fontSize = 20;
        stepBadgeText.characterSpacing = 2f;
        stepBadgeText.alignment = TextAlignmentOptions.Center;
        stepBadgeText.color = Color.white;
        stepBadgeText.raycastTarget = false;

        GameObject skipObj = new GameObject("SkipButton", typeof(RectTransform), typeof(Image), typeof(Button));
        skipObj.transform.SetParent(topRow, false);
        RectTransform sRect = (RectTransform)skipObj.transform;
        sRect.anchorMin = new Vector2(1f, 0.5f);
        sRect.anchorMax = new Vector2(1f, 0.5f);
        sRect.pivot = new Vector2(1f, 0.5f);
        sRect.sizeDelta = new Vector2(96f, 36f);
        sRect.anchoredPosition = Vector2.zero;
        Image sBg = skipObj.GetComponent<Image>();
        sBg.sprite = roundedFillSprite;
        sBg.type = Image.Type.Sliced;
        sBg.pixelsPerUnitMultiplier = 2f;
        sBg.color = SkipBg;
        skipButton = skipObj.GetComponent<Button>();
        skipButton.targetGraphic = sBg;
        skipButton.onClick.AddListener(SkipTutorial);

        GameObject sLblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        sLblObj.transform.SetParent(sRect, false);
        Stretch((RectTransform)sLblObj.transform);
        TextMeshProUGUI sLbl = sLblObj.GetComponent<TextMeshProUGUI>();
        sLbl.font = UIFonts.Bold != null ? UIFonts.Bold : UIFonts.Body;
        sLbl.fontSize = 20;
        sLbl.alignment = TextAlignmentOptions.Center;
        sLbl.color = SkipInk;
        sLbl.text = "Skip";
        sLbl.raycastTarget = false;

        // Row 2: Crisp Headline (30px Lilita One -> razor sharp on 1920x1080 scaler!)
        GameObject hlObj = new GameObject("Headline", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        hlObj.transform.SetParent(inner, false);
        hlObj.GetComponent<LayoutElement>().preferredHeight = 36f;
        headlineText = hlObj.GetComponent<TextMeshProUGUI>();
        headlineText.font = UIFonts.Headline != null ? UIFonts.Headline : UIFonts.Bold;
        headlineText.fontSize = 30;
        headlineText.enableAutoSizing = true;
        headlineText.fontSizeMin = 22;
        headlineText.fontSizeMax = 30;
        headlineText.alignment = TextAlignmentOptions.MidlineLeft;
        headlineText.color = HeadlineGreen;
        headlineText.raycastTarget = false;

        // Row 3: Crisp Body Instruction (22px Nunito Regular)
        GameObject bodyObj = new GameObject("Body", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        bodyObj.transform.SetParent(inner, false);
        bodyLayout = bodyObj.GetComponent<LayoutElement>();
        bodyLayout.preferredHeight = 64f;
        bodyText = bodyObj.GetComponent<TextMeshProUGUI>();
        bodyText.font = UIFonts.Body != null ? UIFonts.Body : UIFonts.Bold;
        bodyText.fontSize = 22;
        bodyText.enableAutoSizing = true;
        bodyText.fontSizeMin = 20;
        bodyText.fontSizeMax = 22;
        bodyText.lineSpacing = 4f;
        bodyText.alignment = TextAlignmentOptions.TopLeft;
        bodyText.color = BodyInk;
        bodyText.richText = true;
        bodyText.raycastTarget = false;

        // Row 4: Rounded Progress Bar (strictly below Body, zero overlap!)
        GameObject pBgObj = new GameObject("ProgressBg", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        pBgObj.transform.SetParent(inner, false);
        pBgObj.GetComponent<LayoutElement>().preferredHeight = 14f;
        progressBg = pBgObj.GetComponent<Image>();
        progressBg.sprite = roundedFillSprite;
        progressBg.type = Image.Type.Sliced;
        progressBg.pixelsPerUnitMultiplier = 2.5f;
        progressBg.color = TrackBg;
        progressBg.raycastTarget = false;

        GameObject pFillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        pFillObj.transform.SetParent(pBgObj.transform, false);
        RectTransform pFillRect = (RectTransform)pFillObj.transform;
        pFillRect.anchorMin = Vector2.zero;
        pFillRect.anchorMax = new Vector2(0f, 1f);
        pFillRect.offsetMin = Vector2.zero;
        pFillRect.offsetMax = Vector2.zero;
        progressFill = pFillObj.GetComponent<Image>();
        progressFill.sprite = roundedFillSprite;
        progressFill.type = Image.Type.Sliced;
        progressFill.pixelsPerUnitMultiplier = 2.5f;
        progressFill.color = ProgressGreen;
        progressFill.raycastTarget = false;
    }

    void BuildCoachMarkUi()
    {
        if (coachCanvasObj != null && coachRoot != null && glowRingImage != null && rippleRingImage != null)
        {
            if (rippleRingImage.sprite == null)
            {
                rippleRingImage.sprite = roundedRingSprite;
                rippleRingImage.type = Image.Type.Sliced;
            }
            if (glowRingImage.sprite == null)
            {
                glowRingImage.sprite = roundedRingSprite;
                glowRingImage.type = Image.Type.Sliced;
            }
            if (calloutBg != null && calloutBg.sprite == null)
            {
                calloutBg.sprite = headerAmberSprite != null ? headerAmberSprite : roundedFillSprite;
                calloutBg.type = Image.Type.Sliced;
            }
            if (calloutPointerImage != null && calloutPointerImage.sprite == null)
                calloutPointerImage.sprite = triangleSprite;
            coachRoot.gameObject.SetActive(false);
            return;
        }

        coachCanvasObj = new GameObject("TutorialCoachCanvas");
        Canvas canvas = coachCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 155;

        CanvasScaler scaler = coachCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        coachCanvasRect = (RectTransform)coachCanvasObj.transform;

        GameObject rootObj = new GameObject("CoachHighlight", typeof(RectTransform));
        rootObj.transform.SetParent(coachCanvasRect, false);
        coachRoot = (RectTransform)rootObj.transform;
        coachRoot.anchorMin = new Vector2(0.5f, 0.5f);
        coachRoot.anchorMax = new Vector2(0.5f, 0.5f);
        coachRoot.pivot = new Vector2(0.5f, 0.5f);

        GameObject ripObj = new GameObject("RippleRing", typeof(RectTransform), typeof(Image));
        ripObj.transform.SetParent(coachRoot, false);
        RectTransform ripRect = (RectTransform)ripObj.transform;
        ripRect.anchorMin = ripRect.anchorMax = ripRect.pivot = Vector2.one * 0.5f;
        rippleRingImage = ripObj.GetComponent<Image>();
        rippleRingImage.sprite = roundedRingSprite;
        rippleRingImage.type = Image.Type.Sliced;
        rippleRingImage.color = CoachGlowGold;
        rippleRingImage.raycastTarget = false;

        GameObject glowObj = new GameObject("GlowRing", typeof(RectTransform), typeof(Image));
        glowObj.transform.SetParent(coachRoot, false);
        RectTransform glowRect = (RectTransform)glowObj.transform;
        glowRect.anchorMin = glowRect.anchorMax = glowRect.pivot = Vector2.one * 0.5f;
        glowRingImage = glowObj.GetComponent<Image>();
        glowRingImage.sprite = roundedRingSprite;
        glowRingImage.type = Image.Type.Sliced;
        glowRingImage.color = CoachGlowGold;
        glowRingImage.raycastTarget = false;

        GameObject calloutObj = new GameObject("Callout", typeof(RectTransform), typeof(Image));
        calloutObj.transform.SetParent(coachRoot, false);
        calloutGroup = (RectTransform)calloutObj.transform;
        calloutGroup.anchorMin = calloutGroup.anchorMax = calloutGroup.pivot = Vector2.one * 0.5f;
        calloutGroup.sizeDelta = new Vector2(210f, 58f);

        Image pillBg = calloutObj.GetComponent<Image>();
        if (headerAmberSprite != null)
        {
            pillBg.sprite = headerAmberSprite;
            pillBg.type = Image.Type.Sliced;
            pillBg.pixelsPerUnitMultiplier = 8.5f;
            pillBg.color = Color.white;
        }
        else
        {
            pillBg.sprite = roundedFillSprite;
            pillBg.type = Image.Type.Sliced;
            pillBg.color = CoachPointerAmber;
        }
        pillBg.raycastTarget = false;

        GameObject ptrObj = new GameObject("Pointer", typeof(RectTransform), typeof(Image));
        ptrObj.transform.SetParent(calloutGroup, false);
        calloutPointer = (RectTransform)ptrObj.transform;
        calloutPointer.sizeDelta = new Vector2(24f, 18f);
        calloutPointer.pivot = Vector2.one * 0.5f;
        Image ptrImg = ptrObj.GetComponent<Image>();
        ptrImg.sprite = triangleSprite;
        ptrImg.color = CoachPointerAmber;
        ptrImg.raycastTarget = false;

        GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        lblObj.transform.SetParent(calloutGroup, false);
        RectTransform lblRect = (RectTransform)lblObj.transform;
        lblRect.anchorMin = Vector2.zero;
        lblRect.anchorMax = Vector2.one;
        lblRect.offsetMin = new Vector2(14f, 10f);
        lblRect.offsetMax = new Vector2(-14f, -4f);
        calloutText = lblObj.GetComponent<TextMeshProUGUI>();
        calloutText.font = UIFonts.Bold != null ? UIFonts.Bold : UIFonts.Body;
        calloutText.fontSize = 22;
        calloutText.enableAutoSizing = true;
        calloutText.fontSizeMin = 20;
        calloutText.fontSizeMax = 22;
        calloutText.alignment = TextAlignmentOptions.Center;
        calloutText.color = Color.white;
        calloutText.text = "Tap here";
        calloutText.raycastTarget = false;

        coachRoot.gameObject.SetActive(false);
    }

    void BuildGuideArrow()
    {
        GameObject rootObj = new GameObject("TutorialGuideArrow", typeof(MeshFilter), typeof(MeshRenderer));
        rootObj.hideFlags = HideFlags.DontSave;
        arrowRoot = rootObj.transform;

        arrowMesh = new Mesh { name = "TutorialArrowMesh" };
        float offset = 1.25f, len = 0.55f, halfW = 0.34f;
        arrowMesh.vertices = new[]
        {
            new Vector3(0f, 0f, offset + len),
            new Vector3(-halfW, 0f, offset),
            new Vector3(halfW, 0f, offset)
        };
        arrowMesh.triangles = new[] { 0, 2, 1, 0, 1, 2 };
        arrowMesh.RecalculateNormals();
        arrowMesh.RecalculateBounds();
        rootObj.GetComponent<MeshFilter>().sharedMesh = arrowMesh;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        arrowMaterial = new Material(shader);
        arrowMaterial.color = GuideArrowColor;

        MeshRenderer mr = rootObj.GetComponent<MeshRenderer>();
        mr.sharedMaterial = arrowMaterial;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        rootObj.SetActive(false);
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
