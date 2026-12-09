using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [General] Kabut di dunia adalah polusi udara. Makin banyak pohon yang ditanam
/// player dan masih hidup, makin rendah densitas kabut dan makin hangat/cerah
/// pencahayaannya (Trilight ambient + directional light halus).
/// </summary>
[DisallowMultipleComponent]
public class PollutionFogController : MonoBehaviour
{
    [Header("Polusi")]
    public int targetTrees = 20;
    public float updateInterval = 0.5f;

    [Header("Override jumlah pohon (scene menu)")]
    [Tooltip("Kalau aktif, jumlah pohon dewasa diisi manual, bukan dari PestDefenseGame.")]
    public bool manualTreeCount;
    [Min(0)] public int manualCount;

    [Header("Kabut tebal (awal)")]
    public float pollutedDensity = 0.022f;
    public Color pollutedColor = new Color(0.45f, 0.45f, 0.40f, 1f);
    public float pollutedAmbient = 0.85f;

    [Header("Udara bersih (hutan penuh)")]
    public float clearDensity = 0f;
    public Color clearColor = new Color(0.66f, 0.74f, 0.72f, 1f);
    public float clearAmbient = 1.05f;

    [Header("Ambient Gradient (Trilight - halus, tidak datar)")]
    public Color pollutedSky = new Color(0.56f, 0.59f, 0.56f, 1f);
    public Color pollutedEquator = new Color(0.48f, 0.47f, 0.41f, 1f);
    public Color pollutedGround = new Color(0.28f, 0.25f, 0.21f, 1f);

    public Color clearSky = new Color(0.76f, 0.86f, 0.96f, 1f);
    public Color clearEquator = new Color(0.74f, 0.78f, 0.70f, 1f);
    public Color clearGround = new Color(0.38f, 0.36f, 0.30f, 1f);

    [Header("Cahaya matahari")]
    public Light sunLight;
    public Color pollutedSunColor = new Color(0.98f, 0.92f, 0.80f, 1f);
    public Color clearSunColor = new Color(1.00f, 0.96f, 0.88f, 1f);
    public float pollutedSunIntensity = 0.88f;
    public float clearSunIntensity = 1.32f;

    /// <summary>0 = polusi parah, 1 = hutan penuh.</summary>
    public float Progress { get; private set; }

    /// <summary>1 = siang cerah, mendekati 0 = gelap. Diatur WeatherSystem.</summary>
    [HideInInspector] public float daylight = 1f;

    float targetProgress;
    float nextCountUpdate;
    float lastAppliedProgress = -1f;
    float lastAppliedDaylight = -1f;

    void Start()
    {
        if (sunLight == null)
        {
            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional)
                {
                    sunLight = lights[i];
                    break;
                }
            }
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RefreshTarget();
        Progress = manualTreeCount ? targetProgress : 0f;
        Apply(Progress);
        nextCountUpdate = Time.time;
    }

    /// <summary>Dipakai scene menu: jumlah pohon diisi manual dan langsung diterapkan.</summary>
    public void SetManualTreeCount(int adults, int clearAtTrees)
    {
        manualTreeCount = true;
        manualCount = Mathf.Max(0, adults);
        targetTrees = Mathf.Max(1, clearAtTrees);
        RefreshTarget();
        Progress = targetProgress;
        Apply(Progress);
    }

    void RefreshTarget()
    {
        int adults = manualTreeCount
            ? manualCount
            : (PestDefenseGame.Instance != null ? PestDefenseGame.Instance.PlantedAlive : 0);
        targetProgress = Mathf.Clamp01(adults / (float)Mathf.Max(1, targetTrees));
    }

    void Update()
    {
        if (Time.time >= nextCountUpdate)
        {
            nextCountUpdate = Time.time + Mathf.Max(0.1f, updateInterval);
            RefreshTarget();
        }

        // Transisi kontinu tiap frame supaya perubahan cahaya & kabut mulus.
        Progress = Mathf.MoveTowards(Progress, targetProgress, Time.deltaTime * 0.18f);
        if (Mathf.Abs(Progress - lastAppliedProgress) > 0.0005f ||
            Mathf.Abs(daylight - lastAppliedDaylight) > 0.0005f)
        {
            Apply(Progress);
        }
    }

    void Apply(float t)
    {
        lastAppliedProgress = t;
        lastAppliedDaylight = daylight;
        float light = Mathf.Lerp(0.35f, 1f, daylight);

        float density = Mathf.Lerp(pollutedDensity, clearDensity, t);
        RenderSettings.fogDensity = density;
        if (RenderSettings.fog != (density > 0f)) RenderSettings.fog = density > 0f;
        RenderSettings.fogColor = Color.Lerp(pollutedColor, clearColor, t) * light;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientIntensity = Mathf.Lerp(pollutedAmbient, clearAmbient, t) * light;
        RenderSettings.ambientSkyColor = Color.Lerp(pollutedSky, clearSky, t) * light;
        RenderSettings.ambientEquatorColor = Color.Lerp(pollutedEquator, clearEquator, t) * light;
        RenderSettings.ambientGroundColor = Color.Lerp(pollutedGround, clearGround, t) * light;

        if (sunLight != null)
        {
            sunLight.color = Color.Lerp(pollutedSunColor, clearSunColor, t);
            sunLight.intensity = Mathf.Lerp(pollutedSunIntensity, clearSunIntensity, t) * light;
        }
    }
}
