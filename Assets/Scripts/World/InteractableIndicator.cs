using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [World] Indikator mengambang di atas objek interactable (Toko, Dekomposer,
/// Water Station) berupa panah 3D memantul + label billboard yang berubah
/// sesuai jarak player dan konteks (mis. bawa bahan hama / air habis).
/// </summary>
[DisallowMultipleComponent]
public class InteractableIndicator : MonoBehaviour
{
    public enum StationKind
    {
        Shop,
        Decomposer,
        WaterStation
    }

    public StationKind kind = StationKind.Shop;
    public float heightOffset = 3.2f;
    public float interactRadius = 8.5f;
    public float maxVisibleDistance = 65f;

    Transform root;
    Transform arrowTransform;
    MeshRenderer arrowRenderer;
    Mesh arrowMesh;
    Material arrowMaterial;
    TextMeshPro label;

    Transform player;
    Camera cachedCamera;
    DecomposerStation decomposer;
    float nextRefresh;
    bool cachedUrgent;

    static readonly Color ShopColor = new Color(1f, 0.84f, 0.36f, 1f);
    static readonly Color DecomposerIdle = new Color(0.74f, 0.90f, 0.62f, 1f);
    static readonly Color DecomposerUrgent = new Color(0.32f, 1f, 0.48f, 1f);
    static readonly Color WaterColor = new Color(0.45f, 0.88f, 1f, 1f);
    static readonly Color WaterUrgent = new Color(1f, 0.56f, 0.36f, 1f);

    public static InteractableIndicator Attach(GameObject target, StationKind stationKind, float height, float radius)
    {
        if (target == null) return null;
        InteractableIndicator existing = target.GetComponent<InteractableIndicator>();
        if (existing != null) return existing;

        InteractableIndicator ind = target.AddComponent<InteractableIndicator>();
        ind.kind = stationKind;
        ind.heightOffset = height;
        ind.interactRadius = radius;
        return ind;
    }

    void Start()
    {
        decomposer = GetComponent<DecomposerStation>();
        GameObject p = GameObject.FindWithTag("Player");
        if (p != null) player = p.transform;
        cachedCamera = Camera.main;
        BuildVisuals();
        cachedUrgent = IsUrgent();
        RefreshContent(false);
    }

    void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
        if (arrowMesh != null) Destroy(arrowMesh);
        if (arrowMaterial != null) Destroy(arrowMaterial);
    }

    void LateUpdate()
    {
        if (root == null) return;

        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled) cachedCamera = Camera.main;
        Camera cam = cachedCamera;
        if (cam == null) return;

        if (player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) player = p.transform;
        }

        // Hide when any blocking modal or end-game panel is active
        bool modalOpen = ShopPanel.AnyOpen || DecomposerPanel.AnyOpen || TreeCarePanel.AnyOpen ||
                         GameFlowManager.Instance?.endPanel?.IsOpen == true;
        if (modalOpen)
        {
            if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
            return;
        }

        float distSqr = 0f;
        if (player != null)
        {
            float dx = transform.position.x - player.position.x;
            float dz = transform.position.z - player.position.z;
            distSqr = dx * dx + dz * dz;
        }

        bool visible = distSqr <= maxVisibleDistance * maxVisibleDistance;
        if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        if (!visible) return;

        float nearR = Mathf.Max(2f, interactRadius);
        bool isNear = distSqr <= nearR * nearR;

        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.25f;
            cachedUrgent = IsUrgent();
            RefreshContent(isNear);
        }
        bool urgent = cachedUrgent;

        float bobSpeed = urgent ? 5.2f : 2.8f;
        float bobAmp = urgent ? 0.24f : 0.14f;
        float bob = Mathf.Sin(Time.unscaledTime * bobSpeed) * bobAmp;

        root.position = transform.position + Vector3.up * (heightOffset + bob);

        // Billboard label toward active camera (works in both FPS and Isometric)
        Vector3 lookDir = root.position - cam.transform.position;
        if (lookDir.sqrMagnitude > 0.001f)
            label.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

        // Gently spin downward 3D pointer chevron
        if (arrowTransform != null)
        {
            arrowTransform.Rotate(Vector3.up, (urgent ? 120f : 65f) * Time.unscaledDeltaTime, Space.Self);
            float pulse = urgent ? 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.14f : (isNear ? 1.12f : 1f);
            arrowTransform.localScale = Vector3.one * pulse;
        }

        // Scale label slightly with camera distance so it stays readable in Isometric & FPS
        float camDist = Vector3.Distance(cam.transform.position, root.position);
        float scale = Mathf.Clamp(camDist * 0.055f, 0.72f, 2.15f);
        label.transform.localScale = Vector3.one * scale;
    }

    bool IsUrgent()
    {
        if (kind == StationKind.Decomposer)
        {
            if (HasReadyFertilizer()) return true;
            if (CountCompostInputs() >= 2) return true;
            return false;
        }

        if (kind == StationKind.WaterStation)
        {
            WateringCanSupply supply = WateringCanSupply.Instance;
            return supply != null && supply.FillRatio <= 0.35f;
        }

        return false;
    }

    bool HasReadyFertilizer()
    {
        if (decomposer == null || decomposer.boxes == null) return false;
        for (int i = 0; i < decomposer.boxes.Length; i++)
            if (decomposer.boxes[i] != null && decomposer.boxes[i].readyFertilizer > 0)
                return true;
        return false;
    }

    static int CountCompostInputs()
    {
        InventorySystem inv = InventorySystem.Instance;
        if (inv == null) return 0;
        int total = 0;
        for (int i = 0; i < GameItems.CompostInputs.Length; i++)
            total += inv.CountItem(GameItems.CompostInputs[i]);
        return total;
    }

    void RefreshContent(bool isNear)
    {
        if (label == null) return;

        Color accent;
        string text;

        switch (kind)
        {
            case StationKind.Decomposer:
                if (HasReadyFertilizer())
                {
                    accent = DecomposerUrgent;
                    text = "COMPOSTER\n<size=78%>[TAP] Fertilizer ready!</size>";
                }
                else if (CountCompostInputs() >= 2)
                {
                    accent = DecomposerUrgent;
                    text = "COMPOSTER\n<size=78%>[TAP] Turn pests into fertilizer!</size>";
                }
                else
                {
                    accent = DecomposerIdle;
                    text = isNear
                        ? "COMPOSTER\n<size=78%>[TAP TO OPEN]</size>"
                        : "COMPOSTER\n<size=75%>Pests -> Fertilizer</size>";
                }
                break;

            case StationKind.WaterStation:
                WateringCanSupply supply = WateringCanSupply.Instance;
                if (supply != null && !supply.HasWater)
                {
                    accent = WaterUrgent;
                    text = "WATER STATION\n<size=78%>OUT OF WATER! Tap to refill</size>";
                }
                else if (supply != null && supply.FillRatio <= 0.35f)
                {
                    accent = WaterColor;
                    text = "WATER STATION\n<size=78%>Water " + supply.Label + " - Tap to refill</size>";
                }
                else
                {
                    accent = WaterColor;
                    text = isNear
                        ? "WATER STATION\n<size=78%>[TAP TO REFILL]</size>"
                        : "WATER STATION";
                }
                break;

            default:
                accent = ShopColor;
                text = isNear
                    ? "SHOP\n<size=78%>[TAP TO OPEN]</size>"
                    : "SHOP\n<size=75%>Seeds & Sell Harvest</size>";
                break;
        }

        label.text = text;
        label.color = accent;
        if (arrowMaterial != null) arrowMaterial.color = accent;
    }

    void BuildVisuals()
    {
        GameObject rootObj = new GameObject("InteractableIndicator_" + kind);
        rootObj.hideFlags = HideFlags.DontSave;
        root = rootObj.transform;
        root.position = transform.position + Vector3.up * heightOffset;

        // Floating downward 3D arrow/diamond pointer
        GameObject arrowObj = new GameObject("Pointer", typeof(MeshFilter), typeof(MeshRenderer));
        arrowObj.transform.SetParent(root, false);
        arrowObj.transform.localPosition = new Vector3(0f, -0.55f, 0f);
        arrowTransform = arrowObj.transform;

        arrowMesh = BuildDownArrowMesh(0.32f, 0.56f);
        arrowObj.GetComponent<MeshFilter>().sharedMesh = arrowMesh;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        arrowMaterial = new Material(shader);
        arrowMaterial.color = ShopColor;

        arrowRenderer = arrowObj.GetComponent<MeshRenderer>();
        arrowRenderer.sharedMaterial = arrowMaterial;
        arrowRenderer.shadowCastingMode = ShadowCastingMode.Off;
        arrowRenderer.receiveShadows = false;

        // World-space TMP label
        GameObject textObj = new GameObject("Label", typeof(TextMeshPro));
        textObj.transform.SetParent(root, false);
        textObj.transform.localPosition = new Vector3(0f, 0.35f, 0f);

        label = textObj.GetComponent<TextMeshPro>();
        label.font = UIFonts.Bold != null ? UIFonts.Bold : UIFonts.Body;
        label.fontSize = 4.2f;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        if (label.fontSharedMaterial != null)
        {
            label.outlineWidth = 0.22f;
            label.outlineColor = new Color32(10, 14, 18, 245);
        }
        label.richText = true;

        MeshRenderer mr = textObj.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sortingOrder = 10;
        }
    }

    static Mesh BuildDownArrowMesh(float radius, float height)
    {
        // Octahedron-like downward pointer (top pyramid shorter, bottom tip longer)
        Mesh mesh = new Mesh { name = "InteractPointerMesh" };
        float topY = height * 0.35f;
        float botY = -height * 0.65f;

        Vector3[] verts =
        {
            new Vector3(0f, topY, 0f),     // 0 top
            new Vector3(radius, 0f, 0f),   // 1 +X
            new Vector3(0f, 0f, radius),   // 2 +Z
            new Vector3(-radius, 0f, 0f),  // 3 -X
            new Vector3(0f, 0f, -radius),  // 4 -Z
            new Vector3(0f, botY, 0f)      // 5 bottom tip
        };

        int[] tris =
        {
            0, 2, 1,  0, 3, 2,  0, 4, 3,  0, 1, 4,
            5, 1, 2,  5, 2, 3,  5, 3, 4,  5, 4, 1
        };

        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
