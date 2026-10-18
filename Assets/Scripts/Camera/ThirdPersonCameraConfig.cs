using UnityEngine;

/// <summary>
/// Datos de la cámara orbital (solo lectura en runtime).
/// Crear: menú Assets → Create → Config → Third Person Camera.
/// </summary>
[CreateAssetMenu(fileName = "ThirdPersonCameraConfig", menuName = "Config/Third Person Camera")]
public sealed class ThirdPersonCameraConfig : ScriptableObject
{
    /// <summary>Distancia en metros entre el pivote del jugador y la cámara.</summary>
    [field: SerializeField, Min(0.5f)] public float FollowDistance { get; private set; } = 2f;

    /// <summary>Altura del punto al que mira (aprox. pecho), relativa a los pies.</summary>
    [field: SerializeField, Min(0f)] public float PivotHeight { get; private set; } = 1.5f;

    /// <summary>Multiplicador del delta del mouse / stick para orbitar.</summary>
    [field: SerializeField, Min(0.001f)] public float LookSensitivity { get; private set; } = 0.15f;

    /// <summary>Límite inferior de pitch (mirar hacia arriba / suelo).</summary>
    [field: SerializeField, Range(-89f, 0f)] public float MinPitch { get; private set; } = -35f;

    /// <summary>Límite superior de pitch (mirar hacia abajo / cielo).</summary>
    [field: SerializeField, Range(0f, 89f)] public float MaxPitch { get; private set; } = 70f;

    /// <summary>Si es true, en Play el cursor se oculta y se bloquea para orbitar.</summary>
    [field: SerializeField] public bool LockCursorOnPlay { get; private set; } = true;
}
