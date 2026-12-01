using UnityEngine;

/// <summary>
/// [General] Level peta. Pulaunya sama; target, tekanan hama, dan luas area gelap
/// naik tiap level. Level terpilih disimpan di PlayerPrefs dan ikut save.
/// </summary>
public static class GameLevel
{
    public struct Level
    {
        public string name;
        public int targetTrees;
        public float spawnInterval;
        public int maxAlive;
        public float darkScale;

        public Level(string name, int targetTrees, float spawnInterval, int maxAlive, float darkScale)
        {
            this.name = name;
            this.targetTrees = targetTrees;
            this.spawnInterval = spawnInterval;
            this.maxAlive = maxAlive;
            this.darkScale = darkScale;
        }
    }

    public static readonly Level[] All =
    {
        new Level("Pulau Awal", 100, 12f, 4, 1f),
        new Level("Pulau Berkabut", 150, 9f, 5, 1.2f),
        new Level("Pulau Gelap", 200, 7f, 6, 1.45f)
    };

    const string Key = "GG.Level";

    /// <summary>Indeks level (0 = pertama).</summary>
    public static int Current
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, All.Length - 1);
        set => PlayerPrefs.SetInt(Key, Mathf.Clamp(value, 0, All.Length - 1));
    }

    public static Level Active => All[Current];

    /// <summary>Level run yang sedang dimainkan (yang ditulis ke save).</summary>
    public static int Playing { get; private set; }

    /// <summary>Terapkan ke scene permainan. Dipanggil GameFlowManager.Start.</summary>
    public static void Apply(DayCycleManager day, DarkZones dark)
    {
        Playing = Current;
        Level level = Active;

        if (day != null) day.targetTrees = level.targetTrees;

        PollutionFogController fog = Object.FindFirstObjectByType<PollutionFogController>();
        if (fog != null) fog.targetTrees = level.targetTrees;

        foreach (PestSpawner spawner in Object.FindObjectsByType<PestSpawner>(FindObjectsSortMode.None))
        {
            spawner.spawnInterval = level.spawnInterval;
            spawner.maxAlive = level.maxAlive;
        }

        if (dark == null) return;
        for (int i = 0; i < dark.zones.Length; i++)
            dark.zones[i].radius *= level.darkScale;
    }
}
