using UnityEngine;

/// <summary>
/// Marca un enemigo u objeto como objetivo de lock-on. Expone el punto al que apunta cámara y retícula.
/// </summary>
[DisallowMultipleComponent]
public sealed class LockOnTarget : MonoBehaviour
{
    [Tooltip("Altura del anillo sobre los pies del objeto (aprox. pecho).")]
    [SerializeField, Min(0f)] float aimHeight = 0f;

    /// <summary>Punto en mundo donde se dibuja el círculo y hacia donde mira el jugador.</summary>
    public Vector3 AimWorldPoint => transform.position + Vector3.up * aimHeight;

    /// <summary>Health en este objeto o en un padre (el duende la tiene en la raíz).</summary>
    public Health OwnerHealth
    {
        get
        {
            var health = GetComponent<Health>();
            return health != null ? health : GetComponentInParent<Health>();
        }
    }
}
