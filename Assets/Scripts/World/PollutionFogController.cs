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

    [Header("Kabut tebal (awal)")]
    public float pollutedDensity = 0.022f;
    public Color pollutedColor = new Color(0.45f, 0.45f, 0.40f, 1f);
    public float pollutedAmbient = 0.85f;

    [Header("Udara bersih (hutan penuh)")]
    public float clearDensity = 0.004f;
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
        Apply(0f);
        nextCountUpdate = Time.time;
    }

    void Update()
    {
        if (Time.time >= nextCountUpdate)
        {
            nextCountUpdate = Time.time + Mathf.Max(0.1f, updateInterval);
            int planted = CountLivingPlantedTrees();
            targetProgress = Mathf.Clamp01(planted / (float)Mathf.Max(1, targetTrees));
        }

        // Transisi kontinu tiap frame supaya perubahan cahaya & kabut mulus.
        Progress = Mathf.MoveTowards(Progress, targetProgress, Time.deltaTime * 0.18f);
        Apply(Progress);
    }

    static int CountLivingPlantedTrees()
    {
        PestDefenseGame game = PestDefenseGame.Instance;
        if (game == null) return 0;

        int count = 0;
        var trees = game.AllTrees;
        for (int i = 0; i < trees.Count; i++)
            if (trees[i] != null && trees[i].plantedByPlayer && trees[i].IsAlive &&
                !trees[i].rotten) count++;

        return count;
    }

    void Apply(float t)
    {
        float light = Mathf.Lerp(0.35f, 1f, daylight);

        float density = Mathf.Lerp(pollutedDensity, clearDensity, t);
        RenderSettings.fogDensity = density;
        if (RenderSettings.fogMode == FogMode.Linear)
        {
            // Approximate the old Exp2 curve's 10% and 90% fog distances.
            // Linear avoids white speckles on the mobile URP fog path.
            float distanceScale = 1f / Mathf.Max(0.00001f, density);
            RenderSettings.fogEndDistance = 1.52f * distanceScale;
            RenderSettings.fogStartDistance = 0.325f * distanceScale;
        }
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
