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

    public bool IsOpen => overlay != null && overlay.activeSelf;

    void Awake()
    {
        // Other canvases may share this host. Bind only the authored PauseCanvas.
        var pauseCanvas = transform.Find("PauseCanvas");
        if (pauseCanvas == null) { Debug.LogError("PauseCanvas belum dihubungkan.", this); return; }
        pauseCanvas.Find("PauseButton").GetComponent<Button>().onClick.AddListener(Open);
        overlay.transform.Find("Resume").GetComponent<Button>().onClick.AddListener(Close);
        overlay.transform.Find("SaveAndMenu").GetComponent<Button>().onClick.AddListener(SaveAndMenu);
        overlay.transform.Find("PauseSettings").GetComponent<Button>().onClick.AddListener(() => SettingsPanelUI.Open(transform));
        overlay.SetActive(false);
    }

#if UNITY_EDITOR
    void BuildForEditor()
    {
        // Harus di atas semua canvas HUD scene (sampai 128), di bawah panel akhir (210).
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "PauseCanvas", 200);

        Button pause = RuntimeUI.CreateButton(canvas.transform, "PauseButton", "II", 34,
            new Color(0.08f, 0.10f, 0.10f, 0.75f), Color.white);
        RuntimeUI.SetRect(pause.GetComponent<RectTransform>(), new Vector2(0f, 1f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, 90f),
            new Vector2(24f, -92f));
        pause.onClick.AddListener(Open);

        Image dim = RuntimeUI.CreateImage(canvas.transform, "PauseOverlay",
            new Color(0f, 0f, 0f, 0.75f));
        RuntimeUI.Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        overlay = dim.gameObject;

        TextMeshProUGUI title = RuntimeUI.CreateText(dim.transform, "Title", "JEDA", 60,
            new Color(0.78f, 1f, 0.82f), TextAnchor.MiddleCenter);
        title.font = UIFonts.Headline;
        title.fontStyle = FontStyles.Normal;
        Center(title.rectTransform, new Vector2(600f, 90f), 170f);

        Button resume = RuntimeUI.CreateButton(dim.transform, "Resume", "LANJUTKAN", 30,
            new Color(0.18f, 0.56f, 0.32f, 1f), Color.white);
        Center(resume.GetComponent<RectTransform>(), new Vector2(460f, 80f), 40f);
        resume.onClick.AddListener(Close);

        Button menu = RuntimeUI.CreateButton(dim.transform, "SaveAndMenu", "SIMPAN & MENU UTAMA", 28,
            new Color(0.19f, 0.23f, 0.24f, 1f), Color.white);
        Center(menu.GetComponent<RectTransform>(), new Vector2(460f, 80f), -70f);
        menu.onClick.AddListener(SaveAndMenu);

        Button settings = RuntimeUI.CreateButton(dim.transform, "PauseSettings", "PENGATURAN", 28,
            new Color(0.19f, 0.32f, 0.25f, 1f), Color.white);
        Center(settings.GetComponent<RectTransform>(), new Vector2(460f, 80f), -180f);
        settings.onClick.AddListener(() => SettingsPanelUI.Open(transform));

        overlay.SetActive(false);
    }

#endif

    public void Open()
    {
        // timeScale 0 tanpa menu ini berarti panel akhir sedang tampil.
        if (IsOpen || Time.timeScale <= 0f) return;

        overlay.SetActive(true);
        Time.timeScale = 0f;
    }

    public void Close()
    {
        if (!IsOpen) return;

        overlay.SetActive(false);
        Time.timeScale = 1f;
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
