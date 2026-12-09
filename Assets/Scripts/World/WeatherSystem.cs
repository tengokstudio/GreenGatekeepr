using UnityEngine;

/// <summary>
/// [World] Cuaca dinamis: malam mengikuti jam in-game, dan satu kali hujan tiap
/// hari yang menyiram pohon secara otomatis.
/// Dipasang otomatis oleh <see cref="GameFlowManager"/>.
/// </summary>
[DisallowMultipleComponent]
public class WeatherSystem : MonoBehaviour
{
    public static WeatherSystem Instance { get; private set; }

    [Header("Hujan")]
    public float rainDuration = 35f;
    [Tooltip("Hujan mulai di antara dua titik hari ini (0 = pagi, 1 = akhir hari).")]
    public Vector2 rainWindow = new Vector2(0.15f, 0.7f);

    PollutionFogController fog;
    Transform player;
    ParticleSystem rain;
    Material sky;
    Material originalSky;
    Material rainMaterial;
    float skyExposure = 1f;
    float rainLeft;
    float rainAt;
    float nextWatering;
    int plannedDay = -1;

    public bool IsRaining => rainLeft > 0f;

    /// <summary>0 = malam, 1 = siang. Jam 05-07 fajar, 18-21 senja -> malam menjelang 10 PM.</summary>
    public static float DaylightAt(float hour)
    {
        if (hour < 12f) return Mathf.Clamp01((hour - 5f) / 2f);
        return Mathf.Clamp01((21f - hour) / 3f);
    }

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        fog = FindFirstObjectByType<PollutionFogController>();
        GameObject playerObject = GameObject.FindWithTag("Player");
        if (playerObject != null) player = playerObject.transform;

        originalSky = RenderSettings.skybox;
        if (originalSky != null && originalSky.HasProperty("_Exposure"))
        {
            // Salinan, supaya aset material skybox tidak ikut berubah.
            sky = new Material(originalSky);
            skyExposure = sky.GetFloat("_Exposure");
            RenderSettings.skybox = sky;
        }

        CreateRain();
    }

    void OnDestroy()
    {
        if (sky != null && RenderSettings.skybox == sky) RenderSettings.skybox = originalSky;
        if (sky != null) Destroy(sky);
        if (rainMaterial != null) Destroy(rainMaterial);
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        DayCycleManager day = DayCycleManager.Instance;
        if (day == null) return;

        if (day.currentDay != plannedDay)
        {
            plannedDay = day.currentDay;
            rainAt = Random.Range(rainWindow.x, rainWindow.y);
            // Save yang dimuat setelah jam hujan: lewati hujan hari ini.
            if (day.DayProgress > rainAt) rainAt = float.MaxValue;
        }

        if (day.DayProgress >= rainAt)
        {
            rainAt = float.MaxValue;
            StartRain(rainDuration);
        }

        bool paused = (PestDefenseGame.Instance != null && PestDefenseGame.Instance.EditMode) || day.IsTransitioning;
        if (IsRaining && !paused) TickRain();

        float hour = day.CurrentHour;
        float light = DaylightAt(hour) * (IsRaining ? 0.7f : 1f);

        if (fog != null) fog.daylight = light;
        if (sky != null) sky.SetFloat("_Exposure", skyExposure * Mathf.Lerp(0.2f, 1f, light));

        if (rain != null && player != null)
            rain.transform.position = player.position + Vector3.up * 14f;
    }

    public void StartRain(float seconds)
    {
        rainLeft = Mathf.Max(0f, seconds);
        nextWatering = 0f;
        if (rain != null) rain.Play();

        if (TreeEditController.Instance != null)
            TreeEditController.Instance.ShowHint("Hujan turun! Pohon tersiram otomatis.", 3f);
    }

    void TickRain()
    {
        rainLeft -= Time.deltaTime;
        nextWatering -= Time.deltaTime;

        if (nextWatering <= 0f)
        {
            nextWatering = 1f;
            if (PestDefenseGame.Instance != null)
            {
                var trees = PestDefenseGame.Instance.AllTrees;
                for (int i = 0; i < trees.Count; i++)
                {
                    if (trees[i] != null && trees[i].TryGetComponent<TreeGrowth>(out var tg))
                        tg.WaterByRain();
                }
            }
            else
            {
                foreach (TreeGrowth tree in FindObjectsByType<TreeGrowth>(FindObjectsSortMode.None))
                    tree.WaterByRain();
            }
        }

        if (rainLeft <= 0f && rain != null) rain.Stop();
    }

    void CreateRain()
    {
        GameObject drops = new GameObject("Rain");
        drops.transform.SetParent(transform, false);

        rain = drops.AddComponent<ParticleSystem>();
        rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = rain.main;
        main.startLifetime = 1f;
        main.startSpeed = 0f;
        main.startSize = 0.05f;
        main.maxParticles = 900;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = rain.emission;
        emission.rateOverTime = 800f;

        ParticleSystem.ShapeModule shape = rain.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(34f, 0.5f, 34f);

        ParticleSystem.VelocityOverLifetimeModule velocity = rain.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = 0f;
        velocity.y = -17f;
        velocity.z = 0f;

        ParticleSystemRenderer view = drops.GetComponent<ParticleSystemRenderer>();
        view.renderMode = ParticleSystemRenderMode.Stretch;
        view.lengthScale = 9f;
        rainMaterial = GridOverlay.CreateMaterial(new Color(0.65f, 0.78f, 1f, 0.55f));
        view.sharedMaterial = rainMaterial;
    }
}
