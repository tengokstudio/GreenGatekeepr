using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

using UnityEngine.UI;

/// <summary>
/// [UI] Main menu: Mulai Baru, Lanjutkan (jika ada save), Level, Pengaturan, Keluar.
/// Scene ini dibuat oleh Tools > Gameplay > Create Main Menu Scene.
/// </summary>
[DisallowMultipleComponent]
public class MainMenuUI : MonoBehaviour
{
    [Header("Judul dan keterangan")]
    [SerializeField] Sprite titleLogo;
    [Tooltip("Isi untuk memakai judul tulisan sebagai pengganti logo.")]
    [SerializeField, TextArea(1, 2)] string titleOverride;
    [Tooltip("Angka 100 diganti target pohon level terpilih.")]
    [SerializeField, TextArea(2, 4)] string description = "Tanam 100 pohon dalam 5 hari.\nBersihkan polusi, lawan hama.";
    [SerializeField] string emptySaveText = "Belum ada progres tersimpan.";

    [System.Serializable]
    class ButtonStyle
    {
        public string label;
        public Sprite artwork;
        public ButtonStyle(string text) { label = text; }
    }

    [Header("Tombol")]
    [SerializeField] ButtonStyle mulaiBaru = new ButtonStyle("MULAI BARU");
    [SerializeField] ButtonStyle lanjutkan = new ButtonStyle("LANJUTKAN");
    [Tooltip("Label diisi otomatis. Artwork kosong = ikut tombol Lanjutkan.")]
    [SerializeField] ButtonStyle pilihLevel = new ButtonStyle("LEVEL");
    [Tooltip("Artwork kosong = ikut tombol Lanjutkan.")]
    [SerializeField] ButtonStyle pengaturan = new ButtonStyle("PENGATURAN");
    [SerializeField] ButtonStyle keluar = new ButtonStyle("KELUAR");
    [SerializeField] Sprite panelShade;

    [Header("Suara tombol")]
    [SerializeField] AudioClip tapSound;
    [SerializeField, Range(0f, 1f)] float tapVolume = 0.5f;

    [Header("Suasana hutan")]
    [SerializeField] AudioClip forestMusic;
    [SerializeField, Range(0f, 1f)] float musicVolume = 0.6f;
    [SerializeField] AudioClip forestAmbience;
    [SerializeField, Range(0f, 1f)] float ambienceVolume = 0.46f;
    [SerializeField] AudioClip fogSound;
    [SerializeField, Range(0f, 1f)] float fogVolume = 0.58f;

    AudioSource buttonAudio, musicAudio, ambienceAudio;
    float backgroundGain;
    float uncoveredGain = 1f;
    bool actionPending;
    bool quitting;

    static readonly Color Cream = new Color32(255, 242, 211, 255);
    static readonly Color Ink = new Color32(24, 49, 31, 255);
    const float ButtonHeight = 52f;

    Text descriptionText;
    Text levelText;

    void Awake()
    {
        Time.timeScale = 1f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        buttonAudio = gameObject.AddComponent<AudioSource>();
        buttonAudio.playOnAwake = false;
        buttonAudio.spatialBlend = 0f;
        if (tapSound == null) tapSound = Resources.Load<AudioClip>("MenuWoodTap");

        EnsureEventSystem();
        EnsureCamera();
        Build();
    }

    void Start()
    {
        musicAudio = PlayLoop(forestMusic);
        ambienceAudio = PlayLoop(forestAmbience);
    }

    AudioSource PlayLoop(AudioClip clip)
    {
        if (clip == null) return null;

        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = true;
        source.clip = clip;
        source.volume = 0f;
        source.Play();
        return source;
    }

    void Update()
    {
        float target = quitting ? 0f : 1f;
        if (backgroundGain == target) return;

        backgroundGain = Mathf.MoveTowards(backgroundGain, target,
            Time.unscaledDeltaTime * (quitting ? 4f : 1.6f));
        ApplyBackgroundGain();
    }

    void ApplyBackgroundGain()
    {
        float gain = backgroundGain * uncoveredGain;
        if (musicAudio != null) musicAudio.volume = musicVolume * gain;
        if (ambienceAudio != null) ambienceAudio.volume = ambienceVolume * gain;
    }

    void SetFogAmount(float amount)
    {
        uncoveredGain = 1f - amount;
        ApplyBackgroundGain();
    }

    void Build()
    {
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "MainMenuCanvas", 0);

        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        scaler.referenceResolution = new Vector2(480f, 600f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        RectTransform safe = RuntimeUI.CreateRect("Safe Area", canvas.transform);
        safe.gameObject.AddComponent<SafeAreaFitter>();
        Image shade = RuntimeUI.CreateImage(canvas.transform, "Forest Shade",
            panelShade != null ? Color.white : new Color(0.04f, 0.12f, 0.09f, 0.9f));
        shade.sprite = panelShade;
        shade.transform.SetAsFirstSibling();
        RuntimeUI.SetRect(shade.rectTransform, Vector2.zero, Vector2.up,
            new Vector2(0, 0.5f), new Vector2(535f, 0), Vector2.zero);

        RectTransform panel = RuntimeUI.CreateRect("Menu", safe);
        Vector2 leftCenter = new Vector2(0f, 0.5f);
        RuntimeUI.SetRect(panel, leftCenter, leftCenter, leftCenter,
            new Vector2(405f, 560f), new Vector2(34f, 0f));

        if (titleLogo != null && string.IsNullOrWhiteSpace(titleOverride))
        {
            Image logo = RuntimeUI.CreateImage(panel, "Title Logo", Color.white);
            logo.sprite = titleLogo;
            logo.preserveAspect = true;
            Place(logo.rectTransform, 0, 405, 137);
        }
        else
        {
            var title = Label(panel, "Title", string.IsNullOrWhiteSpace(titleOverride)
                ? "GREEN\nGATEKEEPER" : titleOverride, 56, Cream, 0, 137);
            title.fontStyle = FontStyle.Bold;
        }

        descriptionText = Label(panel, "Description", Goal(), 21, Cream, 147, 63);

        bool hasSave = SaveSystem.HasSave;
        AddButton(panel, mulaiBaru, 220, true, true, StartNewGame);
        AddButton(panel, lanjutkan, 278, false, hasSave, ContinueGame);

        Button level = AddButton(panel, pilihLevel, 336, false, true, CycleLevel);
        levelText = level.GetComponentInChildren<Text>();
        levelText.text = LevelLabel();

        AddButton(panel, pengaturan, 394, false, true, OpenSettings);
        AddButton(panel, keluar, 452, false, true, QuitGame);
        Label(panel, "Save Info", hasSave ? SaveSystem.DescribeSave() : emptySaveText,
            16, new Color32(225, 210, 169, 255), 515, 40);
    }

    string Goal() => description.Replace("100", GameLevel.Active.targetTrees.ToString());

    static string LevelLabel() => "LEVEL " + (GameLevel.Current + 1) + ": " +
        GameLevel.Active.name.ToUpperInvariant();

    void CycleLevel()
    {
        GameLevel.Current = (GameLevel.Current + 1) % GameLevel.All.Length;
        levelText.text = LevelLabel();
        descriptionText.text = Goal();
    }

    void OpenSettings()
    {
        SettingsPanelUI.Open(transform);
    }

    static void Place(RectTransform rect, float down, float width, float height)
    {
        RuntimeUI.SetRect(rect, Vector2.up, Vector2.up, Vector2.up,
            new Vector2(width, height), new Vector2(0, -down));
    }

    static Text Label(Transform parent, string name, string content, int size,
        Color color, float down, float height)
    {
        Text text = RuntimeUI.CreateText(parent, name, content, size, color, TextAnchor.MiddleLeft);
        Place(text.rectTransform, down, 405, height);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 12;
        text.resizeTextMaxSize = size;
        return text;
    }

    Button AddButton(Transform parent, ButtonStyle style, float down, bool primary,
        bool enabled, UnityEngine.Events.UnityAction action)
    {
        Sprite artwork = style.artwork != null || primary ? style.artwork : lanjutkan.artwork;
        Color fill = artwork != null ? Color.white :
            (primary ? new Color32(200, 225, 125, 255) : new Color32(43, 70, 49, 255));
        Button button = RuntimeUI.CreateButton(parent, action.Method.Name, style.label, 24,
            fill, enabled ? (primary ? Ink : Cream) : new Color32(155, 166, 151, 255));
        Place((RectTransform)button.transform, down, 350, ButtonHeight);
        Image hitTarget = button.image;
        hitTarget.color = Color.clear;
        Image face = RuntimeUI.CreateImage(button.transform, "Artwork", fill);
        RuntimeUI.Stretch(face.rectTransform);
        face.transform.SetAsFirstSibling();
        face.sprite = artwork;
        button.targetGraphic = face;
        var press = button.gameObject.AddComponent<MenuButtonPress>();
        press.artwork = face.rectTransform;
        ColorBlock colors = button.colors;
        colors.pressedColor = new Color32(174, 188, 151, 255);
        button.colors = colors;
        Text label = button.GetComponentInChildren<Text>();
        label.transform.SetParent(face.transform, false);
        RuntimeUI.Stretch(label.rectTransform, 6f);
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 12;
        label.resizeTextMaxSize = 24;
        button.interactable = enabled;
        button.onClick.AddListener(() =>
        {
            if (actionPending || quitting || MenuFogTransition.IsRunning || !button.IsInteractable()) return;
            actionPending = true;
            press.Confirm();
            if (tapSound != null) buttonAudio.PlayOneShot(tapSound, tapVolume);
            StartCoroutine(CompletePress(action));
        });
        return button;
    }

    IEnumerator CompletePress(UnityEngine.Events.UnityAction action)
    {
        yield return new WaitForSecondsRealtime(0.12f);
        action.Invoke();
        actionPending = false;
    }

    void StartNewGame()
    {
        Time.timeScale = 1f;
        MenuFogTransition.EnterGame(false, fogSound, fogVolume, SetFogAmount);
    }

    void ContinueGame()
    {
        if (!SaveSystem.HasSave) return;

        Time.timeScale = 1f;
        MenuFogTransition.EnterGame(true, fogSound, fogVolume, SetFogAmount);
    }

    void QuitGame()
    {
        quitting = true;
        StartCoroutine(QuitAfterFade());
    }

    IEnumerator QuitAfterFade()
    {
        yield return new WaitUntil(() => backgroundGain == 0f);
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
