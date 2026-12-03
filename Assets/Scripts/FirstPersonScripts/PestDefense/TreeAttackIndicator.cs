using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [World] Indikator lingkaran kuning di bawah kaki player dengan panah merah
/// yang mengarah ke POHON yang sedang diserang hama (bukan ke arah hamanya).
/// Muncul otomatis hanya saat ada pohon yang sedang digigit hama.
/// </summary>
[DisallowMultipleComponent]
public class TreeAttackIndicator : MonoBehaviour
{
    [Header("References")]
    public PestDefenseGame game;

    [Header("Ring (Lingkaran Bawah Player)")]
    public float ringInnerRadius = 0.72f;
    public float ringOuterRadius = 0.90f;
    public int ringSegments = 48;
    public Color ringColor = new Color(1f, 0.82f, 0.08f, 0.92f);

    [Header("Arrow (Panah Arah Pohon)")]
    public float arrowOffsetFromCenter = 1.06f;
    public float arrowLength = 0.52f;
    public float arrowWidth = 0.50f;
    public Color arrowColor = new Color(0.95f, 0.16f, 0.14f, 0.96f);
    public int maxArrows = 6;

    [Header("Posisi & Animasi")]
    [Tooltip("Ketinggian di atas permukaan tanah agar tidak z-fighting.")]
    public float groundHeightOffset = 0.08f;
    public float pulseSpeed = 5f;
    public float pulseAmplitude = 0.10f;

    readonly List<TreeDurability> attackedTrees = new List<TreeDurability>();
    readonly List<Transform> arrowPool = new List<Transform>();

    Transform visualRoot;
    MeshRenderer ringRenderer;
    Mesh ringMesh;
    Mesh arrowMesh;
    Material ringMaterial;
    Material arrowMaterial;

    void Awake()
    {
        BuildVisuals();
        SetVisible(false);
    }

    void OnDestroy()
    {
        if (visualRoot != null) Destroy(visualRoot.gameObject);
        if (ringMesh != null) Destroy(ringMesh);
        if (arrowMesh != null) Destroy(arrowMesh);
        if (ringMaterial != null) Destroy(ringMaterial);
        if (arrowMaterial != null) Destroy(arrowMaterial);
    }

    void LateUpdate()
    {
        if (game == null) game = PestDefenseGame.Instance;

        bool ended = GameFlowManager.Instance != null && GameFlowManager.Instance.ended;
        if (game == null || ended)
        {
            SetVisible(false);
            return;
        }

        CollectAttackedTrees(game.ActivePests, attackedTrees);
        if (attackedTrees.Count == 0)
        {
            SetVisible(false);
            return;
        }

        Vector3 playerPos = transform.position;
        float groundY = GridOverlay.SampleGroundHeight(playerPos, playerPos.y);
        visualRoot.position = new Vector3(playerPos.x, groundY + groundHeightOffset, playerPos.z);

        // Urutkan pohon terdekat lebih dulu jika jumlahnya melebihi maxArrows.
        if (attackedTrees.Count > 1)
        {
            attackedTrees.Sort((a, b) =>
            {
                float da = HorizontalSqrDistance(playerPos, a.transform.position);
                float db = HorizontalSqrDistance(playerPos, b.transform.position);
                return da.CompareTo(db);
            });
        }

        SetVisible(true);

        float pulse = 1f + Mathf.Sin(Time.unscaledTime * pulseSpeed) * pulseAmplitude;
        int shown = 0;
        int limit = Mathf.Min(attackedTrees.Count, Mathf.Max(1, maxArrows));

        for (int i = 0; i < limit; i++)
        {
            Vector3 toTree = attackedTrees[i].transform.position - playerPos;
            toTree.y = 0f;
            if (toTree.sqrMagnitude < 0.04f) continue;

            Transform arrow = GetOrCreateArrow(shown);
            arrow.gameObject.SetActive(true);
            arrow.localPosition = Vector3.zero;
            arrow.localRotation = Quaternion.LookRotation(toTree.normalized, Vector3.up);
            arrow.localScale = new Vector3(pulse, 1f, pulse);
            shown++;
        }

        for (int i = shown; i < arrowPool.Count; i++)
            if (arrowPool[i] != null) arrowPool[i].gameObject.SetActive(false);

        if (shown == 0)
            SetVisible(false);
    }

    /// <summary>
    /// Kumpulkan daftar pohon unik yang sedang aktif digigit hama hidup.
    /// Jika 2+ hama menyerang pohon yang sama, pohon hanya masuk sekali.
    /// </summary>
    public static void CollectAttackedTrees(IReadOnlyList<PestEnemy> pests, List<TreeDurability> results)
    {
        results.Clear();
        if (pests == null) return;

        for (int i = 0; i < pests.Count; i++)
        {
            PestEnemy pest = pests[i];
            if (pest == null || !pest.IsAttackingTree) continue;

            TreeDurability tree = pest.TargetTree;
            if (tree != null && !results.Contains(tree))
                results.Add(tree);
        }
    }

    void BuildVisuals()
    {
        GameObject rootObj = new GameObject("TreeAttackIndicator_Visual");
        rootObj.hideFlags = HideFlags.DontSave;
        visualRoot = rootObj.transform;

        ringMaterial = CreateIndicatorMaterial(ringColor);
        arrowMaterial = CreateIndicatorMaterial(arrowColor);

        ringMesh = BuildRingMesh(ringInnerRadius, ringOuterRadius, Mathf.Max(16, ringSegments));
        arrowMesh = BuildArrowMesh(arrowOffsetFromCenter, arrowLength, arrowWidth);

        GameObject ringObj = new GameObject("Ring", typeof(MeshFilter), typeof(MeshRenderer));
        ringObj.transform.SetParent(visualRoot, false);
        ringObj.GetComponent<MeshFilter>().sharedMesh = ringMesh;
        ringRenderer = ConfigureRenderer(ringObj.GetComponent<MeshRenderer>(), ringMaterial);

        GetOrCreateArrow(0).gameObject.SetActive(false);
    }

    Transform GetOrCreateArrow(int index)
    {
        while (arrowPool.Count <= index)
        {
            GameObject obj = new GameObject("Arrow_" + arrowPool.Count, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(visualRoot, false);
            obj.GetComponent<MeshFilter>().sharedMesh = arrowMesh;
            ConfigureRenderer(obj.GetComponent<MeshRenderer>(), arrowMaterial);
            arrowPool.Add(obj.transform);
        }
        return arrowPool[index];
    }

    void SetVisible(bool visible)
    {
        if (visualRoot != null && visualRoot.gameObject.activeSelf != visible)
            visualRoot.gameObject.SetActive(visible);
    }

    static MeshRenderer ConfigureRenderer(MeshRenderer renderer, Material material)
    {
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    static Material CreateIndicatorMaterial(Color color)
    {
        Material mat = GridOverlay.CreateMaterial(color);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
        mat.renderQueue = (int)RenderQueue.Transparent + 10;
        return mat;
    }

    public static Mesh BuildRingMesh(float innerRadius, float outerRadius, int segments)
    {
        Mesh mesh = new Mesh { name = "TreeAttackIndicator_Ring" };
        mesh.hideFlags = HideFlags.DontSave;

        int vertCount = segments * 2;
        Vector3[] verts = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        int[] tris = new int[segments * 6];

        float step = Mathf.PI * 2f / segments;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * step;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);

            int v = i * 2;
            verts[v] = new Vector3(cos * innerRadius, 0f, sin * innerRadius);
            verts[v + 1] = new Vector3(cos * outerRadius, 0f, sin * outerRadius);
            normals[v] = Vector3.up;
            normals[v + 1] = Vector3.up;

            int next = ((i + 1) % segments) * 2;
            int t = i * 6;
            // Winding searah jarum jam dilihat dari +Y => normal menghadap +Y.
            tris[t] = v;
            tris[t + 1] = next;
            tris[t + 2] = v + 1;
            tris[t + 3] = next;
            tris[t + 4] = next + 1;
            tris[t + 5] = v + 1;
        }

        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }

    public static Mesh BuildArrowMesh(float baseOffset, float length, float width)
    {
        Mesh mesh = new Mesh { name = "TreeAttackIndicator_Arrow" };
        mesh.hideFlags = HideFlags.DontSave;

        float halfW = width * 0.5f;
        Vector3[] verts =
        {
            new Vector3(-halfW, 0f, baseOffset),
            new Vector3(0f, 0f, baseOffset + length),
            new Vector3(halfW, 0f, baseOffset)
        };
        Vector3[] normals = { Vector3.up, Vector3.up, Vector3.up };
        int[] tris = { 0, 1, 2 };

        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }

    static float HorizontalSqrDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }
}
