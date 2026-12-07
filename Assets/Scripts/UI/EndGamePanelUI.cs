using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [UI] Panel akhir run (Congratulations / Game Over) beserta statistik.
/// Layout dan referensi UI tersimpan di scene, bukan dibangun saat Play.
/// Tombol memakai unscaled time karena permainan dijeda dengan Time.timeScale = 0.
/// </summary>
[DisallowMultipleComponent]
public class EndGamePanelUI : MonoBehaviour
{
    [SerializeField] Canvas canvas;
    [SerializeField] Image panelImage;
    [SerializeField] Sprite winFrame;
    [SerializeField] Sprite lossFrame;
    [SerializeField] Image accentImage;
    [SerializeField] TextMeshProUGUI titleText;
    [SerializeField] TextMeshProUGUI subtitleText;
    [SerializeField] TextMeshProUGUI statsText;
    [SerializeField] TextMeshProUGUI footerText;
    [SerializeField] Button primaryButton;
    [SerializeField] TextMeshProUGUI primaryLabel;
    [SerializeField] Button secondaryButton;
    [SerializeField] TextMeshProUGUI secondaryLabel;

    bool built;

    public bool IsOpen => canvas != null && canvas.gameObject.activeInHierarchy;

    void Awake()
    {
        EnsureBuilt();
        Hide();
    }

    void EnsureBuilt()
    {
        if (built) return;
        built = true;
        if (primaryButton != null) primaryButton.onClick.AddListener(HandlePrimary);
        if (secondaryButton != null) secondaryButton.onClick.AddListener(HandleSecondary);
    }

#if UNITY_EDITOR
    void BuildForEditor()
    {
        if (built) return;
        built = true;

        canvas = RuntimeUI.CreateCanvas(transform, "EndGameCanvas", 210);

        Image dim = RuntimeUI.CreateImage(canvas.transform, "Dim", new Color(0f, 0f, 0f, 0.78f));
        RuntimeUI.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        RectTransform panel = RuntimeUI.CreateRect("Panel", canvas.transform);
        RuntimeUI.SetRect(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(880f, 820f), Vector2.zero);

        panelImage = panel.gameObject.AddComponent<Image>();
        panelImage.color = new Color(0.055f, 0.075f, 0.070f, 0.985f);
        panelImage.raycastTarget = true;

        accentImage = RuntimeUI.CreateImage(panel, "Accent", new Color(0.30f, 0.82f, 0.42f, 1f));
        RuntimeUI.SetRect(accentImage.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, 8f), Vector2.zero);

        titleText = RuntimeUI.CreateText(panel, "Title", "SELAMAT!", 52,
            new Color(0.72f, 1f, 0.78f), TextAnchor.MiddleCenter);
        titleText.font = UIFonts.Headline;
        titleText.fontStyle = FontStyles.Normal;
        RuntimeUI.SetRect(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(-80f, 70f), new Vector2(0f, -34f));

        subtitleText = RuntimeUI.CreateText(panel, "Subtitle", "", 24,
            new Color(0.82f, 0.9f, 0.86f), TextAnchor.UpperCenter);
        RuntimeUI.SetRect(subtitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), new Vector2(-100f, 56f), new Vector2(0f, -112f));

        RectTransform statsBox = RuntimeUI.CreateRect("StatsBox", panel);
        RuntimeUI.SetRect(statsBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(760f, 420f), new Vector2(0f, 10f));
        Image statsBackground = statsBox.gameObject.AddComponent<Image>();
        statsBackground.color = new Color(0.03f, 0.045f, 0.042f, 0.92f);
        statsBackground.raycastTarget = false;

        statsText = RuntimeUI.CreateText(statsBox, "Stats", "", 24,
            new Color(0.90f, 0.95f, 0.91f), TextAnchor.UpperLeft);
        RuntimeUI.Stretch(statsText.rectTransform, 24f);
        statsText.lineSpacing = 10f;

        primaryButton = RuntimeUI.CreateButton(panel, "Primary", "LANJUTKAN", 28,
            new Color(0.18f, 0.56f, 0.32f, 1f), Color.white);
        RuntimeUI.SetRect(primaryButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(330f, 72f),
            new Vector2(-180f, 104f));
        primaryLabel = primaryButton.GetComponentInChildren<TextMeshProUGUI>();
        primaryButton.onClick.AddListener(HandlePrimary);

        secondaryButton = RuntimeUI.CreateButton(panel, "Secondary", "MENU UTAMA", 26,
            new Color(0.19f, 0.23f, 0.24f, 1f), Color.white);
        RuntimeUI.SetRect(secondaryButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(330f, 72f),
            new Vector2(180f, 104f));
        secondaryLabel = secondaryButton.GetComponentInChildren<TextMeshProUGUI>();
        secondaryButton.onClick.AddListener(HandleSecondary);

        footerText = RuntimeUI.CreateText(panel, "Footer", "", 19,
            new Color(0.62f, 0.70f, 0.66f), TextAnchor.MiddleCenter);
        RuntimeUI.SetRect(footerText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0.5f, 0f), new Vector2(-120f, 30f), new Vector2(0f, 58f));

        canvas.gameObject.SetActive(false);
    }

#endif

    public void Show(bool win, RunStats stats, DayCycleManager day, int target, int alive)
    {
        EnsureBuilt();

        Color accent = win ? new Color(0.30f, 0.86f, 0.44f, 1f)
                           : new Color(0.88f, 0.28f, 0.22f, 1f);

        if (accentImage != null) accentImage.color = accent;
        if (panelImage != null)
        {
            panelImage.sprite = win ? winFrame : lossFrame;
            panelImage.color = Color.white;
        }

        if (titleText != null)
        {
            titleText.text = win ? "SELAMAT!" : "GAME OVER";
            titleText.color = win ? new Color(0.10f, 0.20f, 0.08f) : new Color(0.18f, 0.05f, 0.04f);
        }

        if (subtitleText != null)
        {
            subtitleText.color = titleText != null ? titleText.color : Color.black;
            subtitleText.text = win
                ? "Target " + target + " pohon dewasa tercapai!"
                : "Target " + target + " pohon dewasa belum tercapai.";
        }

        if (statsText != null) statsText.text = BuildStats(stats, day, target, alive);

        if (primaryLabel != null)
        {
            primaryLabel.text = "LANJUT KE HARI " + (day != null ? day.currentDay : 6);
            primaryLabel.color = Color.white;
        }

        if (secondaryLabel != null) secondaryLabel.text = "MENU UTAMA";

        if (footerText != null)
        {
            footerText.color = Color.white;
            footerText.text = "Progres tersimpan. Kamu bisa terus merawat pulau.";
        }

        if (canvas != null) canvas.gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    public void Hide()
    {
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    string BuildStats(RunStats stats, DayCycleManager day, int target, int alive)
    {
        StringBuilder builder = new StringBuilder();

        int currentDay = day != null ? day.totalDays : 5;
        int totalDays = day != null ? day.totalDays : 5;
        string clock = day != null ? DayCycleManager.FormatHourAmPm(day.endHour) : "10 PM";

        builder.AppendLine("Hari            : " + currentDay + " / " + totalDays + "   (" + clock + ")");
        builder.AppendLine("Pohon dewasa    : " + alive + " / " + target);
        builder.AppendLine("Bibit ditanam   : " + (stats != null ? stats.plantedTotal : 0));
        builder.AppendLine();

        builder.AppendLine("Rincian jenis pohon:");
        if (stats != null && stats.species != null && stats.species.Count > 0)
        {
            for (int i = 0; i < stats.species.Count; i++)
            {
                RunStats.SpeciesCount entry = stats.species[i];
                if (entry == null) continue;

                string name = string.IsNullOrEmpty(entry.displayName) ? entry.variantId : entry.displayName;
                builder.AppendLine("   - " + name + " : " + entry.count);
            }
        }
        else
        {
            builder.AppendLine("   - (belum ada pohon)");
        }

        builder.AppendLine();
        builder.AppendLine("Hama dibasmi        : " + (stats != null ? stats.pestsKilled : 0));
        builder.AppendLine("Pohon dimakan hama  : " + (stats != null ? stats.treesDestroyedByPests : 0));

        return builder.ToString();
    }

    void HandlePrimary()
    {
        if (GameFlowManager.Instance == null) return;

        GameFlowManager.Instance.ContinueAfterResults();
    }

    void HandleSecondary()
    {
        if (GameFlowManager.Instance != null) GameFlowManager.Instance.BackToMenu();
    }
}
