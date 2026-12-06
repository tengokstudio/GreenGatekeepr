using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [UI] Banner peringatan di bawah HUD: memberi tahu sarang mana yang akan
/// memunculkan hama, berapa detik lagi, dan saat gelombang hama sedang aktif.
/// </summary>
[DisallowMultipleComponent]
public class PestWarningUI : MonoBehaviour
{
    [SerializeField] Canvas canvas;
    [SerializeField] Image background;
    [SerializeField] Image accent;
    [SerializeField] TextMeshProUGUI title;
    [SerializeField] TextMeshProUGUI detail;

    PestSpawner[] spawners;
    float nextRefresh;

    void Awake()
    {
        Hide();
    }

#if UNITY_EDITOR
    void BuildForEditor()
    {
        canvas = RuntimeUI.CreateCanvas(transform, "PestWarningCanvas", 45);

        RectTransform root = RuntimeUI.CreateRect("Banner", canvas.transform);
        RuntimeUI.SetRect(root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(840f, 78f), new Vector2(0f, -88f));

        background = root.gameObject.AddComponent<Image>();
        background.color = new Color(0.13f, 0.10f, 0.05f, 0.94f);
        background.raycastTarget = false;

        accent = RuntimeUI.CreateImage(root, "Accent", new Color(1f, 0.62f, 0.16f, 1f));
        RuntimeUI.SetRect(accent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(0f, 0.5f), new Vector2(7f, 0f), Vector2.zero);

        title = RuntimeUI.CreateText(root, "Title", "", 23,
            new Color(1f, 0.86f, 0.58f), TextAnchor.MiddleCenter);
        title.font = UIFonts.Headline;
        title.fontStyle = FontStyles.Normal;
        RuntimeUI.SetRect(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f),
            new Vector2(0.5f, 0.5f), new Vector2(-40f, 0f), Vector2.zero);

        detail = RuntimeUI.CreateText(root, "Detail", "", 20,
            new Color(1f, 0.95f, 0.84f), TextAnchor.MiddleCenter);
        RuntimeUI.SetRect(detail.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(-40f, 0f), Vector2.zero);

        canvas.gameObject.SetActive(false);
    }

#endif

    void Update()
    {
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.1f;
            Refresh();
        }
    }

    void Refresh()
    {
        if (GameFlowManager.Instance != null && GameFlowManager.Instance.ended)
        {
            Hide();
            return;
        }

        if (spawners == null || spawners.Length == 0)
            spawners = FindObjectsByType<PestSpawner>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        PestSpawner warning = null;
        PestSpawner active = null;
        int warningCount = 0;
        int activeCount = 0;
        bool warningRight = false;
        bool warningLeft = false;
        bool activeRight = false;
        bool activeLeft = false;

        for (int i = 0; i < spawners.Length; i++)
        {
            PestSpawner spawner = spawners[i];
            if (spawner == null) continue;

            if (spawner.WarningActive)
            {
                warningCount++;
                if (warning == null || spawner.WarningSecondsLeft < warning.WarningSecondsLeft)
                    warning = spawner;
                if (IsRight(spawner)) warningRight = true; else warningLeft = true;
            }
            else if (spawner.SpawningActive)
            {
                activeCount++;
                if (active == null || spawner.SpawningSecondsLeft < active.SpawningSecondsLeft)
                    active = spawner;
                if (IsRight(spawner)) activeRight = true; else activeLeft = true;
            }
        }

        if (warning != null)
        {
            int seconds = Mathf.Max(1, Mathf.CeilToInt(warning.WarningSecondsLeft));
            title.text = "PERINGATAN HAMA";
            title.color = new Color(1f, 0.82f, 0.42f);
            background.color = new Color(0.16f, 0.10f, 0.04f, 0.95f);
            accent.color = new Color(1f, 0.62f, 0.16f, 1f);

            string nests = NestNames(warningRight, warningLeft);
            detail.text = "Hama dari " + nests + " muncul dalam " + seconds + " detik. Sarang menyala terang!";
            if (warningCount > 1) detail.text = "Hama dari " + nests + " muncul dalam " + seconds + " detik.";
            Show();
            return;
        }

        if (active != null)
        {
            int seconds = Mathf.Max(0, Mathf.CeilToInt(active.SpawningSecondsLeft));
            title.text = "HAMA MENYERANG";
            title.color = new Color(1f, 0.62f, 0.52f);
            background.color = new Color(0.17f, 0.055f, 0.045f, 0.94f);
            accent.color = new Color(0.92f, 0.24f, 0.18f, 1f);

            string nests = NestNames(activeRight, activeLeft);
            detail.text = "Sarang " + nests + " memunculkan hama. Gelombang berakhir dalam " + seconds + " detik.";
            if (activeCount > 1) detail.text = "Dua sarang memunculkan hama. Gelombang berakhir dalam " + seconds + " detik.";
            Show();
            return;
        }

        Hide();
    }

    void Show()
    {
        if (canvas != null && !canvas.gameObject.activeSelf)
        {
            canvas.gameObject.SetActive(true);
            AudioManager.Play(AudioManager.PestWarning, 0.72f, 0.03f, 2f);
        }
    }

    void Hide()
    {
        if (canvas != null && canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
    }

    static bool IsRight(PestSpawner spawner)
    {
        return spawner != null && spawner.name.ToLowerInvariant().Contains("right");
    }

    static string NestNames(bool right, bool left)
    {
        if (right && left) return "SARANG KANAN & KIRI";
        if (right) return "SARANG KANAN";
        if (left) return "SARANG KIRI";
        return "SARANG";
    }
}
