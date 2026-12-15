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
        SkinSettingsPrefab();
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
        var ink = new Color32(34, 38, 48, 255);
        EditPrefab("InventorySlot", root => {
            var image = root.GetComponent<Image>();
            image.sprite = frame; image.color = Color.white; image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 6.5f;

            var icon = root.transform.Find("Icon").GetComponent<Image>();
            icon.preserveAspect = true;
            var iconRect = icon.rectTransform;
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = new Vector2(72f, 72f);
            iconRect.anchoredPosition = new Vector2(0f, 12f);

            var label = root.transform.Find("Name").GetComponent<TMP_Text>();
            label.color = ink;
            label.font = UIFonts.Bold;
            label.enableAutoSizing = true; label.fontSizeMin = 11; label.fontSizeMax = 15;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            var labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.anchoredPosition = new Vector2(0f, 18f);
            labelRect.sizeDelta = new Vector2(-20f, 24f);

            var count = root.transform.Find("Count").GetComponent<TMP_Text>();
            count.color = ink;
            count.font = UIFonts.Bold;
            count.fontSize = 16;
            count.alignment = TextAlignmentOptions.TopRight;
            var countRect = count.rectTransform;
            countRect.anchorMin = new Vector2(1f, 1f);
            countRect.anchorMax = new Vector2(1f, 1f);
            countRect.pivot = new Vector2(1f, 1f);
            countRect.anchoredPosition = new Vector2(-18f, -17f);
            countRect.sizeDelta = new Vector2(48f, 22f);
        });
    }

    static void SkinRowPrefab()
    {
        var frame = AssetDatabase.LoadAllAssetsAtPath(SlotSheet).OfType<Sprite>().Single();
        var ink = new Color32(34, 38, 48, 255);
        var muted = new Color32(74, 82, 92, 255);
        EditPrefab("ShopRow", root => {
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, 96f);
            var le = root.GetComponent<LayoutElement>();
            if (le != null) le.preferredHeight = 96f;
            var bg = root.GetComponent<Image>();
            bg.sprite = frame; bg.color = Color.white; bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 6.5f;

            var accent = root.transform.Find("Accent") as RectTransform;
            if (accent != null)
            {
                accent.anchoredPosition = new Vector2(18f, 0f);
                accent.sizeDelta = new Vector2(7f, -34f);
            }

            var icon = root.transform.Find("Icon").GetComponent<Image>();
            icon.preserveAspect = true;
            var iconRect = icon.rectTransform;
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(66f, 0f);
            iconRect.sizeDelta = new Vector2(54f, 54f);

            var nameTxt = root.transform.Find("Name").GetComponent<TMP_Text>();
            var nameRect = nameTxt.rectTransform;
            nameRect.anchorMin = new Vector2(0f, 0.5f);
            nameRect.anchorMax = new Vector2(1f, 0.5f);
            nameRect.pivot = new Vector2(0.5f, 0.5f);
            nameRect.anchoredPosition = new Vector2(-67f, 18f);
            nameRect.sizeDelta = new Vector2(-354f, 30f);
            nameTxt.font = UIFonts.Bold; nameTxt.color = ink;
            nameTxt.enableAutoSizing = true; nameTxt.fontSizeMin = 17; nameTxt.fontSizeMax = 23;
            nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
            nameTxt.overflowMode = TextOverflowModes.Ellipsis;

            var detailTxt = root.transform.Find("Detail").GetComponent<TMP_Text>();
            var detailRect = detailTxt.rectTransform;
            detailRect.anchorMin = new Vector2(0f, 0.5f);
            detailRect.anchorMax = new Vector2(1f, 0.5f);
            detailRect.pivot = new Vector2(0.5f, 0.5f);
            detailRect.anchoredPosition = new Vector2(-67f, -17f);
            detailRect.sizeDelta = new Vector2(-354f, 26f);
            detailTxt.color = muted;
            detailTxt.enableAutoSizing = true; detailTxt.fontSizeMin = 14; detailTxt.fontSizeMax = 18;
            detailTxt.textWrappingMode = TextWrappingModes.NoWrap;
            detailTxt.overflowMode = TextOverflowModes.Ellipsis;

            var btn = root.transform.Find("Action").GetComponent<Button>();
            var btnRect = (RectTransform)btn.transform;
            btnRect.anchoredPosition = new Vector2(-22f, 0f);
            btnRect.sizeDelta = new Vector2(204f, 62f);
            Style(btn, "FrameGreen", true, 6.5f);
            StyleLabel(btn, 10f, 10f, 10f, 4f);
            var btnLbl = btn.GetComponentInChildren<TMP_Text>(true);
            if (btnLbl != null)
            {
                btnLbl.enableAutoSizing = true; btnLbl.fontSizeMin = 16; btnLbl.fontSizeMax = 21;
                btnLbl.overflowMode = TextOverflowModes.Ellipsis;
            }
        });
    }

    static void SkinCardPrefab()
    {
        var frame = AssetDatabase.LoadAllAssetsAtPath(SlotSheet).OfType<Sprite>().Single();
        var forest = new Color32(26, 56, 36, 255);
        var ink = new Color32(34, 38, 48, 255);
        var muted = new Color32(74, 82, 92, 255);
        EditPrefab("DecomposerCard", root => {
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = new Vector2(328f, 420f);
            var le = root.GetComponent<LayoutElement>();
            if (le != null) { le.preferredWidth = 328f; le.preferredHeight = 420f; }
            var bg = root.GetComponent<Image>();
            bg.sprite = frame; bg.color = Color.white; bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 4.5f;

            var title = root.transform.Find("Title").GetComponent<TMP_Text>();
            title.color = forest;
            title.rectTransform.anchoredPosition = new Vector2(0f, -32f);
            title.rectTransform.sizeDelta = new Vector2(-56f, 40f);

            var badge = root.transform.Find("Badge").GetComponent<TMP_Text>();
            badge.color = muted;
            badge.rectTransform.anchoredPosition = new Vector2(0f, -78f);
            badge.rectTransform.sizeDelta = new Vector2(240f, 32f);

            var slots = root.transform.Find("Slots") as RectTransform;
            if (slots != null)
            {
                slots.anchoredPosition = new Vector2(0f, -124f);
                slots.sizeDelta = new Vector2(180f, 56f);
                var hlg = slots.GetComponent<HorizontalLayoutGroup>();
                if (hlg != null) hlg.spacing = 20f;
                for (int i = 0; i < slots.childCount; i++)
                {
                    var sRect = (RectTransform)slots.GetChild(i);
                    sRect.sizeDelta = new Vector2(48f, 48f);
                    var sImg = sRect.GetComponent<Image>();
                    if (sImg != null)
                    {
                        sImg.sprite = frame; sImg.type = Image.Type.Sliced;
                        sImg.pixelsPerUnitMultiplier = 12f;
                        sImg.color = new Color(0.76f, 0.78f, 0.82f, 1f);
                    }
                }
            }

            var status = root.transform.Find("Status").GetComponent<TMP_Text>();
            status.color = ink;
            status.rectTransform.anchoredPosition = new Vector2(0f, -194f);
            status.rectTransform.sizeDelta = new Vector2(-56f, 54f);
            status.enableAutoSizing = true; status.fontSizeMin = 16; status.fontSizeMax = 22;
            status.overflowMode = TextOverflowModes.Ellipsis;

            var progress = root.transform.Find("Progress") as RectTransform;
            if (progress != null)
            {
                progress.anchoredPosition = new Vector2(0f, -262f);
                progress.sizeDelta = new Vector2(-64f, 24f);
                var pImg = progress.GetComponent<Image>();
                if (pImg != null) pImg.color = new Color(0.16f, 0.19f, 0.23f, 0.85f);
            }

            var btn = root.transform.Find("Action").GetComponent<Button>();
            var btnRect = (RectTransform)btn.transform;
            btnRect.anchoredPosition = new Vector2(0f, 32f);
            btnRect.sizeDelta = new Vector2(-56f, 74f);
            Style(btn, "FrameGreen", true, 6.5f);
            StyleLabel(btn, 12f, 12f, 12f, 6f);
            var btnLbl = btn.GetComponentInChildren<TMP_Text>(true);
            if (btnLbl != null)
            {
                btnLbl.enableAutoSizing = true; btnLbl.fontSizeMin = 15; btnLbl.fontSizeMax = 20;
                btnLbl.overflowMode = TextOverflowModes.Ellipsis;
            }
        });
    }

    static void SkinSettingsPrefab()
    {
        var forest = new Color32(26, 56, 36, 255);
        EditPrefab("SettingsPanel", root => {
            var dim = root.transform.Find("SettingsCanvas/Dim");
            if (dim == null) return;
            var dimImg = dim.GetComponent<Image>();
            if (dimImg != null) dimImg.color = new Color(0f, 0f, 0f, 0.55f);

            var card = dim.Find("Card") as RectTransform;
            if (card == null)
            {
                var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image));
                cardGo.layer = dim.gameObject.layer;
                card = (RectTransform)cardGo.transform;
                card.SetParent(dim, false);
                card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
                card.anchoredPosition = Vector2.zero;
            }
            StyleCardSurface(card.gameObject, 5f, new Vector2(720f, 512f));
            var cardImg = card.GetComponent<Image>();
            if (cardImg != null) cardImg.raycastTarget = true;

            foreach (var childName in new[] { "Title", "CloseSettings", "Language", "Sensitivity", "Skin" })
            {
                var child = dim.Find(childName);
                if (child != null) child.SetParent(card, false);
            }

            var title = card.Find("Title")?.GetComponent<TMP_Text>();
            if (title != null)
            {
                title.font = UIFonts.Headline != null ? UIFonts.Headline : UIFonts.Bold;
                title.color = forest;
                title.fontSize = 42f;
                title.alignment = TextAlignmentOptions.Left;
                title.rectTransform.anchorMin = new Vector2(0f, 1f);
                title.rectTransform.anchorMax = new Vector2(0f, 1f);
                title.rectTransform.pivot = new Vector2(0f, 1f);
                title.rectTransform.anchoredPosition = new Vector2(56f, -40f);
                title.rectTransform.sizeDelta = new Vector2(500f, 60f);
            }

            var close = card.Find("CloseSettings")?.GetComponent<Button>();
            if (close != null)
            {
                var cr = (RectTransform)close.transform;
                cr.anchorMin = new Vector2(1f, 1f);
                cr.anchorMax = new Vector2(1f, 1f);
                cr.pivot = new Vector2(1f, 1f);
                cr.anchoredPosition = new Vector2(-48f, -40f);
                cr.sizeDelta = new Vector2(58f, 58f);
                Style(close, "FrameRed", true, 7.5f);
                StyleLabel(close, 4f, 8f, 4f, 4f);
                var closeLbl = close.GetComponentInChildren<TMP_Text>(true);
                if (closeLbl != null) { closeLbl.text = "X"; closeLbl.fontSize = 26f; }
            }

            var rows = new (string name, float y)[] {
                ("Language", -134f), ("Sensitivity", -246f), ("Skin", -358f)
            };
            foreach (var row in rows)
            {
                var btn = card.Find(row.name)?.GetComponent<Button>();
                if (btn == null) continue;
                var br = (RectTransform)btn.transform;
                br.anchorMin = new Vector2(0.5f, 1f);
                br.anchorMax = new Vector2(0.5f, 1f);
                br.pivot = new Vector2(0.5f, 1f);
                br.anchoredPosition = new Vector2(0f, row.y);
                br.sizeDelta = new Vector2(600f, 92f);
                Style(btn, "FrameAmber", true, 6f);
                StyleLabel(btn, 24f, 16f, 24f, 6f);
                var lbl = btn.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null)
                {
                    lbl.fontSize = 30f;
                    lbl.enableAutoSizing = true;
                    lbl.fontSizeMin = 20f;
                    lbl.fontSizeMax = 30f;
                    lbl.overflowMode = TextOverflowModes.Ellipsis;
                }
            }
        });
    }

    static void ApplyScene()
    {
        var inv = Object.FindFirstObjectByType<InventorySystem>(FindObjectsInactive.Include);
        foreach (var def in inv.itemDefinitions)
        {
            string name = def.id == GameItems.GetahPohon ? "IconAcorn" : def.id == GameItems.GetahPinus ? "IconPineCone" :
                def.id == GameItems.NiraSawit ? "IconSeed" : def.id == "fertilizer" ? "IconFertilizer" :
                def.id == "watering_can" ? "IconWateringCan" : def.id == "sun_lamp" ? "IconSunLamp" : null;
            if (name != null && sprites.ContainsKey(name)) def.icon = sprites[name];
        }
        EditorUtility.SetDirty(inv);
        var ui = Object.FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);
        if (ui.panel != null)
        {
            var header = ui.panel.Find("Header") as RectTransform;
            if (header != null)
            {
                header.offsetMin = new Vector2(44f, -100f);
                header.offsetMax = new Vector2(-44f, -24f);
                var titleText = header.Find("Title")?.GetComponent<TMP_Text>();
                if (titleText != null) titleText.fontSize = 36f;
            }
            if (ui.capacityText != null)
            {
                ui.capacityText.fontSize = 24f;
                ui.capacityText.rectTransform.anchoredPosition = new Vector2(-74f, 0f);
            }
            if (ui.closeButton != null)
            {
                var closeRect = (RectTransform)ui.closeButton.transform;
                closeRect.anchorMin = new Vector2(1f, 0.5f);
                closeRect.anchorMax = new Vector2(1f, 0.5f);
                closeRect.pivot = new Vector2(1f, 0.5f);
                closeRect.sizeDelta = new Vector2(56f, 56f);
                closeRect.anchoredPosition = Vector2.zero;
            }
            var viewport = ui.panel.Find("Viewport") as RectTransform;
            if (viewport != null)
            {
                viewport.offsetMin = new Vector2(28f, 24f);
                viewport.offsetMax = new Vector2(-28f, -108f);
            }
        }
        if (ui.content != null)
        {
            var grid = ui.content.GetComponent<GridLayoutGroup>();
            if (grid != null)
            {
                grid.cellSize = new Vector2(156f, 156f);
                grid.spacing = new Vector2(16f, 16f);
                grid.padding = new RectOffset(12, 12, 16, 20);
            }
        }
        if (ui.panel != null && ui.panel.parent != null && ui.panel.parent.GetComponent<RectMask2D>() == null)
            ui.panel.parent.gameObject.AddComponent<RectMask2D>();
        Style(ui.closeButton, "FrameRed", true, 7.5f);
        StyleLabel(ui.closeButton, 4f, 8f, 4f, 4f);
        Style(ui.tabButton, "FrameGreen", true, 6f);
        // Remove mistaken SunLamp icon on Inventory tab; use crisp left/right arrow label instead.
        var oldIcon = ui.tabButton.transform.Find("SkinIcon");
        if (oldIcon != null) Object.DestroyImmediate(oldIcon.gameObject);
        var tabRect = (RectTransform)ui.tabButton.transform;
        tabRect.sizeDelta = new Vector2(96f, 136f);
        var tabLabel = ui.tabLabel;
        if (tabLabel != null)
        {
            var tabLabelRect = tabLabel.rectTransform;
            tabLabelRect.anchorMin = Vector2.zero;
            tabLabelRect.anchorMax = Vector2.one;
            tabLabelRect.pivot = new Vector2(0.5f, 0.5f);
            tabLabelRect.offsetMin = new Vector2(6f, 14f);
            tabLabelRect.offsetMax = new Vector2(-6f, -6f);
            tabLabel.font = UIFonts.Headline != null ? UIFonts.Headline : UIFonts.Bold;
            tabLabel.fontSize = 50;
            tabLabel.alignment = TextAlignmentOptions.Center;
            tabLabel.color = Color.white;
            tabLabel.text = "<";
        }

        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name != "MobileUI" && root.name != "TreeEditUI") continue;
            if (root.name == "MobileUI")
            {
                var joystick = root.transform.Find("SafeArea/Joystick") as RectTransform;
                if (joystick != null)
                {
                    joystick.anchoredPosition = new Vector2(225f, 200f);
                    joystick.sizeDelta = new Vector2(272f, 272f);
                    var handle = joystick.Find("Handle") as RectTransform;
                    if (handle != null) handle.sizeDelta = new Vector2(118f, 118f);
                }
            }
            if (root.name == "TreeEditUI")
            {
                var hint = root.transform.Find("SafeArea/Hint") as RectTransform;
                if (hint != null) hint.sizeDelta = new Vector2(860f, 96f);
            }
            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.name == "AttackButton")
                {
                    var atkRect = (RectTransform)button.transform;
                    atkRect.anchoredPosition = new Vector2(-215f, 200f);
                    atkRect.sizeDelta = new Vector2(192f, 192f);
                    Style(button, "AttackCircle", false);
                    var label = button.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name != "Ammo");
                    if (label != null)
                    {
                        // Place ATK cleanly below the red circle so it never overlaps the spray icon.
                        label.rectTransform.anchorMin = new Vector2(0.5f, 0f);
                        label.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                        label.rectTransform.pivot = new Vector2(0.5f, 1f);
                        label.rectTransform.sizeDelta = new Vector2(160f, 38f);
                        label.rectTransform.anchoredPosition = new Vector2(0f, -4f);
                        label.fontSize = 28;
                        label.color = Color.white;
                    }
                    var ammo = button.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "Ammo");
                    if (ammo != null)
                    {
                        ammo.rectTransform.anchoredPosition = new Vector2(0f, 8f);
                        ammo.rectTransform.sizeDelta = new Vector2(280f, 44f);
                        ammo.fontSize = 32;
                    }
                }
                else if (button.name == "CameraModeButton")
                {
                    var camRect = (RectTransform)button.transform;
                    camRect.anchoredPosition = new Vector2(168f, 424f);
                    camRect.sizeDelta = new Vector2(128f, 128f);
                    Style(button, "FrameGreen", true, 6f);
                    StyleLabel(button, 12f, 16f, 12f, 8f);
                    var label = button.GetComponentInChildren<TMP_Text>(true);
                    if (label != null) label.fontSize = 38;
                }
                else if (button.name == "EditButton")
                {
                    var editRect = (RectTransform)button.transform;
                    editRect.anchorMin = new Vector2(1f, 1f);
                    editRect.anchorMax = new Vector2(1f, 1f);
                    editRect.pivot = new Vector2(1f, 1f);
                    editRect.anchoredPosition = new Vector2(-28f, -20f);
                    editRect.sizeDelta = new Vector2(250f, 100f);
                    Style(button, "FrameGreen", true, 6f);
                    Icon(button.transform, "IconSprout", new Vector2(52f, 52f), new Vector2(-68f, 4f));
                    var label = button.GetComponentInChildren<TMP_Text>();
                    if (label != null)
                    {
                        label.rectTransform.offsetMin = new Vector2(74f, 14f);
                        label.rectTransform.offsetMax = new Vector2(-16f, -6f);
                        label.fontSize = 36f;
                        label.color = Color.white;
                    }
                }
            }
        }
        var forestInk = new Color32(26, 56, 36, 255);
        var charcoalInk = new Color32(34, 38, 48, 255);
        var mutedInk = new Color32(74, 82, 92, 255);
        var ochreInk = new Color32(145, 86, 12, 255);
        var plumInk = new Color32(108, 46, 145, 255);
        var leafInk = new Color32(28, 112, 52, 255);

        // ---------------- ShopUI ----------------
        var shop = Object.FindFirstObjectByType<ShopPanel>(FindObjectsInactive.Include);
        StyleCardSurface(shop.root, 4.5f, new Vector2(1080f, 840f));
        if (shop.titleText != null)
        {
            shop.titleText.color = forestInk; shop.titleText.fontSize = 38f;
            shop.titleText.rectTransform.anchoredPosition = new Vector2(56f, -42f);
            shop.titleText.rectTransform.sizeDelta = new Vector2(420f, 58f);
        }
        if (shop.coinsText != null)
        {
            shop.coinsText.color = ochreInk; shop.coinsText.fontSize = 28f;
            shop.coinsText.rectTransform.anchoredPosition = new Vector2(-134f, -42f);
            shop.coinsText.rectTransform.sizeDelta = new Vector2(320f, 58f);
        }
        if (shop.closeButton != null)
        {
            var cr = (RectTransform)shop.closeButton.transform;
            cr.anchoredPosition = new Vector2(-56f, -42f); cr.sizeDelta = new Vector2(58f, 58f);
        }
        if (shop.root != null)
        {
            var tabs = shop.root.transform.Find("Tabs") as RectTransform;
            if (tabs != null) { tabs.offsetMin = new Vector2(56f, -178f); tabs.offsetMax = new Vector2(-56f, -114f); }
            var pages = shop.root.transform.Find("Pages") as RectTransform;
            if (pages != null) { pages.offsetMin = new Vector2(52f, 104f); pages.offsetMax = new Vector2(-52f, -230f); }
        }
        if (shop.hintText != null)
        {
            shop.hintText.color = mutedInk; shop.hintText.fontSize = 20f;
            shop.hintText.rectTransform.offsetMin = new Vector2(60f, -224f);
            shop.hintText.rectTransform.offsetMax = new Vector2(-60f, -188f);
        }
        if (shop.messageText != null)
        {
            shop.messageText.color = charcoalInk; shop.messageText.fontSize = 21f;
            shop.messageText.rectTransform.offsetMin = new Vector2(56f, 46f);
            shop.messageText.rectTransform.offsetMax = new Vector2(-56f, 94f);
        }
        foreach (var list in new[] { shop.buyContent, shop.sellContent })
        {
            var vlg = list != null ? list.GetComponent<VerticalLayoutGroup>() : null;
            if (vlg != null) { vlg.spacing = 12f; vlg.padding = new RectOffset(8, 8, 8, 12); }
        }
        Style(shop.closeButton, "FrameRed", true, 7.5f);
        StyleLabel(shop.closeButton, 4f, 8f, 4f, 4f);
        Style(shop.buyTabButton, "FrameGreen", true, 6.5f);
        StyleLabel(shop.buyTabButton, 12f, 12f, 12f, 4f);
        Style(shop.sellTabButton, "FrameAmber", true, 6.5f);
        StyleLabel(shop.sellTabButton, 12f, 12f, 12f, 4f);
        var data = new SerializedObject(shop);
        data.FindProperty("sellButtonSprite").objectReferenceValue = sprites["FrameAmber"];
        data.FindProperty("cardFrameSprite").objectReferenceValue = sprites["FrameCream"];
        data.ApplyModifiedPropertiesWithoutUndo();

        // ---------------- DecomposerUI ----------------
        var compost = Object.FindFirstObjectByType<DecomposerPanel>(FindObjectsInactive.Include);
        StyleCardSurface(compost.root, 4.5f, new Vector2(1160f, 820f));
        if (compost.titleText != null)
        {
            compost.titleText.color = forestInk; compost.titleText.fontSize = 38f;
            compost.titleText.rectTransform.anchoredPosition = new Vector2(64f, -44f);
            compost.titleText.rectTransform.sizeDelta = new Vector2(560f, 58f);
        }
        if (compost.closeButton != null)
        {
            var cr = (RectTransform)compost.closeButton.transform;
            cr.anchoredPosition = new Vector2(-64f, -44f); cr.sizeDelta = new Vector2(58f, 58f);
        }
        if (compost.pestCountText != null)
        {
            compost.pestCountText.color = plumInk; compost.pestCountText.fontSize = 24f;
            compost.pestCountText.rectTransform.anchoredPosition = new Vector2(64f, -108f);
        }
        if (compost.fertilizerCountText != null)
        {
            compost.fertilizerCountText.color = leafInk; compost.fertilizerCountText.fontSize = 24f;
            compost.fertilizerCountText.rectTransform.anchoredPosition = new Vector2(310f, -108f);
        }
        if (compost.hintText != null)
        {
            compost.hintText.color = mutedInk; compost.hintText.fontSize = 21f;
            compost.hintText.rectTransform.offsetMin = new Vector2(64f, -184f);
            compost.hintText.rectTransform.offsetMax = new Vector2(-64f, -148f);
        }
        if (compost.boxRow != null)
        {
            compost.boxRow.offsetMin = new Vector2(64f, 104f);
            compost.boxRow.offsetMax = new Vector2(-64f, -196f);
            var hlg = compost.boxRow.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null) hlg.spacing = 24f;
        }
        if (compost.messageText != null)
        {
            compost.messageText.color = charcoalInk; compost.messageText.fontSize = 22f;
            compost.messageText.rectTransform.offsetMin = new Vector2(64f, 46f);
            compost.messageText.rectTransform.offsetMax = new Vector2(-64f, 94f);
        }
        Style(compost.closeButton, "FrameRed", true, 7.5f);
        StyleLabel(compost.closeButton, 4f, 8f, 4f, 4f);

        // ---------------- TreeCareUI ----------------
        var care = Object.FindFirstObjectByType<TreeCarePanel>(FindObjectsInactive.Include);
        StyleCardSurface(care.root, 5f, new Vector2(880f, 500f));
        if (care.titleText != null)
        {
            care.titleText.color = forestInk; care.titleText.fontSize = 36f;
            care.titleText.rectTransform.anchoredPosition = new Vector2(52f, -38f);
            care.titleText.rectTransform.sizeDelta = new Vector2(620f, 54f);
        }
        if (care.closeButton != null)
        {
            var cr = (RectTransform)care.closeButton.transform;
            cr.anchoredPosition = new Vector2(-48f, -38f); cr.sizeDelta = new Vector2(56f, 56f);
        }
        if (care.stageText != null)
        {
            care.stageText.font = UIFonts.Bold; care.stageText.color = charcoalInk; care.stageText.fontSize = 24f;
            care.stageText.rectTransform.offsetMin = new Vector2(52f, -138f);
            care.stageText.rectTransform.offsetMax = new Vector2(-118f, -96f);
        }
        if (care.toolsText != null)
        {
            care.toolsText.color = mutedInk; care.toolsText.fontSize = 20f;
            care.toolsText.rectTransform.offsetMin = new Vector2(52f, -176f);
            care.toolsText.rectTransform.offsetMax = new Vector2(-52f, -142f);
        }
        if (care.root != null)
        {
            var buttons = care.root.transform.Find("Buttons") as RectTransform;
            if (buttons != null)
            {
                buttons.offsetMin = new Vector2(52f, 102f);
                buttons.offsetMax = new Vector2(-52f, 266f);
                var hlg = buttons.GetComponent<HorizontalLayoutGroup>();
                if (hlg != null)
                {
                    hlg.spacing = 48f;
                    hlg.childAlignment = TextAnchor.MiddleCenter;
                    hlg.childControlWidth = false; hlg.childControlHeight = false;
                    hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
                }
            }
        }
        if (care.messageText != null)
        {
            care.messageText.color = new Color32(32, 76, 118, 255); care.messageText.fontSize = 20f;
            care.messageText.enableAutoSizing = true; care.messageText.fontSizeMin = 16f; care.messageText.fontSizeMax = 20f;
            care.messageText.rectTransform.offsetMin = new Vector2(52f, 46f);
            care.messageText.rectTransform.offsetMax = new Vector2(-52f, 94f);
        }
        Style(care.closeButton, "FrameRed", true, 7.5f);
        StyleLabel(care.closeButton, 4f, 8f, 4f, 4f);
        Style(care.waterButton, "WaterButton", false);
        Style(care.fertilizerButton, "FertilizerButton", false);
        // Square badge buttons: match 1:1 sprite aspect and center label below the top-right badge.
        foreach (var button in new[] { care.waterButton, care.fertilizerButton })
        {
            if (button == null) continue;
            ((RectTransform)button.transform).sizeDelta = new Vector2(156f, 156f);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) continue;
            label.font = UIFonts.Bold; label.fontSize = 20;
            label.enableAutoSizing = true; label.fontSizeMin = 13; label.fontSizeMax = 20;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.rectTransform.offsetMin = new Vector2(16f, 22f);
            label.rectTransform.offsetMax = new Vector2(-16f, -44f);
            label.color = Color.white;
        }

        // ---------------- In-Game Top Stats HUD Pill ----------------
        var defense = Object.FindFirstObjectByType<PestDefenseGame>(FindObjectsInactive.Include);
        if (defense != null && defense.hudText != null)
        {
            var topBar = defense.hudText.transform.parent as RectTransform;
            if (topBar != null)
            {
                // Proportional horizontal stretch so TopBar never collides with Pause/Edit on 4:3 tablets or foldables.
                topBar.anchorMin = new Vector2(0.185f, 1f);
                topBar.anchorMax = new Vector2(0.815f, 1f);
                topBar.pivot = new Vector2(0.5f, 1f);
                topBar.anchoredPosition = new Vector2(0f, -20f);
                topBar.sizeDelta = new Vector2(0f, 88f);
                var topImg = topBar.GetComponent<Image>();
                if (topImg != null)
                {
                    topImg.sprite = sprites["FrameCream"];
                    topImg.type = Image.Type.Sliced;
                    topImg.pixelsPerUnitMultiplier = 6f;
                    topImg.color = Color.white;
                }
                var crosshair = topBar.parent != null ? topBar.parent.Find("Crosshair") as RectTransform : null;
                if (crosshair != null) crosshair.sizeDelta = new Vector2(36f, 36f);
            }
            var hud = defense.hudText;
            hud.font = UIFonts.Bold;
            hud.color = charcoalInk;
            hud.fontSize = 28f;
            hud.enableAutoSizing = true;
            hud.fontSizeMin = 18f;
            hud.fontSizeMax = 28f;
            hud.alignment = TextAlignmentOptions.Center;
            hud.textWrappingMode = TextWrappingModes.NoWrap;
            hud.overflowMode = TextOverflowModes.Ellipsis;
            hud.rectTransform.anchorMin = Vector2.zero;
            hud.rectTransform.anchorMax = Vector2.one;
            hud.rectTransform.offsetMin = new Vector2(40f, 18f);
            hud.rectTransform.offsetMax = new Vector2(-40f, -10f);
        }

        // Keep PestWarning banner cleanly below the taller TopBar.
        var pestWarning = Object.FindFirstObjectByType<PestWarningUI>(FindObjectsInactive.Include);
        if (pestWarning != null)
        {
            var banner = pestWarning.transform.Find("PestWarningCanvas/Banner") as RectTransform;
            if (banner != null) banner.anchoredPosition = new Vector2(0f, -118f);
        }

        // ---------------- In-Game Pause Button ----------------
        var pauseMenu = Object.FindFirstObjectByType<PauseMenuUI>(FindObjectsInactive.Include);
        if (pauseMenu != null)
        {
            var pauseCanvas = pauseMenu.transform.Find("PauseCanvas");
            if (pauseCanvas != null)
            {
                var safeArea = pauseCanvas.Find("SafeArea") as RectTransform;
                if (safeArea == null)
                {
                    var safeGo = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeAreaFitter));
                    safeGo.layer = pauseCanvas.gameObject.layer;
                    safeArea = (RectTransform)safeGo.transform;
                    safeArea.SetParent(pauseCanvas, false);
                    safeArea.anchorMin = Vector2.zero;
                    safeArea.anchorMax = Vector2.one;
                    safeArea.offsetMin = Vector2.zero;
                    safeArea.offsetMax = Vector2.zero;
                    safeArea.SetAsFirstSibling();
                }

                var pauseBtnTransform = safeArea.Find("PauseButton") ?? pauseCanvas.Find("PauseButton");
                var pauseBtn = pauseBtnTransform != null ? pauseBtnTransform.GetComponent<Button>() : null;
                if (pauseBtn != null)
                {
                    if (pauseBtn.transform.parent != safeArea)
                        pauseBtn.transform.SetParent(safeArea, false);
                    var pr = (RectTransform)pauseBtn.transform;
                    pr.anchorMin = new Vector2(0f, 1f);
                    pr.anchorMax = new Vector2(0f, 1f);
                    pr.pivot = new Vector2(0f, 1f);
                    pr.anchoredPosition = new Vector2(28f, -20f);
                    pr.sizeDelta = new Vector2(104f, 104f);
                    Style(pauseBtn, "FrameAmber", true, 6f);
                    StyleLabel(pauseBtn, 8f, 16f, 8f, 6f);
                    var pauseLbl = pauseBtn.GetComponentInChildren<TMP_Text>(true);
                    if (pauseLbl != null)
                    {
                        pauseLbl.font = UIFonts.Bold;
                        pauseLbl.fontSize = 42f;
                        pauseLbl.characterSpacing = 5f;
                        pauseLbl.color = Color.white;
                    }
                }

                // ---------------- Pause Card (matches Shop / Decomposer / TreeCare) ----------------
                var pauseOverlay = pauseCanvas.Find("PauseOverlay");
                if (pauseOverlay != null)
                {
                    var dimImg = pauseOverlay.GetComponent<Image>();
                    if (dimImg != null) dimImg.color = new Color(0f, 0f, 0f, 0.55f);

                    var card = pauseOverlay.Find("Card") as RectTransform;
                    if (card == null)
                    {
                        var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image));
                        cardGo.layer = pauseCanvas.gameObject.layer;
                        card = (RectTransform)cardGo.transform;
                        card.SetParent(pauseOverlay, false);
                        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
                        card.anchoredPosition = Vector2.zero;
                    }
                    StyleCardSurface(card.gameObject, 5f, new Vector2(720f, 512f));
                    var cardImg = card.GetComponent<Image>();
                    if (cardImg != null) cardImg.raycastTarget = true;

                    foreach (var childName in new[] { "Title", "Resume", "PauseSettings", "SaveAndMenu" })
                    {
                        var child = pauseOverlay.Find(childName);
                        if (child != null) child.SetParent(card, false);
                    }

                    var pTitle = card.Find("Title")?.GetComponent<TMP_Text>();
                    if (pTitle != null)
                    {
                        pTitle.font = UIFonts.Headline != null ? UIFonts.Headline : UIFonts.Bold;
                        pTitle.color = forestInk;
                        pTitle.fontSize = 42f;
                        pTitle.alignment = TextAlignmentOptions.Left;
                        pTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
                        pTitle.rectTransform.anchorMax = new Vector2(0f, 1f);
                        pTitle.rectTransform.pivot = new Vector2(0f, 1f);
                        pTitle.rectTransform.anchoredPosition = new Vector2(56f, -40f);
                        pTitle.rectTransform.sizeDelta = new Vector2(500f, 60f);
                    }

                    var closeTf = card.Find("CloseButton");
                    Button pClose = closeTf != null ? closeTf.GetComponent<Button>() : null;
                    if (pClose == null)
                        pClose = RuntimeUI.CreateButton(card, "CloseButton", "X", 26, Color.white, Color.white);
                    var pCloseRect = (RectTransform)pClose.transform;
                    pCloseRect.anchorMin = new Vector2(1f, 1f);
                    pCloseRect.anchorMax = new Vector2(1f, 1f);
                    pCloseRect.pivot = new Vector2(1f, 1f);
                    pCloseRect.anchoredPosition = new Vector2(-48f, -40f);
                    pCloseRect.sizeDelta = new Vector2(58f, 58f);
                    Style(pClose, "FrameRed", true, 7.5f);
                    StyleLabel(pClose, 4f, 8f, 4f, 4f);
                    var pCloseLbl = pClose.GetComponentInChildren<TMP_Text>(true);
                    if (pCloseLbl != null) pCloseLbl.fontSize = 26f;

                    var pauseButtons = new (string name, string sprite, float y)[] {
                        ("Resume", "FrameGreen", -134f),
                        ("PauseSettings", "FrameAmber", -246f),
                        ("SaveAndMenu", "FrameRed", -358f)
                    };
                    foreach (var spec in pauseButtons)
                    {
                        var btn = card.Find(spec.name)?.GetComponent<Button>();
                        if (btn == null) continue;
                        var br = (RectTransform)btn.transform;
                        br.anchorMin = new Vector2(0.5f, 1f);
                        br.anchorMax = new Vector2(0.5f, 1f);
                        br.pivot = new Vector2(0.5f, 1f);
                        br.anchoredPosition = new Vector2(0f, spec.y);
                        br.sizeDelta = new Vector2(600f, 92f);
                        Style(btn, spec.sprite, true, 6f);
                        StyleLabel(btn, 24f, 16f, 24f, 6f);
                        var lbl = btn.GetComponentInChildren<TMP_Text>(true);
                        if (lbl != null)
                        {
                            lbl.fontSize = 30f;
                            lbl.enableAutoSizing = true;
                            lbl.fontSizeMin = 22f;
                            lbl.fontSizeMax = 30f;
                            lbl.overflowMode = TextOverflowModes.Ellipsis;
                        }
                    }
                }
            }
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

    static void StyleCardSurface(GameObject panelRoot, float ppuMultiplier, Vector2 size)
    {
        if (panelRoot == null) return;
        var rt = (RectTransform)panelRoot.transform;
        rt.sizeDelta = size;
        var img = panelRoot.GetComponent<Image>();
        if (img == null) return;
        img.sprite = sprites["FrameCream"];
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = ppuMultiplier;
        img.color = Color.white;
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
