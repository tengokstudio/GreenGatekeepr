using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Hama yang menyerang pohon. Dia mencari pohon terdekat yang masih hidup, berjalan
/// mendekat, lalu menggigit berkala. Hama TIDAK PERNAH menyerang player.
///
/// [FPS] Saat mati, hama menjadi mayat yang bertahan <see cref="corpseLifetime"/> detik.
/// Kalau player mendekat, muncul tanda "AMBIL"; tap mayat untuk memasukkannya ke inventory.
/// </summary>
[DisallowMultipleComponent]
public class PestEnemy : MonoBehaviour, IDamageable
{
    [Header("Health")]
    public float maxHealth = 30f;

    [Header("Movement")]
    public float moveSpeed = 3.5f;
    public float turnSpeed = 12f;

    [Header("Attack")]
    public float attackRange = 1.8f;
    public float attackInterval = 0.9f;
    public float damagePerBite = 4f;

    [Header("Lifetime")]
    [Tooltip("Jeda sebelum hama hilang setelah semua pohon hancur.")]
    public float despawnAfterTreesGone = 3f;

    [Tooltip("[FPS] Hama hidup despawn setelah umur ini (detik).")]
    public float maxLifetime = 120f;

    [Tooltip("[FPS] Hama hidup despawn setelah memakan sebanyak ini pohon.")]
    public int treesToEatBeforeDespawn = 5;

    [Header("Corpse & Pickup (FPS)")]
    public string lootItemId = "pest_corpse";
    public float corpseLifetime = 20f;
    public float pickupRange = 6f;

    [Header("Events")]
    public UnityEvent onAttackTree;
    public UnityEvent onDeath;

    static Material markerMaterial;
    static readonly int AttackingId = Animator.StringToHash("Attacking");

    Animator animator;
    float animationRate = 1f;
    int lootAmount = 1;
    int variantIndex = -1;

    PestDefenseGame game;
    TreeDurability target;
    TreeDurability lockedTarget;
    Collider ownCollider;
    CameraSwitcher switcher;
    Transform player;
    GameObject marker;
    Vector3 markerBasePosition;
    Vector3 corpseStartScale;
    Quaternion corpseStartRotation;
    Vector3 approachDir = Vector3.forward;
    Vector3 targetLocalTrunkOffset;
    float targetTrunkRadius = 0.35f;
    float currentHealth;
    float nextAttackTime;
    float treesGoneAt = -1f;
    float corpseAge;
    float aliveTime;
    int treesEaten;
    bool dead;
    bool pickedUp;
    bool despawning;

    public bool IsAlive => !dead && !despawning && gameObject.activeInHierarchy;
    public bool IsCorpse => dead && !pickedUp;
    public TreeDurability TargetTree => target;
    public bool IsAttackingTree => IsAlive && target != null && target.IsAlive && InAttackRange();

    /// <summary>
    /// Khusus hama tutorial Day 1: mengunci target ke pohon baru milik player
    /// (bukan pohon lain), tidak despawn sendiri, dan mayatnya bertahan lama.
    /// </summary>
    public void LockTutorialTarget(TreeDurability targetTree)
    {
        lockedTarget = targetTree;
        maxHealth = 3 * MobileAttackInput.Damage;
        currentHealth = maxHealth;
        damagePerBite = 0.6f;
        attackInterval = 1.2f;
        moveSpeed = 3.2f;
        maxLifetime = 0f;
        corpseLifetime = 120f;
        lootAmount = 1;
        PickTarget();
    }

    void Awake()
    {
        currentHealth = maxHealth;
        ownCollider = GetComponent<Collider>();
        animator = GetComponentInChildren<Animator>();
        if (game == null) game = PestDefenseGame.Instance;
        switcher = FindFirstObjectByType<CameraSwitcher>();
    }

    /// <summary>Dipanggil PestSpawner tepat setelah Instantiate.</summary>
    public void ApplyVariant(PestVariant variant, int index)
    {
        // Animasi jalan ikut kecepatan relatif terhadap hama biasa (nilai prefab).
        if (moveSpeed > 0f) animationRate = variant.speed / moveSpeed;

        variantIndex = index;
        maxHealth = currentHealth = variant.health;
        moveSpeed = variant.speed;
        damagePerBite = variant.damage;
        lootAmount = Mathf.Max(1, variant.loot);
        transform.localScale *= variant.scale;

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        foreach (Renderer part in GetComponentsInChildren<Renderer>())
        {
            part.GetPropertyBlock(block);
            block.SetColor("_BaseColor", variant.tint);
            part.SetPropertyBlock(block);
        }
    }

    public PestSave Capture()
    {
        return new PestSave
        {
            position = transform.position,
            rotation = dead ? corpseStartRotation : transform.rotation,
            health = currentHealth,
            age = aliveTime,
            treesEaten = treesEaten,
            attackDelay = Mathf.Max(0f, nextAttackTime - Time.time),
            corpse = IsCorpse,
            corpseAge = corpseAge,
            variantIndex = variantIndex
        };
    }

    public void Restore(PestSave save)
    {
        currentHealth = save.health;
        aliveTime = save.age;
        treesEaten = save.treesEaten;
        nextAttackTime = Time.time + save.attackDelay;
        if (!save.corpse) return;

        dead = true;
        corpseAge = save.corpseAge;
        corpseStartRotation = transform.rotation;
        Vector3 scale = transform.localScale;
        transform.localScale = new Vector3(scale.x * 1.2f, scale.y * 0.4f, scale.z * 1.2f);
        transform.rotation *= Quaternion.Euler(0f, 0f, 12f);
        if (animator != null) animator.speed = 0f;
        if (game != null) game.UnregisterPest(this);
        CreateMarker();
    }

    public void Initialize(PestDefenseGame owner)
    {
        game = owner;
        if (game != null) game.RegisterPest(this);
    }

    void Start()
    {
        if (game == null) game = PestDefenseGame.Instance;
        if (game != null && IsAlive) game.RegisterPest(this);
        if (switcher == null) switcher = FindFirstObjectByType<CameraSwitcher>();

        IgnorePlayerCollision();
        if (IsAlive) PickTarget();
    }

    void IgnorePlayerCollision()
    {
        GameObject playerObject = GameObject.FindWithTag("Player");
        if (playerObject != null) player = playerObject.transform;

        if (ownCollider == null || playerObject == null) return;

        Collider[] playerColliders = playerObject.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < playerColliders.Length; i++)
        {
            if (playerColliders[i] != null)
                Physics.IgnoreCollision(ownCollider, playerColliders[i], true);
        }
    }

    void Update()
    {
        if (game == null) game = PestDefenseGame.Instance;

        if (dead)
        {
            UpdateCorpse();
            return;
        }

        if (despawning) return;

        // [Isometric] Edit mode mem-pause seluruh AI hama.
        bool paused = game != null && game.EditMode;
        if (animator != null) animator.speed = paused ? 0f : animationRate;
        if (paused) return;

        // [FPS] Hama hidup punya batas umur.
        aliveTime += Time.deltaTime;
        if (maxLifetime > 0f && aliveTime >= maxLifetime)
        {
            StartDespawn();
            return;
        }

        // Semua pohon sudah habis: hama berkeliaran sebentar lalu pergi.
        if (game != null && game.AllTreesDestroyed)
        {
            if (treesGoneAt < 0f) treesGoneAt = Time.time;
            if (Time.time - treesGoneAt >= despawnAfterTreesGone) StartDespawn();
            return;
        }

        bool needsTarget = target == null || !target.IsAlive || (lockedTarget == null && target.IsImmune);
        if (needsTarget) PickTarget();
        if (animator != null)
            animator.SetBool(AttackingId, target != null && InAttackRange());
        if (target == null) return;

        MoveToTree();
        TryAttack();
    }

    bool InAttackRange()
    {
        if (target == null) return false;
        Vector3 delta = GetTargetTrunkWorldCenter() - transform.position;
        delta.y = 0f;
        float maxRange = ComputeStandRadius() + 0.22f;
        return delta.sqrMagnitude <= maxRange * maxRange;
    }

    float ComputeStandRadius()
    {
        // Moncong kumbang memanjang ~0.50m ke depan di skala 1.0; sedikit overlap -0.08m biar gigitan nempel batang.
        float pestNose = 0.48f * Mathf.Max(0.4f, transform.localScale.z);
        float raw = targetTrunkRadius + pestNose - 0.08f;
        return Mathf.Clamp(raw, 0.45f, Mathf.Max(0.6f, attackRange));
    }

    public Vector3 GetTargetTrunkWorldCenter()
    {
        if (target == null) return transform.position;
        Vector3 world = target.transform.TransformPoint(targetLocalTrunkOffset);
        world.y = target.transform.position.y;
        return world;
    }

    void PickTarget()
    {
        if (lockedTarget != null && lockedTarget.IsAlive)
            target = lockedTarget;
        else
            target = game != null ? game.GetNearestTree(transform.position) : null;

        if (target == null) return;

        CacheTargetTrunk(target);

        // Dekati batang dari sisi kedatangan hama (+ sedikit sebaran sudut supaya beberapa hama melingkari batang).
        Vector3 trunkWorld = GetTargetTrunkWorldCenter();
        Vector3 fromTrunk = transform.position - trunkWorld;
        fromTrunk.y = 0f;
        float baseAngle = fromTrunk.sqrMagnitude > 0.01f
            ? Mathf.Atan2(fromTrunk.z, fromTrunk.x)
            : Random.Range(0f, Mathf.PI * 2f);
        float angle = baseAngle + Random.Range(-0.7f, 0.7f);
        approachDir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
    }

    void CacheTargetTrunk(TreeDurability tree)
    {
        targetLocalTrunkOffset = Vector3.zero;
        float scale = Mathf.Max(0.2f, tree.transform.lossyScale.x);
        targetTrunkRadius = 0.35f * scale;

        // Ukur pusat & radius batang sebenarnya dari vertex bagian bawah (y <= 0.65m di atas pangkal).
        MeshFilter[] filters = tree.GetComponentsInChildren<MeshFilter>(false);
        Matrix4x4 w2l = tree.transform.worldToLocalMatrix;
        float baseWorldY = tree.transform.position.y;
        float cutoffY = baseWorldY + 0.65f * scale;

        Vector2 sumLocalXZ = Vector2.zero;
        int count = 0;
        for (int f = 0; f < filters.Length; f++)
        {
            MeshFilter mf = filters[f];
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            Renderer r = mf.GetComponent<Renderer>();
            if (r == null || !r.enabled) continue;
            if (tree.healthBarRoot != null && mf.transform.IsChildOf(tree.healthBarRoot.transform)) continue;

            Matrix4x4 l2w = mf.transform.localToWorldMatrix;
            Vector3[] verts = mf.sharedMesh.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 wv = l2w.MultiplyPoint3x4(verts[i]);
                if (wv.y > cutoffY) continue;
                Vector3 lv = w2l.MultiplyPoint3x4(wv);
                sumLocalXZ.x += lv.x;
                sumLocalXZ.y += lv.z;
                count++;
            }
        }

        if (count == 0) return;

        Vector2 meanLocalXZ = sumLocalXZ / count;
        targetLocalTrunkOffset = new Vector3(meanLocalXZ.x, 0f, meanLocalXZ.y);

        // Hitung rata-rata radius batang di sekitar pusat batang lokal.
        float sumR = 0f;
        int rCount = 0;
        for (int f = 0; f < filters.Length; f++)
        {
            MeshFilter mf = filters[f];
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            Renderer r = mf.GetComponent<Renderer>();
            if (r == null || !r.enabled) continue;
            if (tree.healthBarRoot != null && mf.transform.IsChildOf(tree.healthBarRoot.transform)) continue;

            Matrix4x4 l2w = mf.transform.localToWorldMatrix;
            Vector3[] verts = mf.sharedMesh.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 wv = l2w.MultiplyPoint3x4(verts[i]);
                if (wv.y > cutoffY) continue;
                Vector3 lv = w2l.MultiplyPoint3x4(wv);
                float dx = lv.x - meanLocalXZ.x;
                float dz = lv.z - meanLocalXZ.y;
                sumR += Mathf.Sqrt(dx * dx + dz * dz);
                rCount++;
            }
        }

        if (rCount > 0)
        {
            float avgWorldRadius = (sumR / rCount) * scale;
            targetTrunkRadius = Mathf.Clamp(avgWorldRadius, 0.22f, 0.60f);
        }
    }

    void MoveToTree()
    {
        Vector3 trunkWorld = GetTargetTrunkWorldCenter();
        Vector3 goal = trunkWorld + approachDir * ComputeStandRadius();
        goal.y = transform.position.y;

        Vector3 toGoal = goal - transform.position;
        toGoal.y = 0f;

        float distance = toGoal.magnitude;
        if (distance > 0.06f)
        {
            float step = Mathf.Min(moveSpeed * Time.deltaTime, distance);
            Vector3 nextPos = transform.position + toGoal.normalized * step;
            nextPos.y = GridOverlay.SampleGroundHeight(nextPos, nextPos.y);
            transform.position = nextPos;
        }

        // Saat sudah dekat / menggigit, selalu menghadap langsung ke batang pohon (bukan menyamping).
        Vector3 faceDir = (distance <= 0.30f || InAttackRange())
            ? (trunkWorld - transform.position)
            : toGoal;
        faceDir.y = 0f;

        if (faceDir.sqrMagnitude > 0.0004f)
        {
            Quaternion look = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, turnSpeed * Time.deltaTime);
        }
    }

    void TryAttack()
    {
        if (target == null || !target.IsAlive) return;

        if (!InAttackRange()) return;
        if (Time.time < nextAttackTime) return;

        nextAttackTime = Time.time + Mathf.Max(0.1f, attackInterval);
        target.ApplyDamage(damagePerBite, GetTargetTrunkWorldCenter(), false);
        AudioManager.Play(AudioManager.PestBite, 0.55f, 0.1f, 0.28f);
        onAttackTree?.Invoke();

        // [FPS] Hitung pohon yang hancur karena gigitan hama ini.
        if (!target.IsAlive)
        {
            treesEaten++;
            if (treesToEatBeforeDespawn > 0 && treesEaten >= treesToEatBeforeDespawn)
            {
                StartDespawn();
                return;
            }
        }

        // Squash hanya untuk model tanpa animasi gigit.
        if (animator == null) StartCoroutine(BiteRoutine());
    }

    IEnumerator BiteRoutine()
    {
        Vector3 baseScale = transform.localScale;
        transform.localScale = new Vector3(baseScale.x * 1.15f, baseScale.y * 0.8f, baseScale.z * 1.15f);
        yield return new WaitForSeconds(0.12f);
        if (transform != null) transform.localScale = baseScale;
    }

    public void ApplyDamage(float amount, Vector3 hitPoint)
    {
        if (dead || despawning || amount <= 0f) return;

        currentHealth -= amount;
        if (currentHealth > 0f)
        {
            AudioManager.Play(AudioManager.PestHit, 0.72f, 0.1f, 0.08f);
            return;
        }

        Die();
    }

    void Die()
    {
        dead = true;
        corpseAge = 0f;
        corpseStartScale = transform.localScale;
        corpseStartRotation = transform.rotation;

        if (animator != null) animator.speed = 0f;
        if (game != null) game.OnPestKilled(this);
        AudioManager.Play(AudioManager.PestDie, 0.8f, 0.08f, 0.08f);
        onDeath?.Invoke();

        CreateMarker();
        StartCoroutine(CorpseRoutine());
    }

    IEnumerator CorpseRoutine()
    {
        Vector3 targetScale = new Vector3(
            corpseStartScale.x * 1.2f,
            corpseStartScale.y * 0.4f,
            corpseStartScale.z * 1.2f);

        float time = 0f;
        const float duration = 0.35f;

        while (time < duration)
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);
            transform.localScale = Vector3.Lerp(corpseStartScale, targetScale, t);
            transform.rotation = corpseStartRotation * Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 12f, t));
            yield return null;
        }

        transform.localScale = targetScale;
    }

    void UpdateCorpse()
    {
        if (pickedUp) return;

        // Edit mode pause juga menahan umur mayat.
        if (game != null && game.EditMode)
        {
            if (marker != null) marker.SetActive(false);
            return;
        }

        corpseAge += Time.deltaTime;

        bool firstPerson = switcher != null && switcher.CurrentMode == CameraSwitcher.Mode.FirstPerson;
        bool near = player != null &&
                    HorizontalDistance(player.position, transform.position) <= pickupRange;

        if (marker != null)
        {
            bool show = firstPerson && near;
            if (marker.activeSelf != show) marker.SetActive(show);

            if (show)
            {
                marker.transform.position = markerBasePosition +
                    Vector3.up * (0.07f * Mathf.Sin(Time.time * 4f));
            }
        }

        if (corpseAge >= corpseLifetime) DespawnCorpse();
    }

    /// <summary>Dipanggil oleh WorldTapRouter saat mayat di-tap di mode FPS.</summary>
    public bool TryPickup()
    {
        if (!dead || pickedUp || despawning) return false;
        if (switcher == null || switcher.CurrentMode != CameraSwitcher.Mode.FirstPerson) return false;
        if (player == null) return false;
        if (HorizontalDistance(player.position, transform.position) > pickupRange) return false;
        if (InventorySystem.Instance == null) return false;
        if (!InventorySystem.Instance.AddItem(lootItemId, lootAmount)) return false;

        pickedUp = true;
        AudioManager.Play(AudioManager.PickupItem, 0.85f);
        if (marker != null) marker.SetActive(false);
        if (ownCollider != null) ownCollider.enabled = false;
        StartCoroutine(PickupRoutine());
        return true;
    }

    IEnumerator PickupRoutine()
    {
        Vector3 startScale = transform.localScale;
        float time = 0f;
        const float duration = 0.18f;

        while (time < duration)
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);
            transform.localScale = Vector3.Lerp(startScale, startScale * 1.25f, t);
            yield return null;
        }

        time = 0f;
        while (time < duration)
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);
            transform.localScale = Vector3.Lerp(startScale * 1.25f, Vector3.zero, t);
            yield return null;
        }

        Destroy(gameObject);
    }

    /// <summary>
    /// [FPS] Hama yang masih hidup pergi tanpa meninggalkan mayat. Dipakai saat umur
    /// habis atau setelah memakan cukup banyak pohon.
    /// </summary>
    public void StartDespawn()
    {
        if (dead || despawning) return;

        despawning = true;
        target = null;
        if (game != null) game.UnregisterPest(this);
        if (ownCollider != null) ownCollider.enabled = false;
        StartCoroutine(DespawnRoutine());
    }

    void DespawnCorpse()
    {
        if (pickedUp) return;

        pickedUp = true;
        if (marker != null) marker.SetActive(false);
        if (ownCollider != null) ownCollider.enabled = false;
        StartCoroutine(DespawnRoutine());
    }

    IEnumerator DespawnRoutine()
    {
        Vector3 startScale = transform.localScale;
        float time = 0f;
        const float duration = 0.6f;

        while (time < duration)
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);
            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, t);
            transform.position += Vector3.down * (Time.deltaTime * 0.25f);
            yield return null;
        }

        Destroy(gameObject);
    }

    void CreateMarker()
    {
        if (marker != null) return;

        markerBasePosition = transform.position + Vector3.up * 1.15f;
        var text = WorldTextView.Spawn("PickupMarker", null, markerBasePosition);
        if (text == null) return;
        marker = text.gameObject;
        text.text = "TAKE";
        text.color = new Color(1f, 0.92f, 0.35f);
        var diamond = marker.transform.Find("Diamond").gameObject;
        Renderer diamondRenderer = diamond.GetComponent<Renderer>();
        if (diamondRenderer != null) diamondRenderer.sharedMaterial = MarkerMaterial;
        marker.SetActive(false);
    }

    void OnDestroy()
    {
        if (marker != null) Destroy(marker);
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    static Material MarkerMaterial
    {
        get
        {
            if (markerMaterial != null) return markerMaterial;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) return null;

            markerMaterial = new Material(shader);
            Color color = new Color(1f, 0.85f, 0.25f);
            if (markerMaterial.HasProperty("_BaseColor")) markerMaterial.SetColor("_BaseColor", color);
            markerMaterial.color = color;
            markerMaterial.EnableKeyword("_EMISSION");
            if (markerMaterial.HasProperty("_EmissionColor"))
                markerMaterial.SetColor("_EmissionColor", color * 1.5f);

            return markerMaterial;
        }
    }
}
