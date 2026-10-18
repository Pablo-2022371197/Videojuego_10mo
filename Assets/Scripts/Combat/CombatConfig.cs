using UnityEngine;

/// <summary>
/// Daño y ventanas de hitbox para ataques cuerpo a cuerpo.
/// Crear: menú Assets → Create → Config → Combat.
/// 
/// !!!!!!!! IMPORTANTE !!!!!!!!}
/// No modificar las duraciones, ya que los frames están medidos con la animación.
/// 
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
    public float HitboxStartNormalized { get; private set; } = 0.29f;

    /// <summary>Fin de la ventana de daño en el clip (0–1).</summary>
    public float HitboxEndNormalized { get; private set; } = 0.34f;
}
