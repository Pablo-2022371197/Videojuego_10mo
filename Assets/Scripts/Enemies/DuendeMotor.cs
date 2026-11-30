using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Chase simple en NavMesh: persigue al jugador en rango y se detiene a ~2 m. Sin daño.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
public sealed class DuendeMotor : MonoBehaviour
{
    [SerializeField] float detectRange = 12f;
    [SerializeField] float stopDistance = 2f;
    [SerializeField] bool holdStill;
    [SerializeField] Animator animator;

    NavMeshAgent _agent;
    PlayerMotor _player;
    Health _health;

    public bool HoldStill
    {
        get => holdStill;
        set
        {
            holdStill = value;
            if (_agent != null)
                _agent.isStopped = value;
        }
    }

    void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _health = GetComponent<Health>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);
        if (_agent != null)
        {
            _agent.stoppingDistance = stopDistance;
            _agent.updateRotation = true;
        }
    }

    void OnEnable()
    {
        if (_health != null)
            _health.Died += HandleDied;
    }

    void OnDisable()
    {
        if (_health != null)
            _health.Died -= HandleDied;
    }

    void Update()
    {
        if (_agent == null || !_agent.isOnNavMesh || holdStill)
            return;
        if (_health != null && !_health.IsAlive)
            return;

        if (_player == null)
            _player = FindFirstObjectByType<PlayerMotor>();
        if (_player == null)
            return;

        var toPlayer = _player.transform.position - transform.position;
        toPlayer.y = 0f;
        var inRange = toPlayer.sqrMagnitude <= detectRange * detectRange;
        if (!inRange)
        {
            _agent.isStopped = true;
            _agent.ResetPath();
            SetWalk(false);
            return;
        }

        _agent.isStopped = false;
        _agent.SetDestination(_player.transform.position);
        SetWalk(_agent.velocity.sqrMagnitude > 0.05f);
    }

    void SetWalk(bool walking)
    {
        if (animator == null)
            return;
        if (animator.speed < 0.01f)
            animator.speed = 1f;
    }

    void HandleDied()
    {
        CombatSfx.PlayDuendeDeath(transform.position);
        if (_agent != null && _agent.isOnNavMesh)
            _agent.isStopped = true;
    }
}
