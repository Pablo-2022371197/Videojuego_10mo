using UnityEngine;

/// <summary>
/// Zona en el suelo: 10 de daño al entrar y cada segundo mientras el jugador permanece dentro.
/// No afecta al dummy ni a otros <see cref="Health"/>.
/// </summary>
[DisallowMultipleComponent]
public sealed class DamageZone : MonoBehaviour
{
    [SerializeField, Min(1)] int damagePerTick = 10;
    [SerializeField, Min(0.05f)] float intervalSeconds = 1f;

    Health _inside;
    float _timer;

    /// <summary>
    /// Aplica color rojo unlit al renderer y deja el collider como trigger alto.
    /// </summary>
    void Awake()
    {
        ApplyVisual();
        ConfigureTrigger();
    }

    /// <summary>
    /// Primer tick de daño al entrar el jugador.
    /// </summary>
    void OnTriggerEnter(Collider other)
    {
        if (!TryGetPlayerHealth(other, out var health))
            return;

        _inside = health;
        _timer = 0f;
        if (health.IsAlive)
            health.TakeDamage(damagePerTick);
    }

    /// <summary>
    /// Por si Enter se perdió (ya estaba solapado al activar).
    /// </summary>
    void OnTriggerStay(Collider other)
    {
        if (_inside != null)
            return;

        if (TryGetPlayerHealth(other, out var health))
        {
            _inside = health;
            _timer = 0f;
            if (health.IsAlive)
                health.TakeDamage(damagePerTick);
        }
    }

    /// <summary>
    /// Deja de tickear al salir el jugador.
    /// </summary>
    void OnTriggerExit(Collider other)
    {
        if (!TryGetPlayerHealth(other, out var health))
            return;

        if (_inside == health)
            _inside = null;
    }

    /// <summary>
    /// Ticks siguientes cada <see cref="intervalSeconds"/>.
    /// </summary>
    void Update()
    {
        if (_inside == null || !_inside.IsAlive)
            return;

        _timer += Time.deltaTime;
        if (_timer < intervalSeconds)
            return;

        _timer = 0f;
        _inside.TakeDamage(damagePerTick);
    }

    static bool TryGetPlayerHealth(Collider other, out Health health)
    {
        health = null;
        if (other == null)
            return false;

        var motor = other.GetComponentInParent<PlayerMotor>();
        if (motor == null)
            return false;

        health = motor.GetComponent<Health>();
        return health != null;
    }

    void ApplyVisual()
    {
        var renderer = GetComponent<MeshRenderer>();
        if (renderer == null)
            renderer = GetComponentInChildren<MeshRenderer>();
        if (renderer == null)
            return;

        renderer.sharedMaterial = RuntimeUnlit.Create(new Color(0.85f, 0.08f, 0.08f, 1f), transparent: false);
    }

    void ConfigureTrigger()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null)
            box = gameObject.AddComponent<BoxCollider>();

        box.isTrigger = true;

        var lossy = transform.lossyScale;
        var worldHeight = 2f;
        var localHeight = lossy.y > 0.0001f ? worldHeight / lossy.y : worldHeight;
        var localCenterY = localHeight * 0.5f;
        box.size = new Vector3(1f, localHeight, 1f);
        box.center = new Vector3(0f, localCenterY, 0f);
    }
}
