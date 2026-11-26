using UnityEngine;

/// <summary>
/// Daño, rango, cooldown y ventana de hitbox del jefe. No reutiliza <see cref="CombatConfig"/> del Arcángel.
/// Crear: menú Assets → Create → Config → Boss Combat.
/// </summary>
[CreateAssetMenu(fileName = "BossCombatConfig", menuName = "Config/Boss Combat")]
public sealed class BossCombatConfig : ScriptableObject
{
    /// <summary>Daño por impacto de espada al jugador.</summary>
    [field: SerializeField, Min(1)] public int Damage { get; private set; } = 18;

    /// <summary>Distancia horizontal (XZ) para empezar un golpe.</summary>
    [field: SerializeField, Min(0.5f)] public float AttackRange { get; private set; } = 4f;

    /// <summary>Segundos de espera tras terminar el clip de ataque.</summary>
    [field: SerializeField, Min(0f)] public float CooldownSeconds { get; private set; } = 1f;

    /// <summary>
    /// Inicio de la ventana de daño en el clip (0 = primer frame, 1 = último).
    /// Valor de partida; afinar con F3 y velocidad x0.25.
    /// </summary>
    [field: SerializeField, Range(0f, 1f)] public float HitboxStartNormalized { get; private set; } = 0.25f;

    /// <summary>Fin de la ventana de daño en el clip (0–1).</summary>
    [field: SerializeField, Range(0f, 1f)] public float HitboxEndNormalized { get; private set; } = 0.65f;
}
