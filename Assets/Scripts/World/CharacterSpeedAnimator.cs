using UnityEngine;

/// <summary>
/// [General] Menyetel parameter "Speed" Animator model karakter dari kecepatan
/// datar CharacterController induknya (blend Idle / Walk / Run).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public class CharacterSpeedAnimator : MonoBehaviour
{
    static readonly int SpeedId = Animator.StringToHash("Speed");

    public float damping = 0.1f;

    Animator animator;
    CharacterController body;

    void Awake()
    {
        animator = GetComponent<Animator>();
        body = GetComponentInParent<CharacterController>();
    }

    void Update()
    {
        if (body == null || Time.deltaTime <= 0f) return;

        Vector3 velocity = body.velocity;
        velocity.y = 0f;
        animator.SetFloat(SpeedId, velocity.magnitude, damping, Time.deltaTime);
    }
}
