using UnityEngine;

/// <summary>
/// Trigger en la hoja de la espada: aplica daño una vez por swing a objetos con <see cref="Health"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CapsuleCollider))]
public sealed class SwordHitbox : MonoBehaviour
{
    [SerializeField] CombatConfig config;
    [SerializeField] Transform ownerRoot;

    CapsuleCollider _collider;
    int _swingId;
    bool _hasHitThisSwing;
    bool _hasPlayedWallVfxThisSwing;

    /// <summary>
    /// Cachea el collider y lo deja apagado.
    /// </summary>
    void Awake()
    {
        _collider = GetComponent<CapsuleCollider>();
        _collider.isTrigger = true;
        EnsureHitboxRigidbody(gameObject);
        if (ownerRoot == null)
        {
            var archangel = GameObject.Find("Archangel");
            if (archangel != null)
                ownerRoot = archangel.transform;
        }

        SetHitboxActive(false);
    }

    /// <summary>
    /// Asigna config y raíz del jugador (para ignorar auto-colisiones).
    /// </summary>
    public void Configure(CombatConfig combatConfig, Transform owner)
    {
        config = combatConfig;
        ownerRoot = owner;
    }

    /// <summary>
    /// Nuevo golpe: reinicia el token para permitir un impacto.
    /// </summary>
    public void BeginSwing(int swingId)
    {
        _swingId = swingId;
        _hasHitThisSwing = false;
        _hasPlayedWallVfxThisSwing = false;
    }

    /// <summary>
    /// Activa o desactiva el collider de la hoja.
    /// </summary>
    public void SetHitboxActive(bool active)
    {
        if (_collider == null)
            return;

        var wasEnabled = _collider.enabled;
        _collider.enabled = active;

        // Si ya estábamos dentro del dummy al encender, Enter no se dispara.
        if (active && !wasEnabled)
            TryHitOverlapping();
    }

    /// <summary>
    /// Aplica daño si el otro collider pertenece a un <see cref="Health"/> válido.
    /// </summary>
    void OnTriggerEnter(Collider other) => TryHitCollider(other);

    /// <summary>
    /// Mismo criterio que Enter mientras la hitbox sigue activa.
    /// </summary>
    void OnTriggerStay(Collider other) => TryHitCollider(other);

    /// <summary>
    /// Enemigo vivo: daño y sangre. Collider sólido de pared: debris. Ignora el propio jugador.
    /// </summary>
    void TryHitCollider(Collider other)
    {
        if (_collider == null || !_collider.enabled || other == null || !IsEnemyCollider(other))
            return;

        var health = other.GetComponentInParent<Health>();
        if (health != null && health.IsAlive)
        {
            TryHitEnemy(other, health);
            return;
        }

        TryHitWall(other);
    }

    /// <summary>
    /// Daño y sangre una vez por swing. No usa el VFX de pared.
    /// </summary>
    void TryHitEnemy(Collider other, Health health)
    {
        if (_hasHitThisSwing)
            return;

        var damage = config != null ? config.Damage : 18;
        health.TakeDamage(damage);
        _hasHitThisSwing = true;

        var point = other.ClosestPoint(transform.position);
        var away = point - other.bounds.center;
        if (away.sqrMagnitude < 0.0001f)
            away = transform.forward;
        SoftParticleFactory.PlayBlood(point, away);
    }

    /// <summary>
    /// Chispas, polvo y rocas en el primer collider sólido de pared por swing.
    /// </summary>
    void TryHitWall(Collider other)
    {
        if (_hasPlayedWallVfxThisSwing || other.isTrigger)
            return;

        if (!TryResolveWallContact(other, out var point, out var normal))
            return;

        if (normal.y > 0.7f)
            return;

        SoftParticleFactory.PlayWallImpact(point, normal);
        _hasPlayedWallVfxThisSwing = true;
    }

    /// <summary>
    /// Punto y normal de impacto contra un collider sólido, desde la hoja.
    /// </summary>
    bool TryResolveWallContact(Collider other, out Vector3 point, out Vector3 normal)
    {
        var origin = transform.position;
        var closest = other.ClosestPoint(origin);
        var toWall = closest - origin;
        if (toWall.sqrMagnitude < 0.0001f)
            toWall = other.bounds.center - origin;

        var direction = toWall.normalized;
        var ray = new Ray(origin - direction * 0.08f, direction);
        if (other.Raycast(ray, out var hit, toWall.magnitude + 0.25f))
        {
            point = hit.point;
            normal = hit.normal;
            return true;
        }

        point = closest;
        normal = -direction;
        return normal.sqrMagnitude > 0.0001f;
    }

    void TryHitOverlapping()
    {
        var bounds = _collider.bounds;
        var hits = Physics.OverlapBox(
            bounds.center,
            bounds.extents,
            transform.rotation,
            ~0,
            QueryTriggerInteraction.Collide);

        for (var i = 0; i < hits.Length; i++)
            TryHitCollider(hits[i]);
    }

    /// <summary>
    /// Ignora colliders del propio Archangel.
    /// </summary>
    bool IsEnemyCollider(Collider other)
    {
        if (ownerRoot == null)
            return true;

        return !other.transform.IsChildOf(ownerRoot) && other.transform != ownerRoot;
    }

    /// <summary>
    /// Busca la malla de espada y crea el hijo <c>SwordHitbox</c> si no existe.
    /// </summary>
    public static SwordHitbox EnsureOnArchangel(Transform archangelRoot, CombatConfig combatConfig)
    {
        var existing = archangelRoot.GetComponentInChildren<SwordHitbox>(true);
        if (existing != null)
        {
            var parentName = existing.transform.parent != null
                ? existing.transform.parent.name
                : string.Empty;
            if (!IsBodyMeshName(parentName))
            {
                existing.Configure(combatConfig, archangelRoot);
                return existing;
            }

            Object.Destroy(existing.gameObject);
        }

        var bladeRenderer = FindBladeRenderer(archangelRoot);
        if (bladeRenderer == null)
        {
            Debug.LogWarning("SwordHitbox: no se encontró malla de espada (Archangel_Light_W o similar).");
            return null;
        }

        var hitboxGo = new GameObject("SwordHitbox");
        hitboxGo.transform.SetParent(bladeRenderer.transform, false);
        FitCapsuleToBlade(hitboxGo.transform, bladeRenderer);

        EnsureHitboxRigidbody(hitboxGo);

        var hitbox = hitboxGo.AddComponent<SwordHitbox>();
        hitbox.Configure(combatConfig, archangelRoot);
        return hitbox;
    }

    static void EnsureHitboxRigidbody(GameObject hitboxGo)
    {
        var rb = hitboxGo.GetComponent<Rigidbody>();
        if (rb == null)
            rb = hitboxGo.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    /// <summary>
    /// Prioriza Archangel_Light_W (SkinnedMeshRenderer en el FBX); incluye MeshRenderer y SkinnedMeshRenderer.
    /// </summary>
    static Renderer FindBladeRenderer(Transform root)
    {
        Renderer keywordMatch = null;
        Renderer anyMesh = null;

        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            var name = renderer.gameObject.name;
            if (IsBodyMeshName(name))
                continue;

            if (name.Contains("Archangel_Light_W") || name.Contains("Light_W"))
                return renderer;

            if (keywordMatch == null && (name.Contains("sword") || name.Contains("Sword")
                || name.Contains("weapon") || name.Contains("Weapon")
                || name.Contains("blade") || name.Contains("Blade")))
                keywordMatch = renderer;

            if (anyMesh == null)
                anyMesh = renderer;
        }

        return keywordMatch != null ? keywordMatch : anyMesh;
    }

    static bool IsBodyMeshName(string name)
    {
        return name.Contains("body") || name.Contains("Body")
            || name.Contains("Light_body") || name.Contains("skin") || name.Contains("Skin");
    }

    /// <summary>
    /// Capsule desde el centro del bounds hacia la punta (lejos de la mano / padre).
    /// </summary>
    static void FitCapsuleToBlade(Transform hitboxTransform, Renderer bladeRenderer)
    {
        var meshTransform = bladeRenderer.transform;
        var bounds = GetRendererLocalBounds(bladeRenderer);

        var handWorld = meshTransform.parent != null
            ? meshTransform.parent.position
            : meshTransform.position;

        var centerWorld = meshTransform.TransformPoint(bounds.center);
        var awayFromHand = centerWorld - handWorld;
        if (awayFromHand.sqrMagnitude < 0.000001f)
            awayFromHand = meshTransform.forward;
        awayFromHand.Normalize();

        var tipWorld = centerWorld;
        var maxAlong = float.MinValue;
        var corners = GetBoundsCornersWorld(bounds, meshTransform);
        for (var i = 0; i < corners.Length; i++)
        {
            var along = Vector3.Dot(corners[i] - centerWorld, awayFromHand);
            if (along > maxAlong)
            {
                maxAlong = along;
                tipWorld = corners[i];
            }
        }

        if (maxAlong < 0.001f)
            tipWorld = centerWorld + awayFromHand * bounds.extents.magnitude;

        var centerLocal = hitboxTransform.InverseTransformPoint(centerWorld);
        var tipLocal = hitboxTransform.InverseTransformPoint(tipWorld);
        var segment = tipLocal - centerLocal;
        var length = segment.magnitude;
        if (length < 0.01f)
            length = 0.1f;

        var capsule = hitboxTransform.gameObject.AddComponent<CapsuleCollider>();
        capsule.isTrigger = true;
        capsule.radius = Mathf.Max(0.02f, Mathf.Min(bounds.extents.x, bounds.extents.y, bounds.extents.z) * 0.35f);
        capsule.height = Mathf.Max(capsule.radius * 2f, length);
        capsule.center = (centerLocal + tipLocal) * 0.5f;

        var dir = segment.normalized;
        var absX = Mathf.Abs(dir.x);
        var absY = Mathf.Abs(dir.y);
        var absZ = Mathf.Abs(dir.z);
        if (absY >= absX && absY >= absZ)
            capsule.direction = 1;
        else if (absX >= absZ)
            capsule.direction = 0;
        else
            capsule.direction = 2;
    }

    static Bounds GetRendererLocalBounds(Renderer renderer)
    {
        var bounds = renderer.localBounds;
        if (bounds.size.sqrMagnitude > 0.0001f)
            return bounds;

        if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
            return skinned.sharedMesh.bounds;

        if (renderer.TryGetComponent<MeshFilter>(out var meshFilter) && meshFilter.sharedMesh != null)
            return meshFilter.sharedMesh.bounds;

        return bounds;
    }

    static Vector3[] GetBoundsCornersWorld(Bounds localBounds, Transform meshTransform)
    {
        var c = localBounds.center;
        var e = localBounds.extents;
        return new[]
        {
            meshTransform.TransformPoint(c + new Vector3(e.x, e.y, e.z)),
            meshTransform.TransformPoint(c + new Vector3(e.x, e.y, -e.z)),
            meshTransform.TransformPoint(c + new Vector3(e.x, -e.y, e.z)),
            meshTransform.TransformPoint(c + new Vector3(e.x, -e.y, -e.z)),
            meshTransform.TransformPoint(c + new Vector3(-e.x, e.y, e.z)),
            meshTransform.TransformPoint(c + new Vector3(-e.x, e.y, -e.z)),
            meshTransform.TransformPoint(c + new Vector3(-e.x, -e.y, e.z)),
            meshTransform.TransformPoint(c + new Vector3(-e.x, -e.y, -e.z)),
        };
    }
}
