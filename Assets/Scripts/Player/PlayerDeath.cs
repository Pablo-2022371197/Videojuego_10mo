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
}
