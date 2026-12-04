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
                new[] { "", "", "IconSunLamp", "IconWateringCan", "IconPineCone", "IconSeed" }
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
                Vector4 border = Vector4.zero;
                if (name == "FrameDisabled")
                    border = new Vector4(135f, 150f, 135f, 135f);
                else if (name.StartsWith("Frame"))
                    // Asymmetric 9-slice: bottom 3D bevel lip is thicker than top/sides.
                    border = new Vector4(150f, 200f, 150f, 145f);
                entries.Add(new SpriteMetaData { name = name, rect = rect, alignment = 0,
                    pivot = Vector2.one * .5f, border = border });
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
                alignment = 0, pivot = Vector2.one * .5f, border = new Vector4(135f, 135f, 135f, 135f) } }, 1024);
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
            image.pixelsPerUnitMultiplier = 6f;
            var icon = root.transform.Find("Icon").GetComponent<Image>();
            icon.preserveAspect = true;
            var label = root.transform.Find("Name").GetComponent<TMP_Text>();
            label.color = new Color32(255, 247, 221, 255);
            label.font = UIFonts.Bold;
            label.enableAutoSizing = true; label.fontSizeMin = 14; label.fontSizeMax = 20;
            label.rectTransform.sizeDelta = new Vector2(-8f, 28f);
            var count = root.transform.Find("Count").GetComponent<TMP_Text>();
            count.color = new Color32(255, 247, 221, 255);
            count.font = UIFonts.Bold;
        });
    }

    static void SkinRowPrefab()
    {
        EditPrefab("ShopRow", root => {
            var btn = root.transform.Find("Action").GetComponent<Button>();
            Style(btn, "FrameGreen", true, 7f);
            StyleLabel(btn, 8f, 10f, 8f, 4f);
            root.transform.Find("Icon").GetComponent<Image>().preserveAspect = true;
        });
    }

    static void SkinCardPrefab()
    {
        EditPrefab("DecomposerCard", root => {
            var btn = root.transform.Find("Action").GetComponent<Button>();
            Style(btn, "FrameGreen", true, 6.5f);
            StyleLabel(btn, 10f, 12f, 10f, 6f);
        });
    }

    static void ApplyScene()
    {
        var inv = Object.FindFirstObjectByType<InventorySystem>(FindObjectsInactive.Include);
        foreach (var def in inv.itemDefinitions)
        {
            string name = def.id == "seed_pohon" ? "IconAcorn" : def.id == "seed_pine" ? "IconPineCone" :
                def.id == "seed_sawit" ? "IconSeed" : def.id == "fertilizer" ? "IconFertilizer" :
                def.id == "watering_can" ? "IconWateringCan" : def.id == "sun_lamp" ? "IconSunLamp" : null;
            if (name != null && sprites.ContainsKey(name)) def.icon = sprites[name];
        }
        EditorUtility.SetDirty(inv);
        var ui = Object.FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);
        Style(ui.closeButton, "FrameRed", true, 7.5f);
        StyleLabel(ui.closeButton, 4f, 8f, 4f, 4f);
        Style(ui.tabButton, "FrameGreen", true, 7f);
        // Remove mistaken SunLamp icon on Inventory tab; use crisp left/right arrow label instead.
        var oldIcon = ui.tabButton.transform.Find("SkinIcon");
        if (oldIcon != null) Object.DestroyImmediate(oldIcon.gameObject);
        var tabRect = (RectTransform)ui.tabButton.transform;
        tabRect.sizeDelta = new Vector2(76f, 112f);
        var tabLabel = ui.tabLabel;
        if (tabLabel != null)
        {
            var tabLabelRect = tabLabel.rectTransform;
            tabLabelRect.anchorMin = Vector2.zero;
            tabLabelRect.anchorMax = Vector2.one;
            tabLabelRect.pivot = new Vector2(0.5f, 0.5f);
            tabLabelRect.offsetMin = new Vector2(4f, 10f);
            tabLabelRect.offsetMax = new Vector2(-4f, -4f);
            tabLabel.font = UIFonts.Headline != null ? UIFonts.Headline : UIFonts.Bold;
            tabLabel.fontSize = 42;
            tabLabel.alignment = TextAlignmentOptions.Center;
            tabLabel.color = Color.white;
            tabLabel.text = "<";
        }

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
                else if (button.name == "CameraModeButton")
                {
                    Style(button, "FrameGreen", true, 7f);
                    StyleLabel(button, 12f, 12f, 12f, 6f);
                }
                else if (button.name == "EditButton")
                {
                    Style(button, "FrameGreen", true, 7f);
                    Icon(button.transform, "IconSprout", new Vector2(44, 44), new Vector2(-70, 3));
                    var label = button.GetComponentInChildren<TMP_Text>();
                    if (label != null)
                    {
                        label.rectTransform.offsetMin = new Vector2(60, 10);
                        label.rectTransform.offsetMax = new Vector2(-12, -4);
                        label.color = Color.white;
                    }
                }
            }
        }
        var shop = Object.FindFirstObjectByType<ShopPanel>(FindObjectsInactive.Include);
        Style(shop.closeButton, "FrameRed", true, 7.5f);
        StyleLabel(shop.closeButton, 4f, 8f, 4f, 4f);
        Style(shop.buyTabButton, "FrameGreen", true, 7f);
        StyleLabel(shop.buyTabButton, 10f, 10f, 10f, 4f);
        Style(shop.sellTabButton, "FrameAmber", true, 7f);
        StyleLabel(shop.sellTabButton, 10f, 10f, 10f, 4f);
        var data = new SerializedObject(shop);
        data.FindProperty("sellButtonSprite").objectReferenceValue = sprites["FrameAmber"];
        data.ApplyModifiedPropertiesWithoutUndo();
        var compost = Object.FindFirstObjectByType<DecomposerPanel>(FindObjectsInactive.Include);
        Style(compost.closeButton, "FrameRed", true, 7.5f);
        StyleLabel(compost.closeButton, 4f, 8f, 4f, 4f);
        var care = Object.FindFirstObjectByType<TreeCarePanel>(FindObjectsInactive.Include);
        Style(care.closeButton, "FrameRed", true, 7.5f);
        StyleLabel(care.closeButton, 4f, 8f, 4f, 4f);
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
            label.color = Color.white;
        }

        // Wire game-native frame sprites onto TutorialQuestManager
        var flow = Object.FindFirstObjectByType<GameFlowManager>(FindObjectsInactive.Include);
        if (flow != null)
        {
            var tutorial = flow.GetComponent<TutorialQuestManager>();
            if (tutorial == null) tutorial = flow.gameObject.AddComponent<TutorialQuestManager>();
            var tso = new SerializedObject(tutorial);
            tso.FindProperty("cardFrameSprite").objectReferenceValue = sprites["FrameCream"];
            tso.FindProperty("headerGreenSprite").objectReferenceValue = sprites["FrameGreen"];
            tso.FindProperty("headerAmberSprite").objectReferenceValue = sprites["FrameAmber"];
            tso.FindProperty("skipRedSprite").objectReferenceValue = sprites["FrameRed"];
            tso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tutorial);
        }
    }

    static void Style(Button button, string spriteName, bool sliced, float ppuMultiplier = 6.5f)
    {
        if (button == null || button.image == null) return;
        button.image.sprite = sprites[spriteName];
        button.image.overrideSprite = null;
        button.image.color = Color.white;
        button.image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        button.image.preserveAspect = !sliced;
        button.image.pixelsPerUnitMultiplier = ppuMultiplier;
        button.transition = Selectable.Transition.SpriteSwap;
        var state = button.spriteState;
        state.disabledSprite = sprites["FrameDisabled"];
        // Red is reserved for cancel/close, not for the pressed state of every action.
        state.highlightedSprite = null; state.pressedSprite = null; state.selectedSprite = null;
        button.spriteState = state;
    }

    static void StyleLabel(Button button, float left, float bottom, float right, float top)
    {
        if (button == null) return;
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label == null) return;
        var rt = label.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
        label.font = UIFonts.Bold != null ? UIFonts.Bold : label.font;
        label.color = Color.white;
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
