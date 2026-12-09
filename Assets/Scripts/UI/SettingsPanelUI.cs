using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Settings view authored in scene/prefab. No runtime layout construction.</summary>
[DisallowMultipleComponent]
public class SettingsPanelUI : MonoBehaviour
{
    [SerializeField] Button languageButton;
    [SerializeField] Button sensitivityButton;
    [SerializeField] Button skinButton;
    [SerializeField] Button closeButton;
    [SerializeField] TMP_Text languageLabel;
    [SerializeField] TMP_Text sensitivityLabel;
    [SerializeField] TMP_Text skinLabel;

    System.Action onClosed;

    public static SettingsPanelUI Open(Transform parent, System.Action onClosed = null)
    {
        var scene = parent != null ? parent.gameObject.scene : UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
        {
            var view = root.GetComponentInChildren<SettingsPanelUI>(true);
            if (view == null) continue;
            view.onClosed = onClosed;
            view.gameObject.SetActive(true);
            view.Refresh();
            AudioManager.PlayPanelOpen();
            return view;
        }
        var prefab = Resources.Load<SettingsPanelUI>("UI/SettingsPanel");
        if (prefab == null) { Debug.LogError("SettingsPanel prefab belum tersedia."); return null; }
        var instance = Instantiate(prefab, parent, false);
        instance.onClosed = onClosed;
        instance.gameObject.SetActive(true);
        instance.Refresh();
        AudioManager.PlayPanelOpen();
        return instance;
    }

    void Awake()
    {
        languageButton.onClick.AddListener(() => Change(() => GameSettings.English = !GameSettings.English));
        sensitivityButton.onClick.AddListener(() => Change(() => GameSettings.Sensitivity =
            (GameSettings.Sensitivity + 1) % GameSettings.SensitivityNames.Length));
        skinButton.onClick.AddListener(() => Change(() => GameSettings.Skin =
            (GameSettings.Skin + 1) % GameSettings.SkinNames.Length));
        closeButton.onClick.AddListener(Close);
    }

    void OnEnable() => Refresh();

    void Change(System.Action action)
    {
        AudioManager.PlayTap();
        action();
        Refresh();
        GameSettings.Apply();
    }

    public void Close()
    {
        AudioManager.PlayPanelClose();
        gameObject.SetActive(false);
        var callback = onClosed;
        onClosed = null;
        callback?.Invoke();
    }

    void Refresh()
    {
        if (languageLabel != null) languageLabel.text = "Bahasa: " + (GameSettings.English ? "English" : "Indonesia");
        if (sensitivityLabel != null) sensitivityLabel.text = "Sensitivitas kamera: " + GameSettings.SensitivityNames[GameSettings.Sensitivity];
        if (skinLabel != null) skinLabel.text = "Skin semprotan: " + GameSettings.SkinNames[GameSettings.Skin];
    }
}

/// <summary>
/// [General] Pengaturan pemain (PlayerPrefs): bahasa, sensitivitas kamera, skin alat.
/// </summary>
public static class GameSettings
{
    public static readonly string[] SensitivityNames = { "Rendah", "Normal", "Tinggi" };
    static readonly float[] SensitivityValues = { 0.11f, 0.18f, 0.29f };

    public static readonly string[] SkinNames = { "Asli", "Hijau", "Emas", "Biru" };
    public static readonly Color[] SkinColors =
    {
        Color.white,
        new Color(0.45f, 1f, 0.5f),
        new Color(1f, 0.8f, 0.2f),
        new Color(0.4f, 0.65f, 1f)
    };

    public static bool English
    {
        get => PlayerPrefs.GetInt("GG.English", 1) == 1;
        set
        {
            Save("GG.English", value ? 1 : 0);
            Localization.MarkDirty();
        }
    }

    public static int Sensitivity
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("GG.Sensitivity", 1), 0, SensitivityValues.Length - 1);
        set => Save("GG.Sensitivity", value);
    }

    public static int Skin
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("GG.Skin", 0), 0, SkinNames.Length - 1);
        set => Save("GG.Skin", value);
    }

    /// <summary>Terapkan ke objek scene yang sedang aktif (aman dipanggil di main menu).</summary>
    public static void Apply()
    {
        MobileCameraRig rig = Object.FindFirstObjectByType<MobileCameraRig>();
        if (rig != null) rig.lookSensitivity = SensitivityValues[Sensitivity];

        SprayWeapon weapon = Object.FindFirstObjectByType<SprayWeapon>(FindObjectsInactive.Include);
        if (weapon != null) weapon.ApplySkin();
    }

    static void Save(string key, int value)
    {
        PlayerPrefs.SetInt(key, value);
        PlayerPrefs.Save();
    }
}
