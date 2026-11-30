using UnityEngine;

/// <summary>
/// Reproduce <c>archangel_hit</c> al recibir daño (no el golpe letal) y bloquea locomoción
/// hasta <see cref="movementUnlockLeadMs"/> milisegundos antes de que termine el clip.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Health))]
[RequireComponent(typeof(Animator))]
public sealed class PlayerHitReact : MonoBehaviour
{
    const string HitStateName = "archangel_hit";
    const float CrossFadeDuration = 0.15f;

    [SerializeField, Min(0)]
    [Tooltip("Milisegundos antes de que termine archangel_hit en los que se desbloquea el movimiento. 0 = hasta el último frame.")]
    int movementUnlockLeadMs = 150;

    [SerializeField] Health health;
    [SerializeField] Animator animator;
    [SerializeField] Rigidbody body;
    [SerializeField] PlayerAttack playerAttack;
    [SerializeField] PlayerDodge playerDodge;

    /// <summary>
    /// True mientras <c>archangel_hit</c> está activo y aún no llegó al lead de desbloqueo.
    /// </summary>
    public bool IsMovementLocked => IsLocomotionLocked();

    /// <summary>Mismo umbral que el movimiento: también bloquea giro en Y.</summary>
    public bool IsRotationLocked => IsLocomotionLocked();

    /// <summary>
    /// Cachea referencias del mismo GameObject.
    /// </summary>
    void Awake()
    {
        if (health == null)
            health = GetComponent<Health>();
        if (animator == null)
            animator = GetComponent<Animator>();
        if (body == null)
            body = GetComponent<Rigidbody>();
        if (playerAttack == null)
            playerAttack = GetComponent<PlayerAttack>();
        if (playerDodge == null)
            playerDodge = GetComponent<PlayerDodge>();
    }

    /// <summary>
    /// Se suscribe al daño no letal.
    /// </summary>
    void OnEnable()
    {
        if (health != null)
            health.Damaged += HandleDamaged;
    }

    /// <summary>
    /// Quita la suscripción.
    /// </summary>
    void OnDisable()
    {
        if (health != null)
            health.Damaged -= HandleDamaged;
    }

    /// <summary>
    /// Corta ataque/esquive, frena XZ y hace CrossFade a hit.
    /// </summary>
    void HandleDamaged()
    {
        playerAttack?.InterruptForHit();
        playerDodge?.InterruptForHit();

        if (body != null)
        {
            var velocity = body.linearVelocity;
            velocity.x = 0f;
            velocity.z = 0f;
            body.linearVelocity = velocity;
        }

        if (animator != null)
            animator.CrossFadeInFixedTime(HitStateName, CrossFadeDuration, 0, 0f);

        CombatSfx.PlayPlayerHurt(transform.position + Vector3.up);
    }

    bool IsLocomotionLocked()
    {
        if (!TryGetActiveHitState(out var stateInfo))
            return false;

        var leadSeconds = movementUnlockLeadMs / 1000f;
        var clipLength = stateInfo.length;
        if (clipLength <= 0.0001f)
            return true;

        var playedSeconds = stateInfo.normalizedTime * clipLength;
        var unlockAt = Mathf.Max(0f, clipLength - leadSeconds);
        return playedSeconds < unlockAt;
    }

    bool TryGetActiveHitState(out AnimatorStateInfo stateInfo)
    {
        stateInfo = default;
        if (animator == null)
            return false;

        if (animator.IsInTransition(0))
        {
            var next = animator.GetNextAnimatorStateInfo(0);
            if (next.IsName(HitStateName))
            {
                stateInfo = next;
                return true;
            }
        }

        var current = animator.GetCurrentAnimatorStateInfo(0);
        if (!current.IsName(HitStateName))
            return false;

        stateInfo = current;
        return true;
    }
}
