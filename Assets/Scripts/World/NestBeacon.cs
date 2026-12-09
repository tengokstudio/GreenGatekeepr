using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [World] Membuat sarang hama menyala saat hari aktifnya tiba:
///  - berkedip cepat saat peringatan (hama akan muncul),
///  - menyala oranye stabil selama gelombang hama,
///  - padam kalau sarang belum aktif / gelombang selesai.
/// Pakai material emissive + point light + kolom glow unlit (tembus kabut)
/// supaya sumber hama selalu terlihat dari jauh.
/// </summary>
[DisallowMultipleComponent]
public class NestBeacon : MonoBehaviour
{
    [Header("Referensi")]
    public PestSpawner spawner;

    [Header("Warna")]
    public Color warningColor = new Color(1f, 0.42f, 0.08f);
    public Color activeColor = new Color(1f, 0.55f, 0.14f);

    [Header("Cahaya")]
    public float warningLightIntensity = 7f;
    public float activeLightIntensity = 4f;

    readonly List<Renderer> renderers = new List<Renderer>();
    readonly List<Material> materials = new List<Material>();
    readonly List<Color> baseColors = new List<Color>();

    Light beaconLight;
    Renderer glowRenderer;
    Material glowMaterial;
    Transform glowOrb;
    Transform glowBeam;
    bool wasIdle;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    void Awake()
    {
        if (spawner == null) spawner = GetComponent<PestSpawner>();

        CacheNestMaterials();
        BuildLight();
        BuildGlow();
        Apply(Color.black, 0f, false, false);
    }

    void CacheNestMaterials()
    {
        Renderer[] found = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < found.Length; i++)
        {
            Renderer renderer = found[i];
            if (renderer == null) continue;
            if (renderer.GetComponent<TMPro.TMP_Text>() != null) continue;

            Material material = renderer.material;
            if (material == null) continue;

            Color baseColor = material.HasProperty(BaseColorId)
                ? material.GetColor(BaseColorId)
                : material.color;

            if (material.HasProperty(EmissionColorId))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor(EmissionColorId, Color.black);
            }

            renderers.Add(renderer);
            materials.Add(material);
            baseColors.Add(baseColor);
        }
    }

    void BuildLight()
    {
        GameObject lightObject = new GameObject("NestBeaconLight");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = new Vector3(0f, 1.6f, 0f);

        beaconLight = lightObject.AddComponent<Light>();
        beaconLight.type = LightType.Point;
        beaconLight.color = warningColor;
        beaconLight.range = 10f;
        beaconLight.intensity = 0f;
        beaconLight.shadows = LightShadows.None;
    }

    void BuildGlow()
    {
        Shader shader = Shader.Find("GreenGatekeeper/UnlitNoFogTransparent");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return;

        glowMaterial = new Material(shader);
        if (glowMaterial.HasProperty(BaseColorId))
            glowMaterial.SetColor(BaseColorId, new Color(1f, 0.5f, 0.08f, 0f));
        glowMaterial.color = new Color(1f, 0.5f, 0.08f, 0f);
        glowMaterial.renderQueue = 3050;

        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "NestBeaconOrb";
        orb.transform.SetParent(transform, false);
        orb.transform.localPosition = new Vector3(0f, 2.6f, 0f);
        orb.transform.localScale = Vector3.one * 1.1f;
        RemoveCollider(orb);
        SetupGlowRenderer(orb);
        glowOrb = orb.transform;
        glowRenderer = orb.GetComponent<Renderer>();

        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beam.name = "NestBeaconBeam";
        beam.transform.SetParent(transform, false);
        beam.transform.localPosition = new Vector3(0f, 3.2f, 0f);
        beam.transform.localScale = new Vector3(0.5f, 3.2f, 0.5f);
        RemoveCollider(beam);
        SetupGlowRenderer(beam);
        glowBeam = beam.transform;
    }

    void SetupGlowRenderer(GameObject target)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer == null) return;

        renderer.sharedMaterial = glowMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    static void RemoveCollider(GameObject target)
    {
        Collider collider = target.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
    }

    void Update()
    {
        if (spawner == null) return;

        bool ended = GameFlowManager.Instance?.endPanel?.IsOpen == true;
        bool warning = !ended && spawner.WarningActive;
        bool active = !ended && spawner.SpawningActive;

        if (!warning && !active)
        {
            if (!wasIdle)
            {
                Apply(Color.black, 0f, false, false);
                wasIdle = true;
            }
            return;
        }
        wasIdle = false;

        float t = Time.unscaledTime;

        if (warning)
        {
            // Kedip cepat 7x per detik: jelas "ada bahaya".
            float flash = 0.5f + 0.5f * Mathf.Sin(t * 12f);
            Apply(warningColor, Mathf.Lerp(0.35f, 1f, flash), true, true);
        }
        else
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.4f);
            Apply(activeColor, Mathf.Lerp(0.55f, 1f, pulse), true, false);
        }
    }

    void Apply(Color color, float strength, bool lit, bool warningFlash)
    {
        float lightIntensity = 0f;
        if (lit)
            lightIntensity = (warningFlash ? warningLightIntensity : activeLightIntensity) * strength;

        if (beaconLight != null)
        {
            beaconLight.color = color;
            beaconLight.intensity = lightIntensity;
        }

        for (int i = 0; i < materials.Count; i++)
        {
            Material material = materials[i];
            if (material == null) continue;

            bool isCore = i < renderers.Count && renderers[i] != null &&
                          renderers[i].name.Contains("TunnelCore");
            float tintWeight = isCore ? 0.85f : 0.22f;
            float emitScale = isCore ? (warningFlash ? 2.4f : 1.6f) : (warningFlash ? 0.55f : 0.30f);

            Color baseColor = baseColors[i];
            if (lit)
            {
                Color tinted = Color.Lerp(baseColor, color, tintWeight);
                if (material.HasProperty(BaseColorId)) material.SetColor(BaseColorId, tinted);
                material.color = tinted;

                if (material.HasProperty(EmissionColorId))
                    material.SetColor(EmissionColorId, color * emitScale * Mathf.Max(0.25f, strength));
            }
            else
            {
                if (material.HasProperty(BaseColorId)) material.SetColor(BaseColorId, baseColor);
                material.color = baseColor;
                if (material.HasProperty(EmissionColorId))
                    material.SetColor(EmissionColorId, isCore ? new Color(0.22f, 0.05f, 0.02f) : Color.black);
            }
        }

        float orbAlpha = lit ? (warningFlash ? 0.55f : 0.34f) * strength : 0f;
        if (glowMaterial != null)
        {
            Color glow = new Color(color.r, color.g, color.b, orbAlpha);
            if (glowMaterial.HasProperty(BaseColorId)) glowMaterial.SetColor(BaseColorId, glow);
            glowMaterial.color = glow;
        }

        if (glowOrb != null)
            glowOrb.gameObject.SetActive(lit && orbAlpha > 0.01f);
        if (glowBeam != null)
            glowBeam.gameObject.SetActive(lit && orbAlpha > 0.01f);

        if (glowBeam != null && lit)
        {
            float width = warningFlash ? 0.65f : 0.45f;
            glowBeam.localScale = new Vector3(width, 3.2f, width);
        }
    }

    void OnDestroy()
    {
        if (glowMaterial != null) Destroy(glowMaterial);
        for (int i = 0; i < materials.Count; i++)
            if (materials[i] != null) Destroy(materials[i]);
        materials.Clear();
    }
}
