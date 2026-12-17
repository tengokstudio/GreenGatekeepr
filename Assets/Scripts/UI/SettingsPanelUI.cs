using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Settings view authored in scene/prefab. No runtime layout construction.</summary>
[DisallowMultipleComponent]
public class SettingsPanelUI : MonoBehaviour
{
    [SerializeField] Button sensitivityButton;
    [SerializeField] Slider sfxSlider;
    [SerializeField] Slider bgmSlider;
    [SerializeField] Button closeButton;
    [SerializeField] TMP_Text sensitivityLabel;
    [SerializeField] TMP_Text sfxLabel;
    [SerializeField] TMP_Text bgmLabel;

    System.Action onClosed;
    bool volumeChanged;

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
        sensitivityButton.onClick.AddListener(() => Change(() => GameSettings.Sensitivity =
            (GameSettings.Sensitivity + 1) % GameSettings.SensitivityNames.Length));
        sfxSlider.onValueChanged.AddListener(value => SetVolume(true, value));
        bgmSlider.onValueChanged.AddListener(value => SetVolume(false, value));
        closeButton.onClick.AddListener(Close);
    }

    void OnEnable() => Refresh();

    void OnDisable()
    {
        if (!volumeChanged) return;
        PlayerPrefs.Save();
        volumeChanged = false;
    }

    void SetVolume(bool sfx, float value)
    {
        int percent = Mathf.RoundToInt(value);
        if (sfx) GameSettings.SfxVolume = percent;
        else GameSettings.BgmVolume = percent;
        volumeChanged = true;
        Refresh();
        AudioManager.ApplyVolumeSettings();
    }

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
        if (sensitivityLabel != null) sensitivityLabel.text = "Camera sensitivity: " + GameSettings.SensitivityNames[GameSettings.Sensitivity];
        sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
        bgmSlider.SetValueWithoutNotify(GameSettings.BgmVolume);
        sfxLabel.text = $"SFX Volume: {GameSettings.SfxVolume}%";
        bgmLabel.text = $"BGM Volume: {GameSettings.BgmVolume}%";
    }
}

/// <summary>
/// [General] Pengaturan pemain (PlayerPrefs): sensitivitas kamera dan volume audio.
/// </summary>
public static class GameSettings
{
    public static readonly string[] SensitivityNames = { "Low", "Normal", "High" };
    static readonly float[] SensitivityValues = { 0.11f, 0.18f, 0.29f };

    public static int Sensitivity
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("GG.Sensitivity", 1), 0, SensitivityValues.Length - 1);
        set => Save("GG.Sensitivity", value);
    }

    public static int SfxVolume
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("GG.SfxVolume", 100), 0, 100);
        set => PlayerPrefs.SetInt("GG.SfxVolume", Mathf.Clamp(value, 0, 100));
    }

    public static int BgmVolume
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("GG.BgmVolume", 100), 0, 100);
        set => PlayerPrefs.SetInt("GG.BgmVolume", Mathf.Clamp(value, 0, 100));
    }

    /// <summary>Terapkan ke objek scene yang sedang aktif (aman dipanggil di main menu).</summary>
    public static void Apply()
    {
        MobileCameraRig rig = Object.FindFirstObjectByType<MobileCameraRig>();
        if (rig != null) rig.lookSensitivity = SensitivityValues[Sensitivity];
    }

    static void Save(string key, int value)
    {
        PlayerPrefs.SetInt(key, value);
        PlayerPrefs.Save();
    }
}
