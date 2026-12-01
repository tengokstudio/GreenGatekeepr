using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [World] Area gelap: bagian pulau yang tidak kena matahari. Pohon hanya bisa
/// ditanam, tumbuh, dan panen di sana kalau tersinari Lampu Matahari. Di luar
/// area ini lampu tidak diperlukan.
/// Dipasang otomatis oleh <see cref="GameFlowManager"/>.
/// </summary>
[DisallowMultipleComponent]
public class DarkZones : MonoBehaviour
{
    public static DarkZones Instance { get; private set; }

    [System.Serializable]
    public struct Zone
    {
        public Vector2 center; // x, z dunia
        public float radius;
    }

    // Dipilih di dalam area tanam 48x48, jauh dari toko, komposer, kolam, dan sarang.
    public Zone[] zones =
    {
        new Zone { center = new Vector2(-14f, 14f), radius = 6.5f },
        new Zone { center = new Vector2(15f, -12f), radius = 6.5f },
        new Zone { center = new Vector2(-1f, -17f), radius = 6f }
    };

    public Color shade = new Color(0f, 0f, 0.03f, 0.75f);

    public static bool IsDark(Vector3 world)
    {
        if (Instance == null) return false;

        Vector2 point = new Vector2(world.x, world.z);
        for (int i = 0; i < Instance.zones.Length; i++)
        {
            Zone zone = Instance.zones[i];
            if ((point - zone.center).sqrMagnitude <= zone.radius * zone.radius) return true;
        }

        return false;
    }

    /// <summary>Terang, atau gelap tetapi tersinari lampu.</summary>
    public static bool IsPlantable(Vector3 world, SunLampPlacer lamps)
    {
        return !IsDark(world) || (lamps != null && lamps.IsIlluminated(world));
    }

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        Material material = GridOverlay.CreateMaterial(shade);
        for (int i = 0; i < zones.Length; i++) CreateDisc(zones[i], material);
    }

    // Cakram bayangan yang mengikuti tinggi tanah.
    void CreateDisc(Zone zone, Material material)
    {
        const int rings = 6;
        const int segments = 40;

        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();

        for (int ring = 0; ring <= rings; ring++)
        {
            float distance = zone.radius * ring / rings;
            for (int s = 0; s < segments; s++)
            {
                float angle = s * Mathf.PI * 2f / segments;
                Vector3 point = new Vector3(zone.center.x + Mathf.Cos(angle) * distance, 0f,
                    zone.center.y + Mathf.Sin(angle) * distance);
                point.y = GridOverlay.SampleGroundHeight(point, 0f) + 0.07f;
                vertices.Add(point);
            }
        }

        for (int ring = 0; ring < rings; ring++)
        {
            for (int s = 0; s < segments; s++)
            {
                int a = ring * segments + s;
                int b = ring * segments + (s + 1) % segments;
                int c = a + segments;
                int d = b + segments;
                triangles.AddRange(new[] { a, b, c, b, d, c });
            }
        }

        Mesh mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();

        GameObject disc = new GameObject("DarkZone", typeof(MeshFilter), typeof(MeshRenderer));
        disc.transform.SetParent(transform, true);
        disc.GetComponent<MeshFilter>().sharedMesh = mesh;

        MeshRenderer view = disc.GetComponent<MeshRenderer>();
        view.sharedMaterial = material;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows = false;
    }
}
