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

    [Tooltip("Jam awal hari (0-23). Default 6 = 6 AM.")]
    public int startHour = 6;

    [Tooltip("Jam akhir hari / istirahat otomatis (0-23). Default 22 = 10 PM.")]
    public int endHour = 22;

    [Tooltip("Target pohon tanam untuk menang.")]
    public int targetTrees = 100;

    [Header("State (jangan diubah manual)")]
    public int currentDay = 1;
    public float dayElapsed;

    public bool IsTransitioning { get; private set; }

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

    /// <summary>Jam in-game saat ini dalam skala 24 jam (default 6.0 -> 22.0).</summary>
    public float CurrentHour
    {
        get
        {
            int span = Mathf.Max(1, endHour - startHour);
            return startHour + DayProgress * span;
        }
    }

    public string DayLabel => currentDay > totalDays ? "DAY " + currentDay : "DAY " + currentDay + " / " + totalDays;

    /// <summary>Jam in-game bulat format AM/PM (contoh: "6 AM", "12 PM", "10 PM").</summary>
    public string ClockLabel
    {
        get
        {
            int hour = Mathf.Clamp(Mathf.FloorToInt(CurrentHour), startHour, endHour);
            return FormatHourAmPm(hour);
        }
    }

    public static string FormatHourAmPm(int hour24)
    {
        int h = ((hour24 % 24) + 24) % 24;
        if (h == 0) return "12 AM";
        if (h < 12) return h + " AM";
        if (h == 12) return "12 PM";
        return (h - 12) + " PM";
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
        if (IsTransitioning || Time.timeScale <= 0f) return;
        if (dayLengthSeconds <= 0.01f) return;

        // Edit mode isometric menghentikan waktu (sesuai permintaan).
        PestDefenseGame game = PestDefenseGame.Instance;
        if (game != null && game.EditMode) return;

        // Selama tutorial hari pertama, tahan jam di 6 AM supaya pemain baru tidak kehabisan waktu.
        if (currentDay == 1 && TutorialQuestManager.Instance != null && TutorialQuestManager.Instance.IsTutorialActive)
            return;

        dayElapsed += Time.deltaTime;

        if (dayElapsed >= dayLengthSeconds)
        {
            dayElapsed = dayLengthSeconds;

            BeginNextDayTransition();
        }
    }

    void BeginNextDayTransition()
    {
        IsTransitioning = true;
        int completedDay = currentDay;
        int nextDay = currentDay + 1;

        if (completedDay >= 1 && completedDay <= 4 && DialogueBoxUI.CanShow)
        {
            DialogueBoxUI.ShowDayEnd(completedDay, () => RunNightFade(nextDay));
            return;
        }

        RunNightFade(nextDay);
    }

    void RunNightFade(int nextDay)
    {
        AudioManager.Play(AudioManager.DayTransition, 0.78f, 0.02f, 1f);

        DayTransitionOverlay overlay = DayTransitionOverlay.Ensure();
        if (overlay == null)
        {
            CompleteAdvanceToDay(nextDay);
            IsTransitioning = false;
            return;
        }

        overlay.Play(
            nextDay,
            () => CompleteAdvanceToDay(nextDay),
            () => IsTransitioning = false);
    }

    void CompleteAdvanceToDay(int nextDay)
    {
        currentDay = nextDay;
        dayElapsed = 0f;
        if (nextDay == totalDays + 1) RunTimeUp?.Invoke();
        if (DayStarted != null) DayStarted.Invoke(currentDay);
        if (GameFlowManager.Instance != null) GameFlowManager.Instance.Autosave();
    }

    /// <summary>Dipanggil SaveLoader saat memuat progress.</summary>
    public void Restore(int day, float elapsed)
    {
        currentDay = Mathf.Max(1, day);
        dayElapsed = Mathf.Clamp(elapsed, 0f, Mathf.Max(0.01f, dayLengthSeconds));
        IsTransitioning = false;
    }

    public void ResetRun()
    {
        currentDay = 1;
        dayElapsed = 0f;
        IsTransitioning = false;
    }
}
