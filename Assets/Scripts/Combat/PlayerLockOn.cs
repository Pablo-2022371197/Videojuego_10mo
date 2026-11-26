using UnityEngine;

/// <summary>
/// Toggle de lock-on: al pulsar Q fija el <see cref="LockOnTarget"/> vivo más cercano en rango.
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

    /// <summary>Objetivo de prueba asignado en escena (TargetTest). El lock usa el más cercano.</summary>
    public LockOnTarget AssignedTarget => lockOnTarget;

    /// <summary>Vida del objetivo fijado, o del más cercano en rango si no hay lock.</summary>
    public Health TargetHealth
    {
        get
        {
            var target = _currentTarget != null ? _currentTarget : FindNearestInRange();
            return target != null ? target.GetComponent<Health>() : null;
        }
    }

    /// <summary>True si hay un objetivo fijado en rango de ruptura, o alguno vivo dentro de MaxDistance.</summary>
    public bool IsInLockRange =>
        _currentTarget != null
            ? IsWithinHorizontalDistance(_currentTarget, useBreakDistance: true)
            : FindNearestInRange() != null;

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
        EnemyHealthBarView.EnsureInScene(this, TargetHealth);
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

        var nearest = FindNearestInRange();
        if (nearest == null)
            return;

        _currentTarget = nearest;
    }

    /// <summary>
    /// <see cref="LockOnTarget"/> vivo más cercano en XZ, dentro de <see cref="LockOnConfig.MaxDistance"/>.
    /// </summary>
    LockOnTarget FindNearestInRange()
    {
        var maxDist = config != null ? config.MaxDistance : 15f;
        var maxSqr = maxDist * maxDist;
        var origin = transform.position;
        LockOnTarget best = null;
        var bestSqr = float.MaxValue;

        var targets = FindObjectsByType<LockOnTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < targets.Length; i++)
        {
            var target = targets[i];
            if (target == null)
                continue;

            var targetHealth = target.GetComponent<Health>();
            if (targetHealth != null && !targetHealth.IsAlive)
                continue;

            var toTarget = target.transform.position - origin;
            toTarget.y = 0f;
            var sqr = toTarget.sqrMagnitude;
            if (sqr > maxSqr || sqr >= bestSqr)
                continue;

            bestSqr = sqr;
            best = target;
        }

        return best;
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
