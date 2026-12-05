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
