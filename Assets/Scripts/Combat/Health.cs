using System;
using UnityEngine;

/// <summary>
/// Vida para jugador y enemigos. Al llegar a 0 dispara <see cref="Died"/>;
/// solo destruye el GameObject si <see cref="destroyOnDeath"/> está activo (dummy y jefe).
/// </summary>
[DisallowMultipleComponent]
public sealed class Health : MonoBehaviour
{
    [SerializeField, Min(1)] int maxHealth = 100;
    [SerializeField] bool destroyOnDeath = true;

    int _current;

    /// <summary>Vida actual.</summary>
    public int Current => _current;

    /// <summary>Vida máxima.</summary>
    public int MaxHealth => maxHealth;

    /// <summary>0–1 para UI.</summary>
    public float Normalized => maxHealth > 0 ? (float)_current / maxHealth : 0f;

    /// <summary>True si aún puede recibir daño o cura.</summary>
    public bool IsAlive => _current > 0;

    /// <summary>Se dispara tras cada cambio de vida (daño o cura).</summary>
    public event Action Changed;

    /// <summary>Se dispara al recibir daño si sigue vivo (no en el golpe letal).</summary>
    public event Action Damaged;

    /// <summary>Se dispara una vez al llegar a 0, antes de destruir si aplica.</summary>
    public event Action Died;

    /// <summary>
    /// Inicializa vida al máximo.
    /// </summary>
    void Awake()
    {
        _current = maxHealth;
    }

    /// <summary>
    /// Deja la vida en un valor concreto, sin animación de golpe. La usa el tutorial.
    /// </summary>
    public void SetCurrent(int value)
    {
        if (maxHealth <= 0)
            return;

        _current = Mathf.Clamp(value, 1, maxHealth);
        Changed?.Invoke();
    }

    /// <summary>
    /// Fija la vida máxima y la actual. El duende del tutorial queda en 1 y se destruye al morir.
    /// </summary>
    public void ResetTo(int amount, bool destroyWhenDead)
    {
        maxHealth = Mathf.Max(1, amount);
        _current = maxHealth;
        destroyOnDeath = destroyWhenDead;
        Changed?.Invoke();
    }

    /// <summary>
    /// Resta vida. A 0 suelta lock-on si este objeto es objetivo, dispara <see cref="Died"/>
    /// y destruye el GameObject solo si <see cref="destroyOnDeath"/>.
    /// </summary>
    public void TakeDamage(int amount)
    {
        if (!IsAlive || amount <= 0)
            return;

        _current = Mathf.Max(0, _current - amount);
        Changed?.Invoke();
        if (_current > 0)
        {
            Damaged?.Invoke();
            return;
        }

        ReleaseLockOnIfTarget();
        Died?.Invoke();

        if (destroyOnDeath)
            Destroy(gameObject);
    }

    /// <summary>
    /// Suma vida hasta el máximo. No hace nada si está muerto (no revive).
    /// </summary>
    public void Heal(int amount)
    {
        if (!IsAlive || amount <= 0)
            return;

        var next = Mathf.Min(maxHealth, _current + amount);
        if (next == _current)
            return;

        _current = next;
        Changed?.Invoke();
    }

    /// <summary>
    /// Si este objeto es el lock-on actual del Arcángel, lo suelta.
    /// </summary>
    void ReleaseLockOnIfTarget()
    {
        var lockTarget = GetComponentInChildren<LockOnTarget>();
        if (lockTarget == null)
            return;

        var player = GameObject.Find("Archangel");
        if (player == null)
            return;

        var lockOn = player.GetComponent<PlayerLockOn>();
        if (lockOn != null && lockOn.CurrentTarget == lockTarget)
            lockOn.ReleaseLock();
    }
}
