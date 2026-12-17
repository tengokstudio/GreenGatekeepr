using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [Audio] Lightweight cozy SFX manager auto-loaded across scenes.
/// Loads clips lazily from Resources/Audio/SFX/ and Resources/MenuWoodTap.
/// Uses a small round-robin AudioSource pool so pitched one-shots never warp each other.
/// </summary>
[DisallowMultipleComponent]
public class AudioManager : MonoBehaviour
{
    public const string PanelOpen = "SFX_UI_PanelOpen";
    public const string PanelClose = "SFX_UI_PanelClose";
    public const string DialogueType = "SFX_Dialogue_Type";
    public const string Error = "SFX_UI_Error";

    public const string TreePlant = "SFX_Tree_Plant";
    public const string TreeWater = "SFX_Tree_Water";
    public const string TreeFertilize = "SFX_Tree_Fertilize";
    public const string TreeGrow = "SFX_Tree_Grow";
    public const string TreeChop = "SFX_Tree_Chop";
    public const string LampPlace = "SFX_Lamp_Place";
    public const string PondRefill = "SFX_Pond_Refill";

    public const string SprayShoot = "SFX_Spray_Shoot";
    public const string SprayReload = "SFX_Spray_Reload";
    public const string PestHit = "SFX_Pest_Hit";
    public const string PestDie = "SFX_Pest_Die";
    public const string PestBite = "SFX_Pest_Bite";
    public const string PestWarning = "SFX_Pest_Warning";

    public const string PickupItem = "SFX_Pickup_Item";
    public const string ShopCoin = "SFX_Shop_Coin";
    public const string CompostAdd = "SFX_Compost_Add";
    public const string CompostReady = "SFX_Compost_Ready";

    public const string FootstepGrass = "SFX_Footstep_Grass";
    public const string RainLoop = "SFX_Rain_Loop";
    public const string DayTransition = "SFX_Day_Transition";
    public const string Victory = "SFX_Victory";
    public const string GameOver = "SFX_GameOver";

    const int PoolSize = 5;
    const float RainTargetVolume = 0.28f;
    const float RainFadeSpeed = 0.45f;
    const float MusicVolume = 0.35f;
    const float AmbienceVolume = 0.22f;

    static AudioManager instance;

    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    AudioSource[] pool;
    int poolIndex;
    AudioSource rainSource;
    AudioSource musicSource;
    AudioSource ambienceSource;
    float rainLevel;
    float sfxGain;
    bool backgroundPaused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        Ensure();
    }

    static AudioManager Ensure()
    {
        if (instance != null) return instance;
        var go = new GameObject("AudioManager");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AudioManager>();
        return instance;
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);

        pool = new AudioSource[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            pool[i] = src;
        }

        rainSource = gameObject.AddComponent<AudioSource>();
        rainSource.playOnAwake = false;
        rainSource.loop = true;
        rainSource.spatialBlend = 0f;
        rainSource.volume = 0f;

        musicSource = CreateBackgroundSource();
        ambienceSource = CreateBackgroundSource();
        ApplyVolumeSettings();

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this) instance = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        lastPlayed.Clear();
        if (rainSource != null)
        {
            rainSource.Stop();
            rainLevel = 0f;
            rainSource.volume = 0f;
        }
    }

    void Update()
    {
        UpdateRainLoop();
    }

    AudioSource CreateBackgroundSource()
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        return source;
    }

    void LateUpdate()
    {
        string scene = SceneManager.GetActiveScene().name;
        bool gameplay = scene == SaveSystem.SceneName;
        bool dialogueOpen = DialogueBoxUI.IsOpen;
        SyncBackgroundLoop(musicSource, "Audio/BGM/gatekeeper", gameplay || scene == SaveSystem.MenuSceneName, dialogueOpen);
        SyncBackgroundLoop(ambienceSource, "Audio/BGM/ambience", gameplay, dialogueOpen);
        backgroundPaused = dialogueOpen;
    }

    void SyncBackgroundLoop(AudioSource source, string path, bool wanted, bool dialogueOpen)
    {
        if (!wanted)
        {
            if (source.clip == null) return;
            source.Stop();
            source.clip = null;
            return;
        }

        if (dialogueOpen)
        {
            if (!backgroundPaused && source.clip != null) source.Pause();
            return;
        }

        if (source.clip == null)
        {
            if (!clips.TryGetValue(path, out AudioClip clip))
            {
                clip = Resources.Load<AudioClip>(path);
                clips[path] = clip;
            }
            if (clip == null) return;
            source.clip = clip;
            source.Play();
        }
        else if (backgroundPaused)
        {
            source.UnPause();
        }
    }

    void UpdateRainLoop()
    {
        if (rainSource == null) return;

        bool raining = WeatherSystem.Instance != null && WeatherSystem.Instance.IsRaining;
        float target = raining ? RainTargetVolume : 0f;

        if (raining && !rainSource.isPlaying)
        {
            AudioClip clip = LoadClip(RainLoop);
            if (clip != null)
            {
                rainSource.clip = clip;
                rainSource.Play();
            }
        }

        if (!rainSource.isPlaying && target <= 0f) return;

        rainLevel = Mathf.MoveTowards(rainLevel, target, RainFadeSpeed * Time.unscaledDeltaTime);
        rainSource.volume = rainLevel * sfxGain;
        if (!raining && rainLevel <= 0.001f && rainSource.isPlaying)
            rainSource.Stop();
    }

    AudioClip LoadClip(string clipName)
    {
        if (string.IsNullOrEmpty(clipName)) return null;
        if (clips.TryGetValue(clipName, out AudioClip cached)) return cached;

        AudioClip loaded = Resources.Load<AudioClip>("Audio/SFX/" + clipName);
        if (loaded == null) loaded = Resources.Load<AudioClip>(clipName);
        clips[clipName] = loaded;
        return loaded;
    }

    void PlayInternal(string clipName, float volume, float pitchJitter, float minInterval)
    {
        if (string.IsNullOrEmpty(clipName) || pool == null || pool.Length == 0) return;

        float now = Time.unscaledTime;
        if (minInterval > 0f && lastPlayed.TryGetValue(clipName, out float prev) && now - prev < minInterval)
            return;

        AudioClip clip = LoadClip(clipName);
        if (clip == null) return;

        lastPlayed[clipName] = now;

        AudioSource src = pool[poolIndex];
        poolIndex = (poolIndex + 1) % pool.Length;
        src.pitch = pitchJitter > 0f ? 1f + Random.Range(-pitchJitter, pitchJitter) : 1f;
        src.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    // ------------------------------------------------------------------
    // Public static API
    // ------------------------------------------------------------------
    public static void ApplyVolumeSettings()
    {
        if (instance == null) return;
        float bgmGain = GameSettings.BgmVolume / 100f;
        instance.sfxGain = GameSettings.SfxVolume / 100f;
        foreach (AudioSource source in instance.pool)
            source.volume = instance.sfxGain;
        instance.rainSource.volume = instance.rainLevel * instance.sfxGain;
        instance.musicSource.volume = MusicVolume * bgmGain;
        instance.ambienceSource.volume = AmbienceVolume * bgmGain;
    }

    public static void Play(string clipName, float volume = 0.85f, float pitchJitter = 0.06f, float minInterval = 0.05f)
    {
        Ensure().PlayInternal(clipName, volume, pitchJitter, minInterval);
    }

    public static void PlayTap(float volume = 0.65f) => Play("MenuWoodTap", volume, 0.05f, 0.04f);
    public static void PlayPanelOpen() => Play(PanelOpen, 0.72f, 0.04f, 0.08f);
    public static void PlayPanelClose() => Play(PanelClose, 0.68f, 0.04f, 0.08f);
    public static void PlayError() => Play(Error, 0.75f, 0.04f, 0.12f);
}
