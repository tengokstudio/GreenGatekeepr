using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using System.Collections.Generic;

[DisallowMultipleComponent]
public class MenuCharacterIdle : MonoBehaviour
{
    [SerializeField] Texture2D closedEyes;
    [SerializeField, Min(1f)] float breathPeriod = 3.8f;
    [SerializeField, Range(0f, 6f)] float headTurn = 3f;

    Transform chest, head;
    public Transform Head => head;
    Vector3 chestRest;
    float height, elapsed, nextBlink = 2.8f;
    bool blinking;
    Mesh animatedMesh;
    MeshRenderer original;
    SkinnedMeshRenderer skin;
    MaterialPropertyBlock originalProperties, blinkProperties;
    Transform hips;
    Vector3 hipRest;
    readonly Transform[] arms = new Transform[2], elbows = new Transform[2], legs = new Transform[2];
    Transform finger;
    static readonly Vector3 PointingPalm = new Vector3(-.103f, -.054f, .082f);
    static readonly float[] Durations = { 2f, 2f, 3f, 3f, 1.5f, 2f, 3f, 2.5f, 2.5f, 2.5f, 3.5f };
    // Normalized cue times follow the gesture order and contact points in Pose.
    static readonly (float Time, string Clip, float Gain)[][] GestureSounds =
    {
        new[] { (.1f, "JogBoot", .51f), (.2f, "JogBoot", .42f), (.3f, "JogBoot", .51f), (.4f, "JogBoot", .42f),
            (.5f, "JogBoot", .51f), (.6f, "JogBoot", .42f), (.7f, "JogBoot", .51f), (.8f, "JogBoot", .42f) },
        new[] { (.09f, "HappyWave", .44f), (.33f, "HappyWave", .36f), (.67f, "HappyWave", .38f) },
        new[] { (.10f, "ScubaSweep", .48f), (.42f, "ScubaSweep", .42f), (.75f, "ScubaSweep", .40f) },
        new[] { (.22f, "WindowPalm", .56f), (.39f, "WindowPalm", .48f), (.55f, "WindowPalm", .56f),
            (.72f, "WindowPalm", .48f), (.87f, "WindowPalm", .40f) },
        new[] { (.20f, "StretchJump", .54f), (.67f, "JumpLanding", .64f) },
        new[] { (.22f, "SiuSpin", .62f), (.67f, "SiuLanding", .72f) },
        new[] { (.19f, "YoloPunch", .56f), (.31f, "YoloPunch", .44f), (.44f, "YoloPunch", .56f),
            (.56f, "YoloPunch", .44f), (.69f, "YoloPunch", .56f), (.81f, "YoloPunch", .44f) },
        new[] { (.12f, "AngryFold", .55f), (.32f, "AngryStamp", .69f), (.59f, "AngryStamp", .58f) },
        new[] { (.08f, "WingFlap", .46f), (.25f, "WingFlap", .56f), (.42f, "WingFlap", .47f),
            (.58f, "WingFlap", .55f), (.75f, "WingFlap", .47f) },
        new[] { (.19f, "FingerWag", .41f), (.31f, "FingerWag", .34f), (.44f, "FingerWag", .29f),
            (.56f, "FingerWag", .34f), (.69f, "FingerWag", .28f) },
        new[] { (.1f, "BrazilDanceStep", .62f), (.2f, "BrazilDanceStep", .39f), (.3f, "BrazilDanceStep", .52f),
            (.4f, "BrazilDanceStep", .45f), (.5f, "BrazilDanceStep", .62f), (.6f, "BrazilDanceStep", .39f),
            (.7f, "BrazilDanceStep", .52f), (.8f, "BrazilDanceStep", .45f), (.9f, "BrazilDanceStep", .40f) }
    };
    int gesture, nextSound;
    float progress = -1f;

    void Awake()
    {
        var filter = GetComponentInChildren<MeshFilter>();
        if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable ||
            !filter.TryGetComponent(out original))
        {
            Debug.LogWarning("Mesh chibi main menu perlu Read/Write untuk animasi idle.", this);
            enabled = false;
            return;
        }

        // Weight the existing pose once. The feet stay planted on the rock.
        animatedMesh = Instantiate(filter.sharedMesh);
        animatedMesh.name = "Menu Chibi Idle";
        var vertices = animatedMesh.vertices;
        Matrix4x4 toRoot = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        Bounds bounds = new Bounds(toRoot.MultiplyPoint3x4(vertices[0]), Vector3.zero);
        for (int i = 1; i < vertices.Length; i++)
            bounds.Encapsulate(toRoot.MultiplyPoint3x4(vertices[i]));

        height = Mathf.Max(bounds.size.y, 0.001f);
        hips = Joint("Idle Hips", transform, bounds.center);
        hipRest = hips.localPosition;
        chest = Joint("Idle Chest", hips, bounds.center + Vector3.up * (height * 0.015f));
        head = Joint("Idle Head", chest, bounds.center + Vector3.up * (height * 0.18f));
        chestRest = chest.localPosition;
        var bones = new Transform[10];
        bones[0] = hips;
        bones[1] = chest;
        bones[2] = head;
        for (int i = 0; i < 2; i++)
        {
            float side = i * 2 - 1;
            arms[i] = bones[3 + i] = Joint("Shoulder", chest, hipRest + height * new Vector3(side * .075f, .105f, .04f));
            elbows[i] = bones[5 + i] = Joint("Elbow", arms[i], hipRest + height * new Vector3(side * .17f, .04f, .032f));
            legs[i] = bones[7 + i] = Joint("Leg", hips, hipRest + height * new Vector3(side * .065f, -.15f, .04f));
        }

        finger = bones[9] = Joint("Index Finger", elbows[0], hipRest + height * PointingPalm);
        var visual = new GameObject("Idle Visual");
        visual.layer = original.gameObject.layer;
        visual.transform.SetParent(filter.transform, false);
        skin = visual.AddComponent<SkinnedMeshRenderer>();
        var bind = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            bind[i] = bones[i].worldToLocalMatrix * visual.transform.localToWorldMatrix;
        var weights = new BoneWeight[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = (toRoot.MultiplyPoint3x4(vertices[i]) - hipRest) / height;
            int side = p.x < 0 ? 0 : 1;
            float y = p.y + .5f;
            if (p.y < -.14f)
            {
                weights[i] = Blend(0, 7 + side, Mathf.InverseLerp(-.14f, -.25f, p.y));
                continue;
            }
            if (p.y > .025f && p.y < .16f && Mathf.Abs(p.x) > .07f && p.z < .105f)
            {
                float reach = Mathf.Abs(p.x) - Mathf.Max(0, p.y - .09f) * .8f;
                float sleeve = p.y < .05f ? (reach > SleeveGap(p.x) ? 1 : 0) :
                    Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.074f, .114f, reach));
                weights[i] = Blend(1, 3 + side, sleeve);
                if (sleeve == 1)
                    weights[i] = Blend(3 + side, 5 + side, Mathf.InverseLerp(.055f, .02f, p.y));
                continue;
            }
            float upper = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.39f, 0.57f, y));
            float skull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 0.73f, y));

            // The two transition ranges do not overlap. Store only the active
            // bone pair, with its strongest weight first for mobile skinning.
            int lowerBone = skull > 0f ? 1 : 0;
            float higherWeight = skull > 0f ? skull : upper;
            weights[i] = Blend(lowerBone, lowerBone + 1, higherWeight);
        }
        animatedMesh.bindposes = bind;
        finger.localScale = Vector3.one * .1f;
        animatedMesh.boneWeights = weights;
        SeparateGloves(toRoot);
        skin.sharedMesh = animatedMesh;
        skin.bones = bones;
        skin.rootBone = hips;
        skin.sharedMaterials = original.sharedMaterials;
        skin.shadowCastingMode = original.shadowCastingMode;
        skin.receiveShadows = original.receiveShadows;
        skin.updateWhenOffscreen = true;

        originalProperties = new MaterialPropertyBlock();
        original.GetPropertyBlock(originalProperties);
        blinkProperties = new MaterialPropertyBlock();
        original.GetPropertyBlock(blinkProperties);
        if (closedEyes != null) blinkProperties.SetTexture("_BaseMap", closedEyes);
    }

    static BoneWeight Blend(int a, int b, float t)
    {
        if (t > .5f) return new BoneWeight { boneIndex0 = b, weight0 = t, boneIndex1 = a, weight1 = 1 - t };
        return new BoneWeight { boneIndex0 = a, weight0 = 1 - t, boneIndex1 = b, weight1 = t };
    }

    // The torso is offset slightly to the right of the mesh origin.
    static float SleeveGap(float x) => x < 0 ? .095f : .112f;

    // The model is a single surface: each glove shares vertices with the belt.
    // Split the contact patch and close both sides with the original texture.
    void SeparateGloves(Matrix4x4 toRoot)
    {
        var points = new List<Vector3>(animatedMesh.vertices);
        var normals = new List<Vector3>(animatedMesh.normals);
        var uv = new List<Vector2>(animatedMesh.uv);
        var weights = new List<BoneWeight>(animatedMesh.boneWeights);
        var indices = new List<int>(animatedMesh.triangles);
        var copies = new Dictionary<int, int>();
        var edges = new Dictionary<(Vector3, Vector3), (int, int)>();
        Vector3 Local(int i) => (toRoot.MultiplyPoint3x4(points[i]) - hipRest) / height;
        int Copy(int i, Vector3 position, BoneWeight weight)
        {
            points.Add(position);
            normals.Add(normals[i]);
            uv.Add(uv[i]);
            weights.Add(weight);
            return points.Count - 1;
        }
        for (int i = 0; i < indices.Count; i += 3)
        {
            Vector3 p = (Local(indices[i]) + Local(indices[i+1]) + Local(indices[i+2])) / 3;
            if (p.y < -.09f || p.y > .045f) continue;
            float contact = Mathf.InverseLerp(.006f, -.04f, p.y);
            float cut = Mathf.Lerp(SleeveGap(p.x), p.x < 0 ? .122f : .14f, contact);
            if (Mathf.Abs(p.x) + contact * .45f * (p.z - .035f) < cut ||
                Mathf.Abs(p.x) < .087f || p.z < Mathf.Lerp(-.015f, .042f, contact)) continue;
            int elbow = p.x < 0 ? 5 : 6;
            for (int k = 0; k < 3; k++)
            {
                int a = indices[i+k];
                int b = indices[i+(k+1)%3];
                if (!edges.Remove((points[b], points[a]))) edges[(points[a], points[b])] = (a, b);
            }
            for (int k = 0; k < 3; k++)
            {
                int a = indices[i+k];
                if (Local(a).y > .025f) continue;
                if (!copies.TryGetValue(a, out int copy))
                {
                    copies[a] = copy = Copy(a, points[a], Blend(0, elbow, 1));
                    weights[a] = Blend(0, 1, .3f);
                }
                indices[i+k] = copy;
            }
        }
        var inverse = toRoot.inverse;
        foreach (var (a, b) in edges.Values)
        {
            if (!copies.TryGetValue(a, out int u) || !copies.TryGetValue(b, out int v)) continue;
            float side = Mathf.Sign(Local(a).x);
            Vector3 center = inverse.MultiplyPoint3x4(hipRest + height * new Vector3(side * .106f + .01f, -.057f, .071f));
            indices.Add(a); indices.Add(b); indices.Add(Copy(a, center, weights[a]));
            indices.Add(v); indices.Add(u); indices.Add(Copy(u, center, weights[u]));
        }

        // Round the cut edges into the cuffs and taper the belt into the shorts.
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 p = Local(i);
            if (p.y > .018f || p.y < -.15f || Mathf.Abs(p.x) < .065f) continue;
            bool glove = weights[i].boneIndex0 == 5 || weights[i].boneIndex0 == 6;
            float blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.018f, -.018f, p.y));
            Vector3 center = new Vector3(.009f, p.y, .052f);
            float radius = Mathf.Lerp(.09f, .146f, Mathf.InverseLerp(-.028f, -.15f, p.y));
            if (glove)
            {
                center = new Vector3(.009f + Mathf.Sign(p.x) * .112f, -.054f, .082f);
                radius = .036f;
            }
            else
                blend *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.15f, -.09f, p.y));

            Vector3 offset = p - center;
            Vector3 rounded = center + Vector3.ClampMagnitude(offset, radius);
            p = Vector3.Lerp(p, rounded, blend);
            points[i] = inverse.MultiplyPoint3x4(hipRest + height * p);
            float smooth = blend * Mathf.InverseLerp(radius * .65f, radius, offset.magnitude);
            normals[i] = Vector3.Slerp(normals[i], inverse.MultiplyVector(offset).normalized, smooth);
        }
        // Fill the missing palm with a rounded mitten, sampling the glove's own fabric.
        for (int side = -1; side <= 1; side += 2)
        {
            int elbow = side < 0 ? 5 : 6;
            Vector3 palm = side < 0 ? PointingPalm : new Vector3(.121f, -.054f, .082f);
            Vector3 fabric = palm + new Vector3(side * .02f, .01f, .028f);
            int sample = -1;
            float nearest = float.MaxValue;
            foreach (int index in copies.Values)
            {
                if (weights[index].boneIndex0 != elbow) continue;
                float distance = (Local(index) - fabric).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                sample = index;
            }
            if (sample < 0) continue;
            AddRoundPart(palm, .0365f, weights[sample], sample, false);
            if (side < 0)
                AddRoundPart(palm + Vector3.up * .055f, .013f, Blend(0, 9, 1), sample, true);
        }

        void AddRoundPart(Vector3 center, float radius, BoneWeight weight, int sample, bool isFinger)
        {
            const int slices = 12, rings = 8;
            int start = points.Count;
            for (int ring = 0; ring <= rings; ring++)
            {
                float angle = Mathf.PI * ring / rings;
                for (int slice = 0; slice < slices; slice++)
                {
                    float yaw = 2 * Mathf.PI * slice / slices;
                    Vector3 normal = new Vector3(Mathf.Sin(angle) * Mathf.Cos(yaw), Mathf.Cos(angle),
                        Mathf.Sin(angle) * Mathf.Sin(yaw));
                    Vector3 offset = radius * normal;
                    if (isFinger) offset.y += ring < rings / 2 ? .026f : -.026f;
                    Vector3 position = hipRest + height * (center + offset);
                    int a = Copy(sample, inverse.MultiplyPoint3x4(position), weight);
                    normals[a] = inverse.MultiplyVector(normal).normalized;
                    if (ring == 0) continue;
                    int b = start + ring * slices + (slice + 1) % slices;
                    if (ring > 1) { indices.Add(a - slices); indices.Add(b - slices); indices.Add(a); }
                    if (ring < rings) { indices.Add(a); indices.Add(b - slices); indices.Add(b); }
                }
            }
        }
        animatedMesh.SetVertices(points);
        animatedMesh.SetNormals(normals);
        animatedMesh.SetUVs(0, uv);
        animatedMesh.boneWeights = weights.ToArray();
        animatedMesh.SetTriangles(indices, 0);
    }

    Transform Joint(string jointName, Transform parent, Vector3 rootPosition)
    {
        Transform joint = new GameObject(jointName).transform;
        joint.SetParent(parent, false);
        joint.position = transform.TransformPoint(rootPosition);
        return joint;
    }

    void OnEnable()
    {
        if (skin == null) return;
        original.enabled = false;
        skin.enabled = true;
        skin.SetPropertyBlock(originalProperties);
        blinking = false;
    }

    void LateUpdate()
    {
        // A slow first frame or app resume must not skip an entire gesture.
        float delta = Mathf.Min(Time.unscaledDeltaTime, .1f);
        elapsed += delta;
        float breath = 0.5f - 0.5f * Mathf.Cos(elapsed * (2f * Mathf.PI / breathPeriod));
        chest.localPosition = chestRest + Vector3.up * (height * 0.005f * breath);
        chest.localRotation = Quaternion.Euler(-0.75f * breath, 0f, 0f);
        head.localRotation = Quaternion.Euler(0.65f * Mathf.Sin(elapsed * 0.82f),
            headTurn * Mathf.Sin(elapsed * 0.67f), 0.6f * Mathf.Sin(elapsed * 0.46f));

        if (progress < 0 && Pointer.current is { } pointer && pointer.press.wasPressedThisFrame)
            Tap(pointer.position.ReadValue());
        if (progress >= 0)
        {
            progress = Mathf.Min(1, progress + delta / Durations[gesture]);
            Pose(progress);
            var sounds = GestureSounds[gesture];
            while (nextSound < sounds.Length && progress >= sounds[nextSound].Time)
            {
                var sound = sounds[nextSound++];
                if (!MenuFogTransition.IsRunning)
                    AudioManager.Play("MenuGestures/" + sound.Clip, sound.Gain);
            }
            if (progress >= 1)
            {
                progress = -1;
                gesture = (gesture + 1) % Durations.Length;
            }
        }

        if (elapsed > nextBlink + 0.13f)
            nextBlink = elapsed + 3.7f + 0.85f * Mathf.Sin(elapsed * 1.3f);
        bool close = closedEyes != null && elapsed >= nextBlink;
        if (close == blinking) return;
        blinking = close;
        skin.SetPropertyBlock(close ? blinkProperties : originalProperties);
    }

    void Tap(Vector2 position)
    {
        if (progress >= 0 || MenuFogTransition.IsRunning || !Camera.main) return;
        if (EventSystem.current)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, hits);
            if (hits.Count > 0) return;
        }
        Ray ray = Camera.main.ScreenPointToRay(position);
        var local = new Ray((transform.InverseTransformPoint(ray.origin) - hipRest) / height,
            transform.worldToLocalMatrix.MultiplyVector(ray.direction));
        if (new Bounds(new Vector3(0, .35f, 0), new Vector3(.52f, .43f, .33f)).IntersectRay(local) ||
            new Bounds(new Vector3(0, -.17f, .04f), new Vector3(.39f, .67f, .22f)).IntersectRay(local))
        {
            nextSound = 0;
            progress = 0;
        }
    }

    void Pose(float t)
    {
        float Ease(float start, float end) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));
        float weight = Ease(0, .15f) * (1 - Ease(.82f, 1));
        float beat = Mathf.Sin(t * Mathf.PI * 6);
        float stride = Mathf.Sin(t * Mathf.PI * 10);
        float air = Mathf.Clamp01((t - .2f) / .47f);
        float jump = 4 * air * (1 - air);
        float crouch = Ease(0, .16f) - Ease(.16f, .26f) + Ease(.61f, .71f) - Ease(.71f, .86f);
        bool jumping = gesture == 4 || gesture == 5;
        float lift = gesture == 0 ? .022f * stride * stride : jumping ? .19f * jump - .028f * crouch : 0;
        float sway = gesture == 2 ? .043f * beat : gesture == 3 ? .025f * beat : 0;
        float rhythm = Mathf.Sin(t * Mathf.PI * 8);
        float stomp = Ease(.21f, .32f) - Ease(.32f, .38f) + Ease(.48f, .59f) - Ease(.59f, .65f);
        if (gesture == 6)
        {
            sway = .046f * rhythm;
            lift = .025f * rhythm * rhythm;
        }
        if (gesture == 8) lift = .09f * beat * beat;
        if (gesture == 10)
        {
            sway = .058f * stride;
            lift = .018f * stride * stride;
        }
        hips.localPosition = hipRest + height * weight * new Vector3(sway, lift, 0);
        float spin = gesture == 5 ? 360 * Ease(.2f, .66f) : 0;
        if (gesture == 10) spin = 18 * Mathf.Cos(t * Mathf.PI * 10) * weight;
        hips.localRotation = Quaternion.Euler(0, spin >= 360 ? 0 : spin, 0);
        chest.localRotation *= Quaternion.Euler(gesture == 0 ? 10 * weight : 18 * crouch * weight * (jumping ? 1 : 0),
            gesture == 0 ? 12 * stride * weight : -180 * sway * weight, -160 * sway * weight);
        head.localRotation *= Quaternion.Euler(0, 0, gesture == 1 ? 9 * weight : 110 * sway * weight);
        if (gesture == 7)
            head.localRotation *= Quaternion.Euler((-9 + 7 * stomp) * weight, 36 * weight, -8 * weight);
        if (gesture == 9)
            head.localRotation *= Quaternion.Euler(4 * weight, -17 * rhythm * weight, 0);

        for (int i = 0; i < 2; i++)
        {
            float s = i * 2 - 1;
            Vector3 upper = new Vector3(.095f, -.065f, -.008f);
            Vector3 lower = new Vector3(-.055f, -.1f, .054f);
            Vector3 arm = upper, forearm = lower;
            float kick = 0, spread = 0;
            switch (gesture)
            {
                case 0: // Jog in place.
                    kick = 28 * s * stride;
                    arm = new Vector3(.35f, -1, s * stride);
                    forearm = new Vector3(-.18f, .4f + s * stride, 1);
                    break;
                case 1: // Wave beside the hat.
                    if (i == 0)
                    {
                        arm = new Vector3(1, .48f, .52f);
                        forearm = new Vector3(.36f + .65f * beat, 1, .38f);
                    }
                    break;
                case 2: // Pinch the nose and sweep the free arm.
                    arm = i == 0 ? new Vector3(.22f, .16f, 1) : new Vector3(1, .55f * beat, .6f);
                    forearm = i == 0 ? new Vector3(-.8f, 1, .14f) : new Vector3(.65f, -.4f + beat, 1);
                    break;
                case 3: // Alternate presses against an imaginary window.
                    float press = Mathf.SmoothStep(0, 1, Mathf.Clamp01(.85f + s * beat));
                    arm = new Vector3(.55f, -.9f + press, 1);
                    forearm = new Vector3(-.25f, 1 - .68f * press, .28f + press);
                    break;
                case 4:
                    arm = forearm = new Vector3(1, .4f * jump - crouch, .22f);
                    spread = 12 * jump;
                    break;
                case 5:
                    float raised = Ease(.12f, .36f) - Ease(.49f, .68f);
                    arm = new Vector3(.68f, 2 * raised - 1, .5f);
                    forearm = new Vector3(.45f - raised, 2 * raised - 1, .3f);
                    spread = 16 * Ease(.45f, .68f);
                    break;
                case 6: // YOLO: alternate overhead punches on the beat.
                    arm = new Vector3(.8f, .95f * s * rhythm, .48f);
                    forearm = new Vector3(.34f, .25f + s * rhythm, .48f);
                    spread = -7 * s * rhythm;
                    break;
                case 7: // Fold the arms, turn away and stamp twice.
                    arm = new Vector3(-.12f, -.8f + s * .22f, 1);
                    forearm = new Vector3(-1, .15f, .26f + .2f * s);
                    if (i == 0) kick = -32 * stomp;
                    break;
                case 8: // Flap both wings in time with the hops.
                    float flap = Mathf.Cos(t * Mathf.PI * 12);
                    arm = new Vector3(1, .85f * flap, .24f);
                    forearm = new Vector3(1, .96f * Mathf.Cos(t * Mathf.PI * 12 - .6f), .22f);
                    spread = -10 * beat * beat;
                    break;
                case 9: // Hold the hand clear of the face while the finger wags.
                    if (i == 0)
                    {
                        arm = new Vector3(.95f, -.3f, .28f);
                        forearm = new Vector3(.56f, 1, .34f);
                    }
                    break;
                case 10: // Quick alternating steps with counter-swinging arms.
                    kick = 24 * s * stride;
                    spread = -8 * s * stride;
                    arm = new Vector3(.62f, -.75f, s * stride);
                    forearm = new Vector3(-.38f, .65f + s * stride, 1);
                    break;
            }
            Quaternion Aim(Vector3 from, Vector3 to)
            {
                from.x *= s;
                to.x *= s;
                return Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), weight);
            }
            arms[i].localRotation = Aim(upper, arm);
            elbows[i].localRotation = Quaternion.Inverse(arms[i].localRotation) * Aim(lower, forearm);
            legs[i].localRotation = Quaternion.Euler(kick * weight, 0, s * spread * weight);
        }
        // Retract the finger inside the mitten between gestures.
        float point = gesture == 9 ? Ease(.14f, .24f) * (1 - Ease(.76f, .86f)) : 0;
        finger.localScale = Vector3.one * Mathf.Lerp(.1f, 1, point);
        finger.localRotation = point > 0
            ? Quaternion.Inverse(elbows[0].rotation) * chest.rotation * Quaternion.Euler(0, 0, 32 * rhythm)
            : Quaternion.identity;
    }

    void OnDisable()
    {
        if (skin == null) return;
        Pose(1);
        progress = -1;
        skin.enabled = false;
        original.enabled = true;
    }

    void OnDestroy()
    {
        if (animatedMesh != null) Destroy(animatedMesh);
    }
}
