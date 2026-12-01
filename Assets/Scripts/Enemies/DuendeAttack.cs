using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Golpe de botella del duende: ventana normalizada del clip Attack y daño 15.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]
public sealed class DuendeAttack : MonoBehaviour
{
    public const string AttackStateName = "Attack";
    const float CrossFadeDuration = 0.12f;
    static readonly string[] BottleBoneNames = { "Bottle_L_1", "Bottle_R_1" };
    const float FistHitboxRadius = 0.11f;

    [SerializeField] DuendeCombatConfig combatConfig;
    [SerializeField] Animator animator;
    [SerializeField] DuendeMotor motor;
    [SerializeField] Health health;

    readonly List<SwordHitbox> _hitboxes = new List<SwordHitbox>(2);
    readonly SwordHitbox.SwingHitToken _swingToken = new SwordHitbox.SwingHitToken();
    PlayerMotor _player;
    int _swingId;
    float _cooldownUntil;
    float _inRangeSince = -1f;
    bool _attacking;
    bool _hitboxWasActive;

    /// <summary>True mientras el clip Attack está en curso.</summary>
    public bool IsAttacking => _attacking;

    /// <summary>True mientras espera el windup en rango, antes de golpear.</summary>
    public bool IsWindingUp => !_attacking && _inRangeSince >= 0f;

    /// <summary>
    /// Crea hitboxes en las botellas y deja el daño del config.
    /// </summary>
    void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);
        if (motor == null)
            motor = GetComponent<DuendeMotor>();
        if (health == null)
            health = GetComponent<Health>();
        if (combatConfig == null)
            combatConfig = LoadConfig();

        if (animator != null)
            animator.applyRootMotion = false;

        var damage = combatConfig != null ? combatConfig.Damage : 15;
        var created = SwordHitbox.EnsureSphereOnNamedBones(transform, transform, damage, BottleBoneNames, FistHitboxRadius);
        for (var i = 0; i < created.Length; i++)
        {
            if (created[i] != null)
                _hitboxes.Add(created[i]);
        }

        SetAllHitboxes(false);
    }

    void OnEnable()
    {
        if (health != null)
            health.Died += HandleDied;
    }

    void OnDisable()
    {
        if (health != null)
            health.Died -= HandleDied;
        CancelAttack();
    }

    /// <summary>
    /// Si el jugador está a rango y no hay cooldown, espera el windup y CrossFadea Attack.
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
            if (motor != null && motor.IsStunned)
            {
                InterruptForHit();
                return;
            }

            UpdateHitboxWindow();
            var clipFinished = TryGetActiveAttackState(out var state) && state.normalizedTime >= 1f;
            if (clipFinished || !IsAttackActive())
                FinishAttack();
            return;
        }

        if (motor != null && (motor.HoldStill || motor.IsStunned))
        {
            _inRangeSince = -1f;
            return;
        }

        if (Time.time < _cooldownUntil)
        {
            _inRangeSince = -1f;
            return;
        }

        if (!CanStartAttack())
        {
            _inRangeSince = -1f;
            return;
        }

        FacePlayer();
        if (_inRangeSince < 0f)
            _inRangeSince = Time.time;

        var windup = combatConfig != null ? combatConfig.WindupSeconds : 1f;
        if (Time.time - _inRangeSince < windup)
            return;

        BeginAttack();
    }

    /// <summary>
    /// Apaga hitboxes y cooldown al devolver al pool.
    /// </summary>
    public void ResetForPool()
    {
        CancelAttack();
        _cooldownUntil = 0f;
        _inRangeSince = -1f;
        _player = null;
    }

    bool CanStartAttack()
    {
        if (motor == null || motor.HoldStill || motor.IsStunned)
            return false;
        CachePlayer();
        if (_player == null)
            return false;

        var toPlayer = _player.transform.position - transform.position;
        toPlayer.y = 0f;
        var range = combatConfig != null ? combatConfig.AttackRange : 2.2f;
        return toPlayer.sqrMagnitude <= range * range;
    }

    void BeginAttack()
    {
        _inRangeSince = -1f;
        _attacking = true;
        _hitboxWasActive = false;
        _swingId++;
        _swingToken.HasHit = false;
        motor?.NotifyAttackStarted();

        var damage = combatConfig != null ? combatConfig.Damage : 15;
        for (var i = 0; i < _hitboxes.Count; i++)
        {
            if (_hitboxes[i] == null)
                continue;
            _hitboxes[i].Configure(transform, damage, true);
            _hitboxes[i].BeginSwing(_swingId, _swingToken);
            _hitboxes[i].SetHitboxActive(false);
        }

        animator.CrossFadeInFixedTime(AttackStateName, CrossFadeDuration, 0, 0f);
        FacePlayer();
    }

    void FinishAttack()
    {
        CancelAttack();
        var cooldown = combatConfig != null ? combatConfig.CooldownSeconds : 1.1f;
        _cooldownUntil = Time.time + cooldown;
        motor?.NotifyAttackFinished();
    }

    /// <summary>
    /// Corta el swing si un golpe aturde al duende.
    /// </summary>
    public void InterruptForHit()
    {
        if (!_attacking)
            return;
        CancelAttack();
        motor?.NotifyAttackFinished();
    }

    /// <summary>
    /// Apaga el golpe en curso (hitboxes y flag). El motor llama esto al aturdir.
    /// </summary>
    public void CancelAttack()
    {
        _attacking = false;
        _inRangeSince = -1f;
        SetAllHitboxes(false);
        _hitboxWasActive = false;
    }

    void UpdateHitboxWindow()
    {
        if (!TryGetActiveAttackState(out var stateInfo))
        {
            SetAllHitboxes(false);
            return;
        }

        var startNorm = combatConfig != null ? combatConfig.HitboxStartNormalized : 0.32f;
        var endNorm = combatConfig != null ? combatConfig.HitboxEndNormalized : 0.58f;
        if (endNorm < startNorm)
            endNorm = startNorm;

        var norm = Mathf.Repeat(stateInfo.normalizedTime, 1f);
        var active = stateInfo.normalizedTime < 1f && norm >= startNorm && norm <= endNorm;
        SetAllHitboxes(active);
    }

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

    void SetAllHitboxes(bool active)
    {
        if (active && !_hitboxWasActive)
            CombatSfx.PlayDuendeWhoosh(transform.position + Vector3.up * 0.8f);

        _hitboxWasActive = active;
        for (var i = 0; i < _hitboxes.Count; i++)
        {
            if (_hitboxes[i] != null)
                _hitboxes[i].SetHitboxActive(active);
        }
    }

    void FacePlayer()
    {
        CachePlayer();
        if (_player == null)
            return;
        var look = _player.transform.position - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
    }

    void CachePlayer()
    {
        if (_player == null)
            _player = FindFirstObjectByType<PlayerMotor>();
    }

    void HandleDied()
    {
        CancelAttack();
    }

    static DuendeCombatConfig LoadConfig()
    {
        var loaded = Resources.FindObjectsOfTypeAll<DuendeCombatConfig>();
        for (var i = 0; i < loaded.Length; i++)
        {
            if (loaded[i] != null)
                return loaded[i];
        }

        return null;
    }
}
