using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [World] Layar transisi fade-black saat hari berakhir jam 10 PM:
/// fade ke hitam -> tampilkan "DAY [N]" -> reset ke 6 AM -> fade masuk.
/// </summary>
[DisallowMultipleComponent]
public class DayTransitionOverlay : MonoBehaviour
{
    public static DayTransitionOverlay Instance { get; private set; }

    [Header("Timing")]
    public float fadeDuration = 0.6f;
    public float holdDuration = 1.6f;

    [Header("Authored UI")]
    [SerializeField] CanvasGroup canvasGroup;
    [SerializeField] TextMeshProUGUI dayTitle;
    [SerializeField] TextMeshProUGUI subtitle;
    bool playing;

    public bool IsPlaying => playing;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (canvasGroup == null || dayTitle == null || subtitle == null)
            BuildUi();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static DayTransitionOverlay Ensure()
    {
        if (Instance != null) return Instance;

        Instance = FindFirstObjectByType<DayTransitionOverlay>(FindObjectsInactive.Include);
        if (Instance != null) return Instance;

        GameObject go = new GameObject("DayTransitionOverlay");
        return go.AddComponent<DayTransitionOverlay>();
    }

    public void Play(int nextDay, Action onPeakBlack, Action onFinished)
    {
        if (playing) return;
        StartCoroutine(RunTransition(nextDay, onPeakBlack, onFinished));
    }

    IEnumerator RunTransition(int nextDay, Action onPeakBlack, Action onFinished)
    {
        playing = true;

        float prevScale = Time.timeScale;
        Time.timeScale = 0f;

        if (dayTitle != null) dayTitle.text = "DAY " + nextDay;
        if (subtitle != null) subtitle.text = "6 AM  •  A New Day";

        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
        }

        yield return Fade(0f, 1f, fadeDuration);

        onPeakBlack?.Invoke();

        float hold = Mathf.Max(0.2f, holdDuration);
        float t = 0f;
        while (t < hold)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }

        yield return Fade(1f, 0f, fadeDuration);

        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        // A completed run can still be played; only a visible end panel keeps it paused.
        var endPanel = GameFlowManager.Instance?.endPanel;
        if (endPanel == null || !endPanel.IsOpen)
            Time.timeScale = prevScale;

        playing = false;
        onFinished?.Invoke();
    }

    IEnumerator Fade(float from, float to, float duration)
    {
        float d = Mathf.Max(0.05f, duration);
        float elapsed = 0f;
        while (elapsed < d)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / d);
            float eased = u * u * (3f - 2f * u);
            SetAlpha(Mathf.Lerp(from, to, eased));
            yield return null;
        }

        SetAlpha(to);
    }

    void SetAlpha(float alpha)
    {
        if (canvasGroup != null) canvasGroup.alpha = alpha;
    }

    void BuildUi()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();

        canvasGroup = gameObject.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        GameObject bg = new GameObject("Black", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(transform, false);
        RectTransform bgRect = (RectTransform)bg.transform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        Image bgImg = bg.GetComponent<Image>();
        bgImg.color = Color.black;

        GameObject titleObj = new GameObject("DayTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(bg.transform, false);
        RectTransform titleRect = (RectTransform)titleObj.transform;
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.pivot = new Vector2(0.5f, 0.5f);
        titleRect.sizeDelta = new Vector2(900f, 140f);
        titleRect.anchoredPosition = new Vector2(0f, 24f);

        dayTitle = titleObj.GetComponent<TextMeshProUGUI>();
        dayTitle.font = UIFonts.Headline != null ? UIFonts.Headline : UIFonts.Bold;
        dayTitle.fontSize = 96;
        dayTitle.alignment = TextAlignmentOptions.Center;
        dayTitle.color = new Color(0.98f, 0.96f, 0.88f, 1f);
        dayTitle.raycastTarget = false;

        GameObject subObj = new GameObject("Subtitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        subObj.transform.SetParent(bg.transform, false);
        RectTransform subRect = (RectTransform)subObj.transform;
        subRect.anchorMin = new Vector2(0.5f, 0.5f);
        subRect.anchorMax = new Vector2(0.5f, 0.5f);
        subRect.pivot = new Vector2(0.5f, 0.5f);
        subRect.sizeDelta = new Vector2(700f, 64f);
        subRect.anchoredPosition = new Vector2(0f, -54f);

        subtitle = subObj.GetComponent<TextMeshProUGUI>();
        subtitle.font = UIFonts.Bold != null ? UIFonts.Bold : UIFonts.Body;
        subtitle.fontSize = 32;
        subtitle.alignment = TextAlignmentOptions.Center;
        subtitle.color = new Color(0.76f, 0.90f, 0.74f, 0.92f);
        subtitle.raycastTarget = false;
    }
}
