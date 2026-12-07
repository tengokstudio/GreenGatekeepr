using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// [FPS] Membuat tombol ATK bisa ditahan untuk menyemprotkan hama terus-menerus.
/// Pasang di GameObject yang sama dengan Button tombol ATK.
/// </summary>
[DisallowMultipleComponent]
public class HoldAttackButton : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public MobileAttackInput attackInput;
    TouchSwipeArea swipeArea;
    int? attackPointer;

    void Awake()
    {
        if (attackInput == null) attackInput = FindFirstObjectByType<MobileAttackInput>();
        swipeArea = FindFirstObjectByType<TouchSwipeArea>(FindObjectsInactive.Include);
    }

    void OnDisable()
    {
        ReleaseAttack();
    }

    void ReleaseAttack()
    {
        if (attackInput != null) attackInput.StopFire();
        attackPointer = null;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || attackPointer.HasValue) return;
        attackPointer = eventData.pointerId;
        if (attackInput != null) attackInput.StartFire();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != attackPointer || swipeArea == null || swipeArea.rig == null) return;
        if (attackInput != null && attackInput.switcher != null &&
            attackInput.switcher.CurrentMode == CameraSwitcher.Mode.FirstPerson)
            swipeArea.rig.OnSwipe(eventData.delta * swipeArea.sensitivityScale);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId == attackPointer) ReleaseAttack();
    }
}
