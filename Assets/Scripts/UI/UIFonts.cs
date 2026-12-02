using TMPro;
using UnityEngine;

/// <summary>
/// [UI] Font game: Nunito untuk teks biasa, Lilita One untuk judul.
/// Aset ada di Assets/Resources/Fonts supaya bisa dimuat dari script runtime
/// maupun dari tool setup di Editor.
/// </summary>
public static class UIFonts
{
    static TMP_FontAsset body;
    static TMP_FontAsset bold;
    static TMP_FontAsset headline;

    public static TMP_FontAsset Body
    {
        get
        {
            if (body == null) body = Load("Nunito-Regular SDF");
            return body;
        }
    }

    public static TMP_FontAsset Bold
    {
        get
        {
            if (bold == null) bold = Load("Nunito-Bold SDF");
            return bold;
        }
    }

    public static TMP_FontAsset Headline
    {
        get
        {
            if (headline == null) headline = Load("LilitaOne-Regular SDF");
            return headline;
        }
    }

    /// <summary>Font TTF untuk TextMesh 3D (label dunia).</summary>
    public static Font WorldBold
    {
        get
        {
            Font font = Resources.Load<Font>("Fonts/Nunito-Bold");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }
    }

    static TMP_FontAsset Load(string name)
    {
        TMP_FontAsset asset = Resources.Load<TMP_FontAsset>("Fonts/" + name);
        if (asset == null) asset = TMP_Settings.defaultFontAsset;
        return asset;
    }
}
