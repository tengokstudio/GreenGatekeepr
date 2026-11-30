using System;
using UnityEngine;

/// <summary>
/// [General] Siklus hari in-game.
///  - 1 hari = <see cref="dayLengthSeconds"/> detik nyata (default 4 menit).
///  - Total <see cref="totalDays"/> hari (default 5).
///  - Jam in-game mulai 06:00 dan berputar 24 jam per hari.
///  - Otomatis pause saat edit mode isometric, dan saat panel akhir terbuka
///    (Time.timeScale = 0).
/// </summary>
[DisallowMultipleComponent]
public class DayCycleManager : MonoBehaviour
{
    public static DayCycleManager Instance { get; private set; }

    [Header("Durasi")]
    [Tooltip("Panjang 1 hari in-game dalam detik nyata.")]
    public float dayLengthSeconds = 240f;

    [Tooltip("Total hari permainan.")]
    public int totalDays = 5;

    [Tooltip("Jam awal hari (0-23).")]
    public int startHour = 6;

    [Tooltip("Target pohon tanam untuk menang.")]
    public int targetTrees = 100;

    [Header("State (jangan diubah manual)")]
    public int currentDay = 1;
    public float dayElapsed;
    public bool finished;

    public event Action<int> DayStarted;
    public event Action RunTimeUp;

    public float DayProgress
    {
        get
        {
            if (dayLengthSeconds <= 0.01f) return 1f;
            return Mathf.Clamp01(dayElapsed / dayLengthSeconds);
        }
    }

    public bool TimeUp => finished;

    public string DayLabel => "HARI " + currentDay + " / " + totalDays;

    /// <summary>Jam in-game dalam format HH:MM.</summary>
    public string ClockLabel
    {
        get
        {
            float t = DayProgress;
            int totalMinutes = Mathf.FloorToInt(startHour * 60f + t * 24f * 60f);
            totalMinutes %= 24 * 60;
            if (totalMinutes < 0) totalMinutes += 24 * 60;

            int hour = totalMinutes / 60;
            int minute = totalMinutes % 60;
            return hour.ToString("00") + ":" + minute.ToString("00");
        }
    }

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (finished) return;
        if (dayLengthSeconds <= 0.01f) return;

        // Edit mode isometric menghentikan waktu (sesuai permintaan).
        PestDefenseGame game = PestDefenseGame.Instance;
        if (game != null && game.EditMode) return;

        dayElapsed += Time.deltaTime;

        while (dayElapsed >= dayLengthSeconds && !finished)
        {
            dayElapsed -= dayLengthSeconds;

            if (currentDay >= totalDays)
            {
                dayElapsed = dayLengthSeconds;
                finished = true;
                if (RunTimeUp != null) RunTimeUp.Invoke();
                return;
            }

            currentDay++;
            if (DayStarted != null) DayStarted.Invoke(currentDay);
        }
    }

    /// <summary>Dipanggil SaveLoader saat memuat progress.</summary>
    public void Restore(int day, float elapsed, bool timeUp)
    {
        currentDay = Mathf.Clamp(day, 1, Mathf.Max(1, totalDays));
        dayElapsed = Mathf.Clamp(elapsed, 0f, Mathf.Max(0.01f, dayLengthSeconds));
        finished = timeUp;
    }

    public void ResetRun()
    {
        currentDay = 1;
        dayElapsed = 0f;
        finished = false;
    }
}
