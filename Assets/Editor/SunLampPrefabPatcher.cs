using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// [Editor] Menambal bagian dalam model 3D Sun Lamp (Assets/Resources/Models/prop_lamp.prefab)
/// dengan housing internal, reflektor metalik, 3 tabung lampu sun-lamp menyala, dan kaca depan
/// tanpa mengubah ukuran luar prefab. Juga merender pratinjau multi-sudut untuk inspeksi visual.
/// </summary>
public static class SunLampPrefabPatcher
{
    const string PrefabPath = "Assets/Resources/Models/prop_lamp.prefab";
    const string MaterialDir = "Assets/Resources/Models/Materials";
    const string ScratchDir = "C:/Users/nabil/.gemini/antigravity/brain/46dd8006-1529-4cae-b02a-d18c1c2d9f6e/scratch";
    const string InteriorName = "SunLampInterior";
    const int BakeLayer = 31;

    [MenuItem("Tools/Gatekeeper/Models/Patch Sun Lamp Interior")]
    public static void PatchSunLampInterior()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Directory.CreateDirectory(MaterialDir);

        Material innerShellMat = EnsureLitMaterial(
            MaterialDir + "/SunLamp_InnerShell.mat",
            new Color(0.20f, 0.25f, 0.18f, 1f),
            metallic: 0.18f,
            smoothness: 0.25f,
            transparent: false,
            emission: Color.black);

        Material reflectorMat = EnsureLitMaterial(
            MaterialDir + "/SunLamp_Reflector.mat",
            new Color(0.86f, 0.88f, 0.80f, 1f),
            metallic: 0.62f,
            smoothness: 0.72f,
            transparent: false,
            emission: Color.black);

        Material bulbMat = EnsureLitMaterial(
            MaterialDir + "/SunLamp_BulbEmissive.mat",
            new Color(1f, 0.96f, 0.80f, 1f),
            metallic: 0.05f,
            smoothness: 0.85f,
            transparent: false,
            emission: new Color(1.65f, 1.42f, 0.85f, 1f));

        Material glassMat = EnsureLitMaterial(
            MaterialDir + "/SunLamp_FrontGlass.mat",
            new Color(1f, 0.97f, 0.86f, 0.20f),
            metallic: 0.05f,
            smoothness: 0.88f,
            transparent: true,
            emission: Color.black);

        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform existing = contents.transform.Find(InteriorName);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            GameObject interior = new GameObject(InteriorName);
            interior.transform.SetParent(contents.transform, false);
            interior.transform.localPosition = new Vector3(0f, 0.378f, -0.012f);
            interior.transform.localRotation = Quaternion.Euler(-6.56f, 0f, 0f);
            interior.transform.localScale = Vector3.one;

            Transform parent = interior.transform;

            // Cangkang dalam & penutup dasar (menutup seluruh rongga belakang grill & ujung pipa kaki).
            CreateBox(parent, "InnerBackWall", innerShellMat,
                new Vector3(0f, 0.01f, 0.075f), Quaternion.identity, new Vector3(0.515f, 0.34f, 0.05f));
            CreateBox(parent, "InnerFloorPlate", innerShellMat,
                new Vector3(0f, -0.154f, -0.02f), Quaternion.identity, new Vector3(0.525f, 0.028f, 0.235f));
            CreateBox(parent, "InnerTopCap", innerShellMat,
                new Vector3(0f, 0.172f, -0.02f), Quaternion.identity, new Vector3(0.515f, 0.028f, 0.225f));
            CreateBox(parent, "InnerSideLeft", innerShellMat,
                new Vector3(-0.254f, 0.01f, -0.02f), Quaternion.identity, new Vector3(0.028f, 0.335f, 0.225f));
            CreateBox(parent, "InnerSideRight", innerShellMat,
                new Vector3(0.254f, 0.01f, -0.02f), Quaternion.identity, new Vector3(0.028f, 0.335f, 0.225f));

            // Panel reflektor metalik di belakang & sekeliling lampu.
            CreateBox(parent, "ReflectorBack", reflectorMat,
                new Vector3(0f, 0.01f, 0.042f), Quaternion.identity, new Vector3(0.485f, 0.305f, 0.018f));
            CreateBox(parent, "ReflectorTop", reflectorMat,
                new Vector3(0f, 0.148f, -0.012f), Quaternion.Euler(22f, 0f, 0f), new Vector3(0.485f, 0.016f, 0.115f));
            CreateBox(parent, "ReflectorBottom", reflectorMat,
                new Vector3(0f, -0.128f, -0.012f), Quaternion.Euler(-22f, 0f, 0f), new Vector3(0.485f, 0.016f, 0.115f));
            CreateBox(parent, "ReflectorLeft", reflectorMat,
                new Vector3(-0.234f, 0.01f, -0.012f), Quaternion.Euler(0f, -22f, 0f), new Vector3(0.016f, 0.295f, 0.115f));
            CreateBox(parent, "ReflectorRight", reflectorMat,
                new Vector3(0.234f, 0.01f, -0.012f), Quaternion.Euler(0f, 22f, 0f), new Vector3(0.016f, 0.295f, 0.115f));

            // 3 tabung lampu sun-lamp horizontal dengan soket ujung.
            float[] bulbY = { -0.082f, 0.01f, 0.102f };
            for (int i = 0; i < bulbY.Length; i++)
            {
                float y = bulbY[i];
                CreateCylinder(parent, "SunBulb_" + i, bulbMat,
                    new Vector3(0f, y, -0.025f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.038f, 0.222f, 0.038f));
                CreateCylinder(parent, "BulbSocket_L_" + i, innerShellMat,
                    new Vector3(-0.226f, y, -0.025f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.046f, 0.016f, 0.046f));
                CreateCylinder(parent, "BulbSocket_R_" + i, innerShellMat,
                    new Vector3(0.226f, y, -0.025f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.046f, 0.016f, 0.046f));
            }

            // Kaca depan tipis tepat di belakang grill depan.
            CreateBox(parent, "FrontGlass", glassMat,
                new Vector3(0f, 0.01f, -0.122f), Quaternion.identity, new Vector3(0.515f, 0.34f, 0.008f));

            PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        RenderPreviews();
        Debug.Log("[SunLampPrefabPatcher] Patched prop_lamp.prefab interior and rendered previews.");
    }

    static Material EnsureLitMaterial(string path, Color baseColor, float metallic, float smoothness,
        bool transparent, Color emission)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        mat.SetColor("_BaseColor", baseColor);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);

        if (transparent)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
        else
        {
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_ZWrite", 1f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.One);
            mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = -1;
        }

        if (emission.maxColorComponent > 0.001f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    static GameObject CreateBox(Transform parent, string name, Material mat, Vector3 localPos,
        Quaternion localRot, Vector3 localScale)
    {
        return CreatePrimitive(PrimitiveType.Cube, parent, name, mat, localPos, localRot, localScale);
    }

    static GameObject CreateCylinder(Transform parent, string name, Material mat, Vector3 localPos,
        Quaternion localRot, Vector3 localScale)
    {
        return CreatePrimitive(PrimitiveType.Cylinder, parent, name, mat, localPos, localRot, localScale);
    }

    static GameObject CreatePrimitive(PrimitiveType type, Transform parent, string name, Material mat,
        Vector3 localPos, Quaternion localRot, Vector3 localScale)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;

        Collider col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        if (renderer != null) renderer.sharedMaterial = mat;
        return go;
    }

    static void RenderPreviews()
    {
        Directory.CreateDirectory(ScratchDir);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) return;

        List<Light> disabledLights = new List<Light>();
        bool prevFog = RenderSettings.fog;
        AmbientMode prevAmbientMode = RenderSettings.ambientMode;
        Color prevAmbientLight = RenderSettings.ambientLight;
        float prevAmbientIntensity = RenderSettings.ambientIntensity;
        float prevReflectionIntensity = RenderSettings.reflectionIntensity;
        bool prevAsyncShader = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;

        GameObject studio = new GameObject("SunLampPreviewStudio");
        Camera cam = null;
        RenderTexture rt = null;
        Texture2D tex = null;

        try
        {
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (l.enabled)
                {
                    l.enabled = false;
                    disabledLights.Add(l);
                }
            }

            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.28f, 0.30f, 0.26f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 0.25f;

            studio.transform.position = new Vector3(0f, -600f, 0f);
            studio.layer = BakeLayer;

            GameObject inst = Object.Instantiate(prefab, studio.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            SetLayerRecursive(studio, BakeLayer);

            AddLight(studio.transform, "Key", Quaternion.Euler(28f, 35f, 0f), new Color(1f, 0.96f, 0.88f), 1.05f);
            AddLight(studio.transform, "BackKey", Quaternion.Euler(28f, 200f, 0f), new Color(0.86f, 0.92f, 1f), 0.75f);

            GameObject camGo = new GameObject("PreviewCamera");
            camGo.transform.SetParent(studio.transform, false);
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.22f, 0.28f, 0.20f, 1f);
            cam.cullingMask = 1 << BakeLayer;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            cam.allowHDR = false;
            cam.allowMSAA = true;

            UniversalAdditionalCameraData urp = cam.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing = false;
            urp.antialiasing = AntialiasingMode.None;

            rt = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            rt.Create();
            cam.targetTexture = rt;
            tex = new Texture2D(512, 512, TextureFormat.RGBA32, false);

            Vector3 target = studio.transform.position + new Vector3(0f, 0.33f, 0f);
            RenderAngle(cam, rt, tex, target, target + new Vector3(0f, 0.14f, -1.65f), ScratchDir + "/sunlamp_front.png");
            RenderAngle(cam, rt, tex, target, target + new Vector3(1.15f, 0.35f, -1.25f), ScratchDir + "/sunlamp_angle.png");
            RenderAngle(cam, rt, tex, target, target + new Vector3(-0.35f, 0.25f, 1.65f), ScratchDir + "/sunlamp_back.png");
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = prevAsyncShader;
            RenderSettings.fog = prevFog;
            RenderSettings.ambientMode = prevAmbientMode;
            RenderSettings.ambientLight = prevAmbientLight;
            RenderSettings.ambientIntensity = prevAmbientIntensity;
            RenderSettings.reflectionIntensity = prevReflectionIntensity;
            foreach (Light l in disabledLights)
                if (l != null) l.enabled = true;

            if (cam != null) cam.targetTexture = null;
            if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
            if (tex != null) Object.DestroyImmediate(tex);
            Object.DestroyImmediate(studio);
        }
    }

    static void RenderAngle(Camera cam, RenderTexture rt, Texture2D tex, Vector3 target, Vector3 camPos, string path)
    {
        cam.transform.position = camPos;
        cam.transform.LookAt(target, Vector3.up);
        cam.Render();
        cam.Render();

        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;

        File.WriteAllBytes(path, tex.EncodeToPNG());
    }

    static void AddLight(Transform parent, string name, Quaternion rot, Color col, float intensity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.rotation = rot;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = col;
        l.intensity = intensity;
        l.cullingMask = 1 << BakeLayer;
        l.shadows = LightShadows.None;
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        for (int i = 0; i < go.transform.childCount; i++)
            SetLayerRecursive(go.transform.GetChild(i).gameObject, layer);
    }
}
