using UnityEngine;
using UnityEngine.EventSystems;

public class SimpleButtonPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public RectTransform artwork; // Objek gambar/isi tombol yang akan mengecil
    float target = 1f;
    float scale = 1f;
    Vector3 authoredScale;

    void Awake()
    {
        if (artwork != null) authoredScale = artwork.localScale;
    }

    public void OnPointerDown(PointerEventData e)
    {
        target = 0.95f; // Skala mengecil menjadi 95% saat ditekan
    }

    public void OnPointerUp(PointerEventData e)
    {
        target = 1f; // Kembali ke ukuran normal saat dilepas
    }

    public void OnPointerExit(PointerEventData e)
    {
        target = 1f; // Kembali ke ukuran normal jika kursor/jari bergeser keluar tombol
    }

    void Update()
    {
        if (scale == target) return;
        scale = Mathf.MoveTowards(scale, target, Time.unscaledDeltaTime * 0.65f);
        if (artwork != null) artwork.localScale = authoredScale * scale;
    }
}