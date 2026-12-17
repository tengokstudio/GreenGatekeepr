using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// [Editor] Merender 2 pose potret 3D Riri (awal & akhir hari) menjadi sprite transparan
/// lalu menyusun + menautkan DialogueCanvas ke Assets/Scenes/BaseMechanic.unity.
/// </summary>
public static class DialogueAvatarBaker
{
    const string BodyFbxPath = "Assets/3dAssets/KARAKKTER/Main menu/Meshy_AI_chibi_akimbo_20k_remesh_20261201_texture_remesh_quad.fbx";
    const string BodyMatPath = "Assets/3dAssets/KARAKKTER/Main menu/Chibi_MainMenu.mat";
    const string BlinkTexPath = "Assets/3dAssets/KARAKKTER/Main menu/Chibi_Idle_Blink.png";
    const string HatFbxPath = "Assets/3dAssets/KARAKKTER/Main menu/topi/topi.fbx";
    const string HatMatPath = "Assets/3dAssets/KARAKKTER/Main menu/topi/Topi_MainMenu.mat";

    const string AvatarDir = "Assets/Resources/UI/Avatars";
    const string IntroAvatarPath = AvatarDir + "/avatar_intro.png";
    const string DayEndAvatarPath = AvatarDir + "/avatar_day_end.png";
    const string ScenePath = "Assets/Scenes/BaseMechanic.unity";
    const string ButtonSheetPath = "Assets/2dAssets/button.png";
    const string SlotSheetPath = "Assets/2dAssets/buttoninv.png";

    const int BakeLayer = 31;
    const int PortraitSize = 512;

    [MenuItem("Tools/Gatekeeper/UI/Bake Riri Dialogue Avatars")]
    public static void BakeAvatarsOnly()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        BakeBothPortraits();
    }

    [MenuItem("Tools/Gatekeeper/UI/Bake Riri Dialogue Avatars & Scene UI")]
    public static void BakeAllAndWireScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        BakeBothPortraits();
        BuildOrUpdateSceneUI();
    }

    static void BakeBothPortraits()
    {
        Directory.CreateDirectory(AvatarDir);

        RenderPortrait(
            IntroAvatarPath,
            closedEyes: false,
            bodyYaw: -16f,
            chestEuler: new Vector3(-2f, 2f, 0f),
            headEuler: new Vector3(-4f, -6f, 2f),
            keyColor: new Color(1f, 0.96f, 0.88f),
            keyIntensity: 0.82f,
            fillColor: new Color(0.76f, 0.90f, 1f),
            fillIntensity: 0.32f,
            rimColor: new Color(1f, 0.98f, 0.84f),
            rimIntensity: 0.22f);

        RenderPortrait(
            DayEndAvatarPath,
            closedEyes: true,
            bodyYaw: -10f,
            chestEuler: new Vector3(4f, -2f, -2f),
            headEuler: new Vector3(6f, 8f, -9f),
            keyColor: new Color(1f, 0.78f, 0.54f),
            keyIntensity: 0.85f,
            fillColor: new Color(0.78f, 0.76f, 0.98f),
            fillIntensity: 0.30f,
            rimColor: new Color(1f, 0.86f, 0.62f),
            rimIntensity: 0.26f);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        ConfigureSpriteImporter(IntroAvatarPath);
        ConfigureSpriteImporter(DayEndAvatarPath);
        Debug.Log("[DialogueAvatarBaker] Baked avatar_intro.png and avatar_day_end.png.");
    }

    static void RenderPortrait(
        string outputPath,
        bool closedEyes,
        float bodyYaw,
        Vector3 chestEuler,
        Vector3 headEuler,
        Color keyColor,
        float keyIntensity,
        Color fillColor,
        float fillIntensity,
        Color rimColor,
        float rimIntensity)
    {
        GameObject bodyAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BodyFbxPath);
        Material bodyMatAsset = AssetDatabase.LoadAssetAtPath<Material>(BodyMatPath);
        Texture2D blinkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BlinkTexPath);
        GameObject hatAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HatFbxPath);
        Material hatMatAsset = AssetDatabase.LoadAssetAtPath<Material>(HatMatPath);

        if (bodyAsset == null || bodyMatAsset == null || hatAsset == null || hatMatAsset == null)
        {
            Debug.LogError("[DialogueAvatarBaker] Missing required 3D character/hat assets.");
            return;
        }

        List<Light> disabledLights = new List<Light>();
        bool prevFog = RenderSettings.fog;
        AmbientMode prevAmbientMode = RenderSettings.ambientMode;
        Color prevAmbientLight = RenderSettings.ambientLight;
        float prevAmbientIntensity = RenderSettings.ambientIntensity;
        float prevReflectionIntensity = RenderSettings.reflectionIntensity;
        bool prevAsyncShader = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        GameObject studio = new GameObject("DialogueAvatarStudio");
        Camera cam = null;
        Mesh bakedMesh = null;
        Material tempBodyMat = null;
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
            RenderSettings.ambientLight = closedEyes
                ? new Color(0.24f, 0.20f, 0.18f)
                : new Color(0.22f, 0.24f, 0.25f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 0.2f;

            studio.transform.position = new Vector3(0f, -500f, 0f);
            studio.layer = BakeLayer;

            // Karakter ditaruh dengan skala 100 sesuai MAIN MENU agar fit topi identik.
            GameObject bodyRoot = Object.Instantiate(bodyAsset, studio.transform);
            bodyRoot.transform.localPosition = Vector3.zero;
            bodyRoot.transform.localRotation = Quaternion.identity;
            bodyRoot.transform.localScale = Vector3.one * 100f;

            MeshFilter bodyFilter = bodyRoot.GetComponentInChildren<MeshFilter>();
            MeshRenderer bodyRenderer = bodyFilter != null ? bodyFilter.GetComponent<MeshRenderer>() : null;
            if (bodyFilter == null || bodyFilter.sharedMesh == null || bodyRenderer == null)
            {
                Debug.LogError("[DialogueAvatarBaker] Body MeshFilter/MeshRenderer not found.");
                return;
            }

            tempBodyMat = new Material(bodyMatAsset);
            if (closedEyes && blinkTex != null)
            {
                tempBodyMat.SetTexture("_BaseMap", blinkTex);
                tempBodyMat.SetTexture("_MainTex", blinkTex);
            }

            // Skinning ringan mengikuti bobot hips/chest/head dari MenuCharacterIdle.cs
            bakedMesh = Object.Instantiate(bodyFilter.sharedMesh);
            Vector3[] vertices = bakedMesh.vertices;
            Matrix4x4 toRoot = bodyRoot.transform.worldToLocalMatrix * bodyFilter.transform.localToWorldMatrix;
            Bounds localBodyBounds = new Bounds(toRoot.MultiplyPoint3x4(vertices[0]), Vector3.zero);
            for (int i = 1; i < vertices.Length; i++)
                localBodyBounds.Encapsulate(toRoot.MultiplyPoint3x4(vertices[i]));

            float height = Mathf.Max(localBodyBounds.size.y, 0.001f);
            Transform hips = CreateJoint("BakeHips", bodyRoot.transform, bodyRoot.transform.TransformPoint(localBodyBounds.center));
            Transform chest = CreateJoint("BakeChest", hips, bodyRoot.transform.TransformPoint(localBodyBounds.center + Vector3.up * (height * 0.015f)));
            Transform head = CreateJoint("BakeHead", chest, bodyRoot.transform.TransformPoint(localBodyBounds.center + Vector3.up * (height * 0.18f)));
            Transform[] bones = { hips, chest, head };

            GameObject skinVisual = new GameObject("BakeVisual");
            skinVisual.transform.SetParent(bodyFilter.transform, false);
            SkinnedMeshRenderer skin = skinVisual.AddComponent<SkinnedMeshRenderer>();
            Matrix4x4[] bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                bind[i] = bones[i].worldToLocalMatrix * skinVisual.transform.localToWorldMatrix;

            BoneWeight[] weights = new BoneWeight[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                float y = (toRoot.MultiplyPoint3x4(vertices[i]).y - localBodyBounds.min.y) / height;
                float upper = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.39f, 0.57f, y));
                float skull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 0.73f, y));
                int lowerBone = skull > 0f ? 1 : 0;
                float higherWeight = skull > 0f ? skull : upper;
                bool higherFirst = higherWeight > 0.5f;
                weights[i] = new BoneWeight
                {
                    boneIndex0 = higherFirst ? lowerBone + 1 : lowerBone,
                    weight0 = higherFirst ? higherWeight : 1f - higherWeight,
                    boneIndex1 = higherFirst ? lowerBone : lowerBone + 1,
                    weight1 = higherFirst ? 1f - higherWeight : higherWeight
                };
            }

            bakedMesh.bindposes = bind;
            bakedMesh.boneWeights = weights;
            skin.sharedMesh = bakedMesh;
            skin.bones = bones;
            skin.rootBone = hips;
            skin.sharedMaterial = tempBodyMat;
            skin.updateWhenOffscreen = true;
            bodyRenderer.enabled = false;

            // Fit topi identik dengan MenuHat.cs sebelum kepala dipose, lalu parent ke bone kepala.
            GameObject hatHolder = FitHatToBody(bodyRoot.transform, bodyFilter, hatAsset, hatMatAsset);
            if (hatHolder != null)
                hatHolder.transform.SetParent(head, true);

            // Terapkan pose setelah topi terpasang di kepala.
            bodyRoot.transform.localRotation = Quaternion.Euler(0f, bodyYaw, 0f);
            chest.localRotation = Quaternion.Euler(chestEuler);
            head.localRotation = Quaternion.Euler(headEuler);

            SetLayerRecursive(studio, BakeLayer);

            // Ukur bounds karakter+topi yang sudah ter-pose untuk framing potret dada-ke-atas.
            Bounds portraitBounds = ComputeWorldBounds(bodyRoot);
            float bustCenterY = portraitBounds.min.y + portraitBounds.size.y * 0.725f;
            Vector3 lookTarget = new Vector3(portraitBounds.center.x, bustCenterY, portraitBounds.center.z);
            float fov = 26f;
            float span = portraitBounds.size.y * 0.54f;
            float distance = (span * 0.5f) / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);

            GameObject camGo = new GameObject("BakeCamera");
            camGo.transform.SetParent(studio.transform, false);
            camGo.transform.position = lookTarget + new Vector3(0f, portraitBounds.size.y * 0.015f, distance);
            camGo.transform.LookAt(lookTarget, Vector3.up);

            Camera camComp = camGo.AddComponent<Camera>();
            cam = camComp;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << BakeLayer;
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = distance + 20f;
            cam.allowHDR = false;
            cam.allowMSAA = true;

            var urpCam = cam.GetUniversalAdditionalCameraData();
            urpCam.renderPostProcessing = false;
            urpCam.antialiasing = AntialiasingMode.None;

            AddStudioLight(studio.transform, "KeyLight", Quaternion.Euler(24f, 152f, 0f), keyColor, keyIntensity);
            AddStudioLight(studio.transform, "FillLight", Quaternion.Euler(-8f, -142f, 0f), fillColor, fillIntensity);
            AddStudioLight(studio.transform, "RimLight", Quaternion.Euler(18f, -18f, 0f), rimColor, rimIntensity);

            rt = new RenderTexture(PortraitSize, PortraitSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();

            RenderTexture prevActive = RenderTexture.active;
            RenderTexture.active = rt;
            tex = new Texture2D(PortraitSize, PortraitSize, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, PortraitSize, PortraitSize), 0, 0);
            tex.Apply();
            RenderTexture.active = prevActive;

            File.WriteAllBytes(outputPath, tex.EncodeToPNG());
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
            if (bakedMesh != null) Object.DestroyImmediate(bakedMesh);
            if (tempBodyMat != null) Object.DestroyImmediate(tempBodyMat);
            Object.DestroyImmediate(studio);
        }
    }

    static Transform CreateJoint(string jointName, Transform parent, Vector3 worldPos)
    {
        GameObject go = new GameObject(jointName);
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        return go.transform;
    }

    static void AddStudioLight(Transform parent, string name, Quaternion rotation, Color color, float intensity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.rotation = rotation;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.cullingMask = 1 << BakeLayer;
        light.shadows = LightShadows.None;
    }

    static GameObject FitHatToBody(Transform bodyRoot, MeshFilter bodyFilter, GameObject hatAsset, Material hatMat)
    {
        GameObject holder = new GameObject("Topi");
        holder.transform.SetParent(bodyRoot, false);
        GameObject instance = Object.Instantiate(hatAsset, holder.transform, false);
        MeshFilter filter = instance.GetComponentInChildren<MeshFilter>();
        if (filter == null || filter.sharedMesh == null) return holder;

        foreach (MeshRenderer r in instance.GetComponentsInChildren<MeshRenderer>(true))
            r.sharedMaterial = hatMat;

        Transform brim = filter.transform;
        Vector3 size = filter.sharedMesh.bounds.size;
        Vector3 axis = size.y < size.z ? Vector3.up : Vector3.forward;
        Vector3[] points = filter.sharedMesh.vertices;
        float center = Vector3.Dot(filter.sharedMesh.bounds.center, axis);
        float span = Vector3.Dot(size, axis);
        float positive = 0f, negative = 0f;
        foreach (Vector3 p in points)
        {
            Vector3 delta = p - filter.sharedMesh.bounds.center;
            float h = Vector3.Dot(p, axis) - center;
            float r = Vector3.ProjectOnPlane(delta, axis).sqrMagnitude;
            if (h > span * 0.3f) positive = Mathf.Max(positive, r);
            if (h < -span * 0.3f) negative = Mathf.Max(negative, r);
        }
        if (positive > negative) axis = -axis;

        Vector3 up = bodyRoot.InverseTransformDirection(brim.TransformDirection(axis));
        holder.transform.localRotation = Quaternion.FromToRotation(up, Vector3.up);

        Bounds hat = ComputeLocalBounds(bodyRoot, points, brim);
        Vector3[] bodyPoints = bodyFilter.sharedMesh.vertices;
        Bounds bodyBounds = ComputeLocalBounds(bodyRoot, bodyPoints, bodyFilter.transform);
        float crownFloor = bodyBounds.min.y + bodyBounds.size.y * 0.80f;
        Bounds hair = new Bounds();
        bool first = true;
        foreach (Vector3 p in bodyPoints)
        {
            Vector3 q = bodyRoot.InverseTransformPoint(bodyFilter.transform.TransformPoint(p));
            if (q.y < crownFloor) continue;
            if (first) { hair = new Bounds(q, Vector3.zero); first = false; }
            else hair.Encapsulate(q);
        }

        float scale = Mathf.Max(hair.size.x * 1.53f / hat.size.x, hair.size.z * 1.52f / hat.size.z);
        holder.transform.localScale = Vector3.one * scale;
        Vector3 seat = new Vector3(hat.center.x, hat.min.y + hat.size.y * 0.21f, hat.center.z);
        holder.transform.localPosition = new Vector3(hair.center.x,
            bodyBounds.max.y - bodyBounds.size.y * 0.104f, hair.center.z) - seat * scale;

        return holder;
    }

    static Bounds ComputeLocalBounds(Transform root, Vector3[] vertices, Transform source)
    {
        Matrix4x4 matrix = root.worldToLocalMatrix * source.localToWorldMatrix;
        Bounds bounds = new Bounds(matrix.MultiplyPoint3x4(vertices[0]), Vector3.zero);
        for (int i = 1; i < vertices.Length; i++)
            bounds.Encapsulate(matrix.MultiplyPoint3x4(vertices[i]));
        return bounds;
    }

    static Bounds ComputeWorldBounds(GameObject root)
    {
        Bounds bounds = new Bounds();
        bool hasBounds = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return bounds;
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        for (int i = 0; i < go.transform.childCount; i++)
            SetLayerRecursive(go.transform.GetChild(i).gameObject, layer);
    }

    static void ConfigureSpriteImporter(string assetPath)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null) return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = PortraitSize;
        importer.filterMode = FilterMode.Bilinear;
        importer.SaveAndReimport();
    }

    static void BuildOrUpdateSceneUI()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath);

        GameObject root = GameObject.Find("DialogueUI");
        if (root == null) root = new GameObject("DialogueUI");
        DialogueBoxUI dialogue = root.GetComponent<DialogueBoxUI>();
        if (dialogue == null) dialogue = root.AddComponent<DialogueBoxUI>();

        Transform oldCanvas = root.transform.Find("DialogueCanvas");
        if (oldCanvas != null)
            Object.DestroyImmediate(oldCanvas.gameObject);

        Dictionary<string, Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(ButtonSheetPath)
            .OfType<Sprite>()
            .ToDictionary(s => s.name);
        Sprite slotFrame = AssetDatabase.LoadAllAssetsAtPath(SlotSheetPath).OfType<Sprite>().FirstOrDefault();
        Sprite introSprite = AssetDatabase.LoadAssetAtPath<Sprite>(IntroAvatarPath);
        Sprite dayEndSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DayEndAvatarPath);

        sprites.TryGetValue("FrameCream", out Sprite frameCream);
        sprites.TryGetValue("FrameAmber", out Sprite frameAmber);
        sprites.TryGetValue("FrameGreen", out Sprite frameGreen);

        Canvas canvas = RuntimeUI.CreateCanvas(root.transform, "DialogueCanvas", 160);

        // Backdrop menutupi layar & bertindak sebagai tombol ketuk di seluruh layar (termasuk kartu).
        RectTransform backdropRect = RuntimeUI.CreateRect("Backdrop", canvas.transform);
        RuntimeUI.Stretch(backdropRect, -200f);
        Image backdropImg = backdropRect.gameObject.AddComponent<Image>();
        backdropImg.color = new Color(0.05f, 0.08f, 0.06f, 0.38f);
        backdropImg.raycastTarget = true;
        Button backdropButton = backdropRect.gameObject.AddComponent<Button>();
        backdropButton.targetGraphic = backdropImg;
        backdropButton.transition = Selectable.Transition.None;

        // Card di bawah-tengah; semua grafik & teks di dalam card memakai raycastTarget = false
        // agar mengetuk kotak dialog juga langsung melanjutkan percakapan lewat backdropButton.
        RectTransform cardRoot = RuntimeUI.CreateRect("Card", canvas.transform);
        RuntimeUI.SetRect(cardRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f), new Vector2(1340f, 290f), new Vector2(0f, 38f));
        Image cardBg = cardRoot.gameObject.AddComponent<Image>();
        if (frameCream != null)
        {
            cardBg.sprite = frameCream;
            cardBg.type = Image.Type.Sliced;
            cardBg.pixelsPerUnitMultiplier = 4.5f;
            cardBg.color = Color.white;
        }
        else
        {
            cardBg.color = new Color(0.97f, 0.94f, 0.85f, 0.98f);
        }
        cardBg.raycastTarget = false;

        // Bingkai avatar di sisi KIRI card, diberi ruang jelas dari border bawah & atas card.
        RectTransform avatarFrameRect = RuntimeUI.CreateRect("AvatarFrame", cardRoot);
        RuntimeUI.SetRect(avatarFrameRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(196f, 196f), new Vector2(42f, 8f));
        Image avatarFrame = avatarFrameRect.gameObject.AddComponent<Image>();
        if (slotFrame != null)
        {
            avatarFrame.sprite = slotFrame;
            avatarFrame.type = Image.Type.Sliced;
            avatarFrame.pixelsPerUnitMultiplier = 6.5f;
            avatarFrame.color = Color.white;
        }
        else
        {
            avatarFrame.color = new Color(0.84f, 0.88f, 0.78f, 1f);
        }
        avatarFrame.raycastTarget = false;

        RectTransform avatarMaskRect = RuntimeUI.CreateRect("AvatarMask", avatarFrameRect);
        RuntimeUI.Stretch(avatarMaskRect, 18f);
        avatarMaskRect.gameObject.AddComponent<RectMask2D>();

        Image avatarImage = RuntimeUI.CreateImage(avatarMaskRect, "Avatar", Color.white);
        RuntimeUI.Stretch(avatarImage.rectTransform, 0f);
        avatarImage.sprite = introSprite;
        avatarImage.preserveAspect = true;
        avatarImage.raycastTarget = false;

        // Lencana nama pembicara ("Riri") di kanan atas bingkai avatar.
        RectTransform badgeRect = RuntimeUI.CreateRect("SpeakerBadge", cardRoot);
        RuntimeUI.SetRect(badgeRect, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 0.5f), new Vector2(188f, 56f), new Vector2(264f, -4f));
        Image speakerBadge = badgeRect.gameObject.AddComponent<Image>();
        if (frameAmber != null)
        {
            speakerBadge.sprite = frameAmber;
            speakerBadge.type = Image.Type.Sliced;
            speakerBadge.pixelsPerUnitMultiplier = 6.5f;
            speakerBadge.color = Color.white;
        }
        else
        {
            speakerBadge.color = new Color(0.95f, 0.74f, 0.30f, 1f);
        }
        speakerBadge.raycastTarget = false;

        TextMeshProUGUI speakerText = RuntimeUI.CreateText(badgeRect, "SpeakerName", DialogueBoxUI.SpeakerRiri,
            30f, new Color32(48, 30, 16, 255), TextAlignmentOptions.Center, UIFonts.Headline, FontStyles.Normal);
        speakerText.rectTransform.anchorMin = Vector2.zero;
        speakerText.rectTransform.anchorMax = Vector2.one;
        speakerText.rectTransform.offsetMin = new Vector2(12f, 8f);
        speakerText.rectTransform.offsetMax = new Vector2(-12f, -4f);

        // Tombol Lewati di pojok kanan atas card.
        Button skipButton = RuntimeUI.CreateButton(cardRoot, "SkipButton", "Skip", 22,
            Color.white, Color.white);
        RectTransform skipRect = (RectTransform)skipButton.transform;
        RuntimeUI.SetRect(skipRect, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(1f, 1f), new Vector2(146f, 52f), new Vector2(-30f, -24f));
        Image skipImg = skipButton.GetComponent<Image>();
        if (frameGreen != null)
        {
            skipImg.sprite = frameGreen;
            skipImg.type = Image.Type.Sliced;
            skipImg.pixelsPerUnitMultiplier = 6.5f;
            skipImg.color = Color.white;
        }
        else
        {
            skipImg.color = new Color(0.24f, 0.54f, 0.31f, 1f);
        }
        TextMeshProUGUI skipLbl = skipButton.GetComponentInChildren<TextMeshProUGUI>(true);
        if (skipLbl != null)
        {
            skipLbl.font = UIFonts.Bold;
            skipLbl.color = new Color32(252, 250, 240, 255);
            skipLbl.rectTransform.offsetMin = new Vector2(10f, 8f);
            skipLbl.rectTransform.offsetMax = new Vector2(-10f, -4f);
            skipLbl.raycastTarget = false;
        }

        // Isi teks dialog di kanan avatar.
        TextMeshProUGUI bodyText = RuntimeUI.CreateText(cardRoot, "BodyText", "", 28f,
            new Color32(34, 42, 36, 255), TextAlignmentOptions.TopLeft, UIFonts.Bold, FontStyles.Normal);
        bodyText.rectTransform.anchorMin = Vector2.zero;
        bodyText.rectTransform.anchorMax = Vector2.one;
        bodyText.rectTransform.offsetMin = new Vector2(268f, 74f);
        bodyText.rectTransform.offsetMax = new Vector2(-44f, -80f);
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        bodyText.overflowMode = TextOverflowModes.Overflow;
        bodyText.enableAutoSizing = true;
        bodyText.fontSizeMin = 22f;
        bodyText.fontSizeMax = 30f;

        // Petunjuk ketuk untuk lanjut di pojok kanan bawah card.
        TextMeshProUGUI continueHintText = RuntimeUI.CreateText(cardRoot, "ContinueHint", "Tap to continue",
            20f, new Color32(62, 104, 68, 255), TextAlignmentOptions.MidlineRight, UIFonts.Bold, FontStyles.Normal);
        RuntimeUI.SetRect(continueHintText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(1f, 0f), new Vector2(360f, 34f), new Vector2(-44f, 46f));

        SerializedObject so = new SerializedObject(dialogue);
        so.FindProperty("canvas").objectReferenceValue = canvas;
        so.FindProperty("backdropButton").objectReferenceValue = backdropButton;
        so.FindProperty("cardRoot").objectReferenceValue = cardRoot;
        so.FindProperty("avatarFrame").objectReferenceValue = avatarFrame;
        so.FindProperty("avatarImage").objectReferenceValue = avatarImage;
        so.FindProperty("speakerBadge").objectReferenceValue = speakerBadge;
        so.FindProperty("speakerText").objectReferenceValue = speakerText;
        so.FindProperty("bodyText").objectReferenceValue = bodyText;
        so.FindProperty("continueHintText").objectReferenceValue = continueHintText;
        so.FindProperty("skipButton").objectReferenceValue = skipButton;
        so.FindProperty("introAvatar").objectReferenceValue = introSprite;
        so.FindProperty("dayEndAvatar").objectReferenceValue = dayEndSprite;
        so.ApplyModifiedPropertiesWithoutUndo();

        canvas.gameObject.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[DialogueAvatarBaker] DialogueCanvas authored and saved in BaseMechanic.unity.");
    }
}
