using UnityEngine;

/// <summary>
/// Combate cuerpo a cuerpo del Arcángel.
/// Un click = un golpe. Un segundo click <b>mientras el golpe sigue activo</b>
/// reserva el combo; se reproduce al llegar a <see cref="chainNormalizedTime"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(PlayerInputReader))]
[DefaultExecutionOrder(50)]
public sealed class PlayerAttack : MonoBehaviour
{
    const float CrossFadeDuration = 0.15f;

    static readonly string[] AttackStateNames =
    {
        "archangel_attack00",
        "archangel_attack01",
    };

    [Header("Combo")]
    [SerializeField, Min(0.05f)]
    [Tooltip("Tras iniciar un golpe, durante cuántos segundos un segundo click reserva el combo. Debe cubrir casi todo el clip.")]
    float comboWindowSeconds = 0.8f;

    [SerializeField, Range(0.15f, 0.95f)]
    [Tooltip("Porcentaje del clip (0-1) en el que se reproduce el segundo golpe. Más bajo = más cadencia.")]
    float chainNormalizedTime = 0.6f;

    [Header("Movement")]
    [SerializeField, Range(0.5f, 1f)]
    [Tooltip("A partir de este % del clip (0-1) se permiten movimiento y giro en Y otra vez, aunque la animación no haya terminado.")]
    float movementUnlockNormalizedTime = 0.65f;

    [Header("Combat")]
    [SerializeField] CombatConfig combatConfig;
    [SerializeField] SwordHitbox swordHitbox;

    [SerializeField] Animator animator;
    [SerializeField] PlayerInputReader inputReader;
    [SerializeField] PlayerDodge playerDodge;
    [SerializeField] Health health;
    [SerializeField] PlayerHitReact playerHitReact;

    const string IdleStateName = "archangel_stand";

    int _nextAttackIndex;
    int _swingId;
    float _comboWindowRemaining;
    float _attackLockUntil;
    float _attack01HitboxEndNormalized = 0.34f;
    bool _comboQueued;
    bool _hitboxWasActive;

    /// <summary>
    /// True mientras el clip de ataque no ha llegado a <see cref="movementUnlockNormalizedTime"/>; el motor anula desplazamiento.
    /// </summary>
    public bool IsMovementLocked => IsLocomotionLockedDuringAttack();

    /// <summary>
    /// Mismo umbral que movimiento: bloquea giro en Y (p. ej. seguimiento de lock-on) hasta ese % del clip.
    /// </summary>
    public bool IsRotationLocked => IsLocomotionLockedDuringAttack();

    /// <summary>
    /// Bloqueo de movimiento/rotación hasta <see cref="movementUnlockNormalizedTime"/> en el clip de ataque activo.
    /// </summary>
    bool IsLocomotionLockedDuringAttack()
    {
        if (!TryGetActiveAttackState(out var stateInfo))
            return false;

        return stateInfo.normalizedTime < movementUnlockNormalizedTime;
    }

    /// <summary>
    /// Cachea Animator e InputReader del mismo GameObject si no están asignados en el Inspector.
    /// </summary>
    void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
        if (inputReader == null)
            inputReader = GetComponent<PlayerInputReader>();
        if (playerDodge == null)
            playerDodge = GetComponent<PlayerDodge>();
        if (health == null)
            health = GetComponent<Health>();
        if (playerHitReact == null)
            playerHitReact = GetComponent<PlayerHitReact>();

        if (swordHitbox != null)
            swordHitbox.Configure(combatConfig, transform);

        CacheAttack01HitboxEnd();
    }

    /// <summary>
    /// La espada es SkinnedMeshRenderer; en Start el esqueleto ya está listo para colocar la hitbox.
    /// </summary>
    void Start()
    {
        swordHitbox = SwordHitbox.EnsureOnArchangel(transform, combatConfig);
    }

    /// <summary>
    /// Cada frame: si hay un golpe en curso, espera combo; si está en idle, lanza ataque con un click nuevo.
    /// </summary>
    void Update()
    {
        if (animator == null || inputReader == null)
            return;

        if (health != null && !health.IsAlive)
        {
            SetSwordHitbox(false);
            return;
        }

        var rising = GetComponent<PlayerDeath>();
        if (rising != null && rising.IsRising)
        {
            SetSwordHitbox(false);
            return;
        }

        if (playerHitReact != null && playerHitReact.IsMovementLocked)
        {
            SetSwordHitbox(false);
            return;
        }

        if (playerDodge != null && playerDodge.IsActive)
        {
            UpdateHitboxWindow();
            return;
        }

        var pressed = inputReader.AttackPressedThisFrame;

        if (IsAttackActive())
        {
            TickComboWindow(pressed);
            UpdateHitboxWindow();

            if (_comboQueued && CanChainNow())
                PlayNextAttack();

            return;
        }

        UpdateHitboxWindow();

        // Si el clip se fue a idle con un combo ya reservado, encadénarlo igual.
        if (_comboQueued && Time.time >= _attackLockUntil)
        {
            PlayNextAttack();
            return;
        }

        _comboWindowRemaining = 0f;
        _comboQueued = false;

        if (Time.time < _attackLockUntil)
            return;

        if (pressed)
            PlayNextAttack();
    }

    /// <summary>
    /// Activa la hitbox en la ventana del config. Attack01 cierra tres frames más tarde.
    /// </summary>
    void UpdateHitboxWindow()
    {
        if (swordHitbox == null)
            return;

        if (!TryGetActiveAttackState(out var stateInfo))
        {
            SetSwordHitbox(false);
            return;
        }

        var startNorm = combatConfig != null ? combatConfig.HitboxStartNormalized : 0.15f;
        var endNorm = combatConfig != null ? combatConfig.HitboxEndNormalized : 0.85f;
        if (stateInfo.IsName(AttackStateNames[1]))
            endNorm = _attack01HitboxEndNormalized;
        if (endNorm < startNorm)
            endNorm = startNorm;

        // Tiempo del clip que ya está reproduciendo el Animator (respeta Start/End del FBX).
        var normalizedTime = stateInfo.normalizedTime;
        var active = normalizedTime >= startNorm && normalizedTime <= endNorm;
        SetSwordHitbox(active);
    }

    /// <summary>
    /// El segundo golpe cierra tres frames más tarde que <see cref="CombatConfig.HitboxEndNormalized"/>.
    /// </summary>
    void CacheAttack01HitboxEnd()
    {
        const float ExtraFrames = 3f;
        var endNorm = combatConfig != null ? combatConfig.HitboxEndNormalized : 0.34f;
        var extra = ExtraFrames / 56f;
        var clips = animator != null && animator.runtimeAnimatorController != null
            ? animator.runtimeAnimatorController.animationClips
            : null;
        if (clips != null)
        {
            for (var i = 0; i < clips.Length; i++)
            {
                var clip = clips[i];
                if (clip == null || clip.name != AttackStateNames[1] || clip.length < 0.0001f)
                    continue;
                var fps = clip.frameRate > 0.01f ? clip.frameRate : 30f;
                extra = ExtraFrames / (fps * clip.length);
                break;
            }
        }

        _attack01HitboxEndNormalized = Mathf.Min(1f, endNorm + extra);
    }

    /// <summary>
    /// Devuelve el AnimatorStateInfo del clip de ataque actual o entrante.
    /// </summary>
    bool TryGetActiveAttackState(out AnimatorStateInfo stateInfo)
    {
        stateInfo = default;

        if (animator.IsInTransition(0))
        {
            var next = animator.GetNextAnimatorStateInfo(0);
            if (IsAttackState(next))
            {
                stateInfo = next;
                return true;
            }
        }

        var current = animator.GetCurrentAnimatorStateInfo(0);
        if (!IsAttackState(current))
            return false;

        stateInfo = current;
        return true;
    }

    /// <summary>
    /// Si hay un click nuevo dentro de la ventana (desde el inicio del golpe), reserva el siguiente.
    /// </summary>
    void TickComboWindow(bool pressed)
    {
        if (_comboWindowRemaining > 0f)
            _comboWindowRemaining -= Time.deltaTime;

        if (!pressed)
            return;

        // Click durante el golpe: cuenta si la ventana sigue abierta O si ya se puede encadenar.
        if (_comboWindowRemaining > 0f || CanChainNow())
            _comboQueued = true;
    }

    /// <summary>
    /// True cuando el clip ya llegó al porcentaje de encadenar, o cuando se está yendo a idle con combo.
    /// </summary>
    bool CanChainNow()
    {
        var current = animator.GetCurrentAnimatorStateInfo(0);

        if (animator.IsInTransition(0))
        {
            var next = animator.GetNextAnimatorStateInfo(0);
            // Todavía entra a este golpe: no encadenar encima del fade-in.
            if (IsAttackState(next))
                return false;
            // Sale a idle: permitir el segundo golpe si ya está reservado.
            return IsAttackState(current);
        }

        if (!IsAttackState(current))
            return false;

        return current.normalizedTime >= chainNormalizedTime;
    }

    /// <summary>
    /// Corta combo y hitbox sin cambiar el Animator (el hit react pone <c>archangel_hit</c>).
    /// </summary>
    public void InterruptForHit()
    {
        _comboQueued = false;
        _comboWindowRemaining = 0f;
        _attackLockUntil = 0f;
        SetSwordHitbox(false);
    }

    /// <summary>
    /// Corta combo y vuelve a idle (p. ej. al esquivar tras desbloquear movimiento).
    /// </summary>
    public void CancelAttackForDodge()
    {
        _comboQueued = false;
        _comboWindowRemaining = 0f;
        _attackLockUntil = 0f;
        SetSwordHitbox(false);

        if (animator != null)
            animator.CrossFadeInFixedTime(IdleStateName, CrossFadeDuration, 0, 0f);
    }

    /// <summary>
    /// Reproduce el siguiente clip de la lista (00 ↔ 01) con CrossFade y abre de nuevo la ventana de combo.
    /// </summary>
    void PlayNextAttack()
    {
        var stateName = AttackStateNames[_nextAttackIndex];
        _nextAttackIndex = (_nextAttackIndex + 1) % AttackStateNames.Length;
        _comboQueued = false;
        _comboWindowRemaining = comboWindowSeconds;
        _attackLockUntil = Time.time + CrossFadeDuration;
        _swingId++;
        swordHitbox?.BeginSwing(_swingId);
        SetSwordHitbox(false);
        animator.CrossFadeInFixedTime(stateName, CrossFadeDuration, 0, 0f);
    }

    /// <summary>
    /// Enciende el collider y el whoosh solo al abrir la ventana de hitbox.
    /// </summary>
    void SetSwordHitbox(bool active)
    {
        if (active && !_hitboxWasActive)
            CombatSfx.PlaySwordWhoosh(transform.position + Vector3.up);

        _hitboxWasActive = active;
        swordHitbox?.SetHitboxActive(active);
    }

    /// <summary>
    /// True si el Animator está en un estado de ataque o transicionando hacia uno.
    /// </summary>
    bool IsAttackActive()
    {
        if (animator.IsInTransition(0))
        {
            var next = animator.GetNextAnimatorStateInfo(0);
            if (IsAttackState(next))
                return true;
        }

        return IsAttackState(animator.GetCurrentAnimatorStateInfo(0));
    }

    /// <summary>
    /// True si el estado dado es uno de los dos clips de golpe.
    /// </summary>
    static bool IsAttackState(AnimatorStateInfo stateInfo)
    {
        for (var i = 0; i < AttackStateNames.Length; i++)
        {
            if (stateInfo.IsName(AttackStateNames[i]))
                return true;
        }

        return false;
    }
}
