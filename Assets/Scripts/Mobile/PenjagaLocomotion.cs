using UnityEngine;

[DisallowMultipleComponent]
public class PenjagaLocomotion : MonoBehaviour
{
    [SerializeField] Animator modelAnimator;
    static readonly int Speed = Animator.StringToHash("Speed");
    Vector3 previousPosition;

    void OnEnable()
    {
        previousPosition = transform.position;
    }

    void LateUpdate()
    {
        Vector3 displacement = transform.position - previousPosition;
        previousPosition = transform.position;
        if (Time.deltaTime <= 0f) return;

        float speed = Vector3.ProjectOnPlane(displacement, transform.up).magnitude / Time.deltaTime;
        modelAnimator.SetFloat(Speed, Mathf.Min(speed, 8f), 0.10f, Time.deltaTime);
    }
}
