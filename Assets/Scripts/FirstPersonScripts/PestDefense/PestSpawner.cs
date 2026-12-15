using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>Satu jenis hama: statistik, ukuran, warna, dan jumlah bangkai yang didapat.</summary>
[System.Serializable]
public class PestVariant
{
    public string name;
    [Tooltip("Hari pertama jenis ini bisa muncul.")]
    public int fromDay;
    public float weight;
    public float health;
    public float speed;
    public float damage;
    public float scale;
    public int loot;
    public Color tint;

    public PestVariant() { }

    public PestVariant(string name, int fromDay, float weight, float health, float speed,
        float damage, float scale, int loot, Color tint)
    {
        this.name = name;
        this.fromDay = fromDay;
        this.weight = weight;
        this.health = health;
        this.speed = speed;
        this.damage = damage;
        this.scale = scale;
        this.loot = loot;
        this.tint = tint;
    }
}

/// <summary>
/// [World] Sarang hama dengan jadwal per hari:
///  - Sebelum <see cref="activeFromDay"/>: diam.
///  - Hari aktif: peringatan <see cref="warningDuration"/> detik (sarang menyala),
///    lalu gelombang spawn selama <see cref="spawnDuration"/> detik.
///  - Hama hidup hilang sendiri setelah <see cref="pestLifetime"/> detik.
/// Timer ikut pause saat edit mode isometric dan saat panel akhir (Time.timeScale = 0).
/// </summary>
[DisallowMultipleComponent]
public class PestSpawner : MonoBehaviour
{
    public enum Phase
    {
        Inactive,
        Warning,
        Spawning,
        Done
    }

    [Header("References")]
    public GameObject pestPrefab;
    public Transform pestParent;
    public PestDefenseGame game;

    [Header("Placement Grid")]
    [SerializeField] internal Vector2Int footprintCells = new Vector2Int(4, 4);

    [Header("Jadwal Hari")]
    [Tooltip("Hari pertama sarang ini aktif. 0 = aktif sejak hari 1.")]
    public int activeFromDay = 1;

    [Tooltip("Lama peringatan sebelum hama pertama muncul (detik).")]
    public float warningDuration = 10f;

    [Tooltip("Lama gelombang spawn dalam satu hari (detik).")]
    public float spawnDuration = 90f;

    [Header("Timing")]
    [Tooltip("Jeda sebelum hama pertama muncul setelah peringatan (detik).")]
    public float firstSpawnDelay = 0.5f;

    [Tooltip("Jarak antar spawn (detik).")]
    public float spawnInterval = 12f;

    [Header("Batas")]
    [Tooltip("Maksimum hama hidup dari sarang ini. Spawn ditahan kalau sudah penuh.")]
    public int maxAlive = 4;

    [Tooltip("Hama hidup menghilang setelah umur ini (detik).")]
    public float pestLifetime = 90f;

    [Header("Placement")]
    [Tooltip("Hama muncul di dalam radius ini dari sarang (meter).")]
    public float spawnRadius = 1.6f;

    [Header("Variasi Hama")]
    public PestVariant[] variants =
    {
        new PestVariant("Medium", 1, 0.6f, 100f, 3.5f, 3f, 1f, 1, Color.white),
        new PestVariant("Small", 3, 0.25f, 75f, 5.5f, 2f, 0.75f, 1, new Color(1f, 0.85f, 0.35f)),
        new PestVariant("Large", 4, 0.15f, 125f, 2.2f, 7f, 1.6f, 2, new Color(0.65f, 0.45f, 1f))
    };

    [Header("Events")]
    public PestSpawnedEvent onSpawned;

    /// <summary>Acak berbobot di antara varian yang sudah terbuka pada hari itu.</summary>
    public PestVariant PickVariant(int day, float roll01)
    {
        float total = 0f;
        for (int i = 0; i < variants.Length; i++)
            if (day >= variants[i].fromDay) total += variants[i].weight;

        float roll = roll01 * total;
        PestVariant picked = null;
        for (int i = 0; i < variants.Length; i++)
        {
            if (day < variants[i].fromDay) continue;

            picked = variants[i];
            roll -= picked.weight;
            if (roll <= 0f) break;
        }

        return picked;
    }

    [System.Serializable]
    public class PestSpawnedEvent : UnityEvent<PestEnemy> { }

    [Header("State (jangan diubah manual)")]
    public Phase phase = Phase.Inactive;
    public float phaseTimer;
    public int observedDay = -1;

    float nextSpawnTimer;
    int spawnedCount;
    readonly List<PestEnemy> alivePests = new List<PestEnemy>();

    public bool WarningActive => phase == Phase.Warning;
    public bool SpawningActive => phase == Phase.Spawning;
    public bool IsActiveToday => phase == Phase.Warning || phase == Phase.Spawning;
    public float WarningSecondsLeft => phase == Phase.Warning ? Mathf.Max(0f, warningDuration - phaseTimer) : 0f;
    public float SpawningSecondsLeft => phase == Phase.Spawning ? Mathf.Max(0f, spawnDuration - phaseTimer) : 0f;
    public int SpawnedCount => spawnedCount;

    public string SaveId => transform.parent != null ? transform.parent.name + "/" + name : name;

    public NestSave Capture(int day)
    {
        bool sameDay = observedDay == day;
        NestSave save = new NestSave
        {
            id = SaveId,
            phase = sameDay ? phase : InitialPhase(day),
            phaseTimer = sameDay ? phaseTimer : 0f,
            nextSpawnTimer = sameDay ? nextSpawnTimer : 0f,
            spawnedCount = spawnedCount
        };
        foreach (PestEnemy pest in alivePests)
            if (pest != null && pest.IsAlive)
                save.pests.Add(pest.Capture());
        return save;
    }

    public void Restore(int day, float elapsed, NestSave save)
    {
        observedDay = day;
        if (save == null)
        {
            // shortcut: legacy saves only have the day clock; elapsed spawn slots cannot be recovered.
            BeginDay(day);
            if (phase == Phase.Inactive) return;
            if (elapsed < warningDuration)
            {
                phaseTimer = elapsed;
                return;
            }
            phaseTimer = elapsed - warningDuration;
            phase = phaseTimer < spawnDuration ? Phase.Spawning : Phase.Done;
            float first = Mathf.Max(0.05f, firstSpawnDelay);
            float interval = Mathf.Max(0.5f, spawnInterval);
            nextSpawnTimer = phaseTimer < first
                ? first - phaseTimer
                : interval - Mathf.Repeat(phaseTimer - first, interval);
            return;
        }

        phase = save.phase;
        phaseTimer = save.phaseTimer;
        nextSpawnTimer = save.nextSpawnTimer;
        spawnedCount = save.spawnedCount;
        if (save.pests == null) return;
        for (int i = 0; i < save.pests.Count; i++)
        {
            PestSave state = save.pests[i];
            if (state == null || pestPrefab == null) continue;
            PestEnemy pest = Instantiate(pestPrefab, state.position, state.rotation, pestParent)
                .GetComponent<PestEnemy>();
            if (pest == null) continue;
            pest.name = name + "_RestoredPest_" + (i + 1);
            pest.maxLifetime = Mathf.Max(0f, pestLifetime);
            if (state.variantIndex >= 0 && state.variantIndex < variants.Length)
                pest.ApplyVariant(variants[state.variantIndex], state.variantIndex);
            pest.Initialize(game);
            pest.Restore(state);
            alivePests.Add(pest);
        }
    }

    /// <summary>Jumlah hama yang masih hidup (mayat tidak dihitung).</summary>
    public int AliveCount
    {
        get
        {
            for (int i = alivePests.Count - 1; i >= 0; i--)
            {
                PestEnemy pest = alivePests[i];
                if (pest == null || !pest.IsAlive) alivePests.RemoveAt(i);
            }

            return alivePests.Count;
        }
    }

    void Start()
    {
        if (game == null) game = PestDefenseGame.Instance;
        if (pestParent == null)
        {
            GameObject parent = GameObject.Find("Pests");
            if (parent != null) pestParent = parent.transform;
        }

        if (!SaveSystem.PendingLoad)
            BeginDay(DayCycleManager.Instance != null ? DayCycleManager.Instance.currentDay : 1);
    }

    void Update()
    {
        if (game == null) game = PestDefenseGame.Instance;

        // Edit mode mem-pause hama, jadi jadwal sarang juga pause.
        if (SaveSystem.PendingLoad || (game != null && game.EditMode)) return;

        int day = DayCycleManager.Instance != null ? DayCycleManager.Instance.currentDay : observedDay;
        if (day != observedDay) BeginDay(day);

        float delta = Time.deltaTime;
        if (delta <= 0f) return;

        if (phase == Phase.Warning)
        {
            phaseTimer += delta;
            if (phaseTimer >= warningDuration)
                BeginSpawning();
            return;
        }

        if (phase != Phase.Spawning) return;

        phaseTimer += delta;
        if (phaseTimer >= spawnDuration)
        {
            phase = Phase.Done;
            Debug.Log("[PestSpawner] " + name + " selesai gelombang hari " + day +
                      " (total " + spawnedCount + " hama).");
            return;
        }

        if (game != null && game.AllTreesDestroyed) return;

        nextSpawnTimer -= delta;
        if (nextSpawnTimer > 0f) return;
        if (maxAlive > 0 && AliveCount >= maxAlive) return;

        SpawnPest();
        nextSpawnTimer = Mathf.Max(0.5f, spawnInterval);
    }

    void BeginDay(int day)
    {
        observedDay = day;
        phaseTimer = 0f;
        nextSpawnTimer = 0f;
        phase = InitialPhase(day);
        if (phase == Phase.Inactive) return;
        Debug.Log("[PestSpawner] " + name + " mulai peringatan hama (hari " + day +
                  ", spawn dalam " + warningDuration + " detik).");
    }

    Phase InitialPhase(int day) => day < activeFromDay ? Phase.Inactive : Phase.Warning;

    void BeginSpawning()
    {
        phase = Phase.Spawning;
        phaseTimer = 0f;
        nextSpawnTimer = Mathf.Max(0.05f, firstSpawnDelay);
        Debug.Log("[PestSpawner] " + name + " mulai spawn hama selama " + spawnDuration + " detik.");
    }

    void SpawnPest()
    {
        if (pestPrefab == null) return;

        Vector2 offset = Random.insideUnitCircle * spawnRadius;
        Vector3 position = transform.position + new Vector3(offset.x, 0f, offset.y);
        Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        GameObject pestObject = Instantiate(pestPrefab, position, rotation, pestParent);
        pestObject.name = name + "_Pest_" + (++spawnedCount);

        PestEnemy pest = pestObject.GetComponent<PestEnemy>();
        if (pest != null)
        {
            // Hama hidup menghilang setelah 90 detik (default baru).
            pest.maxLifetime = Mathf.Max(0f, pestLifetime);

            PestVariant variant = PickVariant(observedDay, Random.value);
            if (variant != null) pest.ApplyVariant(variant, System.Array.IndexOf(variants, variant));

            alivePests.Add(pest);
            pest.Initialize(game);
            onSpawned?.Invoke(pest);
        }
    }

    /// <summary>Memunculkan 1 hama tutorial di Day 1 yang langsung mengincar pohon tutorial.</summary>
    public PestEnemy SpawnTutorialPest(TreeDurability targetTree, Vector3 worldPosition, PestSave state = null)
    {
        if (pestPrefab == null) return null;
        if (game == null) game = PestDefenseGame.Instance;

        float groundY = GridOverlay.SampleGroundHeight(worldPosition, worldPosition.y);
        Vector3 spawnPos = new Vector3(worldPosition.x, groundY, worldPosition.z);
        Vector3 look = targetTree != null ? targetTree.transform.position - spawnPos : Vector3.forward;
        look.y = 0f;
        Quaternion rot = look.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(look.normalized, Vector3.up)
            : Quaternion.identity;

        GameObject pestObject = Instantiate(pestPrefab, state != null ? state.position : spawnPos,
            state != null ? state.rotation : rot, pestParent);
        pestObject.name = "TutorialPest_" + (++spawnedCount);

        PestEnemy pest = pestObject.GetComponent<PestEnemy>();
        if (pest != null)
        {
            pest.Initialize(game);
            pest.LockTutorialTarget(targetTree);
            if (state != null) pest.Restore(state);
            else onSpawned?.Invoke(pest);
        }

        return pest;
    }

    public void StopSpawning(string reason)
    {
        if (phase == Phase.Done) return;

        phase = Phase.Done;
        Debug.Log("[PestSpawner] " + name + " berhenti spawn: " + reason +
                  " (total " + spawnedCount + " hama).");
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, spawnRadius);
    }
}
