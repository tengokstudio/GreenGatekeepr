using UnityEngine;

/// <summary>
/// Peluru mode FPS. Bergerak lurus dari FirePoint memakai SphereCast supaya tidak
/// menembus collider tipis, lalu hancur saat kena sesuatu atau umurnya habis.
/// Kalau objek yang kena punya <see cref="IDamageable"/>, peluru memberi damage.
/// </summary>
[DisallowMultipleComponent]
public class MobileBullet : MonoBehaviour
{
    [Header("Motion")]
    public float speed = 60f;
    public float lifetime = 3f;
    [Tooltip("Jari-jari peluru untuk SphereCast (meter).")]
    public float radius = 0.22f;

    [Header("Damage")]
    public float damage = 20f;

    [Header("Collision")]
    public LayerMask hitMask = ~0;

    [Tooltip("Root penembak; collider miliknya diabaikan.")]
    public Transform ignoreRoot;

    [Header("Events")]
    public BulletHitEvent onHit;

    static readonly RaycastHit[] hitBuffer = new RaycastHit[16];
    static readonly Collider[] overlapBuffer = new Collider[16];

    Vector3 velocity;
    float gravityScale;
    bool checkedSpawnOverlap;
    float dieAt;
    bool hitDone;

    [System.Serializable]
    public class BulletHitEvent : UnityEngine.Events.UnityEvent<RaycastHit> { }

    void Awake()
    {
        dieAt = Time.time + lifetime;
    }

    /// <summary>Dipanggil penembak tepat setelah Instantiate (gerak lurus tanpa gravitasi).</summary>
    public void Launch(Vector3 direction, Transform shooter, float bulletSpeed, float bulletLifetime, LayerMask mask)
    {
        Launch(direction.normalized * bulletSpeed, shooter, bulletLifetime, mask, 0f);
    }

    /// <summary>Dipanggil penembak dengan kecepatan awal dan gravitasi agar lintasan sama dengan WaterSpray.</summary>
    public void Launch(Vector3 initialVelocity, Transform shooter, float bulletLifetime, LayerMask mask, float gravity)
    {
        if (initialVelocity.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(initialVelocity.normalized, Vector3.up);

        // Peluru hanya pembawa damage; yang terlihat adalah air dari WaterSpray.
        foreach (Renderer part in GetComponentsInChildren<Renderer>()) part.enabled = false;

        velocity = initialVelocity;
        speed = initialVelocity.magnitude;
        gravityScale = gravity;
        checkedSpawnOverlap = false;
        ignoreRoot = shooter;
        lifetime = bulletLifetime;
        hitMask = mask;
        dieAt = Time.time + Mathf.Max(0.05f, bulletLifetime);
    }

    void Update()
    {
        if (hitDone) return;

        if (!checkedSpawnOverlap)
        {
            checkedSpawnOverlap = true;
            int overlapCount = Physics.OverlapSphereNonAlloc(transform.position, radius, overlapBuffer,
                hitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlapCount; i++)
            {
                Collider col = overlapBuffer[i];
                if (col == null || IsShooter(col)) continue;
                PestEnemy pest = col.GetComponentInParent<PestEnemy>();
                if (pest != null && pest.IsAlive)
                {
                    Vector3 pt = col.ClosestPoint(transform.position);
                    ApplyHit(col, pt, -transform.forward, default);
                    return;
                }
            }
        }

        if (gravityScale != 0f) velocity += Physics.gravity * (gravityScale * Time.deltaTime);

        Vector3 displacement = velocity * Time.deltaTime;
        float step = displacement.magnitude;
        if (step > 0.0001f)
        {
            int count = Physics.SphereCastNonAlloc(transform.position, radius, displacement / step,
                hitBuffer, step + radius, hitMask, QueryTriggerInteraction.Ignore);

            float bestPestDist = float.MaxValue;
            RaycastHit bestPestHit = default;
            float bestSolidDist = float.MaxValue;
            RaycastHit bestSolidHit = default;

            for (int i = 0; i < count; i++)
            {
                RaycastHit h = hitBuffer[i];
                Collider col = h.collider;
                if (col == null || IsShooter(col)) continue;

                PestEnemy pest = col.GetComponentInParent<PestEnemy>();
                if (pest != null)
                {
                    if (!pest.IsAlive) continue;
                    if (h.distance < bestPestDist)
                    {
                        bestPestDist = h.distance;
                        bestPestHit = h;
                    }
                    continue;
                }

                if (h.distance < bestSolidDist)
                {
                    bestSolidDist = h.distance;
                    bestSolidHit = h;
                }
            }

            // Hama yang menempel di batang pohon tetap diprioritaskan agar semprotan tidak tertelan collider pohon.
            if (bestPestDist < float.MaxValue && bestPestDist <= bestSolidDist + 0.65f)
            {
                OnHit(bestPestHit);
                return;
            }

            if (bestSolidDist < float.MaxValue)
            {
                OnHit(bestSolidHit);
                return;
            }

            transform.position += displacement;
            if (velocity.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(velocity, Vector3.up);
        }

        if (Time.time >= dieAt) Destroy(gameObject);
    }

    bool IsShooter(Collider other)
    {
        if (ignoreRoot == null || other == null) return false;
        Transform t = other.transform;
        return t == ignoreRoot || t.IsChildOf(ignoreRoot);
    }

    void OnHit(RaycastHit hit)
    {
        ApplyHit(hit.collider, hit.point, hit.normal, hit);
    }

    void ApplyHit(Collider collider, Vector3 hitPoint, Vector3 hitNormal, RaycastHit rawHit)
    {
        hitDone = true;

        IDamageable damageable = collider != null ? collider.GetComponentInParent<IDamageable>() : null;

        // Peluru tidak merusak pohon. Penebangan hanya lewat kapak (mode FPS).
        if (damageable != null && !(damageable is TreeDurability))
            damageable.ApplyDamage(damage, hitPoint);

        SprayWeapon.SplashAt(hitPoint, hitNormal);
        onHit?.Invoke(rawHit);
        Destroy(gameObject);
    }
}
