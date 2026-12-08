using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [UI] Helper pembuat elemen UI. Dipakai baik oleh tool editor maupun oleh
/// script runtime (mis. TreeEditController saat mode edit di build pemain).
/// Semua teks memakai TextMeshPro dengan font Nunito / Lilita One dari Resources.
/// </summary>
public static class RuntimeUI
{
    public static TMP_FontAsset Font => UIFonts.Body;
    public static TMP_FontAsset HeadlineFont => UIFonts.Headline;

    public static Canvas CreateCanvas(Transform parent, string name, int sortingOrder)
    {
        GameObject go = new GameObject(name,
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);

        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        return canvas;
    }

    public static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = LayerMask.NameToLayer("UI");

        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    public static Image CreateImage(Transform parent, string name, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static TextMeshProUGUI CreateText(Transform parent, string name, string content,
        float fontSize, Color color, TextAnchor anchor)
    {
        return CreateText(parent, name, content, fontSize, color, ToAlignment(anchor),
            UIFonts.Body, FontStyles.Normal);
    }

    public static TextMeshProUGUI CreateText(Transform parent, string name, string content,
        float fontSize, Color color, TextAlignmentOptions alignment, TMP_FontAsset font,
        FontStyles style)
    {
        RectTransform rect = CreateRect(name, parent);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font != null ? font : UIFonts.Body;
        text.text = content;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.fontStyle = style;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    public static Button CreateButton(Transform parent, string name, string label, int fontSize,
        Color background, Color textColor)
    {
        RectTransform rect = CreateRect(name, parent);

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = background;

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.86f);
        colors.pressedColor = new Color(0.78f, 0.84f, 0.78f, 1f);
        colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
        button.colors = colors;

        TextMeshProUGUI text = CreateText(rect, "Label", label, fontSize, textColor,
            TextAnchor.MiddleCenter);
        text.font = UIFonts.Bold;
        text.fontStyle = FontStyles.Normal;
        Stretch(text.rectTransform);

        return button;
    }

    public static TextAlignmentOptions ToAlignment(TextAnchor anchor)
    {
        switch (anchor)
        {
            case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
            case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
            case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
            case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
            case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
            case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
            case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
            case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
            default: return TextAlignmentOptions.Center;
        }
    }

    public static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 size, Vector2 position)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    public static void Stretch(RectTransform rect, float padding = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }

    public static void SetActive(Canvas canvas, bool active)
    {
        if (canvas != null) canvas.gameObject.SetActive(active);
    }
}

/// <summary>
/// [UI] Font game: Nunito untuk teks biasa, Lilita One untuk judul.
/// Aset ada di Assets/Resources/Fonts supaya bisa dimuat dari script runtime
/// maupun dari tool setup di Editor.
/// </summary>
public static class UIFonts
{
    static TMP_FontAsset body;
    static TMP_FontAsset bold;
    static TMP_FontAsset headline;

    public static TMP_FontAsset Body
    {
        get
        {
            if (body == null) body = Load("Nunito-Regular SDF");
            return body;
        }
    }

    public static TMP_FontAsset Bold
    {
        get
        {
            if (bold == null) bold = Load("Nunito-Bold SDF");
            return bold;
        }
    }

    public static TMP_FontAsset Headline
    {
        get
        {
            if (headline == null) headline = Load("LilitaOne-Regular SDF");
            return headline;
        }
    }

    static TMP_FontAsset Load(string name)
    {
        TMP_FontAsset asset = Resources.Load<TMP_FontAsset>("Fonts/" + name);
        if (asset == null) asset = TMP_Settings.defaultFontAsset;
        return asset;
    }
}

/// <summary>Spawns a fully authored world-space TMP prefab; layout lives in the prefab.</summary>
public static class WorldTextView
{
    static readonly System.Collections.Generic.Dictionary<string, TextMeshPro> cache =
        new System.Collections.Generic.Dictionary<string, TextMeshPro>();

    public static TextMeshPro Spawn(string prefabName, Transform parent, Vector3 position)
    {
        if (!cache.TryGetValue(prefabName, out var prefab) || prefab == null)
        {
            prefab = Resources.Load<TextMeshPro>("UI/" + prefabName);
            if (prefab == null) { Debug.LogError("Missing UI prefab: " + prefabName); return null; }
            cache[prefabName] = prefab;
        }
        return Object.Instantiate(prefab, position, Quaternion.identity, parent);
    }
}
