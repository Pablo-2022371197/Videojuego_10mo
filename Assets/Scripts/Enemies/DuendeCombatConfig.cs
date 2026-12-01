using UnityEngine;

/// <summary>
/// Daño, rango y ventana de hitbox del golpe de botella del duende.
/// </summary>
[CreateAssetMenu(fileName = "DuendeCombatConfig", menuName = "Config/Duende Combat")]
public sealed class DuendeCombatConfig : ScriptableObject
{
    public const string DefaultAssetPath = "Assets/Data/DuendeCombatConfig.asset";

    [SerializeField, Min(1)] int damage = 15;
    [SerializeField, Min(0.5f)] float attackRange = 2.2f;
    [SerializeField, Min(0f)] float cooldownSeconds = 1.1f;
    [SerializeField, Min(0f)] float windupSeconds = 1f;
    [SerializeField, Range(0f, 1f)] float hitboxStartNormalized = 0.32f;
    [SerializeField, Range(0f, 1f)] float hitboxEndNormalized = 0.58f;

    /// <summary>Daño por impacto de botella.</summary>
    public int Damage => damage;

    /// <summary>Distancia XZ para poder golpear.</summary>
    public float AttackRange => attackRange;

    /// <summary>Espera tras terminar el clip de Attack.</summary>
    public float CooldownSeconds => cooldownSeconds;

    /// <summary>Espera en rango, mirando al jugador, antes de CrossFadear Attack.</summary>
    public float WindupSeconds => windupSeconds;

    /// <summary>Inicio de la ventana de daño (0–1 del clip Attack).</summary>
    public float HitboxStartNormalized => hitboxStartNormalized;

    /// <summary>Fin de la ventana de daño (0–1 del clip Attack).</summary>
    public float HitboxEndNormalized => hitboxEndNormalized;
}
