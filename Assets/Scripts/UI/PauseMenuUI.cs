using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [UI] Tombol jeda + menu jeda: Lanjutkan, atau Simpan &amp; Menu Utama.
/// Dipasang otomatis oleh <see cref="GameFlowManager"/>.
/// </summary>
[DisallowMultipleComponent]
public class PauseMenuUI : MonoBehaviour
{
    [SerializeField] GameObject overlay;
    bool settingsOpen;

    public bool IsOpen => (overlay != null && overlay.activeSelf) || settingsOpen;

    void Awake()
    {
        // Other canvases may share this host. Bind only the authored PauseCanvas.
        var pauseCanvas = transform.Find("PauseCanvas");
        if (pauseCanvas == null) { Debug.LogError("PauseCanvas belum dihubungkan.", this); return; }
        var pauseButton = pauseCanvas.Find("SafeArea/PauseButton") ?? pauseCanvas.Find("PauseButton");
        if (pauseButton != null) pauseButton.GetComponent<Button>().onClick.AddListener(Open);
        var card = overlay.transform.Find("Card") ?? overlay.transform;
        card.Find("Resume").GetComponent<Button>().onClick.AddListener(Close);
        card.Find("SaveAndMenu").GetComponent<Button>().onClick.AddListener(SaveAndMenu);
        card.Find("PauseSettings").GetComponent<Button>().onClick.AddListener(OpenSettings);
        var closeButton = card.Find("CloseButton");
        if (closeButton != null) closeButton.GetComponent<Button>().onClick.AddListener(Close);
        overlay.SetActive(false);
    }

#if UNITY_EDITOR
    void BuildForEditor()
    {
        // Harus di atas semua canvas HUD scene (sampai 128), di bawah panel akhir (210).
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "PauseCanvas", 200);

        RectTransform safeArea = RuntimeUI.CreateRect("SafeArea", canvas.transform);
        RuntimeUI.Stretch(safeArea);
        safeArea.gameObject.AddComponent<SafeAreaFitter>();

        Button pause = RuntimeUI.CreateButton(safeArea, "PauseButton", "II", 42,
            new Color(0.08f, 0.10f, 0.10f, 0.75f), Color.white);
        RuntimeUI.SetRect(pause.GetComponent<RectTransform>(), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(104f, 104f),
            new Vector2(28f, -20f));
        pause.onClick.AddListener(Open);

        Image dim = RuntimeUI.CreateImage(canvas.transform, "PauseOverlay",
            new Color(0f, 0f, 0f, 0.55f));
        RuntimeUI.Stretch(dim.rectTransform, -200f);
        dim.raycastTarget = true;
        overlay = dim.gameObject;

        Image card = RuntimeUI.CreateImage(dim.transform, "Card", new Color(0.95f, 0.91f, 0.80f, 1f));
        Center(card.rectTransform, new Vector2(720f, 512f), 0f);
        card.raycastTarget = true;

        TextMeshProUGUI title = RuntimeUI.CreateText(card.transform, "Title", "JEDA", 42,
            new Color32(26, 56, 36, 255), TextAnchor.MiddleLeft);
        title.font = UIFonts.Headline;
        title.fontStyle = FontStyles.Normal;
        RuntimeUI.SetRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(500f, 60f), new Vector2(56f, -40f));

        Button close = RuntimeUI.CreateButton(card.transform, "CloseButton", "X", 26,
            new Color(0.72f, 0.22f, 0.22f, 1f), Color.white);
        RuntimeUI.SetRect(close.GetComponent<RectTransform>(), new Vector2(1f, 1f),
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(58f, 58f),
            new Vector2(-48f, -40f));
        close.onClick.AddListener(Close);

        Button resume = RuntimeUI.CreateButton(card.transform, "Resume", "LANJUTKAN", 30,
            new Color(0.18f, 0.56f, 0.32f, 1f), Color.white);
        RuntimeUI.SetRect(resume.GetComponent<RectTransform>(), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(600f, 92f),
            new Vector2(0f, -134f));
        resume.onClick.AddListener(Close);

        Button settings = RuntimeUI.CreateButton(card.transform, "PauseSettings", "PENGATURAN", 30,
            new Color(0.76f, 0.52f, 0.14f, 1f), Color.white);
        RuntimeUI.SetRect(settings.GetComponent<RectTransform>(), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(600f, 92f),
            new Vector2(0f, -246f));
        settings.onClick.AddListener(OpenSettings);

        Button menu = RuntimeUI.CreateButton(card.transform, "SaveAndMenu", "SIMPAN & MENU UTAMA", 30,
            new Color(0.72f, 0.22f, 0.22f, 1f), Color.white);
        RuntimeUI.SetRect(menu.GetComponent<RectTransform>(), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(600f, 92f),
            new Vector2(0f, -358f));
        menu.onClick.AddListener(SaveAndMenu);

        overlay.SetActive(false);
    }

#endif

    public void Open()
    {
        // timeScale 0 tanpa menu ini berarti panel akhir sedang tampil.
        if (IsOpen || Time.timeScale <= 0f) return;

        overlay.SetActive(true);
        Time.timeScale = 0f;
        AudioManager.PlayPanelOpen();
    }

    public void Close()
    {
        if (!IsOpen) return;

        settingsOpen = false;
        overlay.SetActive(false);
        Time.timeScale = 1f;
        AudioManager.PlayPanelClose();
    }

    void OpenSettings()
    {
        // Hide PauseOverlay while Settings is open so black dim backdrops never double-stack.
        AudioManager.PlayTap();
        settingsOpen = true;
        if (overlay != null) overlay.SetActive(false);
        var panel = SettingsPanelUI.Open(transform, () =>
        {
            settingsOpen = false;
            if (overlay != null) overlay.SetActive(true);
        });
        if (panel == null)
        {
            settingsOpen = false;
            if (overlay != null) overlay.SetActive(true);
        }
    }

    void SaveAndMenu()
    {
        if (GameFlowManager.Instance != null) GameFlowManager.Instance.SaveAndExitToMenu();
    }

#if UNITY_EDITOR
    static void Center(RectTransform rect, Vector2 size, float y)
    {
        Vector2 middle = new Vector2(0.5f, 0.5f);
        RuntimeUI.SetRect(rect, middle, middle, middle, size, new Vector2(0f, y));
    }
#endif
}
