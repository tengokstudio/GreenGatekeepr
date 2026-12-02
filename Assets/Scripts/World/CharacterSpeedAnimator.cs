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
    static readonly int DirectionId = Animator.StringToHash("Direction");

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
        float speed = velocity.magnitude;
        animator.SetFloat(SpeedId, speed, damping, Time.deltaTime);

        // Mundur (relatif hadap model): klip jalan diputar terbalik.
        bool backwards = Vector3.Dot(velocity, transform.forward) < -0.35f * speed && speed > 0.2f;
        animator.SetFloat(DirectionId, backwards ? -1f : 1f);
    }
}
