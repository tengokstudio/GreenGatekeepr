using UnityEngine;

/// <summary>
/// [General] Gerak detail karakter di atas animasi: kedip mata, dan rambut yang
/// ikut berayun saat mulai jalan, berhenti, atau berbalik badan.
/// </summary>
[DisallowMultipleComponent]
public class CharacterDetails : MonoBehaviour
{
    static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

    [Tooltip("Tekstur badan dengan mata tertutup.")]
    public Texture2D closedEyes;
    public Vector2 blinkInterval = new Vector2(2.2f, 4.8f);
    public float blinkDuration = 0.12f;
    [Range(0f, 1f)] public float doubleBlinkChance = 0.2f;

    [Header("Ayunan rambut")]
    public float hairStiffness = 90f;
    public float hairDamping = 9f;
    [Tooltip("Batas ayunan tambahan (derajat).")]
    public float hairLimit = 14f;

    SkinnedMeshRenderer skin;
    MaterialPropertyBlock block;
    float nextBlink;
    float openAt;
    bool closed;

    Transform[] hair;
    Vector3 lastPosition;
    Vector3 lastVelocity;
    float lastYaw;
    // x = ayunan depan-belakang, y = ayunan samping (derajat).
    Vector2 sway;
    Vector2 swaySpeed;

    void Start()
    {
        skin = GetComponentInChildren<SkinnedMeshRenderer>();
        block = new MaterialPropertyBlock();
        nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);

        var found = new System.Collections.Generic.List<Transform>();
        foreach (Transform bone in GetComponentsInChildren<Transform>())
            if (bone.name.StartsWith("Hair")) found.Add(bone);
        hair = found.ToArray();

        lastPosition = transform.position;
        lastYaw = transform.eulerAngles.y;
    }

    void Update()
    {
        if (skin == null || closedEyes == null) return;

        if (!closed && Time.time >= nextBlink)
        {
            SetEyes(true);
            openAt = Time.time + blinkDuration;
        }
        else if (closed && Time.time >= openAt)
        {
            SetEyes(false);
            nextBlink = Time.time + (Random.value < doubleBlinkChance
                ? 0.14f
                : Random.Range(blinkInterval.x, blinkInterval.y));
        }
    }

    void SetEyes(bool shut)
    {
        closed = shut;
        if (shut)
        {
            block.SetTexture(BaseMapId, closedEyes);
            skin.SetPropertyBlock(block);
        }
        else skin.SetPropertyBlock(null);
    }

    // Setelah Animator menulis pose, tambahkan ayunan pegas pada tulang rambut.
    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || hair == null || hair.Length == 0) return;

        Vector3 velocity = (transform.position - lastPosition) / dt;
        Vector3 push = transform.InverseTransformDirection(velocity - lastVelocity);
        float turn = Mathf.DeltaAngle(lastYaw, transform.eulerAngles.y);
        lastPosition = transform.position;
        lastVelocity = velocity;
        lastYaw = transform.eulerAngles.y;

        // Teleport / respawn tidak boleh menyentak rambut.
        if (push.sqrMagnitude < 400f)
            swaySpeed += new Vector2(push.z * 22f, push.x * 22f + Mathf.Clamp(turn, -20f, 20f) * 4f);

        // Langkah waktu dibatasi supaya pegas tetap stabil saat frame turun.
        float step = Mathf.Min(dt, 1f / 30f);
        swaySpeed += (-sway * hairStiffness - swaySpeed * hairDamping) * step;
        sway += swaySpeed * step;
        sway = Vector2.ClampMagnitude(sway, hairLimit);

        Quaternion offset = Quaternion.AngleAxis(sway.x, transform.right) *
                            Quaternion.AngleAxis(-sway.y, transform.forward);
        for (int i = 0; i < hair.Length; i++)
            hair[i].rotation = offset * hair[i].rotation;
    }
}
