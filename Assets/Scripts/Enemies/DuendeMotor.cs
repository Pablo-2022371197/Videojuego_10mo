using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Chase en NavMesh: el agente mueve, el Animator pinta Idle/Walk/Run/Hit/Death.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
public sealed class DuendeMotor : MonoBehaviour
{
    public const string IdleStateName = "Idle";
    public const string WalkStateName = "Walk";
    public const string RunStateName = "Run";
    public const string HitStateName = "Hit";
    public const string DeathStateName = "Death";

    const float CrossFadeDuration = 0.12f;
    const float RunSpeedThreshold = 2.2f;
    const float MoveSpeedThreshold = 0.08f;
    const float DeathTimeout = 3f;
    const float HomeArrive = 0.45f;

    [SerializeField] float detectRange = 6f;
    [SerializeField] float leashRange = 16f;
    [SerializeField] float stopDistance = 2f;
    [SerializeField] bool holdStill;
    [SerializeField] Animator animator;

    NavMeshAgent _agent;
    PlayerMotor _player;
    Health _health;
    DuendeAttack _attack;
    DuendePool _pool;
    Collider _bodyCollider;
    string _locomotionState = IdleStateName;
    bool _dead;
    bool _pooledLive;
    bool _attackHold;
    Vector3 _homePosition;
    Quaternion _homeRotation;
    bool _homeSet;
    Coroutine _deathRoutine;

    /// <summary>El tutorial lo deja quieto, sin chase ni golpe.</summary>
    public bool HoldStill
    {
        get => holdStill;
        set
        {
            holdStill = value;
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                _agent.isStopped = value;
        }
    }

    /// <summary>True entre Get y Release del pool.</summary>
    public bool IsPooledLive => _pooledLive;

    /// <summary>True mientras el clip Hit aturde: no chase ni golpe.</summary>
    public bool IsStunned => !_dead && IsHitPlaying();

    void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _health = GetComponent<Health>();
        _attack = GetComponent<DuendeAttack>();
        _bodyCollider = GetComponent<CapsuleCollider>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);
        if (animator != null)
            animator.applyRootMotion = false;
        if (_agent != null)
        {
            _agent.stoppingDistance = stopDistance;
            _agent.updateRotation = true;
            _agent.updatePosition = true;
        }

        if (_attack == null)
            _attack = gameObject.AddComponent<DuendeAttack>();
    }

    /// <summary>
    /// Los clips Mixamo traen root motion. Si el Animator la escribe, el
    /// transform se va al origen y se desincroniza de <see cref="NavMeshAgent.nextPosition"/>.
    /// Vacío: el agente es el único escritor de la pose.
    /// </summary>
    void OnAnimatorMove()
    {
    }

    void OnEnable()
    {
        if (_health != null)
        {
            _health.Died += HandleDied;
            _health.Damaged += HandleDamaged;
        }
    }

    void OnDisable()
    {
        if (_health != null)
        {
            _health.Died -= HandleDied;
            _health.Damaged -= HandleDamaged;
        }
    }

    void Update()
    {
        if (GamePause.IsPaused || _dead)
            return;
        if (_agent == null)
            return;
        if (IsStunned || _attackHold || (_attack != null && (_attack.IsAttacking || _attack.IsWindingUp)))
        {
            StopAgent();
            if (_attack != null && _attack.IsWindingUp)
                PlayLocomotion(IdleStateName);
            return;
        }

        if (holdStill)
        {
            StopAgent();
            PlayLocomotion(IdleStateName);
            return;
        }

        if (!_agent.enabled || !_agent.isOnNavMesh)
            return;

        if (_player == null)
            _player = FindFirstObjectByType<PlayerMotor>();
        if (_player == null)
            return;

        var here = _agent.nextPosition;
        var toPlayer = _player.transform.position - here;
        toPlayer.y = 0f;
        var home = _homeSet ? _homePosition : here;
        var toHome = here - home;
        toHome.y = 0f;
        var playerFromHome = _player.transform.position - home;
        playerFromHome.y = 0f;
        var leashSqr = leashRange * leashRange;
        var aggroSqr = detectRange * detectRange;
        var outsideLeash = toHome.sqrMagnitude > leashSqr;
        var playerOutsideLeash = playerFromHome.sqrMagnitude > leashSqr;
        var inAggro = toPlayer.sqrMagnitude <= aggroSqr && !playerOutsideLeash && !outsideLeash;
        if (!inAggro)
        {
            ReturnHome(home, toHome);
            return;
        }

        _agent.isStopped = false;
        _agent.SetDestination(_player.transform.position);
        PlayLocomotion(LocomotionFromAgent());
    }

    public bool HasHome => _homeSet;
    public Vector3 HomePosition => _homePosition;
    public Quaternion HomeRotation => _homeRotation;
    public bool NeedsRespawn => _dead || (_health != null && !_health.IsAlive);

    /// <summary>Devuelve la vida al máximo sin moverlo.</summary>
    public void RefillHealth()
    {
        if (_health != null && _health.IsAlive)
            _health.SetCurrent(_health.MaxHealth);
    }

    /// <summary>
    /// Coloca al duende en el mundo, vida y pose de spawn.
    /// </summary>
    public void PrepareSpawn(DuendePool pool, Vector3 position, Quaternion rotation, int health, bool still)
    {
        _pool = pool;
        _pooledLive = true;
        _dead = false;
        _attackHold = false;
        _homePosition = position;
        _homeRotation = rotation;
        _homeSet = true;
        _player = null;
        if (_deathRoutine != null)
        {
            StopCoroutine(_deathRoutine);
            _deathRoutine = null;
        }

        transform.SetParent(null, true);
        transform.SetPositionAndRotation(position, rotation);
        holdStill = still;
        SetBodyEnabled(true);
        if (animator != null)
        {
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.Rebind();
            animator.Update(0f);
            _locomotionState = string.Empty;
            PlayLocomotion(IdleStateName, force: true);
        }

        if (_health != null)
            _health.ResetTo(health, destroyWhenDead: false);

        _attack?.ResetForPool();
        EnableAgent(position);
        if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            _agent.isStopped = still;
    }

    /// <summary>
    /// Para el agente y deja el cuerpo listo para desactivar.
    /// </summary>
    public void PrepareDespawn()
    {
        _pooledLive = false;
        _dead = false;
        _attackHold = false;
        _homeSet = false;
        holdStill = false;
        _player = null;
        if (_deathRoutine != null)
        {
            StopCoroutine(_deathRoutine);
            _deathRoutine = null;
        }

        _attack?.ResetForPool();
        DisableAgent();
        SetBodyEnabled(false);
        if (animator != null)
        {
            _locomotionState = string.Empty;
            animator.enabled = true;
        }
    }

    /// <summary>El golpe congela el NavMesh para no deslizar pies.</summary>
    public void NotifyAttackStarted()
    {
        _attackHold = true;
        StopAgent();
    }

    /// <summary>Tras el clip Attack, el chase sigue.</summary>
    public void NotifyAttackFinished()
    {
        _attackHold = false;
    }

    void PlayLocomotion(string stateName, bool force = false)
    {
        if (animator == null || string.IsNullOrEmpty(stateName))
            return;
        if (!force && _locomotionState == stateName)
            return;
        if (!force && IsHitPlaying())
            return;

        _locomotionState = stateName;
        animator.CrossFadeInFixedTime(stateName, CrossFadeDuration, 0, 0f);
    }

    string LocomotionFromAgent()
    {
        var speed = _agent.desiredVelocity.magnitude;
        if (speed < MoveSpeedThreshold)
            return IdleStateName;
        if (_agent.remainingDistance <= _agent.stoppingDistance + 0.05f && !_agent.pathPending)
            return IdleStateName;
        return speed >= RunSpeedThreshold ? RunStateName : WalkStateName;
    }

    void StopAgent()
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh)
            return;
        _agent.isStopped = true;
        _agent.velocity = Vector3.zero;
    }

    void EnableAgent(Vector3 position)
    {
        if (_agent == null)
            return;

        transform.position = position;
        _agent.enabled = true;
        var warpTo = position;
        if (!_agent.isOnNavMesh && NavMesh.SamplePosition(position, out var hit, 8f, NavMesh.AllAreas))
            warpTo = hit.position;
        if (_agent.isOnNavMesh)
            _agent.Warp(warpTo);
        else
            transform.position = warpTo;
        _agent.isStopped = false;
    }

    void DisableAgent()
    {
        if (_agent == null)
            return;
        if (_agent.enabled && _agent.isOnNavMesh)
        {
            _agent.isStopped = true;
            _agent.ResetPath();
            _agent.velocity = Vector3.zero;
        }

        _agent.enabled = false;
    }

    void SetBodyEnabled(bool enabled)
    {
        if (_bodyCollider != null)
            _bodyCollider.enabled = enabled;
        var renderers = GetComponentsInChildren<Renderer>(true);
        for (var i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].enabled = enabled;
        }
    }

    bool IsInState(string stateName)
    {
        if (animator == null)
            return false;
        if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(stateName))
            return true;
        return animator.GetCurrentAnimatorStateInfo(0).IsName(stateName);
    }

    bool IsHitPlaying()
    {
        if (animator == null)
            return false;
        if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(HitStateName))
            return true;
        var info = animator.GetCurrentAnimatorStateInfo(0);
        return info.IsName(HitStateName) && info.normalizedTime < 0.9f;
    }

    void ReturnHome(Vector3 home, Vector3 toHome)
    {
        if (toHome.sqrMagnitude <= HomeArrive * HomeArrive)
        {
            StopAgent();
            if (_agent.hasPath)
                _agent.ResetPath();
            if (_homeSet)
                transform.rotation = _homeRotation;
            PlayLocomotion(IdleStateName);
            return;
        }

        _agent.isStopped = false;
        _agent.SetDestination(home);
        PlayLocomotion(LocomotionFromAgent());
    }

    void HandleDamaged()
    {
        CombatSfx.PlayDuendeHurt(transform.position);
        if (_dead)
            return;
        _attack?.InterruptForHit();
        StopAgent();
        PlayLocomotion(HitStateName, force: true);
    }

    void HandleDied()
    {
        if (_dead)
            return;
        _dead = true;
        _attackHold = false;
        CombatSfx.PlayDuendeDeath(transform.position);
        DisableAgent();
        if (_bodyCollider != null)
            _bodyCollider.enabled = false;
        PlayLocomotion(DeathStateName, force: true);
        if (_deathRoutine != null)
            StopCoroutine(_deathRoutine);
        _deathRoutine = StartCoroutine(DeathThenRelease());
    }

    IEnumerator DeathThenRelease()
    {
        var timeout = Time.unscaledTime + DeathTimeout;
        while (Time.unscaledTime < timeout)
        {
            if (animator != null && IsInState(DeathStateName))
            {
                var info = animator.GetCurrentAnimatorStateInfo(0);
                if (info.normalizedTime >= 0.95f)
                    break;
            }

            yield return null;
        }

        _deathRoutine = null;
        if (_pool != null)
            _pool.Release(this);
        else
            DuendePool.ReleaseOrDestroy(this);
    }
}
