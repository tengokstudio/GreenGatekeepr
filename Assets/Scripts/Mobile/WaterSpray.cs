using UnityEngine;

/// <summary>
/// [FPS] Efek air semprotan: pancaran butiran, kabut halus, dan percikan di titik kena.
/// Dibuat saat runtime oleh <see cref="SprayWeapon"/>.
/// </summary>
public class WaterSpray : MonoBehaviour
{
    public const float StreamSpeed = 18f;
    public const float StreamGravity = 0.9f;
    /// <summary>Umur terlama butiran; peluru pembawa damage memakai nilai yang sama.</summary>
    public const float MaxFlightTime = 0.6f;
    public const float Range = StreamSpeed * MaxFlightTime;

    /// <summary>Titik yang harus dibidik supaya air yang jatuh tetap mengenai target.</summary>
    public static Vector3 Lofted(Vector3 nozzle, Vector3 target)
    {
        float time = Vector3.Distance(nozzle, target) / StreamSpeed;
        return target + Vector3.up * (0.5f * -Physics.gravity.y * StreamGravity * time * time);
    }

    ParticleSystem stream;
    ParticleSystem mist;
    ParticleSystem splash;
    Texture2D dropTexture;
    readonly System.Collections.Generic.List<Material> materials = new System.Collections.Generic.List<Material>();
    float sprayUntil;
    bool? wasSpraying;

    public static WaterSpray Create()
    {
        WaterSpray spray = new GameObject("WaterSpray").AddComponent<WaterSpray>();
        spray.Build();
        return spray;
    }

    /// <summary>Semprot terus selama <paramref name="seconds"/> ke depan.</summary>
    public void Spray(float seconds)
    {
        sprayUntil = Time.time + seconds;
    }

    /// <summary>Pancarkan dari nozzle menuju titik bidik (dilambungkan sesuai gravitasi).</summary>
    public void Aim(Vector3 nozzle, Vector3 target)
    {
        transform.position = nozzle;
        transform.rotation = Quaternion.LookRotation(Lofted(nozzle, target) - nozzle);
    }

    public void Splash(Vector3 point, Vector3 normal)
    {
        ParticleSystem.EmitParams at = new ParticleSystem.EmitParams();
        for (int i = 0; i < 14; i++)
        {
            at.position = point + normal * 0.03f;
            at.velocity = (normal + Random.insideUnitSphere * 0.9f) * Random.Range(0.8f, 2.4f);
            splash.Emit(at, 1);
        }
    }

    void Update()
    {
        bool spraying = Time.time < sprayUntil;
        if (wasSpraying == spraying) return;
        wasSpraying = spraying;

        ParticleSystem.EmissionModule jet = stream.emission;
        jet.rateOverTime = spraying ? 650f : 0f;
        ParticleSystem.EmissionModule fog = mist.emission;
        fog.rateOverTime = spraying ? 260f : 0f;
    }

    void OnDestroy()
    {
        for (int i = 0; i < materials.Count; i++)
            if (materials[i] != null) Destroy(materials[i]);
        materials.Clear();
        if (dropTexture != null) Destroy(dropTexture);
    }

    void Build()
    {
        dropTexture = DropTexture();
        Texture2D drop = dropTexture;

        // Pancaran utama: butiran memanjang searah gerak, jatuh karena gravitasi.
        stream = Layer("Stream", drop, new Color(0.72f, 0.87f, 1f, 0.85f), 1200);
        ParticleSystem.MainModule main = stream.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, MaxFlightTime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(StreamSpeed * 0.9f, StreamSpeed * 1.05f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.055f);
        main.gravityModifier = StreamGravity;
        Cone(stream, 2.2f, 0.003f);
        // Ekor butiran ditarik ke belakang; majukan titik pancar supaya mulai di ujung nozzle.
        ParticleSystem.ShapeModule origin = stream.shape;
        origin.position = new Vector3(0f, 0f, 0.12f);
        // Ekor pendek: ekor panjang menjulur ke belakang nozzle.
        Stretch(stream, 0.006f, 1.6f);
        Grow(stream, 0.4f, 1.4f);
        Collide(stream);

        // Kabut halus di sekeliling pancaran.
        mist = Layer("Mist", drop, new Color(0.85f, 0.94f, 1f, 0.35f), 500);
        main = mist.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 13f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
        main.gravityModifier = 0.6f;
        Cone(mist, 7f, 0.01f);
        Grow(mist, 0.6f, 1.6f);

        splash = Layer("Splash", drop, new Color(0.8f, 0.92f, 1f, 0.8f), 300);
        main = splash.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
        main.gravityModifier = 1.3f;
        ParticleSystem.ShapeModule shape = splash.shape;
        shape.enabled = false;
    }

    ParticleSystem Layer(string name, Texture2D texture, Color color, int max)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(transform, false);

        ParticleSystem system = child.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        main.startColor = Color.white;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;

        // Memudar di akhir umur.
        ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        Material material = GridOverlay.CreateMaterial(color);
        material.mainTexture = texture;
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        materials.Add(material);
        child.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;

        return system;
    }

    static void Cone(ParticleSystem system, float angle, float radius)
    {
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = radius;
    }

    static void Stretch(ParticleSystem system, float velocityScale, float lengthScale)
    {
        ParticleSystemRenderer view = system.GetComponent<ParticleSystemRenderer>();
        view.renderMode = ParticleSystemRenderMode.Stretch;
        view.velocityScale = velocityScale;
        view.lengthScale = lengthScale;
    }

    static void Grow(ParticleSystem system, float from, float to)
    {
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, to));
    }

    // Butiran pecah saat mengenai permukaan.
    static void Collide(ParticleSystem system)
    {
        ParticleSystem.CollisionModule collision = system.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.quality = ParticleSystemCollisionQuality.Medium;
        collision.bounce = 0.15f;
        collision.dampen = 0.6f;
        collision.lifetimeLoss = 0.6f;
    }

    // Titik bulat berpinggir lembut, supaya butiran tidak berbentuk kotak.
    static Texture2D DropTexture()
    {
        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f),
                    new Vector2(size, size) * 0.5f) / (size * 0.5f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - distance) * 1.8f)));
            }
        }

        texture.Apply();
        return texture;
    }
}
