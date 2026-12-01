using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trigger en la hoja: caja en el Arcángel, cápsula en el jefe. Cada <see cref="Health"/> recibe daño una vez por swing.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(DamageHitbox))]
public sealed class SwordHitbox : MonoBehaviour
{
    /// <summary>
    /// Token compartido: cada <see cref="Health"/> solo recibe daño una vez por swing
    /// (varias hojas del mismo ataque no duplican golpe al mismo objetivo).
    /// </summary>
    public sealed class SwingHitToken
    {
        readonly HashSet<Health> _hitTargets = new HashSet<Health>();

        /// <summary>Reinicia el registro de objetivos para un nuevo swing.</summary>
        public void Reset()
        {
            _hitTargets.Clear();
        }

        /// <summary>True si este swing aún no dañó a <paramref name="health"/>.</summary>
        public bool TryRegisterHit(Health health)
        {
            if (health == null)
                return false;

            return _hitTargets.Add(health);
        }
    }

    [SerializeField] CombatConfig config;
    [SerializeField] Transform ownerRoot;
    [SerializeField] bool playerOnly;
    [SerializeField] int damageOverride;

    Collider _collider;
    int _swingId;
    SwingHitToken _hitToken;
    bool _hasPlayedWallVfxThisSwing;
    readonly HashSet<Collider> _wallChecked = new HashSet<Collider>();
    float _restRadius = -1f;
    Vector3 _restBoxSize;
    bool _hasRestBoxSize;

    /// <summary>True mientras el collider de la hoja está encendido.</summary>
    public bool IsHitboxActive => _collider != null && _collider.enabled;

    /// <summary>Collider de daño de este golpe, o null si aún no hay Awake.</summary>
    public Collider HitboxCollider => _collider;

    /// <summary>
    /// Cachea el collider y lo deja apagado.
    /// </summary>
    void Awake()
    {
        BindCollider();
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
    /// Prefiere la caja del jugador; si no hay, la cápsula del jefe.
    /// </summary>
    void BindCollider()
    {
        Collider next = GetComponent<BoxCollider>();
        if (next == null)
            next = GetComponent<SphereCollider>();
        if (next == null)
            next = GetComponent<CapsuleCollider>();
        if (next == null)
            next = GetComponent<Collider>();

        if (next != _collider)
        {
            _collider = next;
            _restRadius = -1f;
            _hasRestBoxSize = false;
        }

        if (_collider != null)
            _collider.isTrigger = true;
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
        _hitToken.Reset();
        _hasPlayedWallVfxThisSwing = false;
        _wallChecked.Clear();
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
    /// Escala el ancho de la hoja respecto al ajuste original. 1 = ancho original.
    /// Cápsula: radio. Caja: los dos ejes que no son el largo.
    /// </summary>
    public void SetRadiusScale(float scale)
    {
        if (_collider == null)
            BindCollider();
        if (_collider == null)
            return;

        var safe = Mathf.Max(0.01f, scale);
        if (_collider is CapsuleCollider capsule)
        {
            if (_restRadius < 0f)
                _restRadius = capsule.radius;
            capsule.radius = _restRadius * safe;
            return;
        }

        if (_collider is BoxCollider box)
        {
            if (!_hasRestBoxSize)
            {
                _restBoxSize = box.size;
                _hasRestBoxSize = true;
            }

            var size = _restBoxSize;
            var longest = 0;
            if (size.y >= size.x && size.y >= size.z)
                longest = 1;
            else if (size.z >= size.x && size.z >= size.y)
                longest = 2;

            if (longest != 0)
                size.x = _restBoxSize.x * safe;
            if (longest != 1)
                size.y = _restBoxSize.y * safe;
            if (longest != 2)
                size.z = _restBoxSize.z * safe;
            box.size = size;
        }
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
        if (_hitToken != null && !_hitToken.TryRegisterHit(health))
            return;

        var damage = damageOverride > 0 ? damageOverride : (config != null ? config.Damage : 18);
        health.TakeDamage(damage);

        var point = other.ClosestPoint(transform.position);
        var away = point - other.bounds.center;
        if (away.sqrMagnitude < 0.0001f)
            away = transform.forward;
        SoftParticleFactory.PlayBlood(point, away);
        CombatSfx.PlaySwordFlesh(point);
    }

    /// <summary>
    /// Chispas, polvo y rocas en el primer collider sólido de pared por swing.
    /// </summary>
    void TryHitWall(Collider other)
    {
        if (_hasPlayedWallVfxThisSwing || other.isTrigger)
            return;

        if (other is TerrainCollider)
            return;

        if (other is MeshCollider mesh && !mesh.convex)
            return;

        if (!_wallChecked.Add(other))
            return;

        if (!TryResolveWallContact(other, out var point, out var normal))
            return;

        if (normal.y > 0.7f)
            return;

        SoftParticleFactory.PlayWallImpact(point, normal);
        CombatSfx.PlaySwordWall(point);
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
    /// Busca la malla de espada y crea o reajusta el hijo <c>SwordHitbox</c> como caja.
    /// </summary>
    public static SwordHitbox EnsureOnArchangel(Transform archangelRoot, CombatConfig combatConfig)
    {
        var bladeRenderer = FindBladeRenderer(archangelRoot);
        if (bladeRenderer == null)
        {
            Debug.LogWarning("SwordHitbox: no se encontró malla de espada (Archangel_Light_W o similar).");
            return null;
        }

        var existing = archangelRoot.GetComponentInChildren<SwordHitbox>(true);
        if (existing != null)
        {
            var parentName = existing.transform.parent != null
                ? existing.transform.parent.name
                : string.Empty;
            if (IsBodyMeshName(parentName))
            {
                Object.Destroy(existing.gameObject);
            }
            else
            {
                FitBoxToBlade(existing.transform, bladeRenderer);
                existing.BindCollider();
                existing.Configure(combatConfig, archangelRoot);
                return existing;
            }
        }

        var hitboxGo = new GameObject("SwordHitbox");
        FitBoxToBlade(hitboxGo.transform, bladeRenderer);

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
        return EnsureOnNamedBones(root, ownerRoot, damage, new[] { "Bone_Weapon_L", "Bone_Weapon_R" }, 4.9f);
    }

    /// <summary>
    /// Esfera en el puño/hueso: no alarga la cápsula a lo largo del arma.
    /// </summary>
    public static SwordHitbox[] EnsureSphereOnNamedBones(
        Transform root,
        Transform ownerRoot,
        int damage,
        string[] boneNames,
        float radius)
    {
        var bones = FindBonesByNames(root, boneNames);
        if (bones.Length == 0)
            Debug.LogWarning("SwordHitbox: no se encontraron huesos de puño en " + root.name);

        var results = new SwordHitbox[bones.Length];
        for (var i = 0; i < bones.Length; i++)
            results[i] = EnsureSphereOnBone(bones[i], ownerRoot, damage, playerOnly: true, radius);
        return results;
    }

    /// <summary>
    /// Esfera trigger en el hueso, centrada en el puño.
    /// </summary>
    public static SwordHitbox EnsureSphereOnBone(
        Transform bone,
        Transform ownerRoot,
        int damage,
        bool playerOnly,
        float radius)
    {
        if (bone == null)
            return null;

        var existing = bone.GetComponentInChildren<SwordHitbox>(true);
        if (existing != null)
        {
            existing.Configure(ownerRoot, damage, playerOnly);
            FitSphere(existing.transform, radius);
            existing.BindCollider();
            return existing;
        }

        var hitboxGo = new GameObject("FistHitbox");
        hitboxGo.transform.SetParent(bone, false);
        FitSphere(hitboxGo.transform, radius);
        EnsureHitboxRigidbody(hitboxGo);
        var hitbox = hitboxGo.AddComponent<SwordHitbox>();
        hitbox.Configure(ownerRoot, damage, playerOnly);
        return hitbox;
    }

    /// <summary>
    /// Crea o reutiliza una hitbox por cada nombre de hueso (igualdad exacta o Contains).
    /// </summary>
    public static SwordHitbox[] EnsureOnNamedBones(
        Transform root,
        Transform ownerRoot,
        int damage,
        string[] boneNames,
        float fallbackLength = 4.9f)
    {
        var bones = FindBonesByNames(root, boneNames);
        if (bones.Length == 0)
            Debug.LogWarning("SwordHitbox: no se encontraron huesos de arma en " + root.name);

        var skinnedMesh = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var results = new SwordHitbox[bones.Length];
        for (var i = 0; i < bones.Length; i++)
            results[i] = EnsureOnBone(bones[i], ownerRoot, damage, playerOnly: true, skinnedMesh, fallbackLength);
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
        return EnsureOnBone(bone, ownerRoot, damage, playerOnly, skinnedMesh, 4.9f);
    }

    /// <summary>
    /// Capsule trigger hija del hueso, con longitud de fallback si el hueso no tiene hijos.
    /// </summary>
    public static SwordHitbox EnsureOnBone(
        Transform bone,
        Transform ownerRoot,
        int damage,
        bool playerOnly,
        SkinnedMeshRenderer skinnedMesh,
        float fallbackLength)
    {
        if (bone == null)
            return null;

        var existing = bone.GetComponentInChildren<SwordHitbox>(true);
        if (existing != null)
        {
            existing.Configure(ownerRoot, damage, playerOnly);
            FitWeaponCapsule(existing.transform, bone, skinnedMesh, fallbackLength);
            return existing;
        }

        var hitboxGo = new GameObject("SwordHitbox");
        hitboxGo.transform.SetParent(bone, false);
        FitWeaponCapsule(hitboxGo.transform, bone, skinnedMesh, fallbackLength);
        EnsureHitboxRigidbody(hitboxGo);
        var hitbox = hitboxGo.AddComponent<SwordHitbox>();
        hitbox.Configure(ownerRoot, damage, playerOnly);
        return hitbox;
    }

    /// <summary>
    /// Busca huesos por nombre exacto; si no hay, por Contains.
    /// </summary>
    static Transform[] FindBonesByNames(Transform root, string[] boneNames)
    {
        var list = new List<Transform>(boneNames != null ? boneNames.Length : 0);
        if (root == null || boneNames == null || boneNames.Length == 0)
            return list.ToArray();

        var transforms = root.GetComponentsInChildren<Transform>(true);
        for (var n = 0; n < boneNames.Length; n++)
        {
            var wanted = boneNames[n];
            if (string.IsNullOrEmpty(wanted))
                continue;

            Transform found = null;
            for (var i = 0; i < transforms.Length; i++)
            {
                if (transforms[i].name == wanted)
                {
                    found = transforms[i];
                    break;
                }
            }

            if (found == null)
            {
                for (var i = 0; i < transforms.Length; i++)
                {
                    if (transforms[i].name.Contains(wanted))
                    {
                        found = transforms[i];
                        break;
                    }
                }
            }

            if (found != null)
                list.Add(found);
        }

        return list.ToArray();
    }

    /// <summary>
    /// Esfera en el origen del hueso. Quita cápsula/caja largas si ya existían.
    /// </summary>
    static void FitSphere(Transform hitboxTransform, float radius)
    {
        hitboxTransform.localPosition = Vector3.zero;
        hitboxTransform.localRotation = Quaternion.identity;
        hitboxTransform.localScale = Vector3.one;

        var capsule = hitboxTransform.GetComponent<CapsuleCollider>();
        if (capsule != null)
            Object.DestroyImmediate(capsule);
        var box = hitboxTransform.GetComponent<BoxCollider>();
        if (box != null)
            Object.DestroyImmediate(box);

        var sphere = hitboxTransform.GetComponent<SphereCollider>();
        if (sphere == null)
            sphere = hitboxTransform.gameObject.AddComponent<SphereCollider>();

        sphere.isTrigger = true;
        sphere.center = Vector3.zero;
        sphere.radius = Mathf.Max(0.04f, radius);
    }

    /// <summary>
    /// Ajusta la cápsula a los vértices de la hoja; si no hay malla, usa el eje del hueso.
    /// </summary>
    static void FitWeaponCapsule(
        Transform hitboxTransform,
        Transform bone,
        SkinnedMeshRenderer skinnedMesh,
        float fallbackLength = 4.9f)
    {
        if (TryFitCapsuleToSkinnedBone(hitboxTransform, bone, skinnedMesh))
            return;

        FitCapsuleAlongBone(hitboxTransform, bone, fallbackLength);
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
    static void FitCapsuleAlongBone(Transform hitboxTransform, Transform bone, float fallbackLength = 4.9f)
    {
        hitboxTransform.localPosition = Vector3.zero;
        hitboxTransform.localRotation = Quaternion.identity;
        hitboxTransform.localScale = Vector3.one;

        var fallback = Mathf.Max(0.08f, fallbackLength);
        var tipLocal = Vector3.forward * fallback;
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
            tipLocal = Vector3.forward * fallback;
            length = fallback;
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
    /// Caja en el hueso raíz de la hoja: largo +20% hacia la punta y el ancho al doble.
    /// </summary>
    static void FitBoxToBlade(Transform hitboxTransform, Renderer bladeRenderer)
    {
        var parent = bladeRenderer.transform;
        var bounds = GetRendererLocalBounds(bladeRenderer);
        if (bladeRenderer is SkinnedMeshRenderer skinned && skinned.rootBone != null)
        {
            parent = skinned.rootBone;
            bounds = skinned.localBounds;
        }

        hitboxTransform.SetParent(parent, false);
        hitboxTransform.localPosition = Vector3.zero;
        hitboxTransform.localRotation = Quaternion.identity;
        hitboxTransform.localScale = Vector3.one;

        var capsule = hitboxTransform.GetComponent<CapsuleCollider>();
        if (capsule != null)
            Object.DestroyImmediate(capsule);

        var box = hitboxTransform.GetComponent<BoxCollider>();
        if (box == null)
            box = hitboxTransform.gameObject.AddComponent<BoxCollider>();

        var size = bounds.size;
        size.x = Mathf.Max(0.001f, size.x);
        size.y = Mathf.Max(0.001f, size.y);
        size.z = Mathf.Max(0.001f, size.z);

        var longest = 0;
        if (size.y >= size.x && size.y >= size.z)
            longest = 1;
        else if (size.z >= size.x && size.z >= size.y)
            longest = 2;

        const float lengthScale = 1.2f;
        const float widthScale = 2f;
        var extra = size[longest] * (lengthScale - 1f);
        size[longest] *= lengthScale;
        for (var axis = 0; axis < 3; axis++)
        {
            if (axis == longest)
                continue;
            size[axis] *= widthScale;
        }

        var center = bounds.center;
        var originalExtent = bounds.extents[longest];
        var tipIsPositive = Mathf.Abs(center[longest] + originalExtent) >= Mathf.Abs(center[longest] - originalExtent);
        center[longest] += extra * 0.5f * (tipIsPositive ? 1f : -1f);

        box.isTrigger = true;
        box.center = center;
        box.size = size;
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
}
