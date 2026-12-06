using Unity.Cinemachine.Samples;
using UnityEngine;

/// <summary>
/// Menyambungkan virtual joystick ke SimplePlayerController bawaan sample Cinemachine.
/// Nilai joystick ditulis ke InputAxis MoveX / MoveZ, jadi fisika, animasi, dan
/// rotasi karakter tetap memakai logika SimplePlayerController (CharacterController).
/// </summary>
[DisallowMultipleComponent]
public class MobilePlayerInput : MonoBehaviour
{
    [Header("References")]
    public VirtualJoystick joystick;

    [Header("Movement")]
    [Tooltip("Kecepatan gerak default. Karakter langsung lari, bukan jalan pelan.")]
    // Disamakan dengan klip lari Penjaga (Penjaga.controller, threshold 3);
    // lebih cepat dari ini kaki terlihat meluncur.
    public float runSpeed = 3f;

    [Tooltip("Timpa Speed bawaan sample (2.5 = jalan pelan) saat play.")]
    public bool applyRunSpeed = true;

    [Header("Tuning")]
    [Tooltip("Batas bawah input yang diabaikan.")]
    [Range(0f, 0.4f)] public float deadZone = 0.1f;

    SimplePlayerController controller;
    float footstepTimer;

    void Awake()
    {
        controller = GetComponent<SimplePlayerController>();
        if (controller == null) controller = GetComponentInChildren<SimplePlayerController>(true);

        if (applyRunSpeed && controller != null && runSpeed > 0f)
            controller.Speed = runSpeed;
    }

    void Update()
    {
        Vector2 value = joystick != null ? joystick.Value : Vector2.zero;
        if (value.magnitude < deadZone) value = Vector2.zero;

        if (controller == null) return;
        controller.MoveX.Value = value.x;
        controller.MoveZ.Value = value.y;

        if (value.sqrMagnitude > 0.01f && Time.timeScale > 0f &&
            (PestDefenseGame.Instance == null || !PestDefenseGame.Instance.EditMode))
        {
            footstepTimer -= Time.deltaTime;
            if (footstepTimer <= 0f)
            {
                footstepTimer = 0.42f;
                AudioManager.Play(AudioManager.FootstepGrass, 0.34f, 0.12f, 0.25f);
            }
        }
        else
        {
            footstepTimer = 0.12f;
        }
    }

    void OnDisable()
    {
        if (controller == null) return;
        controller.MoveX.Value = 0f;
        controller.MoveZ.Value = 0f;
    }
}
