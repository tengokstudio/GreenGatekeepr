using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Non-destructive wiring/font pass. Never recreates an existing scene layout.</summary>
public static class AuthoredUISetup
{
    const string Folder = "Assets/Resources/UI/";

    [MenuItem("Tools/Gatekeeper/UI/Update fonts and references (active scene)")]
    public static void WireActiveScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            ApplyFonts(root);
            foreach (var inv in root.GetComponentsInChildren<InventoryUI>(true))
                Ref(inv, "slotPrefab", Load("InventorySlot"));
            foreach (var shop in root.GetComponentsInChildren<ShopPanel>(true))
                Ref(shop, "rowPrefab", Load("ShopRow"));
            foreach (var comp in root.GetComponentsInChildren<DecomposerPanel>(true))
                Ref(comp, "cardPrefab", Load("DecomposerCard"));
            foreach (var attack in root.GetComponentsInChildren<MobileAttackInput>(true))
            {
                if (attack.buttonRoot == null) continue;
                var ammo = attack.buttonRoot.transform.Find("Ammo");
                if (ammo != null) Ref(attack, "ammoText", ammo.GetComponent<TextMeshProUGUI>());
            }
        }
        // Keep Settings in the scene (inactive) so it can be selected and edited directly.
        var settings = Object.FindFirstObjectByType<SettingsPanelUI>(FindObjectsInactive.Include);
        if (settings == null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Load("SettingsPanel"));
            go.name = "SettingsPanel";
            go.SetActive(false);
        }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
    }

    public static void PreparePrefabs()
    {
        foreach (string name in new[] { "InventorySlot", "ShopRow", "DecomposerCard", "SettingsPanel" })
        {
            var root = PrefabUtility.LoadPrefabContents(Folder + name + ".prefab");
            try
            {
                ApplyFonts(root);
                if (name == "SettingsPanel")
                {
                    var settings = root.GetComponent<SettingsPanelUI>();
                    var container = root.transform.Find("SettingsCanvas/Dim/Card") ?? root.transform.Find("SettingsCanvas/Dim");
                    var sensitivity = container.Find("Sensitivity").GetComponent<Button>();
                    Ref(settings, "sensitivityButton", sensitivity);
                    Ref(settings, "sensitivityLabel", sensitivity.GetComponentInChildren<TMP_Text>(true));
                    foreach (var pair in new[] { new[] {"SFX Volume", "sfx"}, new[] {"BGM Volume", "bgm"} })
                    {
                        var row = container.Find(pair[0]);
                        Ref(settings, pair[1] + "Slider", row.GetComponentInChildren<Slider>(true));
                        Ref(settings, pair[1] + "Label", row.GetComponentInChildren<TMP_Text>(true));
                    }
                    Ref(settings, "closeButton", container.Find("CloseSettings").GetComponent<Button>());
                }
                PrefabUtility.SaveAsPrefabAsset(root, Folder + name + ".prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        CreateWorldPrefab("GrowthLabel", 2.432f, "Seedling - water", new Color(.78f, 1f, .82f), 6);
        CreateWorldPrefab("GainPopup", 3.2f, "+1 commodity", new Color(1f, .9f, .45f), 7);
        CreateWorldPrefab("DecomposerLabel", 3.2f, "Empty", new Color(.92f, .86f, .74f), 6);
        CreateWorldPrefab("PickupMarker", 3.6f, "PICK UP", new Color(1f, .92f, .35f), 7);
        CreateFogPrefab();
        CreateHealthBarPrefab();
        AssetDatabase.SaveAssets();
    }

    static void CreateWorldPrefab(string name, float size, string sample, Color color, int order)
    {
        if (Load(name) != null) return;
        var go = new GameObject(name, typeof(TextMeshPro), typeof(HealthBarBillboard));
        try
        {
            var text = go.GetComponent<TextMeshPro>();
            text.font = UIFonts.Bold;
            // Legacy TextMesh fontSize * characterSize maps directly to TMP points.
            const float fontSize = 20f;
            float worldScale = size / fontSize;
            text.fontSize = fontSize;
            go.transform.localScale = Vector3.one * worldScale;
            text.alignment = TextAlignmentOptions.Center;
            text.text = sample;
            text.color = color;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(24f, 4f) / worldScale;
            var renderer = text.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = order;
            if (name == "PickupMarker")
            {
                var diamond = GameObject.CreatePrimitive(PrimitiveType.Cube);
                diamond.name = "Diamond";
                Object.DestroyImmediate(diamond.GetComponent<Collider>());
                diamond.transform.SetParent(go.transform, false);
                diamond.transform.localPosition = new Vector3(0f, .55f, 0f) / worldScale;
                diamond.transform.localScale = Vector3.one * (.16f / worldScale);
                diamond.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            }
            PrefabUtility.SaveAsPrefabAsset(go, Folder + name + ".prefab");
        }
        finally { Object.DestroyImmediate(go); }
    }

    static void CreateFogPrefab()
    {
        if (Load("MenuFogTransition") != null) return;
        var canvas = RuntimeUI.CreateCanvas(null, "MenuFogTransition", 32767);
        try
        {
            var transition = canvas.gameObject.AddComponent<MenuFogTransition>();
            var audio = canvas.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            var cover = RuntimeUI.CreateImage(canvas.transform, "Fog Cover", Color.clear);
            RuntimeUI.Stretch(cover.rectTransform);
            cover.raycastTarget = true;
            Ref(transition, "cover", cover);
            var texture = Resources.Load<Texture2D>("MenuForestFog");
            Ref(transition, "fogTexture", texture);
            foreach (var pair in new[] { new[] { "Far Mist", "farMist" }, new[] { "Near Mist", "nearMist" } })
            {
                var rect = RuntimeUI.CreateRect(pair[0], canvas.transform);
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
                var mist = rect.gameObject.AddComponent<RawImage>();
                mist.texture = texture;
                mist.color = Color.clear;
                mist.enabled = texture != null;
                mist.raycastTarget = false;
                Ref(transition, pair[1], mist);
            }
            PrefabUtility.SaveAsPrefabAsset(canvas.gameObject, Folder + "MenuFogTransition.prefab");
        }
        finally { Object.DestroyImmediate(canvas.gameObject); }
    }

    static void CreateHealthBarPrefab()
    {
        if (Load("HealthBar") != null) return;
        var method = typeof(TreeFactory).GetMethod("BuildHealthBarForEditor",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        var args = new object[] { null, 0f, null };
        var root = (GameObject)method.Invoke(null, args);
        try
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var path = Folder + "HealthBar_" + renderer.name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(renderer.sharedMaterial);
                    AssetDatabase.CreateAsset(material, path);
                }
                renderer.sharedMaterial = material;
            }
            PrefabUtility.SaveAsPrefabAsset(root, Folder + "HealthBar.prefab");
        }
        finally { Object.DestroyImmediate(root); }
    }

    public static void ApplyFonts(GameObject root)
    {
        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            bool headline = text.name.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0 &&
                text.name.IndexOf("Subtitle", StringComparison.OrdinalIgnoreCase) < 0;
            bool bold = (text.fontStyle & FontStyles.Bold) != 0 ||
                (text.font != null && text.font.name.IndexOf("Bold", StringComparison.OrdinalIgnoreCase) >= 0);
            text.font = headline ? UIFonts.Headline : bold ? UIFonts.Bold : UIFonts.Body;
            text.fontStyle &= ~FontStyles.Bold;
            EditorUtility.SetDirty(text);
        }
    }

    static GameObject Load(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");

    static void Ref(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        var property = so.FindProperty(field);
        if (property == null) throw new InvalidOperationException(target.name + ": missing field " + field);
        property.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
