using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [UI] Kotak dialog cerita Riri (prolog Day 1 dan penutup Day 1-4).
/// Layout dan referensi di-author di scene; runtime hanya mengisi teks, avatar,
/// efek ketik, dan jeda waktu selama dialog tampil.
/// </summary>
[DisallowMultipleComponent]
public class DialogueBoxUI : MonoBehaviour
{
    public const string SpeakerRiri = "Riri";
    const float CharsPerSecond = 44f;

    static readonly string[] IntroLinesEn =
    {
        "Whew, look at that thick smog rolling across the valley. The island has been choking under it for far too long.",
        "Everything around us needs to breathe freely again, and only a healthy green forest can bring life back here.",
        "We have five days to turn this place around. Plant trees, keep them watered and growing, and drive off any pests trying to ruin them.",
        "I'm Riri! I'm ready to rebuild a healthy natural ecosystem and face climate change head-on.",
        "Let's start with the basics! Follow my notes step by step and we'll have this island thriving in no time."
    };

    static readonly string[] IntroLinesId =
    {
        "Wah, lihat kabut asap tebal di seluruh lembah ini. Pulau ini sudah terlalu lama sesak karenanya.",
        "Semua yang ada di sini butuh udara segar lagi, dan cuma hutan hijau yang sehat yang bisa menghidupkannya kembali.",
        "Kita punya lima hari untuk memulihkan tempat ini. Tanam pohon, rawat sampai tumbuh besar, dan usir hama yang mencoba merusaknya.",
        "Aku Riri! Aku siap membangun kembali ekosistem alam yang sehat dan siap menghadapi perubahan iklim.",
        "Yuk kita mulai dari dasarnya dulu! Ikuti catatanku langkah demi langkah, nanti pulau ini pasti cepat hijau lagi."
    };

    static readonly string[] DayEndLinesEn =
    {
        "That's enough for today. You did a great job getting everything started! Let's head back and get some rest for tomorrow.",
        "Phew, what a productive day! The island is already looking a little greener. Let's call it a night and rest up for tomorrow.",
        "We're past the halfway mark, and the trees are really coming along! Let's head back and recharge for another busy day tomorrow.",
        "You worked so hard today, and tomorrow is our final day. Let's get a good night's sleep so we can give it our all!"
    };

    static readonly string[] DayEndLinesId =
    {
        "Cukup untuk hari ini ya. Kerjamu bagus banget sudah memulai semuanya! Yuk kita pulang dan istirahat buat besok.",
        "Huff, hari yang produktif banget! Pulau ini sudah mulai kelihatan sedikit lebih hijau. Yuk kita tutup hari ini dan istirahat buat besok.",
        "Kita sudah lewat setengah jalan, dan pohon-pohonnya makin kelihatan hasilnya! Yuk kita pulang dan isi tenaga lagi buat besok.",
        "Kerjamu keras banget hari ini, dan besok hari terakhir kita. Yuk tidur nyenyak malam ini biar besok bisa kasih yang terbaik!"
    };

    [SerializeField] Canvas canvas;
    [SerializeField] Button backdropButton;
    [SerializeField] RectTransform cardRoot;
    [SerializeField] Image avatarFrame;
    [SerializeField] Image avatarImage;
    [SerializeField] Image speakerBadge;
    [SerializeField] TextMeshProUGUI speakerText;
    [SerializeField] TextMeshProUGUI bodyText;
    [SerializeField] TextMeshProUGUI continueHintText;
    [SerializeField] Button skipButton;
    [SerializeField] Sprite introAvatar;
    [SerializeField] Sprite dayEndAvatar;

    public static DialogueBoxUI Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.isOpen;
    public static bool IntroSeen { get; private set; }

    public static bool CanShow =>
        Instance != null || FindFirstObjectByType<DialogueBoxUI>(FindObjectsInactive.Include) != null;

    TextMeshProUGUI skipLabel;
    string[] lines = Array.Empty<string>();
    int lineIndex;
    float visibleChars;
    int lastSoundCharIndex = -1;
    int typedAudibleChars;
    float previousTimeScale = 1f;
    bool isOpen;
    bool isDayEndMode;
    int activeDay;
    bool renderedEnglish;
    Action pendingComplete;

    public static void ResetSessionState()
    {
        IntroSeen = false;
    }

    public static void MarkIntroSeen()
    {
        IntroSeen = true;
    }

    public static string[] GetIntroLines(bool english)
    {
        return english ? IntroLinesEn : IntroLinesId;
    }

    public static string[] GetDayEndLines(int completedDay, bool english)
    {
        if (completedDay < 1 || completedDay > 4)
            return Array.Empty<string>();

        int idx = completedDay - 1;
        return new[] { english ? DayEndLinesEn[idx] : DayEndLinesId[idx] };
    }

    public static bool ShowIntro(Action onComplete = null)
    {
        IntroSeen = true;
        DialogueBoxUI ui = EnsureInstance();
        if (ui == null)
        {
            onComplete?.Invoke();
            return false;
        }

        ui.Open(dayEnd: false, dayNumber: 1, onComplete);
        return true;
    }

    public static bool ShowDayEnd(int completedDay, Action onComplete = null)
    {
        if (completedDay < 1 || completedDay > 4)
        {
            onComplete?.Invoke();
            return false;
        }

        DialogueBoxUI ui = EnsureInstance();
        if (ui == null)
        {
            onComplete?.Invoke();
            return false;
        }

        ui.Open(dayEnd: true, dayNumber: completedDay, onComplete);
        return true;
    }

    static DialogueBoxUI EnsureInstance()
    {
        if (Instance != null) return Instance;
        DialogueBoxUI found = FindFirstObjectByType<DialogueBoxUI>(FindObjectsInactive.Include);
        if (found != null) Instance = found;
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (skipButton != null)
        {
            skipLabel = skipButton.GetComponentInChildren<TextMeshProUGUI>(true);
            skipButton.onClick.AddListener(HandleSkip);
        }

        if (backdropButton != null)
            backdropButton.onClick.AddListener(HandleAdvance);

        if (canvas != null)
            canvas.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (isOpen)
        {
            isOpen = false;
            Time.timeScale = previousTimeScale > 0.001f ? previousTimeScale : 1f;
        }
    }

    void Update()
    {
        if (!isOpen) return;

        if (GameSettings.English != renderedEnglish)
            RefreshLanguage(keepProgress: true);

        if (lines == null || lineIndex >= lines.Length || bodyText == null) return;

        string current = lines[lineIndex];
        if (visibleChars < current.Length)
        {
            int prevVisible = Mathf.Clamp(bodyText.maxVisibleCharacters, 0, current.Length);
            visibleChars = Mathf.Min(current.Length, visibleChars + Time.unscaledDeltaTime * CharsPerSecond);
            int nextVisible = Mathf.FloorToInt(visibleChars);
            bodyText.maxVisibleCharacters = nextVisible;

            if (nextVisible > prevVisible)
            {
                bool shouldTick = false;
                for (int i = Mathf.Max(prevVisible, lastSoundCharIndex + 1); i < nextVisible && i < current.Length; i++)
                {
                    lastSoundCharIndex = i;
                    if (char.IsLetterOrDigit(current[i]))
                    {
                        typedAudibleChars++;
                        if ((typedAudibleChars & 1) == 1)
                            shouldTick = true;
                    }
                }
                if (shouldTick)
                    AudioManager.Play(AudioManager.DialogueType, 0.28f, 0.12f, 0.055f);
            }

            if (nextVisible >= current.Length)
                UpdateContinueHint(completed: true);
        }
    }

    void Open(bool dayEnd, int dayNumber, Action onComplete)
    {
        previousTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1f;
        Time.timeScale = 0f;

        isDayEndMode = dayEnd;
        activeDay = dayNumber;
        pendingComplete = onComplete;
        lineIndex = 0;
        lastSoundCharIndex = -1;
        typedAudibleChars = 0;
        isOpen = true;

        if (speakerText != null)
            speakerText.text = SpeakerRiri;

        if (avatarImage != null)
        {
            Sprite portrait = dayEnd
                ? (dayEndAvatar != null ? dayEndAvatar : Resources.Load<Sprite>("UI/Avatars/avatar_day_end"))
                : (introAvatar != null ? introAvatar : Resources.Load<Sprite>("UI/Avatars/avatar_intro"));
            avatarImage.sprite = portrait;
            avatarImage.preserveAspect = true;
            avatarImage.enabled = portrait != null;
        }

        if (canvas != null)
            canvas.gameObject.SetActive(true);

        RefreshLanguage(keepProgress: false);
        AudioManager.Play(AudioManager.PanelOpen, 0.7f, 0.04f, 1f);
    }

    void RefreshLanguage(bool keepProgress)
    {
        renderedEnglish = GameSettings.English;
        lines = isDayEndMode
            ? GetDayEndLines(activeDay, renderedEnglish)
            : GetIntroLines(renderedEnglish);

        if (skipLabel != null)
            skipLabel.text = renderedEnglish ? "Skip" : "Lewati";

        if (lines.Length == 0)
        {
            Close();
            return;
        }

        lineIndex = Mathf.Clamp(lineIndex, 0, lines.Length - 1);
        string line = lines[lineIndex];
        bool completed = keepProgress && bodyText != null && visibleChars >= line.Length;
        if (!keepProgress)
        {
            visibleChars = 0f;
            lastSoundCharIndex = -1;
            typedAudibleChars = 0;
        }
        else if (completed)
        {
            visibleChars = line.Length;
            lastSoundCharIndex = line.Length - 1;
        }

        if (bodyText != null)
        {
            bodyText.text = line;
            bodyText.maxVisibleCharacters = completed ? line.Length : Mathf.FloorToInt(visibleChars);
        }

        UpdateContinueHint(completed);
    }

    void UpdateContinueHint(bool completed)
    {
        if (continueHintText == null) return;

        bool lastLine = lines != null && lineIndex >= lines.Length - 1;
        if (!completed)
        {
            continueHintText.text = renderedEnglish ? "Tap to reveal" : "Ketuk untuk percepat";
            return;
        }

        if (lastLine)
        {
            if (isDayEndMode)
                continueHintText.text = renderedEnglish ? "Tap to finish" : "Ketuk untuk selesai";
            else
                continueHintText.text = renderedEnglish ? "Tap to start" : "Ketuk untuk mulai";
        }
        else
        {
            continueHintText.text = renderedEnglish ? "Tap to continue" : "Ketuk untuk lanjut";
        }
    }

    void HandleAdvance()
    {
        if (!isOpen || lines == null || lineIndex >= lines.Length) return;

        string current = lines[lineIndex];
        if (bodyText != null && bodyText.maxVisibleCharacters < current.Length)
        {
            visibleChars = current.Length;
            bodyText.maxVisibleCharacters = current.Length;
            UpdateContinueHint(completed: true);
            return;
        }

        if (lineIndex + 1 < lines.Length)
        {
            lineIndex++;
            visibleChars = 0f;
            lastSoundCharIndex = -1;
            typedAudibleChars = 0;
            string next = lines[lineIndex];
            if (bodyText != null)
            {
                bodyText.text = next;
                bodyText.maxVisibleCharacters = 0;
            }
            UpdateContinueHint(completed: false);
            AudioManager.Play(AudioManager.PanelOpen, 0.35f, 0.06f, 1.15f);
            return;
        }

        Close();
    }

    void HandleSkip()
    {
        if (!isOpen) return;
        Close();
    }

    void Close()
    {
        isOpen = false;
        if (canvas != null)
            canvas.gameObject.SetActive(false);

        Time.timeScale = previousTimeScale > 0.001f ? previousTimeScale : 1f;
        AudioManager.Play(AudioManager.PanelClose, 0.65f, 0.04f, 1f);

        Action callback = pendingComplete;
        pendingComplete = null;
        callback?.Invoke();
    }
}
