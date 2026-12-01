using UnityEngine;

/// <summary>
/// Esquive con desplazamiento fijo, inclinación procedural y cooldown.
/// Desplazamiento: input relativo a cámara o <c>transform.forward</c> sin input.
/// Inclinación: hacia la mirada del modelo sin lock-on; con lock-on, hacia la dirección del desplazamiento (strafe).
/// La vuelta a vertical puede durar más que el desplazamiento y no bloquea ataques.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerInputReader))]
[DefaultExecutionOrder(100)]
public sealed class PlayerDodge : MonoBehaviour
{
    [Header("Dodge")]
    [SerializeField, Min(0.5f)] float dodgeDistance = 4f;
    [SerializeField, Min(0.5f)] float dodgeSpeed = 16f;
    [SerializeField, Min(0f)] float dodgeCooldown = 0.5f;

    [Header("Lean")]
    [SerializeField, Range(0f, 45f)]
    [Tooltip("Grados de inclinación hacia adelante (dirección de mirada del modelo al iniciar).")]
    float leanMaxDegrees = 15f;

    [SerializeField, Min(0.001f)]
    [Tooltip("Tiempo en segundos para pasar de vertical al ángulo máximo de inclinación.")]
    float leanInDuration = 0.05f;

    [SerializeField, Min(0.001f)]
    [Tooltip("Tiempo en segundos para volver a vertical. Puede ser mayor que la duración del desplazamiento.")]
    float leanOutDuration = 0.65f;

    [SerializeField] PlayerInputReader inputReader;
    [SerializeField] PlayerAttack playerAttack;
    [SerializeField] PlayerLockOn playerLockOn;
    [SerializeField] MovementConfig movementConfig;
    [SerializeField] Transform cameraTransform;
    [SerializeField] Health health;
    [SerializeField] PlayerHitReact playerHitReact;
    [SerializeField] PlayerHealUse playerHealUse;

    Rigidbody _rigidbody;

    bool _isDodging;
    bool _isLeanActive;
    float _dodgeElapsed;
    float _leanElapsed;
    float _dodgeDuration;
    float _cooldownRemaining;
    Vector3 _dodgeDirection;
    Quaternion _yawRotation;
    bool _dodgeRequested;

    /// <summary>True solo durante el desplazamiento (bloquea motor y ataques). La recuperación de inclinación no cuenta.</summary>
    public bool IsActive => _isDodging;

    /// <summary>
    /// Resuelve referencias del mismo GameObject.
    /// </summary>
    void Awake()
    {
        _rigidbody = GetComponent<Rigidbody>();
        if (inputReader == null)
            inputReader = GetComponent<PlayerInputReader>();
        if (playerAttack == null)
            playerAttack = GetComponent<PlayerAttack>();
        if (playerLockOn == null)
            playerLockOn = GetComponent<PlayerLockOn>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        if (health == null)
            health = GetComponent<Health>();
        if (playerHitReact == null)
            playerHitReact = GetComponent<PlayerHitReact>();
        if (playerHealUse == null)
            playerHealUse = GetComponent<PlayerHealUse>();
    }

    /// <summary>
    /// Intenta iniciar esquive con Shift / acción Dodge.
    /// </summary>
    void Update()
    {
        if (_cooldownRemaining > 0f)
            _cooldownRemaining -= Time.deltaTime;

        if (_isDodging)
            return;

        if (health != null && !health.IsAlive)
            return;

        var rising = GetComponent<PlayerDeath>();
        if (rising != null && rising.IsRising)
            return;

        if (inputReader == null || !inputReader.DodgePressedThisFrame)
            return;

        if (_cooldownRemaining > 0f)
            return;

        if (playerAttack != null && playerAttack.IsMovementLocked)
            return;

        if (playerHitReact != null && playerHitReact.IsMovementLocked)
            return;

        if (playerHealUse != null && playerHealUse.IsMovementLocked)
            return;

        _dodgeRequested = true;
    }

    /// <summary>
    /// Inicia el esquive tras el paso de movimiento del motor; aplica velocidad e inclinación.
    /// </summary>
    void FixedUpdate()
    {
        if (health != null && !health.IsAlive)
        {
            InterruptForHit();
            return;
        }

        if (!_isDodging && _dodgeRequested)
        {
            _dodgeRequested = false;
            BeginDodge();
        }

        if (_isLeanActive)
            _leanElapsed += Time.fixedDeltaTime;

        if (_isDodging)
        {
            _dodgeElapsed += Time.fixedDeltaTime;
            if (_dodgeElapsed >= _dodgeDuration)
                EndDodgeMovement();
            else
            {
                var velocity = _rigidbody.linearVelocity;
                velocity.x = _dodgeDirection.x * dodgeSpeed;
                velocity.z = _dodgeDirection.z * dodgeSpeed;
                _rigidbody.linearVelocity = velocity;
            }
        }

        if (!_isLeanActive)
            return;

        if (_leanElapsed >= leanInDuration + leanOutDuration)
        {
            _isLeanActive = false;
            return;
        }

        ApplyLeanPose(_isDodging);
    }

    /// <summary>
    /// Congela dirección de desplazamiento e inclinación según la mirada del modelo; cancela ataque residual.
    /// </summary>
    void BeginDodge()
    {
        _dodgeDirection = ResolveDodgeDirection();
        if (_dodgeDirection.sqrMagnitude < 0.0001f)
            _dodgeDirection = transform.forward;

        _dodgeDirection.y = 0f;
        _dodgeDirection.Normalize();

        _yawRotation = GetHorizontalLookRotation();

        _dodgeDuration = dodgeDistance / dodgeSpeed;
        _dodgeElapsed = 0f;
        _leanElapsed = 0f;
        _isDodging = true;
        _isLeanActive = true;

        playerAttack?.CancelAttackForDodge();
        SoftParticleFactory.PlayDodge(
            transform.position + Vector3.up * 0.08f,
            -_dodgeDirection);
        CombatSfx.PlayDodge(transform.position);
    }

    /// <summary>
    /// Corta el esquive al recibir un hit (sin esperar el lean out).
    /// </summary>
    public void InterruptForHit()
    {
        _dodgeRequested = false;
        if (_isDodging)
            EndDodgeMovement();
        _isLeanActive = false;
    }

    /// <summary>
    /// Termina el desplazamiento e inicia cooldown; la inclinación sigue hasta completar lean out.
    /// </summary>
    void EndDodgeMovement()
    {
        _isDodging = false;
        _cooldownRemaining = dodgeCooldown;

        var velocity = _rigidbody.linearVelocity;
        velocity.x = 0f;
        velocity.z = 0f;
        _rigidbody.linearVelocity = velocity;
    }

    /// <summary>
    /// Con lock-on durante el esquive, el yaw sigue al objetivo; en recuperación usa el yaw del motor.
    /// </summary>
    void UpdateDodgeYaw()
    {
        if (playerLockOn == null || !playerLockOn.IsLocked)
            return;

        var direction = playerLockOn.AimWorldPoint - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
            return;

        var targetYaw = Quaternion.LookRotation(direction.normalized, Vector3.up);
        var rotationSpeed = movementConfig != null ? movementConfig.RotationSpeed : 12f;
        _yawRotation = Quaternion.Slerp(_yawRotation, targetYaw, rotationSpeed * Time.fixedDeltaTime);
    }

    /// <summary>
    /// Aplica inclinación según <see cref="_leanElapsed"/>; base de yaw depende de si aún esquiva o ya recupera.
    /// </summary>
    void ApplyLeanPose(bool dodgeMovementPhase)
    {
        var leanAngle = EvaluateLeanAngle(_leanElapsed);
        if (leanAngle <= 0.0001f && _leanElapsed > leanInDuration)
            return;

        Quaternion yaw;
        if (dodgeMovementPhase)
        {
            UpdateDodgeYaw();
            yaw = _yawRotation;
        }
        else
            yaw = GetHorizontalLookRotation();

        _rigidbody.MoveRotation(ComposeYawAndLean(yaw, leanAngle));
    }

    /// <summary>
    /// Curva de inclinación: subida y bajada hasta vertical (independiente de la duración del desplazamiento).
    /// </summary>
    float EvaluateLeanAngle(float leanElapsed)
    {
        if (leanElapsed <= leanInDuration)
        {
            var t = leanInDuration > 0f ? leanElapsed / leanInDuration : 1f;
            return Mathf.Lerp(0f, leanMaxDegrees, t);
        }

        var outElapsed = leanElapsed - leanInDuration;
        if (outElapsed <= leanOutDuration)
        {
            var t = leanOutDuration > 0f ? outElapsed / leanOutDuration : 1f;
            return Mathf.Lerp(leanMaxDegrees, 0f, t);
        }

        return 0f;
    }

    /// <summary>
    /// Lock-on: inclina en mundo hacia <see cref="_dodgeDirection"/> (el cuerpo sigue mirando al enemigo en yaw).
    /// Sin lock: inclina hacia adelante del yaw congelado (coincide con la mirada al esquivar).
    /// </summary>
    Quaternion ComposeYawAndLean(Quaternion yaw, float leanAngle)
    {
        if (leanAngle <= 0.0001f)
            return yaw;

        if (playerLockOn != null && playerLockOn.IsLocked)
        {
            var leanAxis = Vector3.Cross(Vector3.up, _dodgeDirection);
            if (leanAxis.sqrMagnitude < 0.0001f)
                return yaw;

            var leanWorld = Quaternion.AngleAxis(leanAngle, leanAxis.normalized);
            return leanWorld * yaw;
        }

        var leanLocal = Quaternion.AngleAxis(leanAngle, Vector3.right);
        return yaw * leanLocal;
    }

    /// <summary>
    /// Yaw del Rigidbody en plano XZ (mirada del modelo, no la dirección del esquive).
    /// </summary>
    Quaternion GetHorizontalLookRotation()
    {
        var forward = _rigidbody.rotation * Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            return Quaternion.identity;

        return Quaternion.LookRotation(forward.normalized, Vector3.up);
    }

    /// <summary>
    /// Dirección relativa a cámara con el input actual, o forward del modelo.
    /// </summary>
    Vector3 ResolveDodgeDirection()
    {
        if (inputReader == null)
            return transform.forward;

        var move = inputReader.MoveInput;
        if (move.sqrMagnitude < 0.01f)
        {
            var forward = transform.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
        }

        if (cameraTransform == null)
            return new Vector3(move.x, 0f, move.y).normalized;

        var camForward = cameraTransform.forward;
        camForward.y = 0f;
        camForward.Normalize();

        var camRight = cameraTransform.right;
        camRight.y = 0f;
        camRight.Normalize();

        return (camForward * move.y + camRight * move.x).normalized;
    }
}
