using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Rig kamera mobile dengan dua mode:
///  - Isometric : kamera ortho dengan sudut tetap, mengikuti Player, swipe = pan (tanpa rotasi).
///  - FirstPerson: kamera di tengah (mata), swipe = putar yaw/pitch.
///
/// Transform kedua CinemachineCamera di-drive script ini (komponen prosedural Cinemachine
/// di-nonaktifkan saat runtime), sehingga CinemachineBrain tetap bisa nge-blend antar mode.
/// </summary>
[DisallowMultipleComponent]
public class MobileCameraRig : MonoBehaviour
{
    [Header("References")]
    public Transform player;
    public Camera mainCamera;
    public CinemachineCamera isoCam;
    public CinemachineCamera fpCam;
    public CameraSwitcher switcher;

    [Tooltip("Label kecil di tombol mode (opsional).")]
    public TextMeshProUGUI modeLabel;

    [Header("Isometric")]
    public float isoYaw = 45f;
    public float isoPitch = 45f;
    public float isoDistance = 26f;
    public float isoOrthoSize = 9f;
    public float isoPanRadius = 10f;
    [Tooltip("Seberapa cepat kamera menyusul Player / target pan.")]
    public float isoFollowDamping = 8f;

    [Header("Isometric Edit / Free Pan")]
    [Tooltip("[Isometric] Edit mode: kamera bergeser bebas dan tidak mengikuti Player.")]
    public bool freePan;

    [Tooltip("Radius geser bebas dari posisi Player saat edit mode.")]
    public float freePanRadius = 60f;

    [Header("First Person")]
    public float fpFollowDamping = 16f;
    [Tooltip("Derajat per pixel swipe.")]
    public float lookSensitivity = 0.18f;
    public float fpFieldOfView = 62f;

    [Header("Transition")]
    [Tooltip("Durasi pan kamera saat ganti mode (detik). Satu gerakan halus, bukan dua.")]
    [Range(0.2f, 3f)] public float transitionDuration = 0.9f;

    [Tooltip("Abaikan tombol mode & swipe selama transisi supaya pan cuma sekali.")]
    public bool lockDuringTransition = true;

    [Header("Mobile runtime")]
    public bool disableSampleCameraInput = true;
    public bool applyMobileFrameRate = true;
    [Range(30, 120)] public int targetFrameRate = 60;

    Vector3 isoFocus;
    Vector3 panOffset;
    Vector3 freeFocus;
    float yaw;
    float pitch = 0f;
    CameraSwitcher.Mode lastMode;
    bool modeKnown;
    bool? labelShowsIsometric;
    CinemachineBrain brain;

    void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (switcher == null) switcher = GetComponent<CameraSwitcher>();

        if (mainCamera != null) brain = mainCamera.GetComponent<CinemachineBrain>();

        // Satu blend EaseInOut yang tegas: kamera mengalir sekali dari pose lama ke pose baru.
        if (brain != null)
        {
            brain.DefaultBlend = new CinemachineBlendDefinition(
                CinemachineBlendDefinition.Styles.EaseInOut,
                Mathf.Max(0.05f, transitionDuration));
        }

        // Kamera di-drive manual oleh script ini. Tanpa ini, Cinemachine memakai look-at
        // target (Player) saat blend sehingga kamera "menoleh" lalu balik arah di tengah transisi.
        if (isoCam != null) isoCam.BlendHint |= CinemachineCore.BlendHints.IgnoreTarget;
        if (fpCam != null) fpCam.BlendHint |= CinemachineCore.BlendHints.IgnoreTarget;

        if (player == null)
        {
            GameObject playerObject = GameObject.FindWithTag("Player");
            if (playerObject != null) player = playerObject.transform;
        }

        if (player != null) FindBody();

        // Transisi dikerjakan sendiri (ApplyTransition); blend Cinemachine antara
        // ortho dan perspektif membuat proyeksi meloncat.
        if (brain != null)
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);

        if (disableSampleCameraInput) DisableSampleCameraControls();

        if (applyMobileFrameRate)
        {
            Application.targetFrameRate = targetFrameRate;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        lastMode = switcher != null ? switcher.CurrentMode : CameraSwitcher.Mode.Isometric;
        modeKnown = true;

        yaw = player != null ? player.eulerAngles.y : 0f;
        isoFocus = player != null ? player.position : Vector3.zero;
        fpHeight = player != null ? player.position.y + firstPersonEye.y : 0f;

        UpdateLabel();
    }

    void LateUpdate()
    {
        if (player == null || isoCam == null || fpCam == null) return;

        // Deteksi perubahan mode tanpa bergantung pada event (lebih tahan terhadap urutan Awake).
        if (switcher != null)
        {
            CameraSwitcher.Mode current = switcher.CurrentMode;
            if (!modeKnown || current != lastMode)
            {
                lastMode = current;
                modeKnown = true;
                HandleModeChanged(current);
            }
        }

        if (IsIsometric) UpdateIsometric();
        else UpdateFirstPerson();

        if (transition < 1f) ApplyTransition();

        UpdateBody();
        UpdateLabel();
    }

    [Header("First Person: mata dan langkah")]
    [Tooltip("Posisi mata relatif karakter (tinggi karakter 1.65 m).")]
    public Vector3 firstPersonEye = new Vector3(0f, 1.31f, 0.15f);
    [Tooltip("Batas menunduk / mendongak (derajat).")]
    public Vector2 lookRange = new Vector2(-60f, 84f);
    public float bobHeight = 0.025f;
    public float bobSide = 0.008f;
    public float bobStepLength = 0.95f;

    View transitionFrom;
    float transition = 1f;
    float fpHeight;
    float bobSteps;
    float bobWeight;
    CharacterController body;
    Transform model;
    Transform head;
    Transform neck;
    [Tooltip("Jarak model bergeser ke belakang saat menunduk (meter).")]
    public float bodyBack = 0.03f;
    [Tooltip("Kepala disembunyikan kalau kamera lebih dekat dari ini ke tengah kepala.")]
    public float headHideDistance = 0.75f;
    const float HeadCenterHeight = 0.3f;
    SkinnedMeshRenderer skin;
    SkinnedMeshRenderer shadowSkin;
    Mesh fullMesh;
    Mesh headlessMesh;
    Renderer[] headAttachments;

    bool IsIsometric => switcher == null || switcher.CurrentMode == CameraSwitcher.Mode.Isometric;

    /// <summary>Titik fokus kamera isometrik saat ini (world space).</summary>
    public Vector3 FocusPoint => isoFocus;

    /// <summary>
    /// [Isometric] Aktifkan geser bebas saat edit mode. Kamera berhenti mengikuti Player
    /// dan bisa di-pan ke seluruh area tanam.
    /// </summary>
    public void SetFreePan(bool value)
    {
        if (freePan == value) return;

        freePan = value;

        if (value)
        {
            freeFocus = isoFocus;
        }
        else if (player != null)
        {
            // Kembali mengikuti Player tanpa "loncat": pan offset dihitung dari fokus sekarang.
            Vector3 delta = isoFocus - player.position;
            delta.y = 0f;
            panOffset = Vector3.ClampMagnitude(delta, isoPanRadius);
        }
    }

    void UpdateIsometric()
    {
        Vector3 targetFocus;

        if (freePan)
        {
            if (player != null)
            {
                Vector3 delta = freeFocus - player.position;
                delta.y = 0f;
                if (delta.magnitude > freePanRadius)
                    freeFocus = player.position + delta.normalized * freePanRadius;

                targetFocus = new Vector3(freeFocus.x, player.position.y, freeFocus.z);
            }
            else
            {
                targetFocus = freeFocus;
            }
        }
        else
        {
            targetFocus = player.position + panOffset;
        }

        float t = 1f - Mathf.Exp(-isoFollowDamping * Time.deltaTime);
        isoFocus = Vector3.Lerp(isoFocus, targetFocus, t);

        Quaternion rotation = Quaternion.Euler(isoPitch, isoYaw, 0f);
        Vector3 position = isoFocus - rotation * Vector3.forward * isoDistance;

        isoCam.transform.SetPositionAndRotation(position, rotation);
        isoCam.Lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
        isoCam.Lens.OrthographicSize = isoOrthoSize;
    }

    void UpdateFirstPerson()
    {
        fpCam.transform.SetPositionAndRotation(EyePosition(), Quaternion.Euler(pitch, yaw, 0f));
        fpCam.Lens.ModeOverride = LensSettings.OverrideModes.Perspective;
        fpCam.Lens.FieldOfView = fpFieldOfView;
        // Dekat, supaya badan dan kaki sendiri tidak terpotong.
        fpCam.Lens.NearClipPlane = 0.05f;
    }

    /// <summary>Posisi mata karakter + ayunan langkah.</summary>
    Vector3 EyePosition()
    {
        Quaternion yawRotation = Quaternion.Euler(0f, yaw, 0f);
        Vector3 desired = player.position + yawRotation * firstPersonEye;

        // Datar mengikuti karakter tanpa jeda (kalau tertinggal, kamera masuk ke badan);
        // hanya tinggi yang dihaluskan untuk tanah bergelombang.
        float t = 1f - Mathf.Exp(-fpFollowDamping * Time.deltaTime);
        fpHeight = Mathf.Lerp(fpHeight, desired.y, t);
        desired.y = fpHeight;

        float speed = 0f;
        if (body != null)
        {
            Vector3 velocity = body.velocity;
            velocity.y = 0f;
            speed = velocity.magnitude;
        }

        float target = speed > 0.3f ? Mathf.Clamp01(speed / 3f) : 0f;
        bobWeight = Mathf.MoveTowards(bobWeight, target, Time.deltaTime * 5f);
        // Satu langkah per bobStepLength meter.
        bobSteps = Mathf.Repeat(bobSteps + speed * Time.deltaTime / Mathf.Max(0.1f, bobStepLength), 2f);

        // Naik-turun sekali tiap langkah, goyang kiri-kanan sekali tiap dua langkah.
        // Kosinus penuh (tanpa sudut tajam di titik bawah) supaya ayunannya lembut.
        float up = -0.5f * Mathf.Cos(bobSteps * 2f * Mathf.PI) * bobHeight;
        float side = Mathf.Sin(bobSteps * Mathf.PI) * bobSide;
        return desired + (Vector3.up * up + yawRotation * Vector3.right * side) * bobWeight;
    }

    // ------------------------------------------------------------------
    // Transisi: satu dolly perspektif dari pandangan lama ke pandangan baru
    // ------------------------------------------------------------------
    struct View
    {
        public Vector3 focus;
        public Quaternion rotation;
        public float distance;
        public float fieldOfView;
    }

    // Perspektif dengan jarak dan FOV ini terlihat hampir sama dengan ortho.
    View IsoView() => new View
    {
        focus = isoFocus,
        rotation = Quaternion.Euler(isoPitch, isoYaw, 0f),
        distance = isoDistance,
        fieldOfView = 2f * Mathf.Atan(isoOrthoSize / isoDistance) * Mathf.Rad2Deg
    };

    View FirstPersonView(Vector3 eye) => new View
    {
        focus = eye,
        rotation = Quaternion.Euler(pitch, yaw, 0f),
        distance = 0f,
        fieldOfView = fpFieldOfView
    };

    void ApplyTransition()
    {
        transition = Mathf.Min(1f,
            transition + Time.unscaledDeltaTime / Mathf.Max(0.05f, transitionDuration));
        if (transition >= 1f) return; // bingkai terakhir sudah ditulis Update* di atas

        CinemachineCamera cam = IsIsometric ? isoCam : fpCam;
        View to = IsIsometric ? IsoView() : FirstPersonView(fpCam.transform.position);
        float e = Mathf.SmoothStep(0f, 1f, transition);

        Quaternion rotation = Quaternion.Slerp(transitionFrom.rotation, to.rotation, e);
        Vector3 focus = Vector3.Lerp(transitionFrom.focus, to.focus, e);
        float distance = Mathf.Lerp(transitionFrom.distance, to.distance, e);

        cam.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
        cam.Lens.ModeOverride = LensSettings.OverrideModes.Perspective;
        cam.Lens.FieldOfView = Mathf.Lerp(transitionFrom.fieldOfView, to.fieldOfView, e);
    }

    /// <summary>
    /// Di FPS badan tetap terlihat (kaki bisa dilihat), kepala disembunyikan dan
    /// badan menghadap arah pandang.
    /// </summary>
    void UpdateBody()
    {
        if (model == null) return;

        // Kepala baru dihilangkan saat kamera benar-benar sampai di dalamnya.
        CinemachineCamera view = IsIsometric ? isoCam : fpCam;
        ShowHead(head == null || Vector3.Distance(view.transform.position,
            head.position + Vector3.up * HeadCenterHeight) > headHideDistance);

        if (IsIsometric)
        {
            model.localRotation = Quaternion.identity;
            model.localPosition = Vector3.zero;
            return;
        }

        model.rotation = Quaternion.Euler(0f, yaw, 0f);

        // Saat menunduk model digeser sedikit ke belakang mata, supaya perut chibi
        // tidak menutupi kaki.
        float back = bodyBack * Mathf.InverseLerp(20f, 70f, pitch);
        // Animasi lari mencondongkan badan; mundurkan sebanyak itu supaya dada tidak masuk kamera.
        if (neck != null)
            back += Mathf.Max(0f, Vector3.Dot(neck.position - model.position, model.forward));
        model.position = player.position - model.forward * back;
    }

    void FindBody()
    {
        body = player.GetComponent<CharacterController>();

        CharacterSpeedAnimator animated = player.GetComponentInChildren<CharacterSpeedAnimator>();
        if (animated == null) return;

        model = animated.transform;
        foreach (Transform bone in model.GetComponentsInChildren<Transform>())
        {
            if (bone.name == "Head") head = bone;
            if (bone.name == "Neck") neck = bone;
        }

        BuildHeadless();
    }

    // Mesh tanpa kepala untuk dilihat pemain, plus salinan utuh yang hanya
    // menggambar bayangan supaya bayangan di FPS tetap berkepala.
    void BuildHeadless()
    {
        skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
        if (skin == null || head == null || !skin.sharedMesh.isReadable) return;

        fullMesh = skin.sharedMesh;
        // Kepala beserta anak tulangnya (rambut).
        Transform[] bones = skin.bones;
        bool[] hidden = System.Array.ConvertAll(bones, bone => bone != null && bone.IsChildOf(head));
        BoneWeight[] weights = fullMesh.boneWeights;

        headlessMesh = Instantiate(fullMesh);
        for (int sub = 0; sub < fullMesh.subMeshCount; sub++)
        {
            int[] source = fullMesh.GetTriangles(sub);
            var kept = new System.Collections.Generic.List<int>(source.Length);
            for (int i = 0; i < source.Length; i += 3)
            {
                // boneIndex0 adalah bobot terbesar.
                if (hidden[weights[source[i]].boneIndex0] ||
                    hidden[weights[source[i + 1]].boneIndex0] ||
                    hidden[weights[source[i + 2]].boneIndex0]) continue;

                kept.Add(source[i]);
                kept.Add(source[i + 1]);
                kept.Add(source[i + 2]);
            }

            headlessMesh.SetTriangles(kept, sub);
        }

        GameObject copy = new GameObject("HeadShadow");
        copy.transform.SetParent(skin.transform.parent, false);
        copy.transform.localPosition = skin.transform.localPosition;
        copy.transform.localRotation = skin.transform.localRotation;
        copy.transform.localScale = skin.transform.localScale;
        copy.layer = skin.gameObject.layer;

        shadowSkin = copy.AddComponent<SkinnedMeshRenderer>();
        shadowSkin.sharedMesh = fullMesh;
        shadowSkin.bones = skin.bones;
        shadowSkin.rootBone = skin.rootBone;
        shadowSkin.sharedMaterials = skin.sharedMaterials;
        shadowSkin.localBounds = skin.localBounds;
        shadowSkin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        shadowSkin.enabled = false;
        headAttachments = head.GetComponentsInChildren<Renderer>(true);
    }

    void ShowHead(bool visible)
    {
        if (shadowSkin == null || shadowSkin.enabled != visible) return;

        skin.sharedMesh = visible ? fullMesh : headlessMesh;
        skin.shadowCastingMode = visible
            ? UnityEngine.Rendering.ShadowCastingMode.On
            : UnityEngine.Rendering.ShadowCastingMode.Off;
        shadowSkin.enabled = !visible;

        var attachmentMode = visible
            ? UnityEngine.Rendering.ShadowCastingMode.On
            : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        if (headAttachments != null)
            foreach (Renderer r in headAttachments)
                if (r != null) r.shadowCastingMode = attachmentMode;
    }

    // ------------------------------------------------------------------
    // Dipanggil oleh TouchSwipeArea
    // ------------------------------------------------------------------
    public void OnSwipeStart()
    {
        // Hook kalau nanti perlu efek visual saat swipe mulai (misal fade UI).
    }

    public void OnSwipeEnd()
    {
        // Hook kalau nanti perlu efek visual saat swipe selesai.
    }

    public void OnSwipe(Vector2 deltaPixels)
    {
        // Jangan ganggu pan transisi: satu gerakan saja sampai blend selesai.
        if (lockDuringTransition && IsTransitioning) return;

        if (IsIsometric)
        {
            // Pan: geser titik fokus kamera di bidang XZ, tanpa rotasi.
            float worldPerPixel = (isoOrthoSize * 2f) / Mathf.Max(1, Screen.height);
            Quaternion flatRotation = Quaternion.Euler(0f, isoYaw, 0f);
            Vector3 move = (flatRotation * Vector3.right * deltaPixels.x
                            + flatRotation * Vector3.forward * deltaPixels.y) * worldPerPixel;

            if (freePan) freeFocus += move;
            else panOffset = Vector3.ClampMagnitude(panOffset + move, isoPanRadius);
        }
        else
        {
            yaw += deltaPixels.x * lookSensitivity;
            pitch = Mathf.Clamp(pitch - deltaPixels.y * lookSensitivity, lookRange.x, lookRange.y);
        }
    }

    // ------------------------------------------------------------------
    // Dipanggil oleh tombol UI
    // ------------------------------------------------------------------
    public void ToggleCameraMode()
    {
        // Satu pan per transisi: tap saat kamera masih bergerak diabaikan.
        if (lockDuringTransition && IsTransitioning) return;
        if (switcher == null) return;

        AudioManager.PlayTap();
        switcher.ToggleMode();
    }

    /// <summary>True selama kamera masih dalam pan transisi.</summary>
    public bool IsTransitioning => transition < 1f;

    void HandleModeChanged(CameraSwitcher.Mode mode)
    {
        if (mode == CameraSwitcher.Mode.FirstPerson && player != null)
        {
            transitionFrom = IsoView();
            freePan = false;
            // Mulai dari arah hadap karakter, pandangan lurus sedikit menunduk.
            yaw = player.eulerAngles.y;
            pitch = 8f;
            fpHeight = player.position.y + firstPersonEye.y;
            bobWeight = 0f;
        }
        else
        {
            transitionFrom = FirstPersonView(fpCam.transform.position);
            freePan = false;
            panOffset = Vector3.zero;
            if (player != null) isoFocus = player.position;
        }

        transition = 0f;
        UpdateLabel();
    }

    void UpdateLabel()
    {
        if (modeLabel == null) return;

        bool isometric = IsIsometric;
        if (labelShowsIsometric.HasValue && labelShowsIsometric.Value == isometric) return;

        labelShowsIsometric = isometric;
        modeLabel.text = isometric ? "ISO" : "FPS";
    }

    void DisableSampleCameraControls()
    {
        // Input kamera bawaan sample (mouse/keyboard) dimatikan supaya tidak berebut dengan swipe.
        if (player != null)
        {
            CinemachineInputAxisController input = player.GetComponent<CinemachineInputAxisController>();
            if (input != null) input.enabled = false;
        }

        // Komponen prosedural di vcam dimatikan supaya transform vcam sepenuhnya milik script ini.
        if (fpCam != null)
        {
            DisableAll<CinemachineFollow>(fpCam.gameObject);
            DisableAll<CinemachineRotationComposer>(fpCam.gameObject);
        }

        if (isoCam != null)
        {
            DisableAll<CinemachinePositionComposer>(isoCam.gameObject);
        }
    }

    static void DisableAll<T>(GameObject target) where T : MonoBehaviour
    {
        T[] components = target.GetComponents<T>();
        for (int i = 0; i < components.Length; i++) components[i].enabled = false;
    }
}
