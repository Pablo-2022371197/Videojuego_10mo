using UnityEngine;

/// <summary>
/// Daño y ventanas de hitbox para ataques cuerpo a cuerpo.
/// Crear: menú Assets → Create → Config → Combat.
/// El segundo golpe (<c>archangel_attack01</c>) cierra tres frames más tarde en <see cref="PlayerAttack"/>.
/// </summary>
[CreateAssetMenu(fileName = "CombatConfig", menuName = "Config/Combat")]
public sealed class CombatConfig : ScriptableObject
{
    /// <summary>Daño por impacto de espada.</summary>
    [field: SerializeField, Min(1)] public int Damage { get; private set; } = 18;

    /// <summary>
    /// Inicio de la ventana de daño en el clip (0 = primer frame importado, 1 = último).
    /// Sigue el recorte Start/End del FBX.
    /// </summary>
    [field: SerializeField, Range(0f, 1f)] public float HitboxStartNormalized { get; private set; } = 0.29f;

    /// <summary>Fin de la ventana de daño en el clip (0–1). Attack01 suma tres frames extra en runtime.</summary>
    [field: SerializeField, Range(0f, 1f)] public float HitboxEndNormalized { get; private set; } = 0.34f;
}
