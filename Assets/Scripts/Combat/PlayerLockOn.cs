using UnityEngine;

/// <summary>
/// Toggle de lock-on sobre un <see cref="LockOnTarget"/> asignado (TargetTest en la escena de prueba).
/// Suelta lock al alejarse más allá de <see cref="LockOnConfig.BreakDistance"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerInputReader))]
[DefaultExecutionOrder(-40)]
public sealed class PlayerLockOn : MonoBehaviour
{
    [Header("Configuration")]
    [SerializeField] LockOnConfig config;
    [SerializeField] LockOnTarget lockOnTarget;
    [SerializeField] PlayerInputReader inputReader;
    [SerializeField] Health health;

    [Tooltip("Origen para distancia. Si es null, usa este Transform.")]
    [SerializeField] Transform playerPivot;

    LockOnTarget _currentTarget;

    /// <summary>True mientras hay un objetivo fijado.</summary>
    public bool IsLocked => _currentTarget != null;

    /// <summary>Objetivo activo (null si no hay lock).</summary>
    public LockOnTarget CurrentTarget => _currentTarget;

    /// <summary>Punto de apuntado del objetivo actual; cero si no hay lock.</summary>
    public Vector3 AimWorldPoint => _currentTarget != null ? _currentTarget.AimWorldPoint : Vector3.zero;

    /// <summary>Config de lock expuesto para la cámara (puede ser null).</summary>
    public LockOnConfig LockOnSettings => config;

    /// <summary>Objetivo de prueba asignado en escena (TargetTest).</summary>
    public LockOnTarget AssignedTarget => lockOnTarget;

    /// <summary>Vida del objetivo asignado (null si no hay componente).</summary>
    public Health TargetHealth =>
        lockOnTarget != null ? lockOnTarget.GetComponent<Health>() : null;

    /// <summary>True si el objetivo asignado está dentro del rango para fijar (barra de vida).</summary>
    public bool IsInLockRange => IsTargetWithinLockRange(lockOnTarget);

    /// <summary>
    /// Resuelve referencias por defecto.
    /// </summary>
    void Awake()
    {
        if (inputReader == null)
            inputReader = GetComponent<PlayerInputReader>();
        if (playerPivot == null)
            playerPivot = transform;
        if (health == null)
            health = GetComponent<Health>();
    }

    /// <summary>
    /// Resuelve objetivo y retícula si no están cableados en la escena.
    /// </summary>
    void Start()
    {
        if (lockOnTarget == null)
        {
            var targetRoot = GameObject.Find("TargetTest");
            if (targetRoot != null)
                lockOnTarget = targetRoot.GetComponent<LockOnTarget>();
            if (lockOnTarget == null)
                lockOnTarget = FindFirstObjectByType<LockOnTarget>();
        }

        var cam = Camera.main;
        LockOnReticleView.EnsureInScene(this, cam);

        if (lockOnTarget != null)
        {
            var health = lockOnTarget.GetComponent<Health>();
            if (health != null)
                EnemyHealthBarView.EnsureInScene(this, health);
        }
    }

    /// <summary>
    /// Toggle de lock y comprobación de ruptura mientras está activo.
    /// </summary>
    void Update()
    {
        if (inputReader == null)
            return;

        if (health != null && !health.IsAlive)
        {
            if (IsLocked)
                ReleaseLock();
            return;
        }

        if (inputReader.LockOnPressedThisFrame)
            ToggleLock();

        if (!IsLocked)
            return;

        if (!IsWithinHorizontalDistance(_currentTarget, useBreakDistance: true))
            ReleaseLock();
    }

    /// <summary>
    /// Enciende o apaga el lock según el estado actual.
    /// </summary>
    void ToggleLock()
    {
        if (IsLocked)
        {
            ReleaseLock();
            return;
        }

        if (!IsTargetWithinLockRange(lockOnTarget))
            return;

        _currentTarget = lockOnTarget;
    }

    /// <summary>
    /// Quita el objetivo fijado.
    /// </summary>
    public void ReleaseLock()
    {
        _currentTarget = null;
    }

    /// <summary>
    /// Distancia horizontal jugador → objetivo para mostrar barra / permitir lock.
    /// </summary>
    bool IsTargetWithinLockRange(LockOnTarget target)
    {
        return IsWithinHorizontalDistance(target, useBreakDistance: false);
    }

    /// <summary>
    /// Comprueba distancia horizontal al centro del objetivo (XZ), desde la raíz del jugador.
    /// </summary>
    bool IsWithinHorizontalDistance(LockOnTarget target, bool useBreakDistance)
    {
        if (target == null)
            return false;

        var origin = transform.position;
        var toTarget = target.transform.position - origin;
        toTarget.y = 0f;
        var horizontalDistance = toTarget.magnitude;

        var maxDist = config != null ? config.MaxDistance : 15f;
        var breakDist = config != null ? config.BreakDistance : 18f;
        var limit = useBreakDistance ? breakDist : maxDist;
        return horizontalDistance <= limit;
    }
}
