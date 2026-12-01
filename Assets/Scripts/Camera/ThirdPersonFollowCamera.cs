using UnityEngine;

/// <summary>
/// Cámara en tercera persona: distancia fija al pivote del jugador, orbita con Look (mouse).
/// Con lock-on, sigue detrás del jugador respecto al enemigo y deja de usar el mouse.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CameraInputReader))]
public sealed class ThirdPersonFollowCamera : MonoBehaviour
{
    [Header("Targets")]
    [SerializeField] Transform followTarget;
    [SerializeField] ThirdPersonCameraConfig config;
    [SerializeField] CameraInputReader inputReader;
    [SerializeField] PlayerLockOn playerLockOn;

    float _yaw;
    float _pitch;
    float _yawDebt;
    float _pitchDebt;
    const float MaxLookStep = 18f;
    float _shakeTime;
    float _shakeDuration;
    float _shakeAmplitude;
    float _shakeFrequency;

    Camera _camera;

    /// <summary>
    /// Mientras el trailer tapa la pantalla, la cámara gira sola para calentar la vista.
    /// </summary>
    public static bool HoldLook { get; set; }

    /// <summary>
    /// Cachea CameraInputReader si no está asignado.
    /// </summary>
    void Awake()
    {
        if (inputReader == null)
            inputReader = GetComponent<CameraInputReader>();
        _camera = GetComponent<Camera>();
    }

    /// <summary>
    /// Busca al Arcángel si no hay target, deja la cámara a su espalda y bloquea el cursor.
    /// </summary>
    void Start()
    {
        ResolveFollowTarget();

        if (playerLockOn == null && followTarget != null)
            playerLockOn = followTarget.GetComponentInParent<PlayerLockOn>();

        SnapBehindTarget();
        if (!GamePause.IsPaused)
            ApplyCursorLock(true);
    }

    /// <summary>
    /// Suelta el cursor al desactivar la cámara (salir de Play).
    /// </summary>
    void OnDisable()
    {
        ApplyCursorLock(false);
    }

    /// <summary>
    /// Acumula yaw/pitch con el mouse cuando no hay lock-on.
    /// El ataque no bloquea la cámara: solo el lock-on deja de usar Look.
    /// </summary>
    void Update()
    {
        if (HoldLook || GamePause.IsPaused || GameOverView.IsOpen || DemoCompleteView.IsOpen)
        {
            _yawDebt = 0f;
            _pitchDebt = 0f;
            return;
        }

        ApplyCursorLock(true);

        if (inputReader != null && !IsLockOnActive())
        {
            var look = inputReader.LookInput;
            var sensitivity = config != null ? config.LookSensitivity : 0.15f;
            _yawDebt = Mathf.Clamp(_yawDebt + look.x * sensitivity, -90f, 90f);
            _pitchDebt = Mathf.Clamp(_pitchDebt - look.y * sensitivity, -60f, 60f);
        }
        else
        {
            _yawDebt = 0f;
            _pitchDebt = 0f;
        }

        var yaw = Mathf.Clamp(_yawDebt, -MaxLookStep, MaxLookStep);
        var pitch = Mathf.Clamp(_pitchDebt, -MaxLookStep, MaxLookStep);
        _yawDebt -= yaw;
        _pitchDebt -= pitch;
        _yaw += yaw;

        var minPitch = config != null ? config.MinPitch : -35f;
        var maxPitch = config != null ? config.MaxPitch : 70f;
        _pitch = Mathf.Clamp(_pitch + pitch, minPitch, maxPitch);
    }

    /// <summary>
    /// Coloca la cámara a distancia fija detrás del pivote; en lock sigue al enemigo.
    /// </summary>
    void LateUpdate()
    {
        if (followTarget == null)
            return;

        if (!HoldLook && IsLockOnActive())
            UpdateLockOnAngles();

        var pivot = GetPivotWorldPosition();
        var distance = config != null ? config.FollowDistance : 4f;
        var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        var offset = rotation * new Vector3(0f, 0f, -distance);

        transform.SetPositionAndRotation(pivot + offset, rotation);
        ApplyShakeOffset();
    }

    /// <summary>Deja la cámara detrás de la espalda del ángel, como en el combate.</summary>
    public void SnapBehindTarget()
    {
        if (followTarget == null)
            ResolveFollowTarget();
        if (followTarget == null)
            return;

        _yaw = followTarget.eulerAngles.y;
        var minPitch = config != null ? config.MinPitch : -35f;
        var maxPitch = config != null ? config.MaxPitch : 70f;
        _pitch = Mathf.Clamp(15f, minPitch, maxPitch);
    }

    /// <summary>Lee el ángulo actual para devolverlo después del calentado.</summary>
    public void CaptureLook(out float yaw, out float pitch)
    {
        yaw = _yaw;
        pitch = _pitch;
    }

    /// <summary>Coloca la órbita sin leer el mouse.</summary>
    public void SetLook(float yaw, float pitch)
    {
        _yaw = yaw;
        var minPitch = config != null ? config.MinPitch : -35f;
        var maxPitch = config != null ? config.MaxPitch : 70f;
        _pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    /// <summary>
    /// Impulso de cámara (slam del jefe). Amplitud en metros, duración en segundos, frecuencia en Hz.
    /// </summary>
    public void AddShake(float amplitude, float duration, float frequency = 14f)
    {
        _shakeAmplitude = Mathf.Max(0f, amplitude);
        _shakeDuration = Mathf.Max(0.01f, duration);
        _shakeFrequency = Mathf.Max(0.1f, frequency);
        _shakeTime = _shakeDuration;
    }

    /// <summary>
    /// Offset seno amortiguado sobre la órbita ya calculada. No es post-proceso.
    /// </summary>
    void ApplyShakeOffset()
    {
        if (_shakeTime <= 0f || GamePause.IsPaused)
            return;

        _shakeTime -= Time.deltaTime;
        if (_shakeTime < 0f)
            _shakeTime = 0f;

        var damper = _shakeDuration > 0.0001f ? _shakeTime / _shakeDuration : 0f;
        var omega = _shakeFrequency * (Mathf.PI * 2f);
        var t = Time.time;
        var shake = new Vector3(
            Mathf.Sin(t * omega),
            Mathf.Sin(t * omega * 1.17f + 1.3f),
            Mathf.Sin(t * omega * 0.91f + 2.1f));
        transform.position += shake * (_shakeAmplitude * damper);
    }

    /// <summary>
    /// Suaviza yaw/pitch para quedar detrás del jugador mirando hacia el objetivo.
    /// </summary>
    void UpdateLockOnAngles()
    {
        var pivot = GetPivotWorldPosition();
        var aim = playerLockOn.AimWorldPoint;

        var toEnemy = aim - pivot;
        toEnemy.y = 0f;
        if (toEnemy.sqrMagnitude < 0.0001f)
            return;

        // Yaw = hacia dónde mira la cámara (enemigo). El offset (0,0,-distance) la coloca detrás del jugador.
        var flatForward = toEnemy.normalized;
        var targetYaw = Mathf.Atan2(flatForward.x, flatForward.z) * Mathf.Rad2Deg;

        var minPitch = config != null ? config.MinPitch : -35f;
        var maxPitch = config != null ? config.MaxPitch : 70f;
        var distance = config != null ? config.FollowDistance : 4f;
        var lockConfig = playerLockOn.LockOnSettings;
        var anchorY = lockConfig != null ? lockConfig.ScreenAnchorNormalizedY : 0.6f;
        var targetScreenY = Screen.height * anchorY;
        var targetPitch = ResolveLockOnPitch(targetYaw, pivot, aim, distance, targetScreenY, minPitch, maxPitch);

        var yawSpeed = lockConfig != null ? lockConfig.YawSmoothSpeed : 10f;
        var pitchSpeed = lockConfig != null ? lockConfig.PitchSmoothSpeed : 10f;
        var dt = Time.deltaTime;

        _yaw = Mathf.LerpAngle(_yaw, targetYaw, yawSpeed * dt);
        _pitch = Mathf.Lerp(_pitch, targetPitch, pitchSpeed * dt);
    }

    bool IsLockOnActive() => playerLockOn != null && playerLockOn.IsLocked;

    /// <summary>
    /// Sigue la raíz con Rigidbody/PlayerMotor, no un hueso animado (el FBX tiene varios "Archangel").
    /// </summary>
    void ResolveFollowTarget()
    {
        if (followTarget == null)
        {
            var player = GameObject.Find("Archangel");
            if (player != null)
                followTarget = player.transform;
        }

        if (followTarget == null)
            return;

        var motor = followTarget.GetComponentInParent<PlayerMotor>();
        if (motor != null)
            followTarget = motor.transform;
    }

    /// <summary>
    /// Ajusta pitch para que el objetivo quede en la altura de pantalla deseada (p. ej. 3/5 del alto).
    /// </summary>
    float ResolveLockOnPitch(
        float yaw,
        Vector3 pivot,
        Vector3 aim,
        float distance,
        float targetScreenY,
        float minPitch,
        float maxPitch)
    {
        if (_camera == null)
            _camera = GetComponent<Camera>();

        var horizontalToAim = new Vector2(aim.x - pivot.x, aim.z - pivot.z).magnitude;
        var pitch = -Mathf.Atan2(aim.y - pivot.y, horizontalToAim) * Mathf.Rad2Deg;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        if (_camera == null)
            return pitch;

        for (var i = 0; i < 12; i++)
        {
            var screenY = AimScreenY(pitch, yaw, pivot, aim, distance);
            if (screenY < 0f)
                break;

            var error = targetScreenY - screenY;
            if (Mathf.Abs(error) < 0.5f)
                break;

            pitch += error * 0.035f;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        return pitch;
    }

    /// <summary>
    /// Coordenada Y en pantalla del punto de apuntado para un pitch/yaw dados (sin mover la cámara real).
    /// </summary>
    float AimScreenY(float pitch, float yaw, Vector3 pivot, Vector3 aim, float distance)
    {
        var rotation = Quaternion.Euler(pitch, yaw, 0f);
        var position = pivot + rotation * new Vector3(0f, 0f, -distance);

        var savedPosition = transform.position;
        var savedRotation = transform.rotation;
        transform.SetPositionAndRotation(position, rotation);
        var screen = _camera.WorldToScreenPoint(aim);
        transform.SetPositionAndRotation(savedPosition, savedRotation);

        return screen.z > 0f ? screen.y : -1f;
    }

    /// <summary>
    /// Punto al que mira la cámara: pies del jugador + altura de pivote (pecho).
    /// </summary>
    Vector3 GetPivotWorldPosition()
    {
        var height = config != null ? config.PivotHeight : 1.5f;
        return followTarget.position + Vector3.up * height;
    }

    /// <summary>
    /// Bloquea o muestra el cursor (pausa / Play).
    /// </summary>
    public void SetCursorLock(bool lockCursor)
    {
        ApplyCursorLock(lockCursor);
    }

    /// <summary>
    /// Bloquea o muestra el cursor según el config y si se entra o se sale de Play.
    /// </summary>
    void ApplyCursorLock(bool lockCursor)
    {
        var shouldLock = lockCursor && config != null && config.LockCursorOnPlay;
        if (!shouldLock && config == null && lockCursor)
            shouldLock = true;

        Cursor.lockState = shouldLock ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !shouldLock;
    }
}
