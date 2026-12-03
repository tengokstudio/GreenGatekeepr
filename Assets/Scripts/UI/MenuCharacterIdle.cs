using UnityEngine;

[DisallowMultipleComponent]
public class MenuCharacterIdle : MonoBehaviour
{
    [SerializeField] Texture2D closedEyes;
    [SerializeField, Min(1f)] float breathPeriod = 3.8f;
    [SerializeField, Range(0f, 6f)] float headTurn = 3f;

    Transform chest, head;
    public Transform Head => head;
    Vector3 chestRest;
    float height, elapsed, nextBlink = 2.8f;
    bool blinking;
    Mesh animatedMesh;
    MeshRenderer original;
    SkinnedMeshRenderer skin;
    MaterialPropertyBlock originalProperties, blinkProperties;

    void Awake()
    {
        var filter = GetComponentInChildren<MeshFilter>();
        if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable ||
            !filter.TryGetComponent(out original))
        {
            Debug.LogWarning("Mesh chibi main menu perlu Read/Write untuk animasi idle.", this);
            enabled = false;
            return;
        }

        // Weight the existing pose once. The feet stay planted on the rock.
        animatedMesh = Instantiate(filter.sharedMesh);
        animatedMesh.name = "Menu Chibi Idle";
        var vertices = animatedMesh.vertices;
        Matrix4x4 toRoot = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        Bounds bounds = new Bounds(toRoot.MultiplyPoint3x4(vertices[0]), Vector3.zero);
        for (int i = 1; i < vertices.Length; i++)
            bounds.Encapsulate(toRoot.MultiplyPoint3x4(vertices[i]));

        height = Mathf.Max(bounds.size.y, 0.001f);
        var hips = Joint("Idle Hips", transform, bounds.center);
        chest = Joint("Idle Chest", hips, bounds.center + Vector3.up * (height * 0.015f));
        head = Joint("Idle Head", chest, bounds.center + Vector3.up * (height * 0.18f));
        chestRest = chest.localPosition;
        var bones = new[] { hips, chest, head };

        var visual = new GameObject("Idle Visual");
        visual.layer = original.gameObject.layer;
        visual.transform.SetParent(filter.transform, false);
        skin = visual.AddComponent<SkinnedMeshRenderer>();
        var bind = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            bind[i] = bones[i].worldToLocalMatrix * visual.transform.localToWorldMatrix;
        var weights = new BoneWeight[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            float y = (toRoot.MultiplyPoint3x4(vertices[i]).y - bounds.min.y) / height;
            float upper = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.39f, 0.57f, y));
            float skull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 0.73f, y));

            // The two transition ranges do not overlap. Store only the active
            // bone pair, with its strongest weight first for mobile skinning.
            int lowerBone = skull > 0f ? 1 : 0;
            float higherWeight = skull > 0f ? skull : upper;
            bool higherBoneFirst = higherWeight > 0.5f;
            weights[i] = new BoneWeight {
                boneIndex0 = higherBoneFirst ? lowerBone + 1 : lowerBone,
                weight0 = higherBoneFirst ? higherWeight : 1f - higherWeight,
                boneIndex1 = higherBoneFirst ? lowerBone : lowerBone + 1,
                weight1 = higherBoneFirst ? 1f - higherWeight : higherWeight
            };
        }
        animatedMesh.bindposes = bind;
        animatedMesh.boneWeights = weights;
        skin.sharedMesh = animatedMesh;
        skin.bones = bones;
        skin.rootBone = hips;
        skin.sharedMaterials = original.sharedMaterials;
        skin.shadowCastingMode = original.shadowCastingMode;
        skin.receiveShadows = original.receiveShadows;
        skin.updateWhenOffscreen = true;

        originalProperties = new MaterialPropertyBlock();
        original.GetPropertyBlock(originalProperties);
        blinkProperties = new MaterialPropertyBlock();
        original.GetPropertyBlock(blinkProperties);
        if (closedEyes != null) blinkProperties.SetTexture("_BaseMap", closedEyes);
    }

    Transform Joint(string jointName, Transform parent, Vector3 rootPosition)
    {
        Transform joint = new GameObject(jointName).transform;
        joint.SetParent(parent, false);
        joint.position = transform.TransformPoint(rootPosition);
        return joint;
    }

    void OnEnable()
    {
        if (skin == null) return;
        original.enabled = false;
        skin.enabled = true;
        skin.SetPropertyBlock(originalProperties);
        blinking = false;
    }

    void LateUpdate()
    {
        elapsed += Time.unscaledDeltaTime;
        float breath = 0.5f - 0.5f * Mathf.Cos(elapsed * (2f * Mathf.PI / breathPeriod));
        chest.localPosition = chestRest + Vector3.up * (height * 0.005f * breath);
        chest.localRotation = Quaternion.Euler(-0.75f * breath, 0f, 0f);
        head.localRotation = Quaternion.Euler(0.65f * Mathf.Sin(elapsed * 0.82f),
            headTurn * Mathf.Sin(elapsed * 0.67f), 0.6f * Mathf.Sin(elapsed * 0.46f));

        if (elapsed > nextBlink + 0.13f)
            nextBlink = elapsed + 3.7f + 0.85f * Mathf.Sin(elapsed * 1.3f);
        bool close = closedEyes != null && elapsed >= nextBlink;
        if (close == blinking) return;
        blinking = close;
        skin.SetPropertyBlock(close ? blinkProperties : originalProperties);
    }

    void OnDisable()
    {
        if (skin == null) return;
        skin.enabled = false;
        original.enabled = true;
    }

    void OnDestroy()
    {
        if (animatedMesh != null) Destroy(animatedMesh);
    }
}
