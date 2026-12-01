using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [UI] Panel Pengaturan, dipakai main menu dan menu jeda.
/// </summary>
[DisallowMultipleComponent]
public class SettingsPanelUI : MonoBehaviour
{
    /// <summary>Buat panel di atas semua UI lain; tombol TUTUP menghancurkannya.</summary>
    public static SettingsPanelUI Open(Transform parent)
    {
        GameObject root = new GameObject("SettingsPanel");
        root.transform.SetParent(parent, false);
        SettingsPanelUI panel = root.AddComponent<SettingsPanelUI>();
        panel.Build();
        return panel;
    }

    void Build()
    {
        Canvas canvas = RuntimeUI.CreateCanvas(transform, "SettingsCanvas", 220);

        Image dim = RuntimeUI.CreateImage(canvas.transform, "Dim",
            new Color(0.02f, 0.04f, 0.035f, 0.97f));
        RuntimeUI.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        Text title = RuntimeUI.CreateText(dim.transform, "Title", "PENGATURAN", 56,
            new Color(0.78f, 1f, 0.82f), TextAnchor.MiddleCenter);
        Center(title.rectTransform, new Vector2(800f, 90f), 260f);

        Option(dim.transform, "Language", 110f,
            () => "Bahasa: " + (GameSettings.English ? "English" : "Indonesia"),
            () => GameSettings.English = !GameSettings.English);

        Option(dim.transform, "Sensitivity", 10f,
            () => "Sensitivitas kamera: " + GameSettings.SensitivityNames[GameSettings.Sensitivity],
            () => GameSettings.Sensitivity =
                (GameSettings.Sensitivity + 1) % GameSettings.SensitivityNames.Length);

        Option(dim.transform, "Skin", -90f,
            () => "Skin semprotan: " + GameSettings.SkinNames[GameSettings.Skin],
            () => GameSettings.Skin = (GameSettings.Skin + 1) % GameSettings.SkinNames.Length);

        Button close = RuntimeUI.CreateButton(dim.transform, "CloseSettings", "TUTUP", 28,
            new Color(0.18f, 0.56f, 0.32f, 1f), Color.white);
        Center(close.GetComponent<RectTransform>(), new Vector2(400f, 78f), -230f);
        close.onClick.AddListener(() => Destroy(gameObject));
    }

    static void Option(Transform parent, string name, float y, Func<string> label, Action next)
    {
        Button button = RuntimeUI.CreateButton(parent, name, label(), 28,
            new Color(0.19f, 0.32f, 0.25f, 1f), Color.white);
        Center(button.GetComponent<RectTransform>(), new Vector2(640f, 78f), y);

        Text text = button.GetComponentInChildren<Text>();
        button.onClick.AddListener(() =>
        {
            next();
            text.text = label();
            GameSettings.Apply();
        });
    }

    static void Center(RectTransform rect, Vector2 size, float y)
    {
        Vector2 middle = new Vector2(0.5f, 0.5f);
        RuntimeUI.SetRect(rect, middle, middle, middle, size, new Vector2(0f, y));
    }
}
