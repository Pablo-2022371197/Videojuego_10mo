using UnityEngine;

/// <summary>
/// Marcador de spawn para el mapa. El dueño del nivel coloca empties; jugador/jefe no editan esta escena.
/// </summary>
[DisallowMultipleComponent]
public sealed class SpawnPoint : MonoBehaviour
{
    public enum Kind
    {
        Player,
        Boss
    }

    [SerializeField] Kind kind = Kind.Player;

    /// <summary>Qué tipo de entidad debe nacer aquí.</summary>
    public Kind SpawnKind => kind;
}
