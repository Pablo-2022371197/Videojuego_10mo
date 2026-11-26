using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Jefe estático: idle (walk Alternate) en el sitio y ataque si el jugador está cerca.
/// No se desplaza ni gira. Hitboxes de espada en ventana normalizada; cooldown al terminar el clip.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]
public sealed class BossAttack : MonoBehaviour
{
    /// <summary>Estado de idle en el Animator Controller.</summary>
    public const string IdleStateName = "Idle";

    /// <summary>Estado de ataque en el Animator Controller.</summary>
    public const string AttackStateName = "Attack";

    const float CrossFadeDuration = 0.15f;

    [SerializeField] BossCombatConfig combatConfig;
    [SerializeField] Animator animator;
    [SerializeField] Health health;

    readonly List<SwordHitbox> _hitboxes = new List<SwordHitbox>(2);
    readonly SwordHitbox.SwingHitToken _swingToken = new SwordHitbox.SwingHitToken();
    PlayerMotor _player;
    int _swingId;
    float _cooldownUntil;
    bool _attacking;

    /// <summary>
    /// Cachea Animator/Health, crea hitboxes en los huesos de arma y deja idle.
    /// </summary>
    void Start()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);
        if (health == null)
            health = GetComponent<Health>();

        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.enabled = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (animator.runtimeAnimatorController != null)
                animator.Play(IdleStateName, 0, 0f);
        }

        var damage = combatConfig != null ? combatConfig.Damage : 18;
        var created = SwordHitbox.EnsureOnWeaponBones(transform, transform, damage);
        for (var i = 0; i < created.Length; i++)
            _hitboxes.Add(created[i]);

        SetAllHitboxes(false);
        if (health != null)
            health.Died += HandleDied;
    }

    /// <summary>
    /// Quita la suscripción de muerte.
    /// </summary>
    void OnDestroy()
    {
        if (health != null)
            health.Died -= HandleDied;
    }

    /// <summary>
    /// Cerca + cooldown listo → ataque. Si no hay jugador cerca, se queda en idle.
    /// </summary>
    void Update()
    {
        if (GamePause.IsPaused)
            return;

        if (health != null && !health.IsAlive)
        {
            SetAllHitboxes(false);
            return;
        }

        if (animator == null)
            return;

        if (_attacking)
        {
            UpdateHitboxWindow();
            var clipFinished = TryGetActiveAttackState(out var attackState) && attackState.normalizedTime >= 1f;
            if (clipFinished || !IsAttackActive())
            {
                _attacking = false;
                SetAllHitboxes(false);
                var cooldown = combatConfig != null ? combatConfig.CooldownSeconds : 1f;
                _cooldownUntil = Time.time + cooldown;
            }

            return;
        }

        if (Time.time < _cooldownUntil)
            return;

        if (IsPlayerInRange())
            StartAttack();
    }

    /// <summary>
    /// CrossFade al ataque y reinicia el token de impacto compartido.
    /// </summary>
    void StartAttack()
    {
        _attacking = true;
        _swingId++;
        _swingToken.HasHit = false;
        for (var i = 0; i < _hitboxes.Count; i++)
        {
            _hitboxes[i].BeginSwing(_swingId, _swingToken);
            _hitboxes[i].SetHitboxActive(false);
        }

        animator.CrossFadeInFixedTime(AttackStateName, CrossFadeDuration, 0, 0f);
    }

    /// <summary>
    /// Enciende las espadas solo dentro de la ventana normalizada del clip.
    /// </summary>
    void UpdateHitboxWindow()
    {
        if (!TryGetActiveAttackState(out var stateInfo))
        {
            SetAllHitboxes(false);
            return;
        }

        var startNorm = combatConfig != null ? combatConfig.HitboxStartNormalized : 0.25f;
        var endNorm = combatConfig != null ? combatConfig.HitboxEndNormalized : 0.65f;
        if (endNorm < startNorm)
            endNorm = startNorm;

        var active = stateInfo.normalizedTime >= startNorm && stateInfo.normalizedTime <= endNorm;
        SetAllHitboxes(active);
    }

    /// <summary>
    /// True si el Animator está en Attack o transicionando hacia Attack.
    /// </summary>
    bool IsAttackActive()
    {
        if (animator.IsInTransition(0))
        {
            var next = animator.GetNextAnimatorStateInfo(0);
            if (next.IsName(AttackStateName))
                return true;
        }

        return animator.GetCurrentAnimatorStateInfo(0).IsName(AttackStateName);
    }

    /// <summary>
    /// StateInfo del ataque actual o del que está entrando.
    /// </summary>
    bool TryGetActiveAttackState(out AnimatorStateInfo stateInfo)
    {
        stateInfo = default;
        if (animator.IsInTransition(0))
        {
            var next = animator.GetNextAnimatorStateInfo(0);
            if (next.IsName(AttackStateName))
            {
                stateInfo = next;
                return true;
            }
        }

        var current = animator.GetCurrentAnimatorStateInfo(0);
        if (!current.IsName(AttackStateName))
            return false;

        stateInfo = current;
        return true;
    }

    /// <summary>
    /// Distancia horizontal al jugador frente al rango de <see cref="BossCombatConfig"/>.
    /// </summary>
    bool IsPlayerInRange()
    {
        if (_player == null)
            _player = FindFirstObjectByType<PlayerMotor>();
        if (_player == null)
            return false;

        var toPlayer = _player.transform.position - transform.position;
        toPlayer.y = 0f;
        var range = combatConfig != null ? combatConfig.AttackRange : 4f;
        return toPlayer.sqrMagnitude <= range * range;
    }

    /// <summary>
    /// Apaga hitboxes al morir.
    /// </summary>
    void HandleDied()
    {
        _attacking = false;
        SetAllHitboxes(false);
    }

    /// <summary>
    /// Activa o desactiva todas las hitboxes de espada.
    /// </summary>
    void SetAllHitboxes(bool active)
    {
        for (var i = 0; i < _hitboxes.Count; i++)
        {
            if (_hitboxes[i] != null)
                _hitboxes[i].SetHitboxActive(active);
        }
    }
}
