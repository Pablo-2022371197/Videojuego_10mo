using UnityEngine;

/// <summary>
/// Reacciona a la muerte del Arcángel: reproduce <c>archangel_die</c> y deja el cuerpo en el último frame.
/// El movimiento y los ataques se cortan leyendo <see cref="Health.IsAlive"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Health))]
[RequireComponent(typeof(Animator))]
public sealed class PlayerDeath : MonoBehaviour
{
    const string DieStateName = "archangel_die";
    const float CrossFadeDuration = 0.15f;

    [SerializeField] Health health;
    [SerializeField] Animator animator;
    [SerializeField] Rigidbody body;

    /// <summary>True tras el primer <see cref="Health.Died"/>.</summary>
    public bool IsDead { get; private set; }

    /// <summary>True mientras la muerte se reproduce al revés y el ángel se levanta.</summary>
    public bool IsRising { get; private set; }

    float _riseUntil;

    /// <summary>
    /// Cachea Health, Animator y Rigidbody del mismo GameObject.
    /// </summary>
    void Awake()
    {
        if (health == null)
            health = GetComponent<Health>();
        if (animator == null)
            animator = GetComponent<Animator>();
        if (body == null)
            body = GetComponent<Rigidbody>();
    }

    /// <summary>
    /// Crea la barra de vida del jugador y se suscribe a la muerte.
    /// </summary>
    void OnEnable()
    {
        if (health != null)
            health.Died += HandleDied;
    }

    /// <summary>
    /// Quita la suscripción para no filtrar el evento.
    /// </summary>
    void OnDisable()
    {
        if (health != null)
            health.Died -= HandleDied;
    }

    /// <summary>
    /// Asegura el HUD del jugador sin referencias entre escenas.
    /// </summary>
    void Start()
    {
        if (gameObject.scene.name == "MainMenu")
            return;

        PlayerHealthBarView.EnsureInScene(health);
        GamePause.EnsureInScene();
    }

    /// <summary>
    /// CrossFade a die y corta velocidad horizontal.
    /// </summary>
    void HandleDied()
    {
        IsDead = true;
        CombatSfx.PlayPlayerDeath(transform.position);

        if (body != null)
        {
            var velocity = body.linearVelocity;
            velocity.x = 0f;
            velocity.z = 0f;
            body.linearVelocity = velocity;
        }

        if (animator != null)
            animator.CrossFadeInFixedTime(DieStateName, CrossFadeDuration, 0, 0f);

        GameOverView.Present();
    }

    void Update()
    {
        if (!IsRising || animator == null)
            return;

        var info = animator.GetCurrentAnimatorStateInfo(0);
        var finished = Time.unscaledTime >= _riseUntil
            || (info.IsName(DieStateName) && info.normalizedTime <= 0.08f);
        if (!finished)
            return;

        IsRising = false;
        animator.speed = 1f;
        animator.CrossFadeInFixedTime("archangel_stand", 0.2f, 0, 0f);
    }

    /// <summary>
    /// Al empezar la pelea: la muerte al revés, de rodillas hasta ponerse de pie.
    /// </summary>
    public void PlayRiseFromKnees()
    {
        if (animator == null || IsDead)
            return;

        IsRising = true;
        _riseUntil = Time.unscaledTime + 3.5f;
        animator.applyRootMotion = false;
        animator.speed = -1f;
        animator.Play(DieStateName, 0, 0.98f);
        animator.Update(0f);
    }

    /// <summary>
    /// Revancha en el mismo mapa: vida llena, pose de pie y el spawn de inicio.
    /// </summary>
    public void ReviveAtSpawn()
    {
        IsDead = false;
        if (health != null)
            health.SetCurrent(health.MaxHealth);

        var attack = GetComponent<PlayerAttack>();
        if (attack != null)
            attack.InterruptForHit();
        var dodge = GetComponent<PlayerDodge>();
        if (dodge != null)
            dodge.InterruptForHit();

        if (body != null && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        VolcanPlayerSpawn.TryPlacePlayerAtMarker(gameObject);

        if (animator != null)
        {
            animator.CrossFadeInFixedTime("archangel_stand", 0.05f, 0, 0f);
            animator.Update(0f);
        }

        var lockOn = GetComponent<PlayerLockOn>();
        if (lockOn != null)
            lockOn.ReleaseLock();

        var cam = FindFirstObjectByType<ThirdPersonFollowCamera>();
        if (cam != null)
            cam.SnapBehindTarget();
    }
}
