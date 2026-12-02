using UnityEngine;

// The edit-mode preview and runtime instance use the same fit. Only the
// component and source FBX reference are serialized into the scene.
[ExecuteAlways, DefaultExecutionOrder(100)]
public class MenuHat : MonoBehaviour
{
    [SerializeField] GameObject hatModel;
    [SerializeField] MenuForestBreeze breeze;
    GameObject holder;
    Mesh mesh;
    Transform brim;
    Vector3[] rest, posed;
    float[] flex;
    float radius;

    void OnEnable()
    {
        if (hatModel == null) return;
        var body = GetComponentInChildren<MeshFilter>();
        if (body == null || body.sharedMesh == null || !body.sharedMesh.isReadable) return;

        bool playing = Application.IsPlaying(gameObject);
        holder = new GameObject("Topi Penjaga");
        holder.hideFlags = HideFlags.DontSave;
        holder.transform.SetParent(transform, false);
        var instance = Instantiate(hatModel, holder.transform, false);
        instance.hideFlags = HideFlags.DontSave;
        var filter = instance.GetComponentInChildren<MeshFilter>();
        brim = filter.transform;

        // Meshy hat has a horizontal brim in its original XY plane and ears
        // along +Z. Use actual imported bounds to account for FBX axis baking.
        Vector3 size = filter.sharedMesh.bounds.size;
        Vector3 axis = size.y < size.z ? Vector3.up : Vector3.forward;
        Vector3[] points = filter.sharedMesh.vertices;
        float center = Vector3.Dot(filter.sharedMesh.bounds.center, axis);
        float span = Vector3.Dot(size, axis);
        float positive = 0f, negative = 0f;
        foreach (var p in points)
        {
            Vector3 delta = p - filter.sharedMesh.bounds.center;
            float h = Vector3.Dot(p, axis) - center;
            float r = Vector3.ProjectOnPlane(delta, axis).sqrMagnitude;
            if (h > span * 0.3f) positive = Mathf.Max(positive, r);
            if (h < -span * 0.3f) negative = Mathf.Max(negative, r);
        }
        if (positive > negative) axis = -axis;
        Vector3 up = transform.InverseTransformDirection(brim.TransformDirection(axis));
        holder.transform.localRotation = Quaternion.FromToRotation(up, Vector3.up);

        Bounds hat = LocalBounds(points, brim);
        Vector3[] bodyPoints = body.sharedMesh.vertices;
        Bounds bodyBounds = LocalBounds(bodyPoints, body.transform);
        float crownFloor = bodyBounds.min.y + bodyBounds.size.y * 0.80f;
        Bounds hair = new Bounds();
        bool first = true;
        foreach (Vector3 p in bodyPoints)
        {
            Vector3 q = transform.InverseTransformPoint(body.transform.TransformPoint(p));
            if (q.y < crownFloor) continue;
            if (first) { hair = new Bounds(q, Vector3.zero); first = false; }
            else hair.Encapsulate(q);
        }
        float scale = Mathf.Max(hair.size.x * 1.53f / hat.size.x, hair.size.z * 1.52f / hat.size.z);
        holder.transform.localScale = Vector3.one * scale;
        Vector3 seat = new Vector3(hat.center.x, hat.min.y + hat.size.y * 0.21f, hat.center.z);
        holder.transform.localPosition = new Vector3(hair.center.x,
            bodyBounds.max.y - bodyBounds.size.y * 0.104f, hair.center.z) - seat * scale;

        if (!playing) return;
        var idle = GetComponent<MenuCharacterIdle>();
        if (idle != null && idle.Head != null) holder.transform.SetParent(idle.Head, true);
        mesh = Instantiate(filter.sharedMesh);
        mesh.MarkDynamic();
        filter.sharedMesh = mesh;
        rest = points;
        posed = new Vector3[points.Length];
        flex = new float[points.Length];
        Vector3 mid = mesh.bounds.center;
        for (int i = 0; i < points.Length; i++)
        {
            flex[i] = Vector3.ProjectOnPlane(points[i] - mid, axis).magnitude;
            radius = Mathf.Max(radius, flex[i]);
        }
        for (int i = 0; i < flex.Length; i++)
            flex[i] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius * 0.57f, radius, flex[i]));
        var bounds = mesh.bounds;
        bounds.Expand(radius * 0.22f);
        mesh.bounds = bounds;
    }

    Bounds LocalBounds(Vector3[] vertices, Transform source)
    {
        var matrix = transform.worldToLocalMatrix * source.localToWorldMatrix;
        var bounds = new Bounds(matrix.MultiplyPoint3x4(vertices[0]), Vector3.zero);
        foreach (var p in vertices) bounds.Encapsulate(matrix.MultiplyPoint3x4(p));
        return bounds;
    }

    void LateUpdate()
    {
        if (mesh == null || breeze == null) return;
        Vector3 wind = brim.InverseTransformDirection(breeze.WindAt(brim.position));
        Vector3 up = brim.InverseTransformDirection(transform.up);
        Vector3 center = mesh.bounds.center;
        for (int i = 0; i < rest.Length; i++)
        {
            float lift = Vector3.Dot(rest[i] - center, wind);
            posed[i] = rest[i] + flex[i] * (wind * radius + up * (lift * 1.7f));
        }
        mesh.SetVertices(posed, 0, posed.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
    }

    void OnDisable()
    {
        if (Application.IsPlaying(gameObject)) { Destroy(holder); Destroy(mesh); }
        else { if (holder != null) DestroyImmediate(holder); if (mesh != null) DestroyImmediate(mesh); }
        holder = null;
        mesh = null;
        radius = 0f;
    }
}
