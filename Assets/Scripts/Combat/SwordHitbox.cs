using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trigger en la hoja de la espada: aplica daño una vez por swing a objetos con <see cref="Health"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CapsuleCollider))]
[RequireComponent(typeof(DamageHitbox))]
public sealed class SwordHitbox : MonoBehaviour
{
    /// <summary>
    /// Token compartido: un swing con varias hojas solo inflige daño una vez.
    /// </summary>
    public sealed class SwingHitToken
    {
        /// <summary>True si este swing ya aplicó daño.</summary>
        public bool HasHit;
    }

    [SerializeField] CombatConfig config;
    [SerializeField] Transform ownerRoot;
    [SerializeField] bool playerOnly;
    [SerializeField] int damageOverride;

    CapsuleCollider _collider;
    int _swingId;
    SwingHitToken _hitToken;
    bool _hasPlayedWallVfxThisSwing;
    float _restRadius = -1f;

    /// <summary>True mientras el collider de la hoja está encendido.</summary>
    public bool IsHitboxActive => _collider != null && _collider.enabled;

    /// <summary>Collider de daño de este golpe, o null si aún no hay Awake.</summary>
    public CapsuleCollider HitboxCollider => _collider;

    /// <summary>
    /// Cachea el collider y lo deja apagado.
    /// </summary>
    void Awake()
    {
        _collider = GetComponent<CapsuleCollider>();
        _collider.isTrigger = true;
        EnsureHitboxRigidbody(gameObject);
        if (GetComponent<DamageHitbox>() == null)
            gameObject.AddComponent<DamageHitbox>();
        if (_hitToken == null)
            _hitToken = new SwingHitToken();
        if (ownerRoot == null && !playerOnly)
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
        playerOnly = false;
    }

    /// <summary>
    /// Configura daño fijo y filtro de jugador (golpe del jefe).
    /// </summary>
    public void Configure(Transform owner, int damage, bool onlyPlayer)
    {
        ownerRoot = owner;
        damageOverride = damage;
        playerOnly = onlyPlayer;
        config = null;
    }

    /// <summary>
    /// Nuevo golpe: reinicia el token para permitir un impacto.
    /// </summary>
    public void BeginSwing(int swingId, SwingHitToken sharedToken = null)
    {
        _swingId = swingId;
        _hitToken = sharedToken != null ? sharedToken : new SwingHitToken();
        _hitToken.HasHit = false;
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
    /// Escala el radio de la cápsula respecto al ajuste de la hoja. 1 = ancho original.
    /// </summary>
    public void SetRadiusScale(float scale)
    {
        if (_collider == null)
            _collider = GetComponent<CapsuleCollider>();
        if (_collider == null)
            return;

        if (_restRadius < 0f)
            _restRadius = _collider.radius;

        _collider.radius = _restRadius * Mathf.Max(0.01f, scale);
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

        if (playerOnly && other.GetComponentInParent<PlayerMotor>() == null)
            return;

        var health = other.GetComponentInParent<Health>();
        if (health != null && health.IsAlive)
        {
            TryHitEnemy(other, health);
            return;
        }

        if (!playerOnly)
            TryHitWall(other);
    }

    /// <summary>
    /// Daño y sangre una vez por swing. No usa el VFX de pared.
    /// </summary>
    void TryHitEnemy(Collider other, Health health)
    {
        if (_hitToken != null && _hitToken.HasHit)
            return;

        var damage = damageOverride > 0 ? damageOverride : (config != null ? config.Damage : 18);
        health.TakeDamage(damage);
        if (_hitToken != null)
            _hitToken.HasHit = true;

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

    /// <summary>
    /// Crea o reutiliza una hitbox por hueso <c>Bone_Weapon_L</c> / <c>Bone_Weapon_R</c>.
    /// </summary>
    public static SwordHitbox[] EnsureOnWeaponBones(Transform root, Transform ownerRoot, int damage)
    {
        var bones = FindWeaponBones(root);
        if (bones.Length == 0)
            Debug.LogWarning("SwordHitbox: no se encontraron huesos Bone_Weapon_L/R en " + root.name);

        var skinnedMesh = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var results = new SwordHitbox[bones.Length];
        for (var i = 0; i < bones.Length; i++)
            results[i] = EnsureOnBone(bones[i], ownerRoot, damage, playerOnly: true, skinnedMesh);
        return results;
    }

    /// <summary>
    /// Capsule trigger hija del hueso, alineada a la hoja skinned (no al dummy Mesh_Base).
    /// </summary>
    public static SwordHitbox EnsureOnBone(
        Transform bone,
        Transform ownerRoot,
        int damage,
        bool playerOnly,
        SkinnedMeshRenderer skinnedMesh = null)
    {
        if (bone == null)
            return null;

        var existing = bone.GetComponentInChildren<SwordHitbox>(true);
        if (existing != null)
        {
            existing.Configure(ownerRoot, damage, playerOnly);
            FitWeaponCapsule(existing.transform, bone, skinnedMesh);
            return existing;
        }

        var hitboxGo = new GameObject("SwordHitbox");
        hitboxGo.transform.SetParent(bone, false);
        FitWeaponCapsule(hitboxGo.transform, bone, skinnedMesh);
        EnsureHitboxRigidbody(hitboxGo);
        var hitbox = hitboxGo.AddComponent<SwordHitbox>();
        hitbox.Configure(ownerRoot, damage, playerOnly);
        return hitbox;
    }

    /// <summary>
    /// Huesos de arma izquierda y derecha del esqueleto del jefe.
    /// </summary>
    static Transform[] FindWeaponBones(Transform root)
    {
        var list = new List<Transform>(2);
        var transforms = root.GetComponentsInChildren<Transform>(true);
        for (var i = 0; i < transforms.Length; i++)
        {
            var name = transforms[i].name;
            if (name.Contains("Bone_Weapon_L") || name.Contains("Bone_Weapon_R"))
                list.Add(transforms[i]);
        }

        return list.ToArray();
    }

    /// <summary>
    /// Ajusta la cápsula a los vértices de la hoja; si no hay malla, usa el eje del hueso.
    /// </summary>
    static void FitWeaponCapsule(Transform hitboxTransform, Transform bone, SkinnedMeshRenderer skinnedMesh)
    {
        if (TryFitCapsuleToSkinnedBone(hitboxTransform, bone, skinnedMesh))
            return;

        FitCapsuleAlongBone(hitboxTransform, bone);
    }

    /// <summary>
    /// Encaja la cápsula en los vértices con peso alto en este hueso (espacio bind).
    /// </summary>
    static bool TryFitCapsuleToSkinnedBone(Transform hitboxTransform, Transform bone, SkinnedMeshRenderer skinnedMesh)
    {
        if (skinnedMesh == null || bone == null)
            return false;

        var mesh = skinnedMesh.sharedMesh;
        if (mesh == null || !mesh.isReadable)
            return false;

        var bones = skinnedMesh.bones;
        var boneIndex = -1;
        for (var i = 0; i < bones.Length; i++)
        {
            if (bones[i] != bone)
                continue;
            boneIndex = i;
            break;
        }

        if (boneIndex < 0)
            return false;

        var weights = mesh.boneWeights;
        var vertices = mesh.vertices;
        var bindPose = mesh.bindposes[boneIndex];
        var points = new List<Vector3>(256);
        for (var i = 0; i < weights.Length; i++)
        {
            if (WeightForBone(weights[i], boneIndex) < 0.5f)
                continue;
            points.Add(bindPose.MultiplyPoint3x4(vertices[i]));
        }

        if (points.Count < 8)
            return false;

        var centroid = Vector3.zero;
        for (var i = 0; i < points.Count; i++)
            centroid += points[i];
        centroid /= points.Count;

        var farthest = points[0];
        var farthestSq = 0f;
        for (var i = 0; i < points.Count; i++)
        {
            var sq = (points[i] - centroid).sqrMagnitude;
            if (sq <= farthestSq)
                continue;
            farthestSq = sq;
            farthest = points[i];
        }

        var axis = farthest - centroid;
        if (axis.sqrMagnitude < 0.0001f)
            return false;
        axis.Normalize();

        var minAlong = float.MaxValue;
        var maxAlong = float.MinValue;
        var maxRadius = 0f;
        for (var i = 0; i < points.Count; i++)
        {
            var rel = points[i] - centroid;
            var along = Vector3.Dot(rel, axis);
            if (along < minAlong)
                minAlong = along;
            if (along > maxAlong)
                maxAlong = along;

            var radial = (rel - axis * along).magnitude;
            if (radial > maxRadius)
                maxRadius = radial;
        }

        var length = maxAlong - minAlong;
        if (length < 0.05f)
            return false;

        hitboxTransform.localPosition = Vector3.zero;
        hitboxTransform.localScale = Vector3.one;
        hitboxTransform.localRotation = Quaternion.FromToRotation(Vector3.up, axis);

        var inv = Quaternion.Inverse(hitboxTransform.localRotation);
        var endA = inv * (centroid + axis * minAlong);
        var endB = inv * (centroid + axis * maxAlong);
        ApplyCapsule(hitboxTransform, (endA + endB) * 0.5f, Vector3.up, length,
            Mathf.Max(0.05f, Mathf.Min(maxRadius * 0.4f, length * 0.12f)));
        return true;
    }

    /// <summary>
    /// Capsule a lo largo del eje local +Z del hueso (hoja), no del dummy Mesh_Base.
    /// </summary>
    static void FitCapsuleAlongBone(Transform hitboxTransform, Transform bone)
    {
        hitboxTransform.localPosition = Vector3.zero;
        hitboxTransform.localRotation = Quaternion.identity;
        hitboxTransform.localScale = Vector3.one;

        var tipLocal = Vector3.forward * 4.9f;
        for (var i = 0; i < bone.childCount; i++)
        {
            var child = bone.GetChild(i);
            if (child.name == "SwordHitbox" || child.name.Contains("Mesh_Base"))
                continue;

            var local = hitboxTransform.InverseTransformPoint(child.position);
            if (local.sqrMagnitude > 0.0025f)
            {
                tipLocal = local;
                break;
            }
        }

        var length = tipLocal.magnitude;
        if (length < 0.05f)
        {
            tipLocal = Vector3.forward * 4.9f;
            length = 4.9f;
        }

        ApplyCapsule(hitboxTransform, tipLocal * 0.5f, tipLocal / length, length,
            Mathf.Max(0.05f, length * 0.08f));
    }

    /// <summary>
    /// Configura o crea el CapsuleCollider alineado al eje local más cercano a <paramref name="direction"/>.
    /// </summary>
    static void ApplyCapsule(Transform hitboxTransform, Vector3 center, Vector3 direction, float length, float radius)
    {
        var capsule = hitboxTransform.GetComponent<CapsuleCollider>();
        if (capsule == null)
            capsule = hitboxTransform.gameObject.AddComponent<CapsuleCollider>();

        capsule.isTrigger = true;
        capsule.radius = radius;
        capsule.height = Mathf.Max(radius * 2f, length);
        capsule.center = center;

        var absX = Mathf.Abs(direction.x);
        var absY = Mathf.Abs(direction.y);
        var absZ = Mathf.Abs(direction.z);
        if (absY >= absX && absY >= absZ)
            capsule.direction = 1;
        else if (absX >= absZ)
            capsule.direction = 0;
        else
            capsule.direction = 2;
    }

    static float WeightForBone(BoneWeight weight, int boneIndex)
    {
        if (weight.boneIndex0 == boneIndex)
            return weight.weight0;
        if (weight.boneIndex1 == boneIndex)
            return weight.weight1;
        if (weight.boneIndex2 == boneIndex)
            return weight.weight2;
        if (weight.boneIndex3 == boneIndex)
            return weight.weight3;
        return 0f;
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
