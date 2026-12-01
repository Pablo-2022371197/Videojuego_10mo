using UnityEngine;

/// <summary>
/// Toggle de lock-on: Q fija el <see cref="LockOnTarget"/> vivo más cercano.
/// Con lock activo, un gesto de Look cambia de objetivo: prioriza al más cercano;
/// el lejano en la misma dirección pide más alineación y más gesto.
/// Suelta lock al alejarse más allá de <see cref="LockOnConfig.BreakDistance"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerInputReader))]
[DefaultExecutionOrder(-40)]
public sealed class PlayerLockOn : MonoBehaviour
{
    const float StickLookMagnitudeCap = 1.75f;
    const float MouseLookDeadzone = 1.5f;

    [Header("Configuration")]
    [SerializeField] LockOnConfig config;
    [SerializeField] LockOnTarget lockOnTarget;
    [SerializeField] PlayerInputReader inputReader;
    [SerializeField] Health health;

    [Tooltip("Origen para distancia. Si es null, usa este Transform.")]
    [SerializeField] Transform playerPivot;

    LockOnTarget _currentTarget;
    CameraInputReader _lookReader;
    Camera _viewCamera;
    bool _lookWasCentered = true;
    float _nextSwitchTime;
    bool _overheadBarsReady;
    Vector2 _mouseFlickAccum;

    /// <summary>True mientras hay un objetivo fijado.</summary>
    public bool IsLocked => _currentTarget != null;

    /// <summary>Objetivo activo (null si no hay lock).</summary>
    public LockOnTarget CurrentTarget => _currentTarget;

    /// <summary>Punto de apuntado del objetivo actual; cero si no hay lock.</summary>
    public Vector3 AimWorldPoint => _currentTarget != null ? _currentTarget.AimWorldPoint : Vector3.zero;

    /// <summary>Config de lock expuesto para la cámara y las barras (puede ser null).</summary>
    public LockOnConfig LockOnSettings => config;

    /// <summary>Objetivo de prueba asignado en escena (TargetTest). El lock usa el más cercano.</summary>
    public LockOnTarget AssignedTarget => lockOnTarget;

    /// <summary>Vida del objetivo fijado, o del más cercano en rango si no hay lock.</summary>
    public Health TargetHealth
    {
        get
        {
            var target = _currentTarget != null ? _currentTarget : FindNearestInRange();
            return target != null ? target.OwnerHealth : null;
        }
    }

    /// <summary>Vida del jefe vivo en rango de barra (BossHealthBarDistance), o null.</summary>
    public Health BossHealthInLockRange
    {
        get
        {
            var boss = FindBossInHealthBarRange();
            return boss != null ? boss.OwnerHealth : null;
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
    /// Resuelve objetivo, retícula, barra de jefe y barras overhead.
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

        ResolveLookReader();
        var cam = Camera.main;
        LockOnReticleView.EnsureInScene(this, cam);
        EnemyHealthBarView.EnsureInScene(this, BossHealthInLockRange);
        OverheadHealthBarView.EnsureAll(this);
    }

    /// <summary>
    /// Toggle de lock, flick de cambio y ruptura de distancia.
    /// </summary>
    void Update()
    {
        if (inputReader == null)
            return;

        if (!_overheadBarsReady)
        {
            OverheadHealthBarView.EnsureAll(this);
            _overheadBarsReady = true;
        }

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

        TrySwitchFromLook();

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
        _lookWasCentered = true;
        _mouseFlickAccum = Vector2.zero;
        CombatSfx.PlayLockOn(nearest.transform.position);
    }

    /// <summary>
    /// Un gesto de Look salta de objetivo. El lejano en la misma dirección exige más flick y más separación en pantalla.
    /// </summary>
    void TrySwitchFromLook()
    {
        if (GamePause.IsPaused)
            return;

        ResolveLookReader();
        if (_lookReader == null)
            return;

        var look = _lookReader.LookInput;
        var magnitude = look.magnitude;
        var isStick = magnitude <= StickLookMagnitudeCap;
        var stickDeadzone = config != null ? config.SwitchLookDeadzone : 0.2f;
        var mouseThreshold = config != null ? config.SwitchMouseLookThreshold : 50f;
        var stickThreshold = config != null ? config.SwitchStickLookThreshold : 0.45f;

        Vector2 flick;
        float flickStrength;
        if (isStick)
        {
            _mouseFlickAccum = Vector2.zero;
            if (magnitude < stickDeadzone)
                _lookWasCentered = true;

            if (!_lookWasCentered || Time.time < _nextSwitchTime || magnitude < stickThreshold)
                return;

            flick = look;
            flickStrength = magnitude;
        }
        else
        {
            // Solo frames rápidos suman al flick; un arrastre suave se descarta.
            var impulseFloor = Mathf.Max(12f, mouseThreshold * 0.35f);
            if (magnitude < MouseLookDeadzone)
            {
                _mouseFlickAccum = Vector2.zero;
                _lookWasCentered = true;
                return;
            }

            if (magnitude < impulseFloor)
            {
                _mouseFlickAccum = Vector2.zero;
                return;
            }

            _mouseFlickAccum += look;
            if (!_lookWasCentered || Time.time < _nextSwitchTime)
                return;

            if (_mouseFlickAccum.magnitude < mouseThreshold)
                return;

            flick = _mouseFlickAccum;
            flickStrength = _mouseFlickAccum.magnitude;
        }

        var next = FindTargetInLookDirection(flick);
        if (next == null)
            return;

        var required = (isStick ? stickThreshold : mouseThreshold) * GetFarTargetThresholdMultiplier(next);
        if (isStick)
            required = Mathf.Min(required, 1f);

        if (flickStrength < required)
            return;

        _currentTarget = next;
        _lookWasCentered = false;
        _mouseFlickAccum = Vector2.zero;
        var cooldown = config != null ? config.SwitchCooldownSeconds : 0.2f;
        _nextSwitchTime = Time.time + cooldown;
    }

    /// <summary>
    /// 1 si el candidato está igual o más cerca; sube si está más lejos en la misma dirección.
    /// </summary>
    float GetFarTargetThresholdMultiplier(LockOnTarget candidate)
    {
        if (_currentTarget == null || candidate == null)
            return 1f;

        var currentDist = GetHorizontalDistance(_currentTarget.transform.position);
        var candidateDist = GetHorizontalDistance(candidate.transform.position);
        var extra = candidateDist - currentDist;
        if (extra <= 0.5f)
            return 1f;

        var extraMeters = config != null ? config.SwitchFarTargetExtraMeters : 3f;
        var maxMult = config != null ? config.SwitchFarTargetMaxMultiplier : 3.5f;
        if (extraMeters < 0.01f)
            extraMeters = 0.01f;

        return Mathf.Min(maxMult, 1f + extra / extraMeters);
    }

    /// <summary>
    /// Candidato vivo en rango, delante de cámara, en el cono del flick.
    /// El cercano gana; el lejano alineado con el lock actual casi no cuenta.
    /// </summary>
    LockOnTarget FindTargetInLookDirection(Vector2 look)
    {
        if (_currentTarget == null)
            return null;

        ResolveViewCamera();
        if (_viewCamera == null)
            return null;

        var flick = look.sqrMagnitude > 0.0001f ? look.normalized : Vector2.zero;
        if (flick.sqrMagnitude < 0.0001f)
            return null;

        var currentScreen = _viewCamera.WorldToScreenPoint(_currentTarget.AimWorldPoint);
        var currentDist = GetHorizontalDistance(_currentTarget.transform.position);
        var maxDist = config != null ? config.MaxDistance : 15f;
        var maxSqr = maxDist * maxDist;
        var extraMeters = config != null ? config.SwitchFarTargetExtraMeters : 3f;
        var basePixels = config != null ? config.SwitchMinScreenPixels : 80f;
        var baseAlign = config != null ? config.SwitchAlignmentMin : 0.4f;
        var origin = transform.position;
        LockOnTarget best = null;
        var bestScore = float.NegativeInfinity;

        var targets = FindObjectsByType<LockOnTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < targets.Length; i++)
        {
            var target = targets[i];
            if (target == null || target == _currentTarget)
                continue;

            var targetHealth = target.OwnerHealth;
            if (targetHealth != null && !targetHealth.IsAlive)
                continue;

            var toTarget = target.transform.position - origin;
            toTarget.y = 0f;
            var sqr = toTarget.sqrMagnitude;
            if (sqr > maxSqr)
                continue;

            var screen = _viewCamera.WorldToScreenPoint(target.AimWorldPoint);
            if (screen.z <= 0f)
                continue;

            var offset = new Vector2(screen.x - currentScreen.x, screen.y - currentScreen.y);
            var offsetMag = offset.magnitude;
            if (offsetMag < 8f)
                continue;

            var alignment = Vector2.Dot(offset / offsetMag, flick);
            if (alignment <= 0f)
                continue;

            var candidateDist = Mathf.Sqrt(sqr);
            var extra = candidateDist - currentDist;
            var farT = extra <= 0.25f ? 0f : Mathf.Clamp01(extra / (extraMeters * 1.5f));
            var alignmentMin = Mathf.Lerp(baseAlign, 0.82f, farT);
            if (alignment < alignmentMin)
                continue;

            var minPixels = Mathf.Lerp(basePixels, basePixels * 2.2f, farT);
            if (offsetMag < minPixels)
                continue;

            var proximity = 1f / (1f + candidateDist);
            var score = alignment * proximity;
            if (extra > 0.25f)
                score /= 1f + extra / extraMeters;

            if (score <= bestScore)
                continue;

            bestScore = score;
            best = target;
        }

        return best;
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

            var targetHealth = target.OwnerHealth;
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
    /// Jefe vivo dentro de BossHealthBarDistance, o null. No usa el rango de lock.
    /// </summary>
    LockOnTarget FindBossInHealthBarRange()
    {
        var maxDist = config != null ? config.BossHealthBarDistance : 20f;
        var maxSqr = maxDist * maxDist;
        var origin = transform.position;
        var targets = FindObjectsByType<LockOnTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < targets.Length; i++)
        {
            var target = targets[i];
            if (!IsBossTarget(target))
                continue;

            var targetHealth = target.OwnerHealth;
            if (targetHealth != null && !targetHealth.IsAlive)
                continue;

            var toTarget = target.transform.position - origin;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > maxSqr)
                continue;

            return target;
        }

        return null;
    }

    /// <summary>
    /// True si este objetivo es el lock actual.
    /// </summary>
    public bool IsLockedOnto(LockOnTarget target) => target != null && _currentTarget == target;

    /// <summary>
    /// Distancia horizontal jugador → posición.
    /// </summary>
    public float GetHorizontalDistance(Vector3 worldPosition)
    {
        var delta = worldPosition - transform.position;
        delta.y = 0f;
        return delta.magnitude;
    }

    /// <summary>
    /// True si el transform tiene <see cref="BossAttack"/>.
    /// </summary>
    public static bool IsBossTarget(LockOnTarget target)
    {
        if (target == null)
            return false;
        return target.GetComponent<BossAttack>() != null
            || target.GetComponentInParent<BossAttack>() != null;
    }

    /// <summary>
    /// Quita el objetivo fijado.
    /// </summary>
    public void ReleaseLock()
    {
        _currentTarget = null;
        _lookWasCentered = true;
        _mouseFlickAccum = Vector2.zero;
    }

    /// <summary>
    /// Comprueba distancia horizontal al centro del objetivo (XZ), desde la raíz del jugador.
    /// </summary>
    bool IsWithinHorizontalDistance(LockOnTarget target, bool useBreakDistance)
    {
        if (target == null)
            return false;

        var horizontalDistance = GetHorizontalDistance(target.transform.position);
        var maxDist = config != null ? config.MaxDistance : 15f;
        var breakDist = config != null ? config.BreakDistance : 18f;
        var limit = useBreakDistance ? breakDist : maxDist;
        return horizontalDistance <= limit;
    }

    void ResolveLookReader()
    {
        if (_lookReader != null)
            return;

        ResolveViewCamera();
        if (_viewCamera != null)
            _lookReader = _viewCamera.GetComponent<CameraInputReader>();
        if (_lookReader == null)
            _lookReader = FindFirstObjectByType<CameraInputReader>();
    }

    void ResolveViewCamera()
    {
        if (_viewCamera == null)
            _viewCamera = Camera.main;
    }
}
