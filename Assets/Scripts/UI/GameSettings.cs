using UnityEngine;

/// <summary>
/// [General] Pengaturan pemain (PlayerPrefs): bahasa, sensitivitas kamera, skin alat.
/// </summary>
public static class GameSettings
{
    public static readonly string[] SensitivityNames = { "Rendah", "Normal", "Tinggi" };
    static readonly float[] SensitivityValues = { 0.11f, 0.18f, 0.29f };

    public static readonly string[] SkinNames = { "Asli", "Hijau", "Emas", "Biru" };
    public static readonly Color[] SkinColors =
    {
        Color.white,
        new Color(0.45f, 1f, 0.5f),
        new Color(1f, 0.8f, 0.2f),
        new Color(0.4f, 0.65f, 1f)
    };

    public static bool English
    {
        get => PlayerPrefs.GetInt("GG.English", 1) == 1;
        set => Save("GG.English", value ? 1 : 0);
    }

    public static int Sensitivity
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("GG.Sensitivity", 1), 0, SensitivityValues.Length - 1);
        set => Save("GG.Sensitivity", value);
    }

    public static int Skin
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("GG.Skin", 0), 0, SkinNames.Length - 1);
        set => Save("GG.Skin", value);
    }

    /// <summary>Terapkan ke objek scene yang sedang aktif (aman dipanggil di main menu).</summary>
    public static void Apply()
    {
        MobileCameraRig rig = Object.FindFirstObjectByType<MobileCameraRig>();
        if (rig != null) rig.lookSensitivity = SensitivityValues[Sensitivity];

        SprayWeapon weapon = Object.FindFirstObjectByType<SprayWeapon>(FindObjectsInactive.Include);
        if (weapon != null) weapon.ApplySkin();
    }

    static void Save(string key, int value)
    {
        PlayerPrefs.SetInt(key, value);
        PlayerPrefs.Save();
    }
}
