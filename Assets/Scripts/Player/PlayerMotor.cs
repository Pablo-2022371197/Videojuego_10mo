using UnityEngine;

/// <summary>
/// Movimiento en plano XZ con Rigidbody (API Unity 6: <c>linearVelocity</c>).
/// Lee input en Update y aplica física en FixedUpdate (patrón leer ≠ aplicar).
/// WASD es relativo a la cámara (adelante = donde mira la vista).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerInputReader))]
public sealed class PlayerMotor : MonoBehaviour
{
    [Header("Configuration")]
    [SerializeField] MovementConfig config;
    [SerializeField] PlayerInputReader inputReader;

    [Tooltip("Cámara para WASD relativo a la vista. Si es null, usa Camera.main en Awake.")]
    [SerializeField] Transform cameraTransform;
    [SerializeField] PlayerLockOn playerLockOn;
    [SerializeField] PlayerAttack playerAttack;
    [SerializeField] PlayerDodge playerDodge;
    [SerializeField] Health health;
    [SerializeField] PlayerHitReact playerHitReact;
    [SerializeField] PlayerHealUse playerHealUse;

    /// <summary>
    /// Producto punto con <c>Vector3.up</c> por debajo de esto se considera pared (suelo ~1, pared ~0).
    /// </summary>
    const float WallNormalMaxUpDot = 0.5f;

    Rigidbody _rigidbody;
    Vector2 _moveInput;

    bool _isAgainstWall;
    Vector3 _wallNormal;

    /// <summary>
    /// Cachea Rigidbody, InputReader y la cámara principal si hace falta.
    /// </summary>
    void Awake()
    {
        _rigidbody = GetComponent<Rigidbody>();
        if (inputReader == null)
            inputReader = GetComponent<PlayerInputReader>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        if (playerLockOn == null)
            playerLockOn = GetComponent<PlayerLockOn>();
        if (playerAttack == null)
            playerAttack = GetComponent<PlayerAttack>();
        if (playerDodge == null)
            playerDodge = GetComponent<PlayerDodge>();
        if (health == null)
            health = GetComponent<Health>();
        if (playerHitReact == null)
            playerHitReact = GetComponent<PlayerHitReact>();
        if (playerHealUse == null)
            playerHealUse = GetComponent<PlayerHealUse>();

        // La física no debe girar al personaje: un choque descentrado (p. ej. otra cápsula)
        // genera torque en Y y lo deja dando vueltas. El yaw lo aplica ApplyRotation.
        _rigidbody.constraints = RigidbodyConstraints.FreezeRotation;
        _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
    }

    /// <summary>
    /// Copia la intención de movimiento del frame (no aplica física aquí).
    /// </summary>
    void Update()
    {
        if (inputReader != null)
            _moveInput = inputReader.MoveInput;
    }

    /// <summary>
    /// Aplica velocidad horizontal y giro en el paso fijo de física.
    /// <c>OnCollisionStay</c> corre después: si sigue habiendo pared, vuelve a marcar el flag.
    /// </summary>
    void FixedUpdate()
    {
        _rigidbody.angularVelocity = Vector3.zero;
        ApplyMovement();
        ApplyRotation();
        _isAgainstWall = false;
    }

    /// <summary>
    /// Escribe X/Z de <c>linearVelocity</c> según input y velocidad del config. Conserva Y (gravedad).
    /// Contra una pared, solo recorta el empujón <b>hacia</b> el collider; alejarse no se proyecta.
    /// </summary>
    void ApplyMovement()
    {
        var velocity = _rigidbody.linearVelocity;

        if (health != null && !health.IsAlive)
        {
            velocity.x = 0f;
            velocity.z = 0f;
            _rigidbody.linearVelocity = velocity;
            return;
        }

        var rising = GetComponent<PlayerDeath>();
        if (rising != null && rising.IsRising)
        {
            velocity.x = 0f;
            velocity.z = 0f;
            _rigidbody.linearVelocity = velocity;
            return;
        }

        if (playerDodge != null && playerDodge.IsActive)
            return;

        if (playerHitReact != null && playerHitReact.IsMovementLocked)
        {
            velocity.x = 0f;
            velocity.z = 0f;
            _rigidbody.linearVelocity = velocity;
            return;
        }

        if (playerHealUse != null && playerHealUse.IsMovementLocked)
        {
            velocity.x = 0f;
            velocity.z = 0f;
            _rigidbody.linearVelocity = velocity;
            return;
        }

        if (playerAttack != null && playerAttack.IsMovementLocked)
        {
            velocity.x = 0f;
            velocity.z = 0f;
            _rigidbody.linearVelocity = velocity;
            return;
        }

        var speed = config != null ? config.MoveSpeed : 5f;
        var worldMove = GetCameraRelativeMoveDirection();

        if (_isAgainstWall)
        {
            var intoWall = Vector3.Dot(worldMove, _wallNormal);
            if (intoWall < 0f)
            {
                worldMove = Vector3.ProjectOnPlane(worldMove, _wallNormal);
                if (worldMove.sqrMagnitude > 0.0001f)
                    worldMove.Normalize();
                else
                    worldMove = Vector3.zero;
            }

            if (intoWall <= 0f)
            {
                var wallSpeedMultiplier = config != null ? config.MoveSpeedAgainstWall : 0.5f;
                worldMove *= wallSpeedMultiplier;
            }
        }

        velocity.x = worldMove.x * speed;
        velocity.z = worldMove.z * speed;
        _rigidbody.linearVelocity = velocity;
    }

    /// <summary>
    /// Gira el cuerpo hacia la dirección de movimiento (solo si hay input).
    /// </summary>
    void ApplyRotation()
    {
        if (health != null && !health.IsAlive)
            return;

        if (playerDodge != null && playerDodge.IsActive)
            return;

        if (playerHitReact != null && playerHitReact.IsRotationLocked)
            return;

        if (playerHealUse != null && playerHealUse.IsRotationLocked)
            return;

        if (playerAttack != null && playerAttack.IsRotationLocked)
            return;

        Vector3 direction;

        if (playerLockOn != null && playerLockOn.IsLocked)
        {
            var aim = playerLockOn.AimWorldPoint;
            direction = aim - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
                return;
        }
        else
        {
            if (_moveInput.sqrMagnitude < 0.01f)
                return;

            direction = GetCameraRelativeMoveDirection();
            if (direction.sqrMagnitude < 0.0001f)
                return;
        }

        var rotationSpeed = config != null ? config.RotationSpeed : 12f;
        var targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        var nextRotation = Quaternion.Slerp(
            _rigidbody.rotation,
            targetRotation,
            rotationSpeed * Time.fixedDeltaTime);

        _rigidbody.MoveRotation(nextRotation);
    }

    /// <summary>
    /// Convierte el stick/WASD en un vector mundo relativo a la cámara (sin componente Y).
    /// </summary>
    Vector3 GetCameraRelativeMoveDirection()
    {
        if (_moveInput.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        if (cameraTransform == null)
            return new Vector3(_moveInput.x, 0f, _moveInput.y).normalized;

        var forward = cameraTransform.forward;
        forward.y = 0f;
        forward.Normalize();

        var right = cameraTransform.right;
        right.y = 0f;
        right.Normalize();

        return (forward * _moveInput.y + right * _moveInput.x).normalized;
    }

    /// <summary>
    /// Mientras hay contacto, marca pared si alguna normal no apunta hacia arriba
    /// y guarda esa normal en XZ para deslizar. El suelo no debe activar el flag.
    /// </summary>
    void OnCollisionStay(Collision collision)
    {
        for (var i = 0; i < collision.contactCount; i++)
        {
            var normal = collision.GetContact(i).normal;
            if (Vector3.Dot(normal, Vector3.up) >= WallNormalMaxUpDot)
                continue;

            normal.y = 0f;
            if (normal.sqrMagnitude < 0.0001f)
                continue;

            _isAgainstWall = true;
            _wallNormal = normal.normalized;
            return;
        }
    }
}
