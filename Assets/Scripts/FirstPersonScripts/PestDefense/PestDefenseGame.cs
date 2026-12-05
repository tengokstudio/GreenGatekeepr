using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Manajer mekanik pembasmian hama:
///  - menyimpan daftar pohon & sarang,
///  - mencari pohon hidup terdekat untuk hama,
///  - mencatat hama yang hidup dan jumlah kill,
///  - menampilkan HUD (pohon, hama, kill, waktu).
/// </summary>
[DisallowMultipleComponent]
public class PestDefenseGame : MonoBehaviour
{
    public static PestDefenseGame Instance { get; private set; }

    [Header("References")]
    public TreeDurability[] trees;
    public PestSpawner[] spawners;
    public Transform pestParent;
    public GameObject pestPrefab;
    public TextMeshProUGUI hudText;

    [Header("Round")]
    [Tooltip("Durasi total spawner aktif (detik).")]
    public float roundDuration = 60f;

    readonly List<PestEnemy> pests = new List<PestEnemy>();
    readonly List<TreeDurability> allTrees = new List<TreeDurability>();

    int kills;
    float startTime;
    float pausedTime;
    float pauseStart;
    bool editMode;
    bool ready;

    public int PestsAlive => pests.Count;
    public IReadOnlyList<PestEnemy> ActivePests => pests;
    public int Kills => kills;

    /// <summary>Jumlah pohon hidup &amp; tidak busuk (termasuk starter forest, dipakai HUD &amp; target 100 pohon).</summary>
    public int PlantedAlive
    {
        get
        {
            EnsureTreeList();

            int count = 0;
            for (int i = 0; i < allTrees.Count; i++)
            {
                TreeDurability tree = allTrees[i];
                if (tree != null && tree.IsAlive && !tree.rotten) count++;
            }

            return count;
        }
    }
    public float Elapsed => ready ? Mathf.Max(0f, Time.time - startTime - pausedTime -
        (editMode ? Time.time - pauseStart : 0f)) : 0f;

    public IReadOnlyList<TreeDurability> AllTrees
    {
        get
        {
            EnsureTreeList();
            return allTrees;
        }
    }

    /// <summary>
    /// [Isometric] Saat edit mode aktif, spawner & AI hama berhenti dan timer round ikut pause.
    /// </summary>
    public bool EditMode
    {
        get => editMode;
        set
        {
            if (editMode == value) return;

            editMode = value;
            if (value) pauseStart = Time.time;
            else pausedTime += Time.time - pauseStart;
        }
    }

    public int TreesAlive
    {
        get
        {
            EnsureTreeList();

            int count = 0;
            for (int i = 0; i < allTrees.Count; i++)
                if (allTrees[i] != null && allTrees[i].IsAlive) count++;
            return count;
        }
    }

    public bool AllTreesDestroyed => TreesAlive == 0;
    public bool TimeUp => Elapsed >= roundDuration;

    void Awake()
    {
        Instance = this;
        EnsureTreeList();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        startTime = Time.time;
        ready = true;

        if (trees == null || trees.Length == 0)
            trees = FindObjectsByType<TreeDurability>(FindObjectsSortMode.None);

        EnsureTreeList();

        if (spawners == null || spawners.Length == 0)
            spawners = FindObjectsByType<PestSpawner>(FindObjectsSortMode.None);
    }

    void EnsureTreeList()
    {
        if (trees == null) return;

        for (int i = 0; i < trees.Length; i++)
        {
            TreeDurability tree = trees[i];
            if (tree != null && !allTrees.Contains(tree)) allTrees.Add(tree);
        }
    }

    /// <summary>Daftarkan pohon baru (forest generator / edit mode) supaya ikut dihitung & dicari hama.</summary>
    public void RegisterTree(TreeDurability tree)
    {
        EnsureTreeList();
        if (tree != null && !allTrees.Contains(tree)) allTrees.Add(tree);
    }

    /// <summary>
    /// Hapus pohon dari daftar. Dipakai saat pohon tanam player dihapus di edit mode,
    /// supaya tidak ikut dihitung sebagai pohon hidup.
    /// </summary>
    public void UnregisterTree(TreeDurability tree)
    {
        if (tree == null) return;

        allTrees.Remove(tree);

        if (trees == null) return;
        for (int i = 0; i < trees.Length; i++)
            if (trees[i] == tree) trees[i] = null;
    }

    void Update()
    {
        // Buang referensi hama yang sudah dihancurkan.
        for (int i = pests.Count - 1; i >= 0; i--)
            if (pests[i] == null || !pests[i].IsAlive) pests.RemoveAt(i);

        UpdateHud();
    }

    public void RegisterPest(PestEnemy pest)
    {
        if (pest == null || pests.Contains(pest)) return;
        pests.Add(pest);
    }

    public void UnregisterPest(PestEnemy pest)
    {
        if (pest == null) return;
        pests.Remove(pest);
    }

    public void OnPestKilled(PestEnemy pest)
    {
        kills++;
        if (pest != null) pests.Remove(pest);

        if (RunStats.Instance != null)
            RunStats.Instance.NotifyPestKilled();
    }

    /// <summary>Dipanggil SaveLoader supaya jumlah kill tetap sama setelah load.</summary>
    public void SetSessionKills(int value)
    {
        kills = Mathf.Max(0, value);
    }

    public TreeDurability GetNearestTree(Vector3 from)
    {
        EnsureTreeList();

        TreeDurability best = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < allTrees.Count; i++)
        {
            TreeDurability tree = allTrees[i];
            if (tree == null || !tree.IsAlive || tree.IsImmune || tree.rotten) continue;

            float distance = (tree.transform.position - from).sqrMagnitude;
            if (distance >= bestDistance) continue;

            bestDistance = distance;
            best = tree;
        }

        return best;
    }

    void UpdateHud()
    {
        if (hudText == null) return;

        EnsureTreeList();

        DayCycleManager day = DayCycleManager.Instance;
        int planted = PlantedAlive;
        int target = day != null ? Mathf.Max(1, day.targetTrees) : 100;
        string dayLabel = day != null ? day.DayLabel : "DAY 1 / 5";
        string clock = day != null ? day.ClockLabel : "6 AM";

        const string sep = "<color=#9C8E7C>  |  </color>";
        string dayPart = "<color=#1A3824>" + dayLabel + "</color>";
        string clockPart = "<color=#91560C>" + clock + "</color>";
        string treePart = "<color=#1C7034>TREES " + planted + "/" + target + "</color>";
        string pestColor = PestsAlive > 0 ? "#B8291E" : "#4A525C";
        string pestPart = "<color=" + pestColor + ">PESTS " + PestsAlive + "</color>";
        string killPart = "<color=#222630>KILLS " + kills + "</color>";

        string state;
        if (EditMode) state = sep + "<color=#1E568A>EDIT MODE</color>";
        else if (GameFlowManager.Instance != null && GameFlowManager.Instance.ended)
            state = GameFlowManager.Instance.won
                ? sep + "<color=#1C7034>TARGET REACHED</color>"
                : sep + "<color=#B8291E>TIME UP</color>";
        else if (day != null && day.TimeUp) state = sep + "<color=#B8291E>TIME UP</color>";
        else state = "";

        hudText.text = dayPart + sep + clockPart + sep + treePart + sep + pestPart + sep + killPart + state;
    }
}
