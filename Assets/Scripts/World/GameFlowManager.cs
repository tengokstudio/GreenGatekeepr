using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [General] Mengatur alur satu run:
///  - menilai jumlah pohon dewasa saat hari ke-5 habis,
///  - menjeda game lewat Time.timeScale = 0 saat panel akhir terbuka,
///  - lanjut ke hari keenam atau kembali ke menu.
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

    [Header("Autosave")]
    [Tooltip("Jeda autosave dalam detik nyata.")]
    public float autosaveInterval = 15f;

    bool autosaveReady;
    float autosaveTimer;

    void Awake()
    {
        Instance = this;

        if (day == null) day = FindFirstObjectByType<DayCycleManager>(FindObjectsInactive.Include);
        if (stats == null) stats = FindFirstObjectByType<RunStats>(FindObjectsInactive.Include);
        if (endPanel == null) endPanel = FindFirstObjectByType<EndGamePanelUI>(FindObjectsInactive.Include);
        if (day != null) day.RunTimeUp += FinishChallenge;
    }

    void OnDestroy()
    {
        if (day != null) day.RunTimeUp -= FinishChallenge;
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        if (Application.isMobilePlatform)
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
        }
        Time.timeScale = 1f;

        if (endPanel != null) endPanel.Hide();

        if (GetComponent<PauseMenuUI>() == null)
            Debug.LogError("PauseMenuUI harus terpasang di scene beserta PauseCanvas.", this);

        if (GetComponent<WeatherSystem>() == null) gameObject.AddComponent<WeatherSystem>();
        if (GetComponent<TutorialQuestManager>() == null) gameObject.AddComponent<TutorialQuestManager>();

        GameLevel.Apply(day);
        GameSettings.Apply();
    }

    /// <summary>
    /// Dipanggil SaveLoader setelah save selesai dipulihkan. Sebelum itu autosave
    /// dilarang supaya state awal scene tidak menimpa save pemain.
    /// </summary>
    public void EnableAutosave()
    {
        autosaveReady = true;
    }

    public void Autosave()
    {
        if (!autosaveReady) return;
        SaveSystem.SaveRun(ended);
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) Autosave();
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) Autosave();
    }

    void OnApplicationQuit()
    {
        Autosave();
    }

    /// <summary>Tombol Simpan &amp; Menu Utama di menu jeda.</summary>
    public void SaveAndExitToMenu()
    {
        Autosave();
        LoadMenu();
    }

    void Update()
    {
        autosaveTimer += Time.deltaTime;
        if (autosaveTimer >= Mathf.Max(1f, autosaveInterval))
        {
            autosaveTimer = 0f;
            Autosave();
        }
    }

    public void HandleSaveLoaded(SaveData data)
    {
        // Save yang sudah completed dibuka untuk free-play: jangan tampilkan
        // panel kemenangan lagi hanya karena target sudah tercapai.
        if (data.completed)
        {
            ended = true;
            won = data.version < 2 || data.challengeWon;
            if (endPanel != null) endPanel.Hide();
            Time.timeScale = 1f;
        }
    }

    void FinishChallenge()
    {
        if (ended) return;

        int alive = PestDefenseGame.Instance != null ? PestDefenseGame.Instance.PlantedAlive : 0;
        int target = Mathf.Max(1, day.targetTrees);
        ended = true;
        won = alive >= target;
        if (endPanel == null) return;
        Time.timeScale = 0f;
        AudioManager.Play(won ? AudioManager.Victory : AudioManager.GameOver, 0.85f, 0f, 1f);
        endPanel.Show(won, stats, day, target, alive);
    }

    /// <summary>Tombol Lanjutkan di panel hasil.</summary>
    public void ContinueAfterResults()
    {
        if (endPanel != null) endPanel.Hide();
        Time.timeScale = 1f;
        ended = true;
    }

    /// <summary>Tombol Main Menu di kedua panel.</summary>
    public void BackToMenu()
    {
        Time.timeScale = 1f;

        Autosave();

        if (endPanel != null) endPanel.Hide();

        LoadMenu();
    }

    void LoadMenu()
    {
        Time.timeScale = 1f;

        if (Application.CanStreamedLevelBeLoaded(SaveSystem.MenuSceneName))
            SceneManager.LoadScene(SaveSystem.MenuSceneName);
        else
            Debug.LogWarning("[GameFlow] Scene MainMenu belum masuk Build Settings.");
    }
}

/// <summary>
/// [General] Level peta. Pulaunya sama; target dan tekanan hama
/// naik tiap level. Level terpilih disimpan di PlayerPrefs dan ikut save.
/// </summary>
public static class GameLevel
{
    public struct Level
    {
        public string name;
        public int targetTrees;
        public float spawnInterval;
        public int maxAlive;

        public Level(string name, int targetTrees, float spawnInterval, int maxAlive)
        {
            this.name = name;
            this.targetTrees = targetTrees;
            this.spawnInterval = spawnInterval;
            this.maxAlive = maxAlive;
        }
    }

    public static readonly Level[] All =
    {
        new Level("Pulau Awal", 100, 12f, 4),
        new Level("Pulau Berkabut", 150, 9f, 5),
        new Level("Pulau Gelap", 200, 7f, 6)
    };

    const string Key = "GG.Level";

    /// <summary>Indeks level (0 = pertama).</summary>
    public static int Current
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, All.Length - 1);
        set => PlayerPrefs.SetInt(Key, Mathf.Clamp(value, 0, All.Length - 1));
    }

    public static Level Active => All[Current];

    /// <summary>Level run yang sedang dimainkan (yang ditulis ke save).</summary>
    public static int Playing { get; private set; }

    /// <summary>Terapkan ke scene permainan. Dipanggil GameFlowManager.Start.</summary>
    public static void Apply(DayCycleManager day)
    {
        Playing = Current;
        Level level = Active;

        if (day != null) day.targetTrees = level.targetTrees;

        PollutionFogController fog = Object.FindFirstObjectByType<PollutionFogController>();
        if (fog != null) fog.targetTrees = level.targetTrees;

        foreach (PestSpawner spawner in Object.FindObjectsByType<PestSpawner>(FindObjectsSortMode.None))
        {
            spawner.spawnInterval = level.spawnInterval;
            spawner.maxAlive = level.maxAlive;
        }
    }
}
