using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Authors gameplay artwork in scene/prefabs. Never runs in Play mode.</summary>
public static class GameplayUISkinSetup
{
    const string Sheet = "Assets/2dAssets/button.png";
    const string SlotSheet = "Assets/2dAssets/buttoninv.png";
    const string Prefabs = "Assets/Resources/UI/";
    static Dictionary<string, Sprite> sprites;

    [MenuItem("Tools/Gatekeeper/UI/Apply gameplay button and icon assets")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        ImportSprites();
        sprites = AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToDictionary(s => s.name);
        SkinSlotPrefab();
        SkinRowPrefab();
        SkinCardPrefab();
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/BaseMechanic.unity");
        ApplyScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[GameplayUISkin] Gameplay artwork applied. Main Menu/pause/settings/end panels unchanged.");
    }

    static void ImportSprites()
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            ImageConversion.LoadImage(texture, File.ReadAllBytes(Sheet));
            var pixels = texture.GetPixels32();
            int w = texture.width, h = texture.height;
            var entries = new List<SpriteMetaData>();
            string[][] names = {
                new[] { "LeafFrameGreen", "LeafFrameRed", "LeafFrameLight", "WaterButton", "FertilizerButton", "FrameBlue" },
                new[] { "PlantCircle", "AttackCircle", "FrameRed", "FrameAmber", "FrameGreen", "FrameDisabled" },
                new[] { "IconSprout", "CircleRed", "FrameCream", "IconFertilizer", "IconAcorn", "IconWater" },
                new[] { "", "", "IconInventory", "IconWateringCan", "IconPineCone", "IconSeed" }
            };
            int[] tops = { 0, 1100, 2070, 3100 }, bottoms = { 1080, 2040, 3060, 3900 };
            // The artwork is not an equal-width grid. These gutters exclude neighbouring
            // badges/spouts so they cannot become stray slivers in a sliced button.
            int[] columns = { 0, 930, 1850, 2735, 3650, 4490, 5561 };
            for (int row = 0; row < names.Length; row++)
            for (int col = 0; col < 6; col++)
            {
                string name = names[row][col];
                if (name.Length == 0) continue;
                // Exclude stray opaque white canvas patches below these two drawings.
                int bottom = name == "IconSprout" ? 2750 : name == "CircleRed" ? 2940 : bottoms[row];
                var rect = Trim(pixels, w, h, columns[col] * w / 5561, columns[col + 1] * w / 5561,
                    tops[row] * h / 4417, bottom * h / 4417);
                bool slice = name.StartsWith("Frame");
                entries.Add(new SpriteMetaData { name = name, rect = rect, alignment = 0,
                    pivot = Vector2.one * .5f, border = slice ? Vector4.one * 130f : Vector4.zero });
            }
            ConfigureImporter(Sheet, entries.ToArray(), 4096);
        }
        finally { Object.DestroyImmediate(texture); }

        texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            ImageConversion.LoadImage(texture, File.ReadAllBytes(SlotSheet));
            var rect = Trim(texture.GetPixels32(), texture.width, texture.height, 0, texture.width, 0, texture.height);
            ConfigureImporter(SlotSheet, new[] { new SpriteMetaData { name = "InventorySlotFrame", rect = rect,
                alignment = 0, pivot = Vector2.one * .5f, border = Vector4.one * 100f } }, 1024);
        }
        finally { Object.DestroyImmediate(texture); }
    }

    // The PNGs already contain alpha. Crop transparent margins without altering source artwork.
    static Rect Trim(Color32[] pixels, int width, int height, int left, int right, int top, int bottom)
    {
        int minX = right, maxX = left, minY = height, maxY = -1;
        for (int y = height - bottom; y < height - top; y++)
        for (int x = left; x < right; x++)
        {
            if (pixels[y * width + x].a <= 10) continue;
            minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
            minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
        }
        if (maxY < 0) throw new InvalidOperationException("Empty artwork cell.");
        return new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    static void ConfigureImporter(string path, SpriteMetaData[] entries, int maxSize)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 100f;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.filterMode = FilterMode.Bilinear;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = maxSize;
        importer.textureCompression = TextureImporterCompression.Compressed;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteGenerateFallbackPhysicsShape = false;
        importer.SetTextureSettings(settings);
#pragma warning disable 618
        importer.spritesheet = entries;
#pragma warning restore 618
        importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings {
            name = "Android", overridden = true, maxTextureSize = Mathf.Min(2048, maxSize),
            format = TextureImporterFormat.ASTC_6x6, textureCompression = TextureImporterCompression.Compressed });
        importer.SaveAndReimport();
    }

    static void EditPrefab(string name, Action<GameObject> edit)
    {
        string path = Prefabs + name + ".prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try { edit(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void SkinSlotPrefab()
    {
        var frame = AssetDatabase.LoadAllAssetsAtPath(SlotSheet).OfType<Sprite>().Single();
        EditPrefab("InventorySlot", root => {
            var image = root.GetComponent<Image>();
            image.sprite = frame; image.color = Color.white; image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 4f;
            var icon = root.transform.Find("Icon").GetComponent<Image>();
            icon.preserveAspect = true;
            var label = root.transform.Find("Name").GetComponent<TMP_Text>();
            label.color = new Color32(255, 247, 221, 255);
            label.font = UIFonts.Bold;
            label.enableAutoSizing = true; label.fontSizeMin = 14; label.fontSizeMax = 20;
            label.rectTransform.sizeDelta = new Vector2(-8f, 28f);
            var count = root.transform.Find("Count").GetComponent<TMP_Text>();
            count.color = new Color32(255, 247, 221, 255);
            count.outlineWidth = 0;
        });
    }

    static void SkinRowPrefab()
    {
        EditPrefab("ShopRow", root => {
            Style(root.transform.Find("Action").GetComponent<Button>(), "FrameGreen", true);
            root.transform.Find("Icon").GetComponent<Image>().preserveAspect = true;
        });
    }

    static void SkinCardPrefab()
    {
        EditPrefab("DecomposerCard", root => Style(root.transform.Find("Action").GetComponent<Button>(), "FrameGreen", true));
    }

    static void ApplyScene()
    {
        var inv = Object.FindFirstObjectByType<InventorySystem>(FindObjectsInactive.Include);
        foreach (var def in inv.itemDefinitions)
        {
            string name = def.id == "seed_pohon" ? "IconAcorn" : def.id == "seed_pine" ? "IconPineCone" :
                def.id == "seed_sawit" ? "IconSeed" : def.id == "fertilizer" ? "IconFertilizer" :
                def.id == "watering_can" ? "IconWateringCan" : null;
            if (name != null) def.icon = sprites[name];
        }
        EditorUtility.SetDirty(inv);
        var ui = Object.FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);
        Style(ui.closeButton, "FrameRed", false);
        Style(ui.tabButton, "FrameGreen", true);
        var tabRect = (RectTransform)ui.tabButton.transform;
        tabRect.sizeDelta = new Vector2(90f, 112f);
        Icon(ui.tabButton.transform, "IconInventory", new Vector2(60, 68), new Vector2(0, 12));
        var tabLabel = ui.tabLabel.rectTransform;
        tabLabel.anchorMin = new Vector2(0, 0); tabLabel.anchorMax = new Vector2(1, 0);
        tabLabel.pivot = new Vector2(.5f, 0); tabLabel.sizeDelta = new Vector2(0, 30);
        tabLabel.anchoredPosition = new Vector2(0, 2);

        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name != "MobileUI" && root.name != "TreeEditUI") continue;
            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.name == "AttackButton")
                {
                    Style(button, "AttackCircle", false);
                    var label = button.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name != "Ammo");
                    if (label != null)
                    {
                        label.rectTransform.anchorMin = new Vector2(0, 0);
                        label.rectTransform.anchorMax = new Vector2(1, 0);
                        label.rectTransform.pivot = new Vector2(.5f, 0);
                        label.rectTransform.sizeDelta = new Vector2(0, 42);
                        label.rectTransform.anchoredPosition = new Vector2(0, 18);
                        label.fontSize = 25;
                    }
                }
                else if (button.name == "CameraModeButton") Style(button, "FrameGreen", false);
                else if (button.name == "EditButton")
                {
                    Style(button, "FrameGreen", true);
                    Icon(button.transform, "IconSprout", new Vector2(48, 48), new Vector2(-72, 0));
                    var label = button.GetComponentInChildren<TMP_Text>();
                    label.rectTransform.offsetMin = new Vector2(64, 6);
                    label.rectTransform.offsetMax = new Vector2(-12, -6);
                }
            }
        }
        var shop = Object.FindFirstObjectByType<ShopPanel>(FindObjectsInactive.Include);
        Style(shop.closeButton, "FrameRed", false);
        Style(shop.buyTabButton, "FrameGreen", true);
        Style(shop.sellTabButton, "FrameAmber", true);
        var data = new SerializedObject(shop);
        data.FindProperty("sellButtonSprite").objectReferenceValue = sprites["FrameAmber"];
        data.ApplyModifiedPropertiesWithoutUndo();
        var compost = Object.FindFirstObjectByType<DecomposerPanel>(FindObjectsInactive.Include);
        Style(compost.closeButton, "FrameRed", false);
        var care = Object.FindFirstObjectByType<TreeCarePanel>(FindObjectsInactive.Include);
        Style(care.closeButton, "FrameRed", false);
        Style(care.waterButton, "WaterButton", false);
        Style(care.fertilizerButton, "FertilizerButton", false);
        // The badges occupy the upper right. Keep labels in the clear center of the artwork.
        foreach (var button in new[] { care.waterButton, care.fertilizerButton })
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) continue;
            label.font = UIFonts.Bold; label.fontSize = 18;
            label.enableAutoSizing = true; label.fontSizeMin = 12; label.fontSizeMax = 18;
            label.rectTransform.offsetMin = new Vector2(8, 12);
            label.rectTransform.offsetMax = new Vector2(-8, -35);
        }
    }

    static void Style(Button button, string spriteName, bool sliced)
    {
        if (button == null || button.image == null) return;
        button.image.sprite = sprites[spriteName];
        button.image.overrideSprite = null;
        button.image.color = Color.white;
        button.image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        button.image.preserveAspect = !sliced;
        button.image.pixelsPerUnitMultiplier = 5f;
        button.transition = Selectable.Transition.SpriteSwap;
        var state = button.spriteState;
        state.disabledSprite = sprites["FrameDisabled"];
        // Red is reserved for cancel/close, not for the pressed state of every action.
        state.highlightedSprite = null; state.pressedSprite = null; state.selectedSprite = null;
        button.spriteState = state;
    }

    static void Icon(Transform parent, string spriteName, Vector2 size, Vector2 position)
    {
        var child = parent.Find("SkinIcon");
        var go = child != null ? child.gameObject : new GameObject("SkinIcon", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
        rect.sizeDelta = size; rect.anchoredPosition = position;
        var image = go.GetComponent<Image>();
        image.sprite = sprites[spriteName]; image.color = Color.white;
        image.preserveAspect = true; image.raycastTarget = false;
    }
}
