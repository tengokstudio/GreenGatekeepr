using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [General] Menyusun Main Menu langsung di scene: Canvas, teks TMP, logo,
/// tombol, dan EventSystem. UI tidak dibangun saat runtime.
///
/// Jalankan: Tools &gt; Gameplay &gt; Create Main Menu Scene
/// </summary>
public static class MainMenuSetup
{
    const string ScenePath = "Assets/Scenes/MAIN MENU.unity";
    const string GameScenePath = "Assets/Scenes/BaseMechanic.unity";
    const string ArtFolder = "Assets/2dAssets/MenuUI/";

    static readonly Color Cream = new Color32(255, 242, 211, 255);
    static readonly Color Ink = new Color32(24, 49, 31, 255);
    static readonly Color MutedCream = new Color32(225, 210, 169, 255);
    static readonly Color FadedCream = new Color32(155, 166, 151, 255);
    static readonly Color FooterColor = new Color32(115, 135, 118, 255);

    [MenuItem("Tools/Gameplay/Create Main Menu Scene", priority = 71)]
    public static void CreateFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene scene;

        if (File.Exists(ScenePath))
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        else
        {
            EnsureFolder("Assets/Scenes");
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        GameObject root = GameObject.Find("MainMenu");
        if (root == null) root = new GameObject("MainMenu");

        EnsureCamera();
        EnsureEventSystem();

        MainMenuController controller = root.GetComponent<MainMenuController>();
        if (controller == null) controller = root.AddComponent<MainMenuController>();

        BuildSceneUI(root, controller);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        SetupBuildScenes();

        Debug.Log("[MainMenuSetup] Main Menu TMP siap di " + ScenePath + ".");
    }

    static void BuildSceneUI(GameObject root, MainMenuController controller)
    {
        Transform old = root.transform.Find("MainMenuCanvas");
        if (old != null)
        {
            // Re-running setup must not erase the artist's authored RectTransforms.
            AuthoredUISetup.ApplyFonts(old.gameObject);
            Debug.Log("[MainMenuSetup] Canvas yang sudah ada dipertahankan; edit layout langsung di scene.");
            return;
        }

        GameObject canvasObject = new GameObject("MainMenuCanvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(root.transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 0;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(480f, 600f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        RectTransform safe = CreateRect("Safe Area", canvasObject.transform);
        safe.anchorMin = Vector2.zero;
        safe.anchorMax = Vector2.one;
        safe.offsetMin = Vector2.zero;
        safe.offsetMax = Vector2.zero;
        safe.gameObject.AddComponent<SafeAreaFitter>();

        Sprite shadeSprite = LoadSprite("ForestShade");
        Image shade = CreateImage(safe, "Forest Shade",
            shadeSprite != null ? Color.white : new Color(0.04f, 0.12f, 0.09f, 0.9f));
        shade.sprite = shadeSprite;
        shade.raycastTarget = false;
        RectTransform shadeRect = shade.rectTransform;
        shadeRect.anchorMin = new Vector2(0f, 0f);
        shadeRect.anchorMax = new Vector2(0f, 1f);
        shadeRect.pivot = new Vector2(0f, 0.5f);
        shadeRect.sizeDelta = new Vector2(535f, 0f);
        shadeRect.anchoredPosition = Vector2.zero;

        RectTransform panel = CreateRect("Menu", safe);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 0.5f);
        panel.sizeDelta = new Vector2(405f, 560f);
        panel.anchoredPosition = new Vector2(34f, 0f);

        Sprite logo = LoadSprite("Green_Gatekeeper_Logo");
        if (logo != null)
        {
            Image title = CreateImage(panel, "Title Logo", Color.white);
            title.sprite = logo;
            title.preserveAspect = true;
            title.raycastTarget = false;
            Place(title.rectTransform, 0f, 405f, 137f);
        }
        else
        {
            TextMeshProUGUI title = CreateText(panel, "Title", "GREEN\nGATEKEEPER",
                56f, Cream, TextAlignmentOptions.TopLeft, 0f, 405f, 137f);
            title.font = UIFonts.Headline;
            title.fontStyle = FontStyles.Normal;
        }

        TextMeshProUGUI description = CreateText(panel, "Description",
            "Tanam 100 pohon dalam 5 hari.\nBersihkan polusi, lawan hama.",
            21f, Cream, TextAlignmentOptions.TopLeft, 147f, 405f, 63f);

        Sprite leaf = LoadSprite("ButtonLeaf");
        Sprite outline = LoadSprite("ButtonOutline");

        Button newGame = CreateButton(panel, "NewGame", "MULAI BARU", 220f, leaf, true);
        Button continueButton = CreateButton(panel, "Continue", "LANJUTKAN", 286f, outline, false);
        Button settings = CreateButton(panel, "Settings", "PENGATURAN", 352f, outline, false);
        Button quit = CreateButton(panel, "Quit", "KELUAR", 418f, outline, false);

        TextMeshProUGUI saveInfo = CreateText(panel, "Save Info",
            "Belum ada progress tersimpan.", 16f, MutedCream,
            TextAlignmentOptions.TopLeft, 490f, 405f, 40f);
        saveInfo.enableAutoSizing = true;
        saveInfo.fontSizeMin = 11f;
        saveInfo.fontSizeMax = 16f;

        CreateText(panel, "Footer", "Green Gatekeeper - Prototype",
            13f, FooterColor, TextAlignmentOptions.TopLeft, 534f, 405f, 20f);

        SerializedObject serialized = new SerializedObject(controller);
        serialized.FindProperty("descriptionText").objectReferenceValue = description;
        serialized.FindProperty("saveInfoText").objectReferenceValue = saveInfo;
        serialized.FindProperty("continueLabel").objectReferenceValue =
            continueButton.GetComponentInChildren<TextMeshProUGUI>();
        serialized.FindProperty("newGameButton").objectReferenceValue = newGame;
        serialized.FindProperty("continueButton").objectReferenceValue = continueButton;
        serialized.FindProperty("settingsButton").objectReferenceValue = settings;
        serialized.FindProperty("quitButton").objectReferenceValue = quit;
        serialized.FindProperty("tapSound").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/MenuWoodTap.wav");
        serialized.FindProperty("forestMusic").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Forest_Menu_BGM_Loop.wav");
        serialized.FindProperty("forestAmbience").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Forest_Breeze_Ambience_Loop.wav");
        serialized.FindProperty("fogSound").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Forest_Fog_Sweep.wav");
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static Button CreateButton(Transform parent, string name, string label,
        float down, Sprite artwork, bool primary)
    {
        GameObject go = new GameObject(name,
            typeof(RectTransform), typeof(Image), typeof(Button), typeof(MenuButtonPress));
        go.transform.SetParent(parent, false);

        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(350f, 56f);
        rect.anchoredPosition = new Vector2(0f, -down);

        Image face = go.GetComponent<Image>();
        face.sprite = artwork;
        face.color = artwork != null ? Color.white
            : (primary ? new Color32(200, 225, 125, 255) : new Color32(43, 70, 49, 255));
        face.raycastTarget = true;

        Button button = go.GetComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.ColorTint;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        colors.pressedColor = new Color32(174, 188, 151, 255);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.65f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        MenuButtonPress press = go.GetComponent<MenuButtonPress>();
        press.artwork = rect;

        TextMeshProUGUI text = CreateStretchedText(go.transform, "Label", label,
            24f, primary ? Ink : Cream);
        text.enableAutoSizing = true;
        text.fontSizeMin = 12f;
        text.fontSizeMax = 24f;

        return button;
    }

    static TextMeshProUGUI CreateText(Transform parent, string name, string content,
        float size, Color color, TextAlignmentOptions alignment, float down, float width, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(0f, -down);

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.font = UIFonts.Body;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    static TextMeshProUGUI CreateStretchedText(Transform parent, string name,
        string content, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(10f, 4f);
        rect.offsetMax = new Vector2(-10f, -4f);

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.font = UIFonts.Headline;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Image CreateImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    static void Place(RectTransform rect, float down, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(0f, -down);
    }

    static Sprite LoadSprite(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(ArtFolder + name + ".png");
    }

    static void EnsureCamera()
    {
        Camera camera = Camera.main;
        if (camera == null) camera = Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include);
        if (camera != null) return;

        GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);

        Camera created = cameraObject.GetComponent<Camera>();
        created.clearFlags = CameraClearFlags.SolidColor;
        created.backgroundColor = new Color(0.025f, 0.055f, 0.048f, 1f);
        created.orthographic = true;
        created.orthographicSize = 5f;
    }

    static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;

        GameObject eventSystem = new GameObject("EventSystem",
            typeof(EventSystem), typeof(InputSystemUIInputModule));
        InputSystemUIInputModule module = eventSystem.GetComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    static void SetupBuildScenes()
    {
        List<EditorBuildSettingsScene> result = new List<EditorBuildSettingsScene>();

        if (File.Exists(ScenePath)) result.Add(new EditorBuildSettingsScene(ScenePath, true));
        if (File.Exists(GameScenePath)) result.Add(new EditorBuildSettingsScene(GameScenePath, true));

        EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
        for (int i = 0; i < existing.Length; i++)
        {
            EditorBuildSettingsScene scene = existing[i];
            if (scene == null) continue;
            if (scene.path == ScenePath || scene.path == GameScenePath) continue;
            result.Add(scene);
        }

        EditorBuildSettings.scenes = result.ToArray();
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        int lastSlash = path.LastIndexOf('/');
        if (lastSlash < 0) return;

        string parent = path.Substring(0, lastSlash);
        string leaf = path.Substring(lastSlash + 1);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
