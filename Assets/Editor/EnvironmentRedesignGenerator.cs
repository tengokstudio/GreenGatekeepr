using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Procedural low-poly redesign generator for Ground (flat grid, elevated outer terrain,
/// widened sand shore, painted ground texture) and detailed Grass / Stone / Chopped Wood scatters.
/// Menu: Tools > Models > Redesign Ground & Scatter
/// </summary>
public static class EnvironmentRedesignGenerator
{
    const string OutputMeshDir = "Assets/3dAssets/Redesigned";
    const string OutputTexDir = "Assets/Textures";
    const string OutputMatDir = "Assets/Materials";
    const string ResourceModelDir = "Assets/Resources/Models";

    // Playable grid is 48x48 centered at origin -> [-24, +24]
    const float GridHalf = 24f;
    const float SeaLevel = -0.6f;

    // Island radii (grass edge & widened sand edge)
    const float GrassHalfX = 29.5f;
    const float GrassHalfZ = 28.5f;
    const float SandExtraWidth = 6.5f; // Widened sand shore on all sides
    const float SkirtExtraWidth = 4.5f; // Underwater slope to seabed

    [MenuItem("Tools/Models/Redesign Ground & Scatter", priority = 62)]
    public static void RunFromMenu()
    {
        GenerateAll();
    }

    public static void GenerateAll()
    {
        EnsureDir(OutputMeshDir);
        EnsureDir(OutputTexDir);
        EnsureDir(OutputMatDir);
        EnsureDir(ResourceModelDir);

        // 1. Textures & Materials
        Texture2D groundTex = GenerateGroundPaintedTexture(1024);
        Material groundMat = CreateOrUpdateLitMaterial(
            OutputMatDir + "/Mat_GroundPainted.mat", groundTex, 0.08f);

        Texture2D detailTex = GenerateDetailPaletteTexture(256);
        Material detailMat = CreateOrUpdateLitMaterial(
            OutputMatDir + "/Mat_EnvDetail.mat", detailTex, 0.14f);

        // 2. Meshes (shared obstacle list prevents rocks/logs/grass from overlapping props or each other)
        List<Vector3> obstacles = new List<Vector3>
        {
            new Vector3(0f, -27.5f, 4.0f),    // Pond
            new Vector3(8.5f, -28.0f, 4.5f),  // Shop
            new Vector3(-8.5f, -27.5f, 4.5f), // Decomposer
            new Vector3(12.0f, 7.5f, 3.2f),   // Nest_Right
            new Vector3(-12.0f, -7.0f, 3.2f)  // Nest_Left
        };

        Mesh groundMesh = BuildGroundMesh();
        SaveMeshAsset(groundMesh, OutputMeshDir + "/Ground_Redesigned.asset");

        Mesh rockMesh = BuildRockScatterMesh(obstacles);
        SaveMeshAsset(rockMesh, OutputMeshDir + "/RockScatter_Redesigned.asset");

        Mesh logMesh = BuildLogScatterMesh(obstacles);
        SaveMeshAsset(logMesh, OutputMeshDir + "/LogScatter_Redesigned.asset");

        Mesh grassMesh = BuildGrassScatterMesh(obstacles);
        SaveMeshAsset(grassMesh, OutputMeshDir + "/GrassScatter_Redesigned.asset");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 3. Prefabs in Resources/Models
        SaveModelPrefab("ground_main", groundMesh, groundMat, true);
        SaveModelPrefab("scatter_grass", grassMesh, detailMat, false);
        SaveModelPrefab("scatter_rocks", rockMesh, detailMat, false);
        SaveModelPrefab("scatter_logs", logMesh, detailMat, false);

        ModelLibrary.ClearCache();

        // 4. Update active scene objects if present
        ApplyToActiveScene(groundMesh, groundMat, grassMesh, rockMesh, logMesh, detailMat);

        Debug.Log("[EnvironmentRedesign] Ground + Grass/Stone/Log redesigned & applied.");
    }

    // =========================================================================
    // ISLAND SHAPE & HEIGHT FIELD
    // =========================================================================
    static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    static float Hash2(float x, float z)
    {
        float h = Mathf.Sin(x * 127.1f + z * 311.7f) * 43758.5453123f;
        return h - Mathf.Floor(h);
    }

    static float ValueNoise(float x, float z)
    {
        float ix = Mathf.Floor(x);
        float iz = Mathf.Floor(z);
        float fx = x - ix;
        float fz = z - iz;
        float ux = fx * fx * (3f - 2f * fx);
        float uz = fz * fz * (3f - 2f * fz);

        float a = Hash2(ix, iz);
        float b = Hash2(ix + 1f, iz);
        float c = Hash2(ix, iz + 1f);
        float d = Hash2(ix + 1f, iz + 1f);

        return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uz);
    }

    static float Fbm(float x, float z, int octaves = 3)
    {
        float val = 0f;
        float amp = 0.5f;
        float freq = 1f;
        for (int i = 0; i < octaves; i++)
        {
            val += amp * ValueNoise(x * freq, z * freq);
            freq *= 2.07f;
            amp *= 0.5f;
        }
        return val;
    }

    /// <summary>
    /// Signed-ish normalized distance from island center:
    /// <= 1.0 means inside grass boundary; 1.0..1.22 is widened sand shore.
    /// </summary>
    static float IslandMetric(float x, float z, out float shoreNoise)
    {
        // Organic coastline wobble
        float angle = Mathf.Atan2(z, x);
        shoreNoise = (Mathf.Sin(angle * 3f + 0.4f) * 0.9f
                    + Mathf.Cos(angle * 5f - 1.1f) * 0.55f
                    + (Fbm(x * 0.08f + 11f, z * 0.08f + 7f, 2) - 0.5f) * 2.2f);

        // Extend -Z slightly around building plaza (Shop/Pond/Decomposer at z ~ -27.5..-28)
        float plazaBump = Mathf.Exp(-Mathf.Pow(x / 13f, 2f)) * SmoothStep(-18f, -29f, z) * 2.8f;

        float rx = GrassHalfX + shoreNoise;
        float rz = GrassHalfZ + shoreNoise * 0.85f + plazaBump;

        // Squircle (p=4) gives a natural rounded-square island around the 48x48 grid
        float nx = Mathf.Abs(x) / Mathf.Max(1f, rx);
        float nz = Mathf.Abs(z) / Mathf.Max(1f, rz);
        return Mathf.Pow(Mathf.Pow(nx, 4f) + Mathf.Pow(nz, 4f), 0.25f);
    }

    /// <summary>
    /// Mask 0..1 where 1 = inside flat building plaza (Shop, Pond, Decomposer).
    /// </summary>
    static float PlazaFlatMask(float x, float z)
    {
        float mx = 1f - SmoothStep(10.5f, 14.5f, Mathf.Abs(x));
        float mz = SmoothStep(-32.5f, -29.5f, z) * (1f - SmoothStep(-24.5f, -22.5f, z));
        return mx * mz;
    }

    /// <summary>
    /// Ground height at world (x, z).
    /// Inside grid [-24, 24] -> mostly flat (y = 0).
    /// Outside grid -> gentle low-poly volume/hills, then sloping down across widened sand to seabed.
    /// </summary>
    public static float GroundHeight(float x, float z)
    {
        // Keep inside 48x48 grid completely flat for clean grid placement
        if (Mathf.Abs(x) <= GridHalf && Mathf.Abs(z) <= GridHalf)
            return 0f;

        // Distance outside the 48x48 grid + organic noise so hill rise isn't a straight ruler line
        float dx = Mathf.Max(0f, Mathf.Abs(x) - GridHalf);
        float dz = Mathf.Max(0f, Mathf.Abs(z) - GridHalf);
        float outGridDist = Mathf.Sqrt(dx * dx + dz * dz);
        float edgeWobble = (Fbm(x * 0.16f + 4.1f, z * 0.16f - 2.3f, 2) - 0.5f) * 1.4f;
        float outerWeight = SmoothStep(0.0f, 5.8f, Mathf.Max(0f, outGridDist + edgeWobble * SmoothStep(0.2f, 2.5f, outGridDist)));

        // Keep building plaza flat
        outerWeight *= (1f - PlazaFlatMask(x, z));

        float shoreNoise;
        float metric = IslandMetric(x, z, out shoreNoise);

        // Gentle hill volume outside grid
        float hillNoise = Fbm(x * 0.10f + 3.7f, z * 0.10f - 5.2f, 3);
        float hillHeight = (0.35f + hillNoise * 1.15f) * outerWeight;

        // Taper hills down smoothly before reaching the sand shore
        float grassFade = 1f - SmoothStep(0.84f, 1.01f, metric);
        float y = hillHeight * grassFade;

        // Shore & widened sand slope:
        float sandEndMetric = 1f + SandExtraWidth / GrassHalfX; // ~1.22
        float skirtEndMetric = sandEndMetric + SkirtExtraWidth / GrassHalfX; // ~1.37

        if (metric > 0.95f)
        {
            float shoreT = SmoothStep(0.95f, sandEndMetric, metric);
            float beachY = Mathf.Lerp(0.04f, SeaLevel - 0.05f, shoreT);
            float blend = SmoothStep(0.95f, 1.04f, metric);
            y = Mathf.Lerp(y, beachY, blend);

            if (metric > sandEndMetric)
            {
                float deepT = SmoothStep(sandEndMetric, skirtEndMetric, metric);
                y = Mathf.Lerp(y, -1.25f, deepT);
            }
        }

        return y;
    }

    static Vector3 GroundNormal(float x, float z)
    {
        const float eps = 0.12f;
        float hL = GroundHeight(x - eps, z);
        float hR = GroundHeight(x + eps, z);
        float hD = GroundHeight(x, z - eps);
        float hU = GroundHeight(x, z + eps);
        return new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
    }

    // =========================================================================
    // GROUND MESH (High-Res Jittered Outer Grid + Analytical Smooth Normals)
    // =========================================================================
    static Mesh BuildGroundMesh()
    {
        const int res = 160;
        const float span = 82f; // [-41, +41]
        float half = span * 0.5f;
        float step = span / res;

        Vector3[,] grid = new Vector3[res + 1, res + 1];
        Vector3[,] norms = new Vector3[res + 1, res + 1];
        float[,] metrics = new float[res + 1, res + 1];
        int[,] vertIdx = new int[res + 1, res + 1];

        for (int iz = 0; iz <= res; iz++)
        {
            for (int ix = 0; ix <= res; ix++)
            {
                float x = -half + ix * step;
                float z = -half + iz * step;

                // Jitter vertices outside the flat 48x48 grid to break regular Mach-band rows
                if (ix > 0 && ix < res && iz > 0 && iz < res &&
                    (Mathf.Abs(x) > GridHalf + 0.6f || Mathf.Abs(z) > GridHalf + 0.6f))
                {
                    x += (Hash2(ix * 13.7f, iz * 29.3f) - 0.5f) * step * 0.52f;
                    z += (Hash2(ix * 41.1f + 7f, iz * 17.9f) - 0.5f) * step * 0.52f;
                }

                float y = GroundHeight(x, z);
                grid[ix, iz] = new Vector3(x, y, z);
                norms[ix, iz] = GroundNormal(x, z);
                float sn;
                metrics[ix, iz] = IslandMetric(x, z, out sn);
                vertIdx[ix, iz] = -1;
            }
        }

        float maxMetric = 1f + (SandExtraWidth + SkirtExtraWidth) / GrassHalfX + 0.03f;

        List<Vector3> verts = new List<Vector3>((res + 1) * (res + 1));
        List<Vector3> normals = new List<Vector3>((res + 1) * (res + 1));
        List<Vector2> uvs = new List<Vector2>((res + 1) * (res + 1));
        List<int> tris = new List<int>(res * res * 6);

        System.Func<int, int, int> getVert = (ix, iz) =>
        {
            int existing = vertIdx[ix, iz];
            if (existing >= 0) return existing;
            Vector3 p = grid[ix, iz];
            int idx = verts.Count;
            verts.Add(p);
            normals.Add(norms[ix, iz]);
            uvs.Add(new Vector2((p.x + half) / span, (p.z + half) / span));
            vertIdx[ix, iz] = idx;
            return idx;
        };

        for (int iz = 0; iz < res; iz++)
        {
            for (int ix = 0; ix < res; ix++)
            {
                float m00 = metrics[ix, iz];
                float m10 = metrics[ix + 1, iz];
                float m01 = metrics[ix, iz + 1];
                float m11 = metrics[ix + 1, iz + 1];

                if (m00 > maxMetric && m10 > maxMetric && m01 > maxMetric && m11 > maxMetric)
                    continue;

                int i00 = getVert(ix, iz);
                int i10 = getVert(ix + 1, iz);
                int i01 = getVert(ix, iz + 1);
                int i11 = getVert(ix + 1, iz + 1);

                bool flip = ((ix + iz) & 1) == 1;
                if (!flip)
                {
                    tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i10);
                }
                else
                {
                    tris.Add(i00); tris.Add(i01); tris.Add(i10);
                    tris.Add(i10); tris.Add(i01); tris.Add(i11);
                }
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "Ground_Redesigned";
        mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    // =========================================================================
    // PAINTED GROUND TEXTURE
    // =========================================================================
    internal static Texture2D GenerateGroundPaintedTexture(int size,
        Rect[] stationBounds = null, string outputPath = null)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.name = "Ground_Painted";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        const float span = 82f;
        float half = span * 0.5f;

        Color cMeadow = new Color(0.35f, 0.58f, 0.27f);
        Color cMoss = new Color(0.26f, 0.47f, 0.22f);
        Color cWarmGrass = new Color(0.49f, 0.67f, 0.29f);
        Color cHillGrass = new Color(0.31f, 0.52f, 0.24f);
        Color cDirt = new Color(0.58f, 0.45f, 0.30f);
        Color cDirtLight = new Color(0.68f, 0.55f, 0.38f);
        Color cSandDry = new Color(0.90f, 0.81f, 0.58f);
        Color cSandGrain = new Color(0.84f, 0.74f, 0.50f);
        Color cSandWet = new Color(0.68f, 0.57f, 0.38f);

        Color[] pixels = new Color[size * size];

        for (int py = 0; py < size; py++)
        {
            float z = -half + (py + 0.5f) / size * span;
            for (int px = 0; px < size; px++)
            {
                float x = -half + (px + 0.5f) / size * span;

                // Painted brush-like multi-scale noise
                float n1 = Fbm(x * 0.13f + 2.1f, z * 0.13f + 4.3f, 3);
                float n2 = Fbm(x * 0.42f - 6.4f, z * 0.42f + 1.9f, 2);
                float dapple = Fbm(x * 1.1f + 9f, z * 1.1f - 3f, 2);

                // Base grass painting
                Color col = Color.Lerp(cMoss, cMeadow, SmoothStep(0.28f, 0.68f, n1));
                col = Color.Lerp(col, cWarmGrass, SmoothStep(0.54f, 0.85f, n2) * 0.75f);

                // Subtle darker richness on elevated outer hills
                float dx = Mathf.Max(0f, Mathf.Abs(x) - GridHalf);
                float dz = Mathf.Max(0f, Mathf.Abs(z) - GridHalf);
                float outGrid = SmoothStep(0.5f, 4.5f, Mathf.Sqrt(dx * dx + dz * dz));
                col = Color.Lerp(col, cHillGrass, outGrid * 0.42f);

                // Subtle painted dirt path around Shop / Pond / Decomposer plaza + center path
                float plazaDist = Mathf.Max(Mathf.Abs(x) - 10.5f, Mathf.Abs(z + 27.2f) - 2.6f);
                float plazaDirt = 1f - SmoothStep(-0.8f, 1.8f, plazaDist + (n2 - 0.5f) * 1.4f);
                float pathToGrid = (1f - SmoothStep(1.1f, 2.8f, Mathf.Abs(x + (n1 - 0.5f) * 1.5f)))
                                 * SmoothStep(-27.5f, -24.5f, z)
                                 * (1f - SmoothStep(-19.5f, -15.0f, z));
                float dirtMask = Mathf.Clamp01(Mathf.Max(plazaDirt * 0.82f, pathToGrid * 0.55f));
                if (stationBounds != null)
                {
                    dirtMask = 0f;
                    foreach (Rect bounds in stationBounds)
                    {
                        float localX = (x - bounds.center.x) / (bounds.width * 0.5f + 0.6f);
                        float localZ = (z - bounds.center.y) / (bounds.height * 0.5f + 0.6f);
                        float distance = Mathf.Sqrt(localX * localX + localZ * localZ);
                        float roughness = (n2 - 0.5f) * 0.30f + (dapple - 0.5f) * 0.12f;
                        dirtMask = Mathf.Max(dirtMask,
                            (1f - SmoothStep(0.55f, 1.20f, distance + roughness)) * 0.82f);
                    }
                }
                Color dirtCol = Color.Lerp(cDirt, cDirtLight, dapple);
                col = Color.Lerp(col, dirtCol, dirtMask);

                // Micro-dapple brushstroke variation
                col *= (0.94f + dapple * 0.12f);

                // Widened sand shore transition
                float sn;
                float metric = IslandMetric(x, z, out sn);
                float sandMask = SmoothStep(0.955f, 1.025f, metric + (n2 - 0.5f) * 0.035f);
                if (sandMask > 0.001f)
                {
                    float sandRipple = Fbm(x * 0.65f, z * 0.65f + 12f, 2);
                    Color sand = Color.Lerp(cSandGrain, cSandDry, sandRipple);

                    // Wet sand near/below sea level
                    float wetMask = SmoothStep(1.10f, 1.21f, metric);
                    sand = Color.Lerp(sand, cSandWet, wetMask * 0.85f);

                    col = Color.Lerp(col, sand, sandMask);
                }

                pixels[py * size + px] = col;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(true);

        string path = outputPath ?? OutputTexDir + "/Ground_Painted.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // =========================================================================
    // DETAIL PALETTE TEXTURE
    // =========================================================================
    static Texture2D GenerateDetailPaletteTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "EnvDetail_Palette";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        // 8 horizontal bands (each band is 1/8 height), gradient along U (0..1)
        Color[][] bands =
        {
            // 0: Grass lush (base dark -> mid -> sunlit tip)
            new[] { new Color(0.18f, 0.38f, 0.16f), new Color(0.32f, 0.60f, 0.24f), new Color(0.55f, 0.80f, 0.33f) },
            // 1: Grass warm/olive
            new[] { new Color(0.24f, 0.42f, 0.17f), new Color(0.45f, 0.64f, 0.25f), new Color(0.70f, 0.78f, 0.34f) },
            // 2: Stone cool slate
            new[] { new Color(0.28f, 0.30f, 0.33f), new Color(0.47f, 0.50f, 0.53f), new Color(0.67f, 0.70f, 0.72f) },
            // 3: Stone mossy/warm
            new[] { new Color(0.33f, 0.36f, 0.28f), new Color(0.49f, 0.54f, 0.41f), new Color(0.64f, 0.69f, 0.54f) },
            // 4: Wood bark
            new[] { new Color(0.22f, 0.14f, 0.09f), new Color(0.36f, 0.23f, 0.15f), new Color(0.49f, 0.33f, 0.22f) },
            // 5: Wood heartwood / rings
            new[] { new Color(0.62f, 0.45f, 0.28f), new Color(0.80f, 0.63f, 0.41f), new Color(0.91f, 0.78f, 0.56f) },
            // 6: Wildflower accent
            new[] { new Color(0.88f, 0.76f, 0.28f), new Color(0.96f, 0.90f, 0.55f), new Color(0.98f, 0.96f, 0.85f) },
            // 7: Pebble warm
            new[] { new Color(0.40f, 0.37f, 0.32f), new Color(0.58f, 0.54f, 0.47f), new Color(0.73f, 0.69f, 0.61f) },
        };

        Color[] pixels = new Color[size * size];
        for (int py = 0; py < size; py++)
        {
            int band = Mathf.Clamp((py * bands.Length) / size, 0, bands.Length - 1);
            Color[] cols = bands[band];
            for (int px = 0; px < size; px++)
            {
                float u = (px + 0.5f) / size;
                Color c = u < 0.5f
                    ? Color.Lerp(cols[0], cols[1], u * 2f)
                    : Color.Lerp(cols[1], cols[2], (u - 0.5f) * 2f);
                pixels[py * size + px] = c;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        string path = OutputTexDir + "/EnvDetail_Palette.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Vector2 PaletteUV(int band, float u)
    {
        float v = (band + 0.5f) / 8f;
        return new Vector2(Mathf.Clamp01(u), v);
    }

    static bool OverlapsObstacle(List<Vector3> obstacles, float x, float z, float radius)
    {
        for (int i = 0; i < obstacles.Count; i++)
        {
            Vector3 o = obstacles[i];
            float dx = x - o.x;
            float dz = z - o.y;
            float minDist = radius + o.z;
            if (dx * dx + dz * dz < minDist * minDist) return true;
        }
        return false;
    }

    // =========================================================================
    // GRASS SCATTER (Detailed Multi-Blade Low-Poly Tufts)
    // =========================================================================
    static Mesh BuildGrassScatterMesh(List<Vector3> obstacles)
    {
        System.Random rng = new System.Random(1042);
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        int targetTufts = 360;
        int placed = 0;
        int attempts = 0;

        while (placed < targetTufts && attempts < 4500)
        {
            attempts++;
            float x = Mathf.Lerp(-GrassHalfX + 1.5f, GrassHalfX - 1.5f, (float)rng.NextDouble());
            float z = Mathf.Lerp(-GrassHalfZ + 1.5f, GrassHalfZ - 1.5f, (float)rng.NextDouble());

            float sn;
            float metric = IslandMetric(x, z, out sn);
            if (metric > 0.94f) continue; // Keep off sand shore
            if (PlazaFlatMask(x, z) > 0.25f) continue; // Keep off shop/pond/decomposer plaza
            if (OverlapsObstacle(obstacles, x, z, 0.70f)) continue;

            // Sparser inside playable grid (mostly near edges), denser outside grid
            bool inGrid = Mathf.Abs(x) < GridHalf - 0.8f && Mathf.Abs(z) < GridHalf - 0.8f;
            if (inGrid && rng.NextDouble() > 0.24) continue;

            float groundY = GroundHeight(x, z);
            int blades = 5 + rng.Next(3); // 5..7 blades per tuft
            int band = rng.NextDouble() < 0.72 ? 0 : 1;
            float tuftScale = inGrid ? Mathf.Lerp(0.75f, 1.05f, (float)rng.NextDouble())
                                     : Mathf.Lerp(0.95f, 1.45f, (float)rng.NextDouble());

            for (int b = 0; b < blades; b++)
            {
                float yaw = (b / (float)blades) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.65f;
                float radialOffset = Mathf.Lerp(0.02f, 0.14f, (float)rng.NextDouble()) * tuftScale;
                float h = Mathf.Lerp(0.28f, 0.56f, (float)rng.NextDouble()) * tuftScale;
                float w = Mathf.Lerp(0.045f, 0.075f, (float)rng.NextDouble()) * tuftScale;
                float bend = Mathf.Lerp(0.10f, 0.26f, (float)rng.NextDouble()) * tuftScale;

                Vector3 basePos = new Vector3(
                    x + Mathf.Cos(yaw) * radialOffset,
                    groundY - 0.04f,
                    z + Mathf.Sin(yaw) * radialOffset);

                AddGrassBlade(verts, uvs, tris, basePos, yaw, h, w, bend, band);
            }

            placed++;
        }

        Mesh mesh = new Mesh();
        mesh.name = "GrassScatter_Redesigned";
        mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void AddGrassBlade(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 basePos, float yaw, float height, float halfWidth, float bend, int band)
    {
        Vector3 outDir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
        Vector3 sideDir = new Vector3(-outDir.z, 0f, outDir.x);

        // 3-segment curved blade (7 vertices, 5 triangles, double-sided or outward+inward)
        Vector3 p0L = basePos - sideDir * halfWidth;
        Vector3 p0R = basePos + sideDir * halfWidth;

        Vector3 mid1 = basePos + outDir * (bend * 0.35f) + Vector3.up * (height * 0.45f);
        Vector3 p1L = mid1 - sideDir * (halfWidth * 0.68f);
        Vector3 p1R = mid1 + sideDir * (halfWidth * 0.68f);

        Vector3 mid2 = basePos + outDir * (bend * 0.72f) + Vector3.up * (height * 0.78f);
        Vector3 p2L = mid2 - sideDir * (halfWidth * 0.32f);
        Vector3 p2R = mid2 + sideDir * (halfWidth * 0.32f);

        Vector3 tip = basePos + outDir * bend + Vector3.up * height;

        // Add both front & back faces for crisp visibility from isometric & first-person angles
        AddQuadDoubleSided(verts, uvs, tris, p0L, p0R, p1R, p1L, PaletteUV(band, 0.08f), PaletteUV(band, 0.45f));
        AddQuadDoubleSided(verts, uvs, tris, p1L, p1R, p2R, p2L, PaletteUV(band, 0.45f), PaletteUV(band, 0.78f));

        int idx = verts.Count;
        verts.Add(p2L); verts.Add(p2R); verts.Add(tip);
        uvs.Add(PaletteUV(band, 0.78f)); uvs.Add(PaletteUV(band, 0.78f)); uvs.Add(PaletteUV(band, 0.98f));
        tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);

        int idxB = verts.Count;
        verts.Add(p2R); verts.Add(p2L); verts.Add(tip);
        uvs.Add(PaletteUV(band, 0.78f)); uvs.Add(PaletteUV(band, 0.78f)); uvs.Add(PaletteUV(band, 0.98f));
        tris.Add(idxB); tris.Add(idxB + 1); tris.Add(idxB + 2);
    }

    static void AddQuadDoubleSided(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvBottom, Vector2 uvTop)
    {
        int i = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
        uvs.Add(uvBottom); uvs.Add(uvBottom); uvs.Add(uvTop); uvs.Add(uvTop);
        tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);

        int j = verts.Count;
        verts.Add(b); verts.Add(a); verts.Add(d); verts.Add(c);
        uvs.Add(uvBottom); uvs.Add(uvBottom); uvs.Add(uvTop); uvs.Add(uvTop);
        tris.Add(j); tris.Add(j + 1); tris.Add(j + 2);
        tris.Add(j); tris.Add(j + 2); tris.Add(j + 3);
    }

    // =========================================================================
    // STONE SCATTER (Faceted Icosahedron Rock Clusters)
    // =========================================================================
    static Mesh BuildRockScatterMesh(List<Vector3> obstacles)
    {
        System.Random rng = new System.Random(2088);
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        int targetClusters = 48;
        int placed = 0;
        int attempts = 0;

        while (placed < targetClusters && attempts < 2500)
        {
            attempts++;
            float x = Mathf.Lerp(-GrassHalfX - 1.5f, GrassHalfX + 1.5f, (float)rng.NextDouble());
            float z = Mathf.Lerp(-GrassHalfZ - 1.5f, GrassHalfZ + 1.5f, (float)rng.NextDouble());

            float sn;
            float metric = IslandMetric(x, z, out sn);
            if (metric > 1.06f) continue; // Keep on grass or inner sand rim
            if (PlazaFlatMask(x, z) > 0.2f) continue;

            // Keep rocks outside planting grid so they don't clip planted trees
            if (Mathf.Abs(x) < GridHalf + 0.5f && Mathf.Abs(z) < GridHalf + 0.5f) continue;

            float mainRadius = Mathf.Lerp(0.42f, 0.85f, (float)rng.NextDouble());
            float clusterRadius = mainRadius * 1.9f;
            if (OverlapsObstacle(obstacles, x, z, clusterRadius)) continue;

            float groundY = GroundHeight(x, z);
            float mainYaw = (float)rng.NextDouble() * Mathf.PI * 2f;
            int band = rng.NextDouble() < 0.6 ? 2 : 3;

            AddFacetedRock(verts, uvs, tris, new Vector3(x, groundY - mainRadius * 0.28f, z),
                new Vector3(mainRadius * 1.15f, mainRadius * 0.72f, mainRadius * 0.95f),
                mainYaw, band, rng);

            // 1-2 smaller companion stones
            int companions = 1 + rng.Next(2);
            for (int c = 0; c < companions; c++)
            {
                float ca = mainYaw + (c == 0 ? 1.4f : -1.7f) + (float)(rng.NextDouble() - 0.5) * 0.6f;
                float dist = mainRadius * Mathf.Lerp(0.85f, 1.35f, (float)rng.NextDouble());
                float cr = mainRadius * Mathf.Lerp(0.32f, 0.52f, (float)rng.NextDouble());
                float cx = x + Mathf.Cos(ca) * dist;
                float cz = z + Mathf.Sin(ca) * dist;
                float cy = GroundHeight(cx, cz) - cr * 0.28f;
                int cBand = rng.NextDouble() < 0.5 ? band : 7;

                AddFacetedRock(verts, uvs, tris, new Vector3(cx, cy, cz),
                    new Vector3(cr * 1.1f, cr * 0.68f, cr * 0.9f),
                    ca + 0.8f, cBand, rng);
            }

            obstacles.Add(new Vector3(x, z, clusterRadius));
            placed++;
        }

        Mesh mesh = new Mesh();
        mesh.name = "RockScatter_Redesigned";
        mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void AddFacetedRock(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 center, Vector3 scale, float yaw, int band, System.Random rng)
    {
        // Base icosahedron vertices
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        Vector3[] icoVerts =
        {
            new Vector3(-1,  t,  0), new Vector3( 1,  t,  0), new Vector3(-1, -t,  0), new Vector3( 1, -t,  0),
            new Vector3( 0, -1,  t), new Vector3( 0,  1,  t), new Vector3( 0, -1, -t), new Vector3( 0,  1, -t),
            new Vector3( t,  0, -1), new Vector3( t,  0,  1), new Vector3(-t,  0, -1), new Vector3(-t,  0,  1)
        };

        int[] icoTris =
        {
            0,11,5,  0,5,1,   0,1,7,   0,7,10,  0,10,11,
            1,5,9,   5,11,4,  11,10,2, 10,7,6,  7,1,8,
            3,9,4,   3,4,2,   3,2,6,   3,6,8,   3,8,9,
            4,9,5,   2,4,11,  6,2,10,  8,6,7,   9,8,1
        };

        Quaternion rot = Quaternion.Euler(
            (float)(rng.NextDouble() - 0.5) * 18f,
            yaw * Mathf.Rad2Deg,
            (float)(rng.NextDouble() - 0.5) * 18f);

        Vector3[] deformed = new Vector3[icoVerts.Length];
        for (int i = 0; i < icoVerts.Length; i++)
        {
            Vector3 v = icoVerts[i].normalized;
            float jitter = Mathf.Lerp(0.76f, 1.24f, (float)rng.NextDouble());
            v *= jitter;
            // Flatten bottom slightly so rock sits grounded
            if (v.y < -0.35f) v.y = -0.35f + (v.y + 0.35f) * 0.25f;
            v = Vector3.Scale(v, scale);
            deformed[i] = center + rot * v;
        }

        // Emit flat-shaded triangles with height-based palette U
        for (int i = 0; i < icoTris.Length; i += 3)
        {
            Vector3 a = deformed[icoTris[i]];
            Vector3 b = deformed[icoTris[i + 1]];
            Vector3 c = deformed[icoTris[i + 2]];

            Vector3 triMid = (a + b + c) / 3f;
            Vector3 outward = triMid - center;
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, outward) < 0f) n = -n;
            n.Normalize();
            float upness = Mathf.Clamp01(n.y * 0.5f + 0.5f);

            Vector2 uv = PaletteUV(band, Mathf.Lerp(0.15f, 0.92f, upness));
            AddOutwardTri(verts, uvs, tris, a, b, c, uv, uv, uv, outward);
        }
    }

    // =========================================================================
    // CHOPPED WOOD SCATTER (Felled Logs, Branch Stubs, Stumps)
    // =========================================================================
    static Mesh BuildLogScatterMesh(List<Vector3> obstacles)
    {
        System.Random rng = new System.Random(3099);
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        int targetLogs = 24;
        int placed = 0;
        int attempts = 0;

        while (placed < targetLogs && attempts < 5000)
        {
            attempts++;
            float x = Mathf.Lerp(-GrassHalfX + 1.5f, GrassHalfX - 1.5f, (float)rng.NextDouble());
            float z = Mathf.Lerp(-GrassHalfZ + 1.5f, GrassHalfZ - 1.5f, (float)rng.NextDouble());

            float sn;
            float metric = IslandMetric(x, z, out sn);
            if (metric > 0.94f) continue;
            if (PlazaFlatMask(x, z) > 0.2f) continue;
            if (Mathf.Abs(x) < GridHalf + 0.6f && Mathf.Abs(z) < GridHalf + 0.6f) continue;

            float logFootprint = 1.25f;
            if (OverlapsObstacle(obstacles, x, z, logFootprint)) continue;

            float yaw = (float)rng.NextDouble() * Mathf.PI * 2f;

            if (rng.NextDouble() < 0.6)
            {
                // Felled log aligned to terrain slope
                float len = Mathf.Lerp(1.35f, 2.15f, (float)rng.NextDouble());
                float rad = Mathf.Lerp(0.19f, 0.27f, (float)rng.NextDouble());
                AddChoppedLogOnGround(verts, uvs, tris, x, z, yaw, len, rad, true, rng);
                obstacles.Add(new Vector3(x, z, len * 0.55f + rad));

                if (rng.NextDouble() < 0.45)
                {
                    float yaw2 = yaw + Mathf.Lerp(-0.30f, 0.30f, (float)rng.NextDouble());
                    Vector3 off = new Vector3(-Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * (rad * 2.5f);
                    float x2 = x + off.x;
                    float z2 = z + off.z;
                    if (IslandMetric(x2, z2, out sn) <= 0.94f && !OverlapsObstacle(obstacles, x2, z2, len * 0.42f))
                    {
                        AddChoppedLogOnGround(verts, uvs, tris, x2, z2,
                            yaw2, len * 0.78f, rad * 0.82f, false, rng);
                        obstacles.Add(new Vector3(x2, z2, len * 0.45f + rad));
                    }
                }
            }
            else
            {
                // Tree stump (embedded cleanly at minY, rising above maxY) + small resting log nearby
                float rad = Mathf.Lerp(0.24f, 0.34f, (float)rng.NextDouble());
                float h = Mathf.Lerp(0.46f, 0.64f, (float)rng.NextDouble());
                float minY = GroundHeight(x, z);
                float maxY = minY;
                for (int k = 0; k < 8; k++)
                {
                    float ka = (k / 8f) * Mathf.PI * 2f;
                    float sy = GroundHeight(x + Mathf.Cos(ka) * rad * 1.45f, z + Mathf.Sin(ka) * rad * 1.45f);
                    if (sy < minY) minY = sy;
                    if (sy > maxY) maxY = sy;
                }
                float totalStumpH = (maxY - minY) + h + 0.08f;
                AddTreeStump(verts, uvs, tris, new Vector3(x, minY - 0.08f, z), yaw, totalStumpH, rad);
                obstacles.Add(new Vector3(x, z, rad * 1.8f));

                float lx = x + Mathf.Cos(yaw) * (rad + 0.95f);
                float lz = z + Mathf.Sin(yaw) * (rad + 0.95f);
                if (IslandMetric(lx, lz, out sn) <= 0.94f && !OverlapsObstacle(obstacles, lx, lz, 0.65f))
                {
                    AddChoppedLogOnGround(verts, uvs, tris, lx, lz,
                        yaw + 1.1f, 0.95f, 0.17f, false, rng);
                    obstacles.Add(new Vector3(lx, lz, 0.65f));
                }
            }

            placed++;
        }

        Mesh mesh = new Mesh();
        mesh.name = "LogScatter_Redesigned";
        mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void AddChoppedLogOnGround(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        float cx, float cz, float yaw, float length, float radius, bool withStub, System.Random rng)
    {
        float halfLen = length * 0.5f;
        float cos = Mathf.Cos(yaw);
        float sin = Mathf.Sin(yaw);
        Vector3 axisXZ = new Vector3(cos, 0f, -sin);
        Vector3 sideXZ = new Vector3(sin, 0f, cos);

        // Sample terrain across 7 length steps x 3 lateral offsets so convex ridges never slice the log
        System.Func<float, float> maxAcrossWidth = (tNorm) =>
        {
            float along = (tNorm - 0.5f) * length;
            float px = cx + axisXZ.x * along;
            float pz = cz + axisXZ.z * along;
            float h0 = GroundHeight(px, pz);
            float hL = GroundHeight(px - sideXZ.x * radius, pz - sideXZ.z * radius);
            float hR = GroundHeight(px + sideXZ.x * radius, pz + sideXZ.z * radius);
            return Mathf.Max(h0, Mathf.Max(hL, hR));
        };

        float yA = maxAcrossWidth(0f);
        float yB = maxAcrossWidth(1f);

        // Lift center line above any intermediate convex hump so bottom stays flush (>= -0.02m)
        float maxHump = 0f;
        for (int s = 1; s <= 5; s++)
        {
            float tNorm = s / 6f;
            float lineY = Mathf.Lerp(yA, yB, tNorm);
            float surfY = maxAcrossWidth(tNorm);
            float diff = surfY - lineY;
            if (diff > maxHump) maxHump = diff;
        }

        float centerY = (yA + yB) * 0.5f + maxHump + radius * 0.88f;
        Vector3 dir = new Vector3(axisXZ.x * length, yB - yA, axisXZ.z * length).normalized;
        Quaternion rot = Quaternion.FromToRotation(Vector3.right, dir);

        AddChoppedLog(verts, uvs, tris, new Vector3(cx, centerY, cz), rot, length, radius, withStub, rng);
    }

    static void AddChoppedLog(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 center, Quaternion rot, float length, float radius, bool withStub, System.Random rng)
    {
        const int sides = 8;
        float halfLen = length * 0.5f;

        Vector3[] ringA = new Vector3[sides];
        Vector3[] ringB = new Vector3[sides];
        Vector3[] innerA = new Vector3[sides];
        Vector3[] innerB = new Vector3[sides];

        for (int i = 0; i < sides; i++)
        {
            float a = (i / (float)sides) * Mathf.PI * 2f;
            float rJitter = 1f + (float)(rng.NextDouble() - 0.5) * 0.10f;
            float rA = radius * rJitter;
            float rB = radius * 0.88f * rJitter;
            float y = Mathf.Sin(a);
            float z = Mathf.Cos(a);

            float chopSkew = y * radius * 0.30f;

            ringA[i] = center + rot * new Vector3(-halfLen, y * rA, z * rA);
            ringB[i] = center + rot * new Vector3(halfLen + chopSkew, y * rB, z * rB);
            innerA[i] = center + rot * new Vector3(-halfLen, y * rA * 0.78f, z * rA * 0.78f);
            innerB[i] = center + rot * new Vector3(halfLen + chopSkew, y * rB * 0.78f, z * rB * 0.78f);
        }

        Vector3 capCenterA = center + rot * new Vector3(-halfLen, 0f, 0f);
        Vector3 capCenterB = center + rot * new Vector3(halfLen, 0f, 0f);
        Vector3 endANormal = rot * Vector3.left;
        Vector3 endBNormal = rot * Vector3.right;

        // Bark sides + cut end rims (guaranteed outward normals)
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            float shade = 0.25f + 0.6f * (0.5f + 0.5f * Mathf.Sin((i / (float)sides) * Mathf.PI * 2f));
            Vector2 barkUV = PaletteUV(4, shade);

            Vector3 quadMid = (ringA[i] + ringA[next] + ringB[next] + ringB[i]) * 0.25f;
            Vector3 axisProj = Vector3.Lerp(capCenterA, capCenterB, 0.5f);
            AddOutwardQuad(verts, uvs, tris, ringA[i], ringA[next], ringB[next], ringB[i], barkUV, quadMid - axisProj);

            Vector2 rimUV = PaletteUV(4, 0.72f);
            AddOutwardQuad(verts, uvs, tris, ringA[next], ringA[i], innerA[i], innerA[next], rimUV, endANormal);
            AddOutwardQuad(verts, uvs, tris, ringB[i], ringB[next], innerB[next], innerB[i], rimUV, endBNormal);
        }

        // Heartwood cut caps (guaranteed outward normals)
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            AddOutwardTri(verts, uvs, tris, capCenterA, innerA[next], innerA[i],
                PaletteUV(5, 0.85f), PaletteUV(5, 0.35f), PaletteUV(5, 0.35f), endANormal);
            AddOutwardTri(verts, uvs, tris, capCenterB, innerB[i], innerB[next],
                PaletteUV(5, 0.85f), PaletteUV(5, 0.35f), PaletteUV(5, 0.35f), endBNormal);
        }

        // Optional chopped branch stub
        if (withStub)
        {
            Vector3 stubBase = center + rot * new Vector3(halfLen * 0.15f, radius * 0.55f, 0f);
            Vector3 stubDir = (rot * new Vector3(0.45f, 0.85f, 0.25f)).normalized;
            AddStub(verts, uvs, tris, stubBase, stubDir, radius * 0.38f, radius * 0.9f);
        }
    }

    static void AddTreeStump(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 baseCenter, float yaw, float height, float radius)
    {
        const int sides = 8;
        Quaternion rot = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);

        Vector3[] bot = new Vector3[sides];
        Vector3[] top = new Vector3[sides];
        Vector3[] innerTop = new Vector3[sides];

        for (int i = 0; i < sides; i++)
        {
            float a = (i / (float)sides) * Mathf.PI * 2f;
            float flare = (i % 2 == 0) ? 1.48f : 1.15f; // Root buttress flare
            float rBot = radius * flare;
            float rTop = radius * 0.86f;

            bot[i] = baseCenter + rot * new Vector3(Mathf.Cos(a) * rBot, 0f, Mathf.Sin(a) * rBot);
            top[i] = baseCenter + rot * new Vector3(Mathf.Cos(a) * rTop, height, Mathf.Sin(a) * rTop);
            innerTop[i] = baseCenter + rot * new Vector3(Mathf.Cos(a) * rTop * 0.78f, height, Mathf.Sin(a) * rTop * 0.78f);
        }

        Vector3 midCenter = baseCenter + Vector3.up * (height * 0.5f);
        Vector3 topCenter = baseCenter + Vector3.up * height;

        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            Vector2 barkUV = PaletteUV(4, 0.3f + (i % 3) * 0.2f);
            Vector3 sideMid = (bot[i] + bot[next] + top[next] + top[i]) * 0.25f;
            AddOutwardQuad(verts, uvs, tris, bot[i], bot[next], top[next], top[i], barkUV, sideMid - midCenter);
            AddOutwardQuad(verts, uvs, tris, top[i], top[next], innerTop[next], innerTop[i], PaletteUV(4, 0.75f), Vector3.up);
        }

        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            AddOutwardTri(verts, uvs, tris, topCenter, innerTop[i], innerTop[next],
                PaletteUV(5, 0.88f), PaletteUV(5, 0.4f), PaletteUV(5, 0.4f), Vector3.up);
        }
    }

    static void AddStub(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 origin, Vector3 dir, float radius, float length)
    {
        const int sides = 6;
        Quaternion q = Quaternion.FromToRotation(Vector3.up, dir);
        Vector3[] bot = new Vector3[sides];
        Vector3[] top = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = (i / (float)sides) * Mathf.PI * 2f;
            bot[i] = origin + q * new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            top[i] = origin + q * new Vector3(Mathf.Cos(a) * radius * 0.75f, length, Mathf.Sin(a) * radius * 0.75f);
        }

        Vector3 midCenter = origin + dir * (length * 0.5f);
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            Vector3 sideMid = (bot[i] + bot[next] + top[next] + top[i]) * 0.25f;
            AddOutwardQuad(verts, uvs, tris, bot[i], bot[next], top[next], top[i], PaletteUV(4, 0.55f), sideMid - midCenter);
        }

        Vector3 capCenter = origin + q * new Vector3(0f, length, 0f);
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            AddOutwardTri(verts, uvs, tris, capCenter, top[i], top[next],
                PaletteUV(5, 0.8f), PaletteUV(5, 0.45f), PaletteUV(5, 0.45f), dir);
        }
    }

    static void AddOutwardQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uv, Vector3 outwardHint)
    {
        Vector3 n = Vector3.Cross(b - a, c - a);
        int i = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
        uvs.Add(uv); uvs.Add(uv); uvs.Add(uv); uvs.Add(uv);

        if (Vector3.Dot(n, outwardHint) >= 0f)
        {
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }
        else
        {
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
            tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
        }
    }

    static void AddOutwardTri(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 a, Vector3 b, Vector3 c, Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector3 outwardHint)
    {
        Vector3 n = Vector3.Cross(b - a, c - a);
        int i = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c);
        uvs.Add(uvA); uvs.Add(uvB); uvs.Add(uvC);

        if (Vector3.Dot(n, outwardHint) >= 0f)
        {
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }
        else
        {
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
        }
    }

    // =========================================================================
    // ASSET & SCENE HELPERS
    // =========================================================================
    static Material CreateOrUpdateLitMaterial(string path, Texture2D tex, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        mat.mainTexture = tex;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void SaveMeshAsset(Mesh mesh, string path)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            existing.name = mesh.name;
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            existing.SetUVs(0, mesh.uv);
            existing.SetTriangles(mesh.triangles, 0);
            existing.RecalculateBounds();
            existing.UploadMeshData(false);
            EditorUtility.SetDirty(existing);
        }
        else
        {
            AssetDatabase.CreateAsset(mesh, path);
        }
    }

    static void SaveModelPrefab(string key, Mesh mesh, Material mat, bool withCollider)
    {
        GameObject root = new GameObject(key);
        MeshFilter mf = root.AddComponent<MeshFilter>();
        mf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(
            OutputMeshDir + "/" + mesh.name + ".asset") ?? mesh;
        MeshRenderer mr = root.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;

        if (withCollider)
        {
            MeshCollider mc = root.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
        }

        string prefabPath = ResourceModelDir + "/" + key + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    static void ApplyToActiveScene(Mesh groundMesh, Material groundMat,
        Mesh grassMesh, Mesh rockMesh, Mesh logMesh, Material detailMat)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        ReplaceSceneObject("Ground3D", "ground_main");
        ReplaceSceneObject("GrassScatter", "scatter_grass");
        ReplaceSceneObject("RockScatter", "scatter_rocks");
        ReplaceSceneObject("LogScatter", "scatter_logs");

        Physics.SyncTransforms();

        GridOverlay grid = UnityEngine.Object.FindFirstObjectByType<GridOverlay>();
        if (grid != null) grid.Rebuild();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void ReplaceSceneObject(string goName, string prefabKey)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ResourceModelDir + "/" + prefabKey + ".prefab");
        if (prefab == null) return;

        GameObject oldGo = GameObject.Find(goName);
        Transform parent = oldGo != null ? oldGo.transform.parent : null;
        int siblingIndex = oldGo != null ? oldGo.transform.GetSiblingIndex() : -1;

        if (oldGo != null)
            UnityEngine.Object.DestroyImmediate(oldGo);

        GameObject fresh = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        fresh.name = goName;
        fresh.transform.localPosition = Vector3.zero;
        fresh.transform.localRotation = Quaternion.identity;
        fresh.transform.localScale = Vector3.one;
        if (siblingIndex >= 0)
            fresh.transform.SetSiblingIndex(siblingIndex);
    }

    static void EnsureDir(string dir)
    {
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
    }
}
