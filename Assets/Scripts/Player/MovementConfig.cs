using UnityEngine;

/// <summary>
/// Datos de movimiento (solo lectura en runtime). Varios personajes pueden compartir o tener su propio asset.
/// Crear: menú Assets → Create → Config → Movement.
/// </summary>
[CreateAssetMenu(fileName = "MovementConfig", menuName = "Config/Movement")]
public sealed class MovementConfig : ScriptableObject
{
    /// <summary>Velocidad horizontal en metros/segundo.</summary>
    [field: SerializeField, Min(0f)] public float MoveSpeed { get; private set; } = 5f;

    /// <summary>
    /// Multiplicador de velocidad horizontal al deslizar contra una pared
    /// (0 = quieto, 1 = igual que al aire libre).
    /// </summary>
    [field: SerializeField, Min(0f)] public float MoveSpeedAgainstWall { get; private set; } = 0.5f;

    /// <summary>Qué tan rápido gira el personaje hacia la dirección de movimiento.</summary>
    [field: SerializeField, Min(0f)] public float RotationSpeed { get; private set; } = 12f;
}
