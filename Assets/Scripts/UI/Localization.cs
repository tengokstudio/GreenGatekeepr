using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// [UI] Bahasa Inggris. Teks game ditulis dalam bahasa Indonesia; saat English
/// aktif, semua TMP_Text diterjemahkan setelah skrip lain memperbaruinya.
/// </summary>
// shortcut: terjemahan frasa dari satu tabel, teks baru harus ditambahkan di sini;
// pindah ke com.unity.localization kalau bahasanya bertambah.
[DefaultExecutionOrder(32000)]
public class Localization : MonoBehaviour
{
    // Pasangan { Indonesia, English }. Frasa terpanjang dicocokkan lebih dulu.
    static readonly string[] Table =
    {
        // Menu dan panel
        "Tanam", "Plant",
        "pohon dalam 5 hari.", "trees in 5 days.",
        "Bersihkan polusi, lawan hama.", "Clear the smog, fight the pests.",
        "Belum ada progres tersimpan.", "No saved progress yet.",
        "pohon dalam 5 hari. Bersihkan polusi, lawan hama.", "trees in 5 days. Clear the smog, fight the pests.",
        "MULAI BARU", "PLAY", "LANJUTKAN", "CONTINUE", "KELUAR", "QUIT", "PENGATURAN", "SETTINGS",
        "TUTUP", "CLOSE", "Bahasa", "Language", "Sensitivitas kamera", "Camera sensitivity",
        "Skin semprotan", "Sprayer skin", "Rendah", "Low", "Tinggi", "High", "Asli", "Default",
        "Hijau", "Green", "Emas", "Gold", "Biru", "Blue",
        "PULAU AWAL", "FIRST ISLAND", "PULAU BERKABUT", "MISTY ISLAND", "PULAU GELAP", "DARK ISLAND",
        "Belum ada progress tersimpan.", "No saved progress yet.", "pohon ditanam", "trees planted",
        "JEDA", "PAUSED", "SIMPAN & MENU UTAMA", "SAVE & MAIN MENU", "MENU UTAMA", "MAIN MENU",
        "COBA LAGI", "RETRY", "SELAMAT!", "CONGRATULATIONS!",
        "Hari ke-5 habis sebelum target", "Day 5 ended before reaching",
        "pohon tercapai. Pulau kembali hijau!", "trees reached. The island is green again!",
        "pohon tercapai.", "trees.",
        "Progress run ini tidak disimpan.", "This run was not saved.",
        "Progress tersimpan otomatis. Menu Utama menyimpan progress ini.", "Progress saved. Main Menu keeps it.",
        "Rincian jenis pohon:", "Trees by species:", "(belum ada pohon)", "(no trees yet)",
        "Pohon hidup", "Trees alive", "Total ditanam", "Total planted",
        "Hama dibasmi", "Pests killed", "Pohon dimakan hama", "Trees eaten by pests",

        // HUD & 3D Signs
        "TOKO KEBUN", "GARDEN SHOP", "AIR", "WATER", "POHON", "TREES",
        "Penyiram: ada", "Watering Can: ready",
        "Efek pupuk: +30% cepat, +25% HP", "Fertilizer bonus: +30% speed, +25% HP",
        "Pilih bibit di inventory, lalu tap tengah sel grid untuk menanam.", "Pick a seed in your inventory, then tap a grid cell to plant.",
        "Tap pohon dewasa untuk menghapus.", "Tap a mature tree to remove it.",
        "Tiap kotak butuh 2 hama, memproses 10 detik, lalu menghasilkan 1 pupuk.", "Each box needs 2 pests, takes 10 seconds, and makes 1 fertilizer.",
        "HARI", "DAY", "TANAM", "PLANTED", "HAMA MENYERANG", "PESTS ATTACKING",
        "PERINGATAN HAMA", "PEST WARNING", "HAMA", "PESTS", "KILL", "KILLS",
        "EDIT MODE (waktu berhenti)", "EDIT MODE (time stopped)", "TARGET TERCAPAI", "TARGET REACHED",
        "WAKTU HABIS", "TIME UP", "SELESAI", "DONE", "AMBIL PUPUK", "TAKE FERTILIZER", "AMBIL", "TAKE",
        "ISI ULANG", "RELOADING", "ISI AIR", "REFILL", "SIRAM", "WATER",
        "SARANG KANAN & KIRI", "RIGHT & LEFT NESTS", "SARANG KANAN", "RIGHT NEST",
        "SARANG KIRI", "LEFT NEST", "SARANG", "NEST", "Hama dari", "Pests from",
        "muncul dalam", "arrive in", "detik. Sarang menyala terang!", "seconds. The nest is glowing!",
        "Dua sarang memunculkan hama. Gelombang berakhir dalam", "Two nests are spawning pests. Wave ends in",
        "Sarang", "Nest", "memunculkan hama. Gelombang berakhir dalam", "is spawning pests. Wave ends in",

        // Toko
        "TOKO", "SHOP", "BELI BIBIT", "BUY SEEDS", "JUAL HASIL", "SELL GOODS", "BELI", "BUY", "JUAL", "SELL",
        "Konfirmasi Pembelian", "Confirm Purchase", "Konfirmasi Penjualan", "Confirm Sale", "BATAL", "CANCEL",
        "MAKS", "MAX", "Harga", "Price", "Laku", "Sells for", "koin", "coins", "punya", "owned",
        "Bibit ditanam lewat tombol EDIT di mode isometrik.", "Plant seeds with the EDIT button in isometric mode.",
        "Jual pupuk & komoditas hasil pohon dewasa.", "Sell fertilizer and goods from mature trees.",
        "Pilih bibit untuk ditanam, atau jual hasil panen.", "Pick seeds to plant, or sell your harvest.",
        "Upgrade Peluru", "Ammo Upgrade", "Level maksimum", "Max level", "peluru", "ammo",
        "Koin tidak cukup.", "Not enough coins.",
        "Membeli", "Bought", "Menjual", "Sold", "untuk dijual", "to sell", "Tidak ada", "No",
        "Pupuk (kebal hama)", "Fertilizer (pest immunity)",

        // Item dan pohon
        "Bibit Pohon", "Oak Seed", "Bibit Pinus", "Pine Seed", "Bibit Sawit", "Palm Seed",
        "Pohon Pinus", "Pine Tree", "Pohon Sawit", "Palm Tree", "Getah Pohon", "Tree Sap",
        "Getah Pinus", "Pine Resin", "Nira Sawit", "Palm Sap", "Lampu Matahari", "Sun Lamp",
        "Penyiram", "Watering Can", "Mayat Hama", "Pest Corpse", "Kayu Busuk", "Rotten Wood",
        "Ranting", "Twig", "Kayu", "Wood", "Bibit", "Seed", "Pupuk", "Fertilizer", "Pohon", "Tree",

        // Dekomposer
        "DEKOMPOSER HAMA", "COMPOSTER", "Dekomposer Hama", "Composter", "KOTAK", "BOX", "Kotak", "Box",
        "KOSONG", "EMPTY", "TERISI", "FILLED", "SIAP", "READY", "MEMPROSES", "PROCESSING",
        "Memproses", "Processing", "TUNGGU...", "WAIT...", "BUTUH BAHAN", "NEED MATERIAL",
        "MASUKKAN BAHAN", "ADD MATERIAL", "Pupuk siap", "Fertilizer ready", "Bahan masuk", "Material added",
        "2 bahan masuk.", "2 materials added.", "Bahan", "Material", "bahan", "materials",
        "Tap MASUKKAN BAHAN dua kali di satu kotak, lalu tunggu 10 detik.", "Tap ADD MATERIAL twice on one box, then wait 10 seconds.",
        "Tidak ada bahan: mayat hama, kayu busuk, atau ranting.", "No materials: pest corpse, rotten wood, or twig.",
        "Tiap kotak butuh 2 bahan, memproses 10 detik, lalu menghasilkan 1 pupuk.", "Each box needs 2 materials, takes 10 seconds, and makes 1 fertilizer.",
        "pupuk", "fertilizer", "Gagal mengambil bahan.", "Could not take the material.", "Kotak ini sedang memproses.", "This box is processing.",
        "masih memproses.", "is still processing.", "Kotak penuh. Ambil pupuk dulu.", "Box full. Take the fertilizer first.",
        "Ambil pupuk yang sudah jadi dulu.", "Take the finished fertilizer first.",
        "Belum ada pupuk di kotak ini.", "No fertilizer in this box yet.",
        "Inventory penuh. Pupuk tidak bisa diambil.", "Inventory full. Cannot take fertilizer.",
        "1 pupuk masuk inventory.", "1 fertilizer added to inventory.",

        // Perawatan
        "Tunas", "Sprout", "Peninggian", "Growing Taller", "Penebalan", "Thickening",
        "Pohon Dewasa", "Mature Tree", "Pohon dewasa", "Mature tree", "tahap", "stage",
        "wajib disiram, pupuk opsional", "needs water, fertilizer optional",
        "siram", "water", "pupuk OK", "fertilized", "tumbuh", "growing", "IMUN", "IMMUNE",
        "BUSUK  -  tap untuk tebang", "ROTTEN  -  tap to cut",
        "kebal hama", "pest immune", "panen otomatis tiap", "auto harvest every", "detik lagi", "seconds left",
        "detik", "seconds", "air", "water", "PUPUK", "FERTILIZE", "LAMPU", "LAMP", "TIDAK ADA", "NONE",
        "Isi air: tap kolam", "Refill: tap the pond",
        "Siram untuk mulai tumbuh. Pupuk: kebal hama, +30% cepat, +25% HP.", "Water to start growing. Fertilizer: pest immunity, +30% speed, +25% HP.",
        "Pupuk membuat pohon kebal hama", "Fertilizer makes the tree pest immune for",
        "Pupuk dipakai: kebal hama", "Fertilizer used: pest immune for", "Tumbuh 30% lebih cepat,", "Grows 30% faster,",
        "HP maks +25%.", "max HP +25%.", "Siram dengan Penyiram untuk mulai tumbuh.", "Water it to start growing.",
        "Sisa", "Remaining", "Pupuk gagal dipakai.", "Could not use fertilizer.",
        "Pupuk habis. Buat pupuk di dekomposer.", "Out of fertilizer. Make some at the composter.",
        "Pohon masih kebal hama", "Tree is still immune for", "Pohon sudah dewasa. Tidak perlu disiram.", "Mature trees need no water.",
        "Pohon sudah disiram dan sedang tumbuh.", "Already watered and growing.", "Pohon sudah tidak ada.", "The tree is gone.",
        "Butuh Penyiram (watering can) di inventory.", "You need a Watering Can.",
        "Air Penyiram habis. Isi ulang dengan men-tap kolam.", "Out of water. Tap the pond to refill.",
        "disiram! Tumbuh dalam", "watered! Grows in", "Air tersisa", "Water left",
        "Pohon dewasa! Menghasilkan", "Tree matured! Produces", "tiap", "every",
        "Tumbuh menjadi", "Grew into", "Siram lagi dengan Penyiram (pupuk opsional).", "Water it again (fertilizer optional).",
        "Pohon busuk. Tebang supaya tidak menular.", "Rotten tree. Cut it before it spreads.",
        "Ada pohon busuk! Tap untuk menebang.", "A tree is rotting! Tap to cut it.",
        "Pohon busuk ditebang: +1 Kayu Busuk", "Rotten tree cut: +1 Rotten Wood", "+1 Ranting", "+1 Twig",
        "Hanya pohon busuk yang perlu ditebang.", "Only rotten trees need cutting.",
        "Inventory penuh. Pohon belum ditebang.", "Inventory full. Tree not cut.", "Inventory penuh", "Inventory full",
        "Hujan turun! Pohon tersiram otomatis.", "Rain! Trees are watered automatically.",

        // Edit mode, air, lampu
        "EDIT MODE: pasang Lampu Matahari dulu, lalu pilih bibit dan tap sel yang tersinari.", "EDIT MODE: place a Sun Lamp first, then pick a seed and tap a lit cell.",
        "Pasang Lampu Matahari dulu, lalu pilih bibit dan tap sel yang tersinari. Tap pohon dewasa untuk menghapus.", "Place a Sun Lamp first, then pick a seed and tap a lit cell. Tap a mature tree to remove it.",
        "Edit mode selesai.", "Edit mode finished.", "Edit pohon hanya bisa di mode isometrik.", "Tree editing works only in isometric mode.",
        "Sel ini belum tersinari Lampu Matahari. Pasang lampu di dekatnya dulu.", "This cell is not lit by a Sun Lamp. Place a lamp nearby first.",
        "Ditanam:", "Planted:", "Siram dengan Penyiram supaya tumbuh.", "Water it so it grows.", "stok", "stock",
        "Pohon masih", "Tree is still", "Selesaikan perawatannya di luar edit mode dulu.", "Finish caring for it outside edit mode.",
        "Dihapus:", "Removed:", "bibit kembali ke inventory", "seed returned to inventory",
        "Di luar area tanam", "Outside the planting area", "Terlalu dekat dengan", "Too close to",
        "Beri jarak minimal 1 kotak.", "Leave at least 1 cell.", "pemain", "the player", "pohon lain", "another tree",
        "toko", "the shop", "komposer", "the composter", "kolam", "the pond", "sarang", "the nest",
        "Terlalu jauh dari", "Too far from", "dekomposer", "the composter", "Stok bibit habis.", "Out of seeds.",
        "Pilih Lampu Matahari atau bibit pohon di inventory dulu.", "Pick a Sun Lamp or a seed first.",
        "Item ini bukan bibit pohon. Pilih bibit atau Lampu Matahari.", "That is not a seed. Pick a seed or a Sun Lamp.",
        "Tap sel grid untuk memasang Lampu Matahari", "Tap a grid cell to place a Sun Lamp",
        "Tap lampu yang sudah terpasang untuk mengambilnya.", "Tap a placed lamp to pick it up.",
        "Tap sel untuk menanam", "Tap a cell to plant",
        "Lampu Matahari diambil lagi (kembali ke inventory).", "Sun Lamp picked up.",
        "Lampu Matahari dipasang. Cahayanya menerangi area di sekitarnya.", "Sun Lamp placed. It lights the area around it.",
        "Stok Lampu Matahari habis.", "Out of Sun Lamps.",
        "Penyiram diisi ulang. Air:", "Watering Can refilled. Water:", "Penyiram sudah penuh", "Watering Can is already full",
        "Kamu jatuh ke laut. Kembali ke titik awal.", "You fell into the sea. Back to the start.",
        "tidak diketahui", "unknown", "pohon", "trees", "hama", "pests", "Hama", "Pest", "Hari", "Day"
    };

    static Regex pattern;
    static readonly Dictionary<string, string> lookup = new Dictionary<string, string>();
    static readonly Dictionary<string, string> cache = new Dictionary<string, string>();

    // Teks yang sudah diganti, supaya bisa dikembalikan saat bahasa diubah.
    readonly Dictionary<Object, string[]> originals = new Dictionary<Object, string[]>();
    readonly List<TMP_Text> tracked = new List<TMP_Text>();
    readonly HashSet<TMP_Text> trackedSet = new HashSet<TMP_Text>();
    static bool dirty = true;
    bool initialized;
    float nextRescanTime;

    public static void MarkDirty() => dirty = true;

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTmpChanged);
        dirty = true;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTmpChanged);
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => dirty = true;

    void OnTmpChanged(Object obj)
    {
        if (obj is TMP_Text t && trackedSet.Add(t)) tracked.Add(t);
    }

    void RefreshTracked()
    {
        tracked.Clear();
        trackedSet.Clear();
        foreach (TMP_Text t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (trackedSet.Add(t)) tracked.Add(t);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        GameObject host = new GameObject("Localization");
        DontDestroyOnLoad(host);
        host.AddComponent<Localization>();
    }

    public static string ToEnglish(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        if (pattern == null) Build();

        if (cache.TryGetValue(text, out string cached)) return cached;

        // Satu lintasan: hasil terjemahan tidak diterjemahkan lagi.
        string result = pattern.Replace(text, match => lookup[match.Value]);
        if (cache.Count > 1000) cache.Clear();
        cache[text] = result;
        return result;
    }

    static void Build()
    {
        for (int i = 0; i + 1 < Table.Length; i += 2) lookup[Table[i]] = Table[i + 1];

        List<string> keys = new List<string>(lookup.Keys);
        keys.Sort((a, b) => b.Length.CompareTo(a.Length));

        List<string> parts = new List<string>();
        foreach (string key in keys)
        {
            // Batas kata hanya di sisi yang berupa huruf, supaya "air" tidak mengenai "cairan".
            string before = char.IsLetter(key[0]) ? "(?<![A-Za-z])" : "";
            string after = char.IsLetter(key[key.Length - 1]) ? "(?![A-Za-z])" : "";
            parts.Add(before + Regex.Escape(key) + after);
        }

        pattern = new Regex(string.Join("|", parts));
    }

    void LateUpdate() => ApplyNow(GameSettings.English);

    public void ApplyNow(bool english)
    {
        if (!english && originals.Count == 0) return;

        float now = Time.unscaledTime;
        if (dirty || !initialized || now >= nextRescanTime)
        {
            initialized = true;
            dirty = false;
            nextRescanTime = now + 1f;
            RefreshTracked();
        }

        for (int i = tracked.Count - 1; i >= 0; i--)
        {
            TMP_Text text = tracked[i];
            if (text == null)
            {
                tracked.RemoveAt(i);
                continue;
            }
            if (english && !text.isActiveAndEnabled) continue;

            string current = text.text;
            string next = Resolve(text, current, english);
            if (next != current) text.text = next;
        }

        if (!english) originals.Clear();
        else if (originals.Count > 2000) originals.Clear();
    }

    string Resolve(Object owner, string current, bool english)
    {
        bool hasPair = originals.TryGetValue(owner, out string[] pair);
        bool known = hasPair && pair[1] == current;

        if (!english)
        {
            if (!known) return current;
            originals.Remove(owner);
            return pair[0];
        }

        if (known) return current;

        string translated = ToEnglish(current);
        if (translated != current)
        {
            if (hasPair)
            {
                pair[0] = current;
                pair[1] = translated;
            }
            else
            {
                originals[owner] = new[] { current, translated };
            }
        }
        return translated;
    }
}
