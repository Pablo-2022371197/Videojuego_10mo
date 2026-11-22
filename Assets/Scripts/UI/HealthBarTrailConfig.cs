using UnityEngine;

/// <summary>
/// Tiempos y color del rastro blancuzco de las barras de vida.
/// Editar: <c>Assets/Data/HealthBarTrailConfig.asset</c>.
/// Crear: menú Assets → Create → Config → Health Bar Trail.
/// </summary>
[CreateAssetMenu(fileName = "HealthBarTrailConfig", menuName = "Config/Health Bar Trail")]
public sealed class HealthBarTrailConfig : ScriptableObject
{
    public const string DefaultAssetPath = "Assets/Data/HealthBarTrailConfig.asset";
    public const float DefaultHoldSeconds = 0.5f;
    public const float DefaultFadeSeconds = 0.4f;

    static HealthBarTrailConfig _cached;

    /// <summary>Espera en segundos antes de recortar el rastro.</summary>
    [field: SerializeField, Min(0f)] public float HoldSeconds { get; private set; } = DefaultHoldSeconds;

    /// <summary>Duración en segundos del recorte sólido hacia la derecha.</summary>
    [field: SerializeField, Min(0.01f)] public float FadeSeconds { get; private set; } = DefaultFadeSeconds;

    /// <summary>Color del tramo blancuzco (el recorte no baja el alpha).</summary>
    [field: SerializeField] public Color TrailColor { get; private set; } = new Color(0.92f, 0.92f, 0.95f, 1f);

    /// <summary>
    /// Devuelve el asset registrado (el editor lo carga desde Data) o uno ya en memoria.
    /// </summary>
    public static HealthBarTrailConfig LoadDefault()
    {
        if (_cached != null)
            return _cached;

        var loaded = Resources.FindObjectsOfTypeAll<HealthBarTrailConfig>();
        for (var i = 0; i < loaded.Length; i++)
        {
            if (loaded[i] != null)
            {
                _cached = loaded[i];
                return _cached;
            }
        }

        return null;
    }

    /// <summary>
    /// Guarda la instancia cargada. Lo usa el bootstrap de editor.
    /// </summary>
    public static void Register(HealthBarTrailConfig config)
    {
        _cached = config;
    }
}
