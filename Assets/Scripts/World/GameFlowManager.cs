using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [General] Mengatur alur satu run:
///  - menang saat jumlah pohon tanam hidup mencapai target,
///  - kalah saat hari ke-5 habis dan target belum tercapai,
///  - menjeda game lewat Time.timeScale = 0 saat panel akhir terbuka,
///  - tombol Lanjutkan / Retry / Main Menu.
/// </summary>
[DisallowMultipleComponent]
public class GameFlowManager : MonoBehaviour
{
    public static GameFlowManager Instance { get; private set; }

    [Header("References")]
    public DayCycleManager day;
    public RunStats stats;
    public EndGamePanelUI endPanel;

    [Header("State")]
    public bool ended;
    public bool won;

    bool loadedCompleted;
    int startedFrame;

    void Awake()
    {
        Instance = this;

        if (day == null) day = FindFirstObjectByType<DayCycleManager>(FindObjectsInactive.Include);
        if (stats == null) stats = FindFirstObjectByType<RunStats>(FindObjectsInactive.Include);
        if (endPanel == null) endPanel = FindFirstObjectByType<EndGamePanelUI>(FindObjectsInactive.Include);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        startedFrame = Time.frameCount;
        Time.timeScale = 1f;

        if (endPanel != null) endPanel.Hide();
    }

    void Update()
    {
        if (ended || loadedCompleted) return;
        if (Time.frameCount < startedFrame + 2) return;

        if (day == null) day = DayCycleManager.Instance;
        if (day == null) return;

        int alive = PestDefenseGame.Instance != null ? PestDefenseGame.Instance.PlantedAlive : 0;
        int target = Mathf.Max(1, day.targetTrees);

        if (alive >= target)
        {
            Win();
            return;
        }

        if (day.TimeUp)
            Lose();
    }

    public void HandleSaveLoaded()
    {
        // Save yang sudah completed dibuka untuk free-play: jangan tampilkan
        // panel kemenangan lagi hanya karena target sudah tercapai.
        if (SaveSystem.LoadedCompleted)
        {
            loadedCompleted = true;
            ended = true;
            won = true;
            if (endPanel != null) endPanel.Hide();
            Time.timeScale = 1f;
        }
    }

    void Win()
    {
        if (ended) return;

        ended = true;
        won = true;
        Time.timeScale = 0f;

        SaveSystem.SaveRun(true);
        Debug.Log("[GameFlow] MENANG! Target pohon tercapai.");

        if (endPanel != null)
            endPanel.Show(true, stats, day, day.targetTrees,
                PestDefenseGame.Instance != null ? PestDefenseGame.Instance.PlantedAlive : 0);
    }

    void Lose()
    {
        if (ended) return;

        ended = true;
        won = false;
        Time.timeScale = 0f;

        Debug.Log("[GameFlow] Waktu habis. Target pohon belum tercapai.");

        if (endPanel != null)
            endPanel.Show(false, stats, day, day.targetTrees,
                PestDefenseGame.Instance != null ? PestDefenseGame.Instance.PlantedAlive : 0);
    }

    /// <summary>Tombol Lanjutkan di panel Congratulations.</summary>
    public void ContinueAfterWin()
    {
        if (endPanel != null) endPanel.Hide();
        Time.timeScale = 1f;
        ended = true;
    }

    /// <summary>Tombol Retry di panel Game Over.</summary>
    public void Retry()
    {
        Time.timeScale = 1f;
        SaveSystem.RequestNewGame();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>Tombol Main Menu di kedua panel.</summary>
    public void BackToMenu()
    {
        Time.timeScale = 1f;

        if (won)
            SaveSystem.SaveRun(true);
        else
            SaveSystem.DeleteSave();

        if (endPanel != null) endPanel.Hide();

        if (Application.CanStreamedLevelBeLoaded(SaveSystem.MenuSceneName))
            SceneManager.LoadScene(SaveSystem.MenuSceneName);
        else
            Debug.LogWarning("[GameFlow] Scene MainMenu belum masuk Build Settings.");
    }
}
