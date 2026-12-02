using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public class MenuForestBreeze : MonoBehaviour
{
    [SerializeField] Transform[] trees;
    [SerializeField] Transform character;
    [SerializeField] Camera menuCamera;
    [SerializeField] Material leafMaterial;
    [SerializeField, Range(0f, 0.04f)] float crownSway = 0.014f;
    [SerializeField, Min(4f)] float leafInterval = 8f;

    // The mist samples world XZ with a (-0.09, 0.04) time offset.
    static readonly Vector3 Wind = new Vector3(0.09f, 0f, -0.04f).normalized;

    public Vector3 WindAt(Vector3 worldPosition)
    {
        return isActiveAndEnabled ? Wind * Strength(Vector3.Dot(worldPosition, Wind) * -0.43f) : Vector3.zero;
    }

    float Strength(float phase)
    {
        return crownSway * (0.30f + 0.50f * Mathf.Sin(clock * 1.35f + phase)
            + 0.20f * Mathf.Sin(clock * 2.2f + phase * 1.7f));
    }

    class Crown
    {
        public MeshFilter filter;
        public Mesh source, mesh;
        public Vector3[] rest, posed;
        public float[] weights;
        public Vector3 localWind;
        public float phase;
    }

    readonly List<Crown> crowns = new List<Crown>();
    Mesh leafMesh;
    Transform leaf;
    Vector3 leafStart;
    float clock, nextSway, nextLeaf = 2.5f, leafAge;
    int leafCount;

    void Awake()
    {
        foreach (Transform tree in trees)
        {
            if (tree == null) continue;
            foreach (MeshFilter filter in tree.GetComponentsInChildren<MeshFilter>())
                PrepareCrown(filter);
        }

        if (menuCamera == null || character == null || leafMaterial == null) return;
        var obj = new GameObject("Drifting Leaf");
        leaf = obj.transform;
        leaf.SetParent(transform, false);
        leafMesh = MakeLeaf();
        obj.AddComponent<MeshFilter>().sharedMesh = leafMesh;
        var renderer = obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = leafMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        obj.SetActive(false);
    }

    void PrepareCrown(MeshFilter filter)
    {
        Mesh source = filter.sharedMesh;
        if (source == null || !source.isReadable) return;
        var rest = source.vertices;
        if (rest.Length == 0) return;
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        var heights = new float[rest.Length];
        for (int i = 0; i < rest.Length; i++)
        {
            heights[i] = filter.transform.TransformPoint(rest[i]).y;
            low = Mathf.Min(low, heights[i]);
            high = Mathf.Max(high, heights[i]);
        }
        for (int i = 0; i < heights.Length; i++)
        {
            float h = Mathf.InverseLerp(low, high, heights[i]);
            float bend = Mathf.InverseLerp(0.38f, 1f, h);
            heights[i] = bend * bend;
        }

        var mesh = Instantiate(source);
        mesh.MarkDynamic();
        Vector3 localWind = filter.transform.InverseTransformVector(Wind * (high - low));
        Bounds bounds = mesh.bounds;
        bounds.Expand(new Vector3(Mathf.Abs(localWind.x), Mathf.Abs(localWind.y),
            Mathf.Abs(localWind.z)) * 0.10f);
        mesh.bounds = bounds;
        filter.sharedMesh = mesh;
        crowns.Add(new Crown {
            filter = filter, source = source, mesh = mesh, rest = rest,
            posed = new Vector3[rest.Length], weights = heights, localWind = localWind,
            phase = Vector3.Dot(filter.transform.position, Wind) * -0.43f
        });
    }

    void Update()
    {
        clock += Time.unscaledDeltaTime;
        if (clock >= nextSway)
        {
            nextSway = clock + 1f / 30f;
            foreach (var c in crowns)
            {
                Vector3 offset = c.localWind * Strength(c.phase);
                for (int i = 0; i < c.rest.Length; i++)
                    c.posed[i] = c.rest[i] + offset * c.weights[i];
                c.mesh.SetVertices(c.posed, 0, c.posed.Length, MeshUpdateFlags.DontRecalculateBounds);
            }
        }

        if (leaf == null) return;
        if (clock >= nextLeaf)
        {
            float depth = menuCamera.WorldToViewportPoint(character.position).z + 1.8f;
            float x = 0.54f + 0.10f * Mathf.PingPong(leafCount * 0.63f, 1f);
            leafStart = menuCamera.ViewportToWorldPoint(new Vector3(x, 1.03f, depth));
            leafAge = 0f;
            leafCount++;
            nextLeaf = clock + Mathf.Max(leafInterval, 6f) + Mathf.Sin(leafCount);
            leaf.gameObject.SetActive(true);
        }
        if (!leaf.gameObject.activeSelf) return;
        leafAge += Time.unscaledDeltaTime;
        leaf.position = leafStart + Wind * (0.52f * leafAge)
            + Vector3.down * (0.68f * leafAge)
            + menuCamera.transform.right * (0.12f * Mathf.Sin(leafAge * 3.6f));
        leaf.rotation = menuCamera.transform.rotation * Quaternion.Euler(
            28f * Mathf.Sin(leafAge * 3.1f), leafAge * 88f, 22f * Mathf.Sin(leafAge * 2.1f));
        leaf.localScale = Vector3.one * Mathf.Clamp01((5f - leafAge) * 2f);
        if (leafAge >= 5f) leaf.gameObject.SetActive(false);
    }

    static Mesh MakeLeaf()
    {
        var mesh = new Mesh { name = "Folded Leaf" };
        mesh.vertices = new[] {
            new Vector3(-0.13f,-0.035f,0f), new Vector3(-0.035f,0.047f,0f),
            new Vector3(0.13f,0.035f,0f), new Vector3(0.025f,-0.048f,0f),
            new Vector3(0f,0f,-0.017f)
        };
        mesh.triangles = new[] { 0,1,4, 1,2,4, 2,3,4, 3,0,4, 4,1,0, 4,2,1, 4,3,2, 4,0,3 };
        mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        mesh.RecalculateBounds();
        return mesh;
    }

    void OnDestroy()
    {
        foreach (var c in crowns)
        {
            if (c.filter != null) c.filter.sharedMesh = c.source;
            Destroy(c.mesh);
        }
        if (leafMesh != null) Destroy(leafMesh);
    }
}
