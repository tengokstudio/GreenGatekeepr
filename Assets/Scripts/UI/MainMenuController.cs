using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// [UI] Logika Main Menu. Semua elemen UI (Canvas, TMP, tombol) sudah
/// tersusun di scene; komponen ini hanya mengurus aksi tombol, status save,
/// dan audio latar.
/// </summary>
[DisallowMultipleComponent]
public class MainMenuController : MonoBehaviour
{
    [Header("Scene UI")]
    [SerializeField] TMP_Text descriptionText;
    [SerializeField] TMP_Text saveInfoText;
    [SerializeField] TMP_Text continueLabel;
    [SerializeField] Button newGameButton;
    [SerializeField] Button continueButton;
    [SerializeField] Button settingsButton;
    [SerializeField] Button quitButton;
    [SerializeField] Canvas overwriteSaveCanvas;
    [SerializeField] Button cancelOverwriteButton;
    [SerializeField] Button confirmOverwriteButton;
    [SerializeField] string emptySaveText = "Belum ada progress tersimpan.";
    [SerializeField, TextArea(2, 3)] string description = "Tanam {0} pohon dalam 5 hari.\nBersihkan polusi, lawan hama.";

    [Header("Button Audio")]
    [SerializeField] AudioClip tapSound;
    [SerializeField, Range(0f, 1f)] float tapVolume = 0.5f;

    [Header("Forest Ambience")]
    [SerializeField] AudioClip forestMusic;
    [SerializeField, Range(0f, 1f)] float musicVolume = 0.32f;
    [SerializeField] AudioClip forestAmbience;
    [SerializeField, Range(0f, 1f)] float ambienceVolume = 0.16f;
    [SerializeField] AudioClip fogSound;
    [SerializeField, Range(0f, 1f)] float fogVolume = 0.31f;

    AudioSource buttonAudio, musicAudio, ambienceAudio;
    float backgroundGain;
    float uncoveredGain = 1f;
    bool actionPending;
    bool quitting;

    static readonly Color Ink = new Color32(24, 49, 31, 255);

    void Awake()
    {
        if (Application.isMobilePlatform)
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
        }
        Time.timeScale = 1f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        buttonAudio = gameObject.AddComponent<AudioSource>();
        buttonAudio.playOnAwake = false;
        buttonAudio.spatialBlend = 0f;
        if (tapSound == null) tapSound = Resources.Load<AudioClip>("MenuWoodTap");

        Wire(newGameButton, RequestNewGame);
        Wire(continueButton, ContinueGame);
        Wire(settingsButton, OpenSettings);
        Wire(quitButton, QuitGame);
        if (cancelOverwriteButton != null) cancelOverwriteButton.onClick.AddListener(CancelOverwrite);
        if (confirmOverwriteButton != null) confirmOverwriteButton.onClick.AddListener(ConfirmOverwrite);
    }

    void Start()
    {
        if (descriptionText != null)
            descriptionText.text = string.Format(description, GameLevel.Active.targetTrees);

        musicAudio = PlayLoop(forestMusic, musicVolume);
        ambienceAudio = PlayLoop(forestAmbience, ambienceVolume);
        RefreshSaveState();
    }

    void OnEnable()
    {
        RefreshSaveState();
    }

    void Wire(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null) return;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            if (actionPending || quitting || MenuFogTransition.IsRunning ||
                (overwriteSaveCanvas != null && overwriteSaveCanvas.isActiveAndEnabled)) return;
            if (!button.IsInteractable()) return;

            actionPending = true;
            MenuButtonPress press = button.GetComponent<MenuButtonPress>();
            if (press != null) press.Confirm();
            if (tapSound != null) buttonAudio.PlayOneShot(tapSound, tapVolume * GameSettings.SfxVolume / 100f);
            StartCoroutine(CompletePress(action));
        });
    }

    IEnumerator CompletePress(UnityEngine.Events.UnityAction action)
    {
        yield return new WaitForSecondsRealtime(0.12f);
        action.Invoke();
        actionPending = false;
    }

    public void RefreshSaveState()
    {
        bool hasSave = SaveSystem.HasSave;
        if (saveInfoText != null)
            saveInfoText.text = hasSave ? SaveSystem.DescribeSave() : emptySaveText;
        if (continueButton != null)
            continueButton.interactable = hasSave;
        if (continueLabel != null)
            continueLabel.color = Color.white;
    }

    void RequestNewGame()
    {
        if (!SaveSystem.HasSave)
        {
            StartNewGame();
            return;
        }

        if (overwriteSaveCanvas == null || cancelOverwriteButton == null || confirmOverwriteButton == null)
        {
            Debug.LogError("Missing overwrite save confirmation card.", this);
            return;
        }

        overwriteSaveCanvas.gameObject.SetActive(true);
        if (EventSystem.current != null) cancelOverwriteButton.Select();
    }

    void CancelOverwrite()
    {
        overwriteSaveCanvas.gameObject.SetActive(false);
        if (EventSystem.current != null && newGameButton != null) newGameButton.Select();
    }

    void ConfirmOverwrite()
    {
        if (actionPending || MenuFogTransition.IsRunning ||
            overwriteSaveCanvas == null || !overwriteSaveCanvas.isActiveAndEnabled) return;

        overwriteSaveCanvas.gameObject.SetActive(false);
        StartNewGame();
    }

    void StartNewGame()
    {
        Time.timeScale = 1f;
        MenuFogTransition.EnterGame(false, fogSound, fogVolume, SetFogAmount);
    }

    void ContinueGame()
    {
        if (!SaveSystem.HasSave) return;

        Time.timeScale = 1f;
        MenuFogTransition.EnterGame(true, fogSound, fogVolume, SetFogAmount);
    }

    void OpenSettings()
    {
        SettingsPanelUI.Open(transform);
    }

    void QuitGame()
    {
        quitting = true;
        StartCoroutine(QuitAfterFade());
    }

    IEnumerator QuitAfterFade()
    {
        yield return new WaitUntil(() => backgroundGain == 0f);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    AudioSource PlayLoop(AudioClip clip, float volume)
    {
        if (clip == null) return null;

        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = true;
        source.clip = clip;
        source.volume = 0f;
        source.Play();
        return source;
    }

    void Update()
    {
        float target = quitting ? 0f : 1f;
        backgroundGain = Mathf.MoveTowards(backgroundGain, target,
            Time.unscaledDeltaTime * (quitting ? 4f : 1.6f));
        ApplyBackgroundGain();
    }

    void ApplyBackgroundGain()
    {
        if (musicAudio == null && ambienceAudio == null) return;
        float gain = backgroundGain * uncoveredGain * GameSettings.BgmVolume / 100f;
        if (musicAudio != null) musicAudio.volume = musicVolume * gain;
        if (ambienceAudio != null) ambienceAudio.volume = ambienceVolume * gain;
    }

    void SetFogAmount(float amount)
    {
        uncoveredGain = 1f - amount;
        ApplyBackgroundGain();
    }
}
