using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Animate only the artwork so the touch target stays the same size.
public class MenuButtonPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public RectTransform artwork;
    float target = 1f;
    float scale = 1f;
    int? pointer;
    Vector3 authoredScale;

    void Awake()
    {
        if (artwork != null) authoredScale = artwork.localScale;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (pointer.HasValue || e.button != PointerEventData.InputButton.Left ||
            !GetComponent<Button>().IsInteractable()) return;
        pointer = e.pointerId;
        target = 0.95f;
    }

    public void OnPointerUp(PointerEventData e) => Release(e);
    public void OnPointerExit(PointerEventData e) => Release(e);

    void Release(PointerEventData e)
    {
        if (pointer != e.pointerId) return;
        pointer = null;
        target = 1f;
    }

    public void Confirm()
    {
        pointer = null;
        scale = 0.95f;
        target = 1f;
        if (artwork != null) artwork.localScale = authoredScale * scale;
    }

    void Update()
    {
        if (scale == target) return;
        scale = Mathf.MoveTowards(scale, target, Time.unscaledDeltaTime * 0.65f);
        if (artwork != null) artwork.localScale = authoredScale * scale;
    }
}
