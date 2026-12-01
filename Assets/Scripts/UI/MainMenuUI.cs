using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [UI] Main menu sederhana: Mulai Baru, Lanjutkan (jika ada save), Keluar.
/// Scene ini dibuat oleh Tools > Gameplay > Create Main Menu Scene.
/// </summary>
[DisallowMultipleComponent]
public class MainMenuUI : MonoBehaviour
{
    Text saveInfo;
    Button continueButton;

    void Awake()
    {
        Time.timeScale = 1f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        EnsureEventSystem();
        EnsureCamera();
        Build();
    }

    void Build()
    {
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "MainMenuCanvas", 0);

        Image background = RuntimeUI.CreateImage(canvas.transform, "Background",
            new Color(0.025f, 0.055f, 0.048f, 1f));
        RuntimeUI.Stretch(background.rectTransform);
        background.raycastTarget = false;

        Image glow = RuntimeUI.CreateImage(canvas.transform, "Glow",
            new Color(0.16f, 0.42f, 0.26f, 0.28f));
        RuntimeUI.SetRect(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(1000f, 1000f), new Vector2(0f, 40f));
        glow.raycastTarget = false;

        Image topStripe = RuntimeUI.CreateImage(canvas.transform, "TopStripe",
            new Color(0.30f, 0.82f, 0.42f, 0.9f));
        RuntimeUI.SetRect(topStripe.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, 6f), Vector2.zero);

        Text title = RuntimeUI.CreateText(canvas.transform, "Title", "GREEN GATEKEEPER", 78,
            new Color(0.78f, 1f, 0.82f), TextAnchor.MiddleCenter);
        RuntimeUI.SetRect(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(1400f, 100f), new Vector2(0f, 270f));
        title.fontStyle = FontStyle.Bold;

        Text subtitle = RuntimeUI.CreateText(canvas.transform, "Subtitle", Goal(), 28,
            new Color(0.72f, 0.84f, 0.77f), TextAnchor.MiddleCenter);
        RuntimeUI.SetRect(subtitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(1300f, 50f), new Vector2(0f, 200f));

        Button newGame = RuntimeUI.CreateButton(canvas.transform, "NewGame", "MULAI BARU", 30,
            new Color(0.18f, 0.56f, 0.32f, 1f), Color.white);
        RuntimeUI.SetRect(newGame.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(460f, 78f),
            new Vector2(0f, 105f));
        newGame.onClick.AddListener(StartNewGame);

        Button level = MenuButton(canvas.transform, "Level", LevelLabel(), -75f);
        Text levelText = level.GetComponentInChildren<Text>();
        level.onClick.AddListener(() =>
        {
            GameLevel.Current = (GameLevel.Current + 1) % GameLevel.All.Length;
            levelText.text = LevelLabel();
            subtitle.text = Goal();
        });

        Button settings = MenuButton(canvas.transform, "Settings", "PENGATURAN", -160f);
        settings.onClick.AddListener(() => SettingsPanelUI.Open(transform));

        continueButton = RuntimeUI.CreateButton(canvas.transform, "Continue", "LANJUTKAN", 28,
            new Color(0.19f, 0.32f, 0.25f, 1f), Color.white);
        RuntimeUI.SetRect(continueButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(460f, 78f),
            new Vector2(0f, 15f));
        continueButton.onClick.AddListener(ContinueGame);

        Button quit = RuntimeUI.CreateButton(canvas.transform, "Quit", "KELUAR", 26,
            new Color(0.20f, 0.22f, 0.21f, 1f), new Color(0.9f, 0.92f, 0.9f));
        RuntimeUI.SetRect(quit.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(460f, 66f),
            new Vector2(0f, -248f));
        quit.onClick.AddListener(QuitGame);

        saveInfo = RuntimeUI.CreateText(canvas.transform, "SaveInfo",
            SaveSystem.DescribeSave(), 21,
            SaveSystem.HasSave ? new Color(0.78f, 0.95f, 0.80f) : new Color(0.58f, 0.64f, 0.60f),
            TextAnchor.MiddleCenter);
        RuntimeUI.SetRect(saveInfo.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(900f, 40f), new Vector2(0f, -310f));

        continueButton.interactable = SaveSystem.HasSave;

        Text footer = RuntimeUI.CreateText(canvas.transform, "Footer",
            "Green Gatekeeper - Prototype", 18, new Color(0.45f, 0.53f, 0.49f),
            TextAnchor.MiddleCenter);
        RuntimeUI.SetRect(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(600f, 30f), new Vector2(0f, 28f));
    }

    static string Goal() => "Tanam " + GameLevel.Active.targetTrees +
        " pohon dalam 5 hari. Bersihkan polusi, lawan hama.";

    static string LevelLabel() => "LEVEL " + (GameLevel.Current + 1) + ": " +
        GameLevel.Active.name.ToUpperInvariant();

    static Button MenuButton(Transform parent, string name, string label, float y)
    {
        Button button = RuntimeUI.CreateButton(parent, name, label, 26,
            new Color(0.19f, 0.32f, 0.25f, 1f), Color.white);
        Vector2 middle = new Vector2(0.5f, 0.5f);
        RuntimeUI.SetRect(button.GetComponent<RectTransform>(), middle, middle, middle,
            new Vector2(460f, 70f), new Vector2(0f, y));
        return button;
    }

    void StartNewGame()
    {
        Time.timeScale = 1f;
        SaveSystem.RequestNewGame();
        SceneManager.LoadScene(SaveSystem.SceneName);
    }

    void ContinueGame()
    {
        if (!SaveSystem.HasSave) return;

        Time.timeScale = 1f;
        SaveSystem.RequestContinue();
        SceneManager.LoadScene(SaveSystem.SceneName);
    }

    void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;

        GameObject eventSystem = new GameObject("EventSystem",
            typeof(EventSystem), typeof(InputSystemUIInputModule));
        InputSystemUIInputModule module = eventSystem.GetComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    static void EnsureCamera()
    {
        if (Camera.main != null) return;

        GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";

        Camera camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.025f, 0.055f, 0.048f, 1f);
        camera.orthographic = true;
        camera.orthographicSize = 5f;
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);
    }
}
