using System;
using UnityEngine;

/// <summary>
/// Yaw hacia el jugador siempre. El chase se arma a 20 m si no hay pad;
/// si hay <see cref="BossChasePad"/> (sandbox), solo al pisarlo.
/// El Y sigue el terreno. Sin root motion.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(40)]
public sealed class BossMotor : MonoBehaviour
{
    /// <summary>Estado de retroceso (Stand Alternate_full).</summary>
    public const string WalkBackStateName = "WalkBack";

    /// <summary>Estado de avance (Walk A Alternate_full).</summary>
    public const string WalkForwardStateName = "WalkForward";

    const float CrossFadeDuration = 0.15f;
    const float WalkForwardLeanDegrees = 20f;
    const float DetectDistance = 20f;

    /// <summary>
    /// El tutorial lo pone en true para que el jefe no arranque la persecución
    /// mientras el jugador todavía está aprendiendo a moverse y a golpear.
    /// </summary>
    public static bool TutorialHoldsChase { get; set; }
    const float GroundProbeUp = 8f;
    const float GroundProbeDown = 24f;

    enum LocoBand
    {
        Hold,
        Forward,
        Back
    }

    [SerializeField] BossCombatConfig combatConfig;
    [SerializeField] Animator animator;
    [SerializeField] Health health;

    readonly RaycastHit[] _groundHits = new RaycastHit[16];

    Rigidbody _body;
    PlayerMotor _player;
    LocoBand _band = LocoBand.Hold;
    string _locoState = BossAttack.IdleStateName;
    bool _chaseArmed;
    bool _armByProximity;
    bool _attackLocksLocomotion;
    bool _freezeYaw;
    float _restY;

    /// <summary>True tras armar chase (pad o 20 m). Permanente.</summary>
    public bool ChaseArmed => _chaseArmed;

    /// <summary>Se dispara una vez al armar el chase.</summary>
    public static event Action ChaseArmedChanged;

    /// <summary>El Arcángel, o null si aún no está en escena.</summary>
    public PlayerMotor Player => _player;

    /// <summary>Y del suelo actual (se actualiza al caminar).</summary>
    public float RestY => _restY;

    /// <summary>
    /// 20° si el chase quiere WalkForward y no hay golpe que pise la raíz; si no, 0.
    /// <see cref="BossAttack"/> lo mezcla con la inclinación de CloseAttack02 / FarAttack01.
    /// </summary>
    public float DesiredWalkLeanDegrees =>
        !_attackLocksLocomotion && _chaseArmed && _band == LocoBand.Forward
            ? WalkForwardLeanDegrees
            : 0f;

    /// <summary>
    /// Cachea Animator, Rigidbody kinematic y la altura de reposo.
    /// </summary>
    void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);
        if (health == null)
            health = GetComponent<Health>();

        EnsureRigidbody();
        _restY = transform.position.y;
        RefreshRestY();
    }

    /// <summary>
    /// Sin pad en escena (Volcán) el chase se arma a 20 m. Con pad, solo el pad.
    /// </summary>
    void Start()
    {
        _armByProximity = FindFirstObjectByType<BossChasePad>() == null;
    }

    /// <summary>
    /// Arma el chase de forma permanente (pad o detección a 20 m).
    /// </summary>
    public void ArmChase()
    {
        if (_chaseArmed)
            return;
        _chaseArmed = true;
        CombatSfx.PlayBossAggro(transform.position);
        ChaseArmedChanged?.Invoke();
    }

    /// <summary>
    /// Congela yaw, locomoción XZ y el CrossFade de walk mientras dura un golpe.
    /// </summary>
    public void BeginAttackHold()
    {
        _attackLocksLocomotion = true;
        _freezeYaw = true;
        _locoState = null;
    }

    /// <summary>
    /// Devuelve el control XZ y recuesta la raíz a <see cref="RestY"/>.
    /// </summary>
    public void EndAttackHold()
    {
        _attackLocksLocomotion = false;
        _freezeYaw = false;
        SnapToRestY();
    }

    /// <summary>
    /// Mira al jugador en el acto (FarAttack01 toma el forward de inmersión).
    /// </summary>
    public void SnapYawToPlayer()
    {
        if (!TryGetFlatToPlayer(out var flat, out _))
            return;

        SnapYawToDirection(flat);
    }

    /// <summary>
    /// Plano XZ hacia el jugador y distancia (un solo <c>sqrt</c>).
    /// </summary>
    public bool TryGetFlatToPlayer(out Vector3 flat, out float distance)
    {
        flat = Vector3.zero;
        distance = 0f;
        if (!TryGetHorizontalToPlayer(out flat))
            return false;

        distance = flat.magnitude;
        return distance > 0.0001f;
    }

    /// <summary>
    /// Gira la raíz al forward plano ya normalizado.
    /// </summary>
    public void SnapYawToDirection(Vector3 flatNormalized)
    {
        if (flatNormalized.sqrMagnitude < 0.0001f)
            return;

        var rotation = Quaternion.LookRotation(flatNormalized, Vector3.up);
        transform.rotation = rotation;
        if (_body != null)
            _body.rotation = rotation;
    }

    /// <summary>
    /// Teleporta la raíz (cápsula + lock) en un arco de ataque.
    /// El slam baja varios metros en un frame. Si la cápsula barre ese tramo
    /// contra el mesh del volcán, el juego se congela al caer.
    /// </summary>
    public void SetRootPosition(Vector3 worldPosition)
    {
        if (_body == null)
        {
            transform.position = worldPosition;
            return;
        }

        _body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        var sweep = (worldPosition - _body.position).sqrMagnitude > 0.35f * 0.35f;
        if (sweep)
        {
            _body.interpolation = RigidbodyInterpolation.None;
            _body.detectCollisions = false;
        }

        _body.position = worldPosition;
        transform.position = worldPosition;

        if (!sweep)
            return;

        _body.detectCollisions = true;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
    }

    /// <summary>
    /// Muestrea el terreno en XZ y actualiza <see cref="RestY"/>.
    /// </summary>
    public void RefreshRestY()
    {
        if (TrySampleGroundY(transform.position, out var y))
            _restY = y;
    }

    /// <summary>
    /// Y del suelo en esa posición XZ, o la Y actual si no hay impacto.
    /// </summary>
    public float SampleGroundY(Vector3 worldPosition)
    {
        return TrySampleGroundY(worldPosition, out var y) ? y : worldPosition.y;
    }

    /// <summary>
    /// Raycast hacia abajo ignorando el propio collider y al jugador.
    /// </summary>
    public bool TrySampleGroundY(Vector3 worldPosition, out float y)
    {
        y = worldPosition.y;
        var origin = worldPosition + Vector3.up * GroundProbeUp;
        var count = Physics.RaycastNonAlloc(
            origin,
            Vector3.down,
            _groundHits,
            GroundProbeUp + GroundProbeDown,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        var best = float.PositiveInfinity;
        var found = false;
        for (var i = 0; i < count; i++)
        {
            var hit = _groundHits[i];
            var col = hit.collider;
            if (col == null)
                continue;
            if (col.transform.IsChildOf(transform))
                continue;
            if (col.GetComponentInParent<PlayerMotor>() != null)
                continue;
            if (hit.distance >= best)
                continue;

            best = hit.distance;
            y = hit.point.y;
            found = true;
        }

        return found;
    }

    /// <summary>
    /// Yaw en Update; CrossFade de locomoción si el chase está armado y no hay golpe.
    /// </summary>
    void Update()
    {
        if (GamePause.IsPaused)
            return;

        if (health != null && !health.IsAlive)
            return;

        CachePlayer();
        TryArmChaseByProximity();
        UpdateLocomotionAnimation();
    }

    /// <summary>
    /// Yaw hacia el jugador salvo durante un golpe; XZ solo con chase y sin override de ataque.
    /// </summary>
    void FixedUpdate()
    {
        if (GamePause.IsPaused)
            return;

        if (health != null && !health.IsAlive)
            return;

        CachePlayer();
        TryArmChaseByProximity();
        ApplyYaw(Time.fixedDeltaTime);

        if (!_chaseArmed || _attackLocksLocomotion)
            return;

        ApplyHorizontalMove(Time.fixedDeltaTime);
    }

    /// <summary>
    /// Latch permanente a 20 m XZ. No corre si hay pad de chase en la escena.
    /// </summary>
    void TryArmChaseByProximity()
    {
        if (TutorialHoldsChase || !_armByProximity || _chaseArmed || _player == null)
            return;

        var playerHealth = _player.GetComponent<Health>();
        if (playerHealth != null && !playerHealth.IsAlive)
            return;

        var toPlayer = _player.transform.position - transform.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude <= DetectDistance * DetectDistance)
            ArmChase();
    }

    /// <summary>
    /// Gira hacia el jugador salvo si el golpe congeló el yaw.
    /// </summary>
    void ApplyYaw(float deltaTime)
    {
        if (_freezeYaw)
            return;

        if (!TryGetHorizontalToPlayer(out var toPlayer))
            return;

        var speed = combatConfig != null ? combatConfig.YawDegreesPerSecond : 180f;
        var target = Quaternion.LookRotation(toPlayer, Vector3.up);
        var next = Quaternion.RotateTowards(transform.rotation, target, speed * deltaTime);
        transform.rotation = next;
        if (_body != null)
            _body.MoveRotation(next);
    }

    /// <summary>
    /// Avanza o retrocede en XZ sin pasarse de la distancia de hold. Y sigue el terreno.
    /// </summary>
    void ApplyHorizontalMove(float deltaTime)
    {
        if (!TryGetHorizontalToPlayer(out var toPlayer))
            return;

        var dist = toPlayer.magnitude;
        UpdateBand(dist);
        if (_band == LocoBand.Hold)
            return;

        var hold = combatConfig != null ? combatConfig.HoldDistance : 3.2f;
        var walkSpeed = combatConfig != null ? combatConfig.WalkSpeed : 2.8f;
        var retreatSpeed = combatConfig != null ? combatConfig.RetreatSpeed : 2f;
        var dir = toPlayer / dist;
        Vector3 delta;
        float nextDist;
        if (_band == LocoBand.Forward)
        {
            delta = dir * (walkSpeed * deltaTime);
            nextDist = dist - walkSpeed * deltaTime;
            if (nextDist < hold)
                delta = dir * Mathf.Max(0f, dist - hold);
        }
        else
        {
            delta = -dir * (retreatSpeed * deltaTime);
            nextDist = dist + retreatSpeed * deltaTime;
            if (nextDist > hold)
                delta = -dir * Mathf.Max(0f, hold - dist);
        }

        var next = transform.position + delta;
        if (TrySampleGroundY(next, out var groundY))
        {
            next.y = groundY;
            _restY = groundY;
        }
        else
            next.y = _restY;

        if (_body != null)
            _body.MovePosition(next);
        else
            transform.position = next;
    }

    /// <summary>
    /// CrossFade Idle / WalkForward / WalkBack. Los ataques pisan esto con su propio CrossFade.
    /// </summary>
    void UpdateLocomotionAnimation()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        if (_attackLocksLocomotion)
            return;

        if (_player != null && TryGetHorizontalToPlayer(out var toPlayer))
            UpdateBand(toPlayer.magnitude);
        else
            _band = LocoBand.Hold;

        var desired = !_chaseArmed || _band == LocoBand.Hold
            ? BossAttack.IdleStateName
            : _band == LocoBand.Forward
                ? WalkForwardStateName
                : WalkBackStateName;

        if (desired == _locoState)
            return;

        var current = animator.GetCurrentAnimatorStateInfo(0);
        if (!animator.IsInTransition(0) && current.IsName(desired))
        {
            _locoState = desired;
            return;
        }

        animator.CrossFadeInFixedTime(desired, CrossFadeDuration, 0, 0f);
        _locoState = desired;
    }

    /// <summary>
    /// Histéresis: Forward hasta hold, Back hasta hold, Hold sale por approach/retreat.
    /// Sin tope de distancia: si el jugador se aleja, sigue en Forward.
    /// </summary>
    void UpdateBand(float distance)
    {
        if (!_chaseArmed)
        {
            _band = LocoBand.Hold;
            return;
        }

        var hold = combatConfig != null ? combatConfig.HoldDistance : 3.2f;
        var approach = combatConfig != null ? combatConfig.ApproachBeyond : 3.6f;
        var retreat = combatConfig != null ? combatConfig.RetreatBelow : 2.2f;

        switch (_band)
        {
            case LocoBand.Forward:
                if (distance <= hold)
                    _band = LocoBand.Hold;
                break;
            case LocoBand.Back:
                if (distance >= hold)
                    _band = LocoBand.Hold;
                break;
            default:
                if (distance > approach)
                    _band = LocoBand.Forward;
                else if (distance < retreat)
                    _band = LocoBand.Back;
                break;
        }
    }

    /// <summary>
    /// Vector XZ hacia el jugador, o false si no hay a quién mirar.
    /// </summary>
    bool TryGetHorizontalToPlayer(out Vector3 toPlayer)
    {
        toPlayer = Vector3.zero;
        if (_player == null)
            return false;

        toPlayer = _player.transform.position - transform.position;
        toPlayer.y = 0f;
        return toPlayer.sqrMagnitude > 0.0001f;
    }

    /// <summary>
    /// Deja Y en el suelo actual sin tocar XZ (fin de salto / slam).
    /// </summary>
    void SnapToRestY()
    {
        RefreshRestY();
        var p = transform.position;
        p.y = _restY;
        SetRootPosition(p);
    }

    /// <summary>
    /// Busca al Arcángel la primera vez que hace falta.
    /// </summary>
    void CachePlayer()
    {
        if (_player == null)
            _player = FindFirstObjectByType<PlayerMotor>();
    }

    /// <summary>
    /// Rigidbody kinematic: mover un CapsuleCollider estático rompe la física.
    /// </summary>
    void EnsureRigidbody()
    {
        _body = GetComponent<Rigidbody>();
        if (_body == null)
            _body = gameObject.AddComponent<Rigidbody>();

        _body.isKinematic = true;
        _body.useGravity = false;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
        _body.constraints = RigidbodyConstraints.FreezeRotation;
        _body.collisionDetectionMode = CollisionDetectionMode.Discrete;
    }
}
