using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// [General] Menaruh 20 pohon acak dari 3 variasi di area 60x60 sekitar player.
/// Pohon yang dibuat ikut didaftarkan ke PestDefenseGame supaya bisa diserang hama.
///
/// Layout hanya diacak SEKALI. Seed dan daftar pohon yang sudah hancur disimpan di
/// PlayerPrefs per scene, jadi setiap run hutan yang sama muncul lagi di posisi yang sama.
/// Main Menu &gt; Mulai Baru memanggil <see cref="RequestNewLayout"/> supaya run baru
/// mendapat susunan pohon yang berbeda.
/// </summary>
[DisallowMultipleComponent]
public class ForestGenerator : MonoBehaviour
{
    [Header("References")]
    public TreeCatalog catalog;
    public PestDefenseGame game;
    public Transform player;
    public Transform treesParent;

    [Header("Placement")]
    public int treeCount = 20;
    public float areaSize = 60f;
    public float cellSize = 2f;
    public float minSpacing = 4f;
    public float minDistanceFromPlayer = 8f;
    public float minDistanceFromNest = 6f;
    public float minScale = 0.9f;
    public float maxScale = 1.15f;

    [Header("Persistence")]
    [Tooltip("Simpan layout hutan supaya tidak diacak ulang setiap run.")]
    public bool persistLayout = true;

    [Tooltip("0 = pilih seed otomatis sekali lalu disimpan. Isi manual untuk layout tetap.")]
    public int layoutSeed;

    readonly List<Vector3> usedPositions = new List<Vector3>();
    readonly HashSet<int> deadIndices = new HashSet<int>();

    bool generated;

    static bool newLayoutRequested;

    const string KeyPrefix = "GG.Forest.";
    // Naikkan kalau jumlah jenis/jumlah pohon atau aturan snap berubah supaya layout lama
    // tidak dipakai lagi.
    const string LayoutVersion = "v4";

    void Start()
    {
        Generate();
    }

    public void Generate()
    {
        if (generated) return;
        generated = true;

        // Run baru (Main Menu / Retry): hutan diacak ulang.
        if (newLayoutRequested)
        {
            newLayoutRequested = false;
            ResetSavedLayout();
        }

        if (catalog == null) catalog = FindFirstObjectByType<TreeCatalog>();
        if (game == null) game = PestDefenseGame.Instance;
        if (player == null)
        {
            GameObject playerObject = GameObject.FindWithTag("Player");
            if (playerObject != null) player = playerObject.transform;
        }
        if (treesParent == null)
        {
            GameObject parent = GameObject.Find("PestDefense/Trees");
            if (parent == null) parent = new GameObject("ForestTrees");
            treesParent = parent.transform;
        }

        if (catalog == null || catalog.Count == 0)
        {
            Debug.LogWarning("[ForestGenerator] TreeCatalog kosong, tidak ada pohon random.");
            return;
        }

        GridOverlay grid = FindFirstObjectByType<GridOverlay>();
        float gridCell = grid != null && grid.cellSize > 0.01f ? grid.cellSize : Mathf.Max(0.5f, cellSize);
        float spawnArea = grid != null && grid.areaSize > 0.01f ? Mathf.Min(areaSize, grid.areaSize) : areaSize;
        Vector3 gridCenter = grid != null ? grid.transform.position : (player != null ? player.position : transform.position);
        gridCenter.y = 0f;

        int seed = ResolveSeed();
        System.Random rng = new System.Random(seed);

        Vector3 center = player != null ? player.position : transform.position;
        center.y = 0f;

        usedPositions.Clear();
        if (game != null)
        {
            IReadOnlyList<TreeDurability> existing = game.AllTrees;
            for (int i = 0; i < existing.Count; i++)
                if (existing[i] != null) usedPositions.Add(existing[i].transform.position);
        }

        PestSpawner[] spawners = FindObjectsByType<PestSpawner>(FindObjectsSortMode.None);
        List<Vector3> nests = new List<Vector3>();
        for (int i = 0; i < spawners.Length; i++) nests.Add(spawners[i].transform.position);

        int halfCells = Mathf.Max(1, Mathf.FloorToInt(spawnArea * 0.5f / gridCell));
        int placed = 0;
        int created = 0;
        int attempts = 0;
        int maxAttempts = Mathf.Max(1, treeCount) * 80;

        while (placed < treeCount && attempts < maxAttempts)
        {
            attempts++;

            int cx = rng.Next(-halfCells, halfCells);
            int cz = rng.Next(-halfCells, halfCells);
            float x = Mathf.Round(gridCenter.x / gridCell) * gridCell + cx * gridCell + gridCell * 0.5f;
            float z = Mathf.Round(gridCenter.z / gridCell) * gridCell + cz * gridCell + gridCell * 0.5f;
            float y = GridOverlay.SampleGroundHeight(new Vector3(x, 0f, z), 0f);
            Vector3 position = new Vector3(x, y, z);

            if (HorizontalDistance(position, center) < minDistanceFromPlayer) continue;
            if (TooClose(position, usedPositions, minSpacing)) continue;
            if (TooClose(position, nests, minDistanceFromNest)) continue;
            if (PlacementRules.IsTooCloseToBuilding(position, gridCell, out _)) continue;

            int index = placed;
            placed++;

            // Sudah dihancurkan di run sebelumnya: tempatnya tetap dipakai supaya
            // layout pohon lain tidak bergeser, tapi pohonnya tidak dibuat lagi.
            if (deadIndices.Contains(index))
            {
                // Tetap konsumsi RNG untuk scale & yaw, supaya urutan acak pohon
                // sesudahnya tetap sama seperti saat layout pertama dibuat.
                Range(rng, minScale, maxScale);
                Range(rng, 0f, 360f);
                usedPositions.Add(position);
                continue;
            }

            TreeVariant variant = catalog.GetByIndex(index % catalog.Count);
            if (variant == null) continue;

            float scale = Range(rng, minScale, maxScale);
            float yaw = Range(rng, 0f, 360f);
            TreeDurability tree = TreeFactory.Create(variant, position, treesParent, false, scale, yaw);
            if (tree == null) continue;

            tree.name = "Forest_" + variant.id + "_" + index;
            if (game != null) game.RegisterTree(tree);

            int captured = index;
            if (tree.onDestroyed == null) tree.onDestroyed = new UnityEvent();
            tree.onDestroyed.AddListener(() => MarkTreeDead(captured));

            usedPositions.Add(position);
            created++;
        }

        Debug.Log("[ForestGenerator] " + created + " pohon random (" + spawnArea + "x" + spawnArea +
                  " area, grid " + gridCell + "m) dibuat dalam " + attempts + " percobaan. Seed " + seed +
                  ", tersimpan: " + deadIndices.Count + ".");
    }

    // ------------------------------------------------------------------
    // Persistence
    // ------------------------------------------------------------------
    int ResolveSeed()
    {
        if (!persistLayout)
            return layoutSeed != 0 ? layoutSeed : Random.Range(1, int.MaxValue);

        if (layoutSeed != 0)
        {
            PlayerPrefs.SetInt(SaveKey("seed"), layoutSeed);
            LoadDeadIndices();
            return layoutSeed;
        }

        if (PlayerPrefs.HasKey(SaveKey("seed")))
        {
            LoadDeadIndices();
            return PlayerPrefs.GetInt(SaveKey("seed"));
        }

        int seed = Random.Range(1, int.MaxValue);
        PlayerPrefs.SetInt(SaveKey("seed"), seed);
        PlayerPrefs.Save();
        return seed;
    }

    void LoadDeadIndices()
    {
        deadIndices.Clear();

        string raw = PlayerPrefs.GetString(SaveKey("dead"), string.Empty);
        if (string.IsNullOrEmpty(raw)) return;

        string[] parts = raw.Split(',');
        for (int i = 0; i < parts.Length; i++)
            if (int.TryParse(parts[i], out int index)) deadIndices.Add(index);
    }

    void MarkTreeDead(int index)
    {
        if (!persistLayout) return;
        if (!deadIndices.Add(index)) return;

        string raw = string.Join(",", deadIndices);
        PlayerPrefs.SetString(SaveKey("dead"), raw);
        PlayerPrefs.Save();
    }

    /// <summary>Minta layout baru untuk run berikutnya (dipanggil Main Menu &gt; Mulai Baru / Retry).</summary>
    public static void RequestNewLayout()
    {
        newLayoutRequested = true;
    }

    /// <summary>Hapus save layout hutan untuk scene aktif (menu Tools &gt; Tree Edit &gt; Reset Forest Save).</summary>
    public static void ResetSavedLayout()
    {
        PlayerPrefs.DeleteKey(SaveKey("seed"));
        PlayerPrefs.DeleteKey(SaveKey("dead"));
        PlayerPrefs.Save();
        Debug.Log("[ForestGenerator] Save layout hutan dihapus untuk scene " +
                  SceneManager.GetActiveScene().name + ".");
    }

    static string SaveKey(string suffix)
    {
        return KeyPrefix + SceneManager.GetActiveScene().name + "." + LayoutVersion + "." + suffix;
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------
    static float Range(System.Random rng, float min, float max)
    {
        return min + (float)rng.NextDouble() * (max - min);
    }

    static bool TooClose(Vector3 position, List<Vector3> others, float minDistance)
    {
        float sqr = minDistance * minDistance;
        for (int i = 0; i < others.Count; i++)
            if ((others[i] - position).sqrMagnitude < sqr) return true;
        return false;
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
