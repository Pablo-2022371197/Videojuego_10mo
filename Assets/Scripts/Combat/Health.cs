using UnityEngine;

/// <summary>
/// Vida simple para objetivos (p. ej. TargetTest). Al llegar a 0 destruye el GameObject.
/// </summary>
[DisallowMultipleComponent]
public sealed class Health : MonoBehaviour
{
    [SerializeField, Min(1)] int maxHealth = 100;

    int _current;

    /// <summary>Vida actual.</summary>
    public int Current => _current;

    /// <summary>Vida máxima.</summary>
    public int MaxHealth => maxHealth;

    /// <summary>0–1 para UI.</summary>
    public float Normalized => maxHealth > 0 ? (float)_current / maxHealth : 0f;

    /// <summary>True si aún puede recibir daño.</summary>
    public bool IsAlive => _current > 0;

    /// <summary>
    /// Inicializa vida al máximo.
    /// </summary>
    void Awake()
    {
        _current = maxHealth;
    }

    /// <summary>
    /// Resta vida; a 0 suelta lock-on y destruye este objeto.
    /// </summary>
    public void TakeDamage(int amount)
    {
        if (!IsAlive || amount <= 0)
            return;

        _current = Mathf.Max(0, _current - amount);
        if (_current > 0)
            return;

        var lockTarget = GetComponent<LockOnTarget>();
        if (lockTarget != null)
        {
            var player = GameObject.Find("Archangel");
            if (player != null)
            {
                var lockOn = player.GetComponent<PlayerLockOn>();
                if (lockOn != null && lockOn.CurrentTarget == lockTarget)
                    lockOn.ReleaseLock();
            }
        }

        Destroy(gameObject);
    }
}
