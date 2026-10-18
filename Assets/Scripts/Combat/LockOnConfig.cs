using UnityEngine;

/// <summary>
/// Datos de lock-on (solo lectura en runtime).
/// Crear: menú Assets → Create → Config → Lock-On.
/// </summary>
[CreateAssetMenu(fileName = "LockOnConfig", menuName = "Config/Lock-On")]
public sealed class LockOnConfig : ScriptableObject
{
    /// <summary>Distancia horizontal máxima para fijar objetivo.</summary>
    [field: SerializeField, Min(0f)] public float MaxDistance { get; private set; } = 15f;

    /// <summary>Distancia horizontal a la que se suelta el lock automáticamente.</summary>
    [field: SerializeField, Min(0f)] public float BreakDistance { get; private set; } = 18f;

    /// <summary>Reservado; no usado en lock souls (cámara siempre al objetivo).</summary>
    [field: SerializeField, Range(0f, 180f)] public float MaxAngleFromCameraForward { get; private set; } = 70f;

    /// <summary>Suavizado de yaw de cámara en lock (mayor = más rápido).</summary>
    [field: SerializeField, Min(0f)] public float YawSmoothSpeed { get; private set; } = 10f;

    /// <summary>Suavizado de pitch de cámara en lock.</summary>
    [field: SerializeField, Min(0f)] public float PitchSmoothSpeed { get; private set; } = 10f;

    /// <summary>
    /// Altura en pantalla del objetivo fijado (0 = borde inferior, 1 = superior). 0.6 ≈ a 3/5 del alto.
    /// </summary>
    [field: SerializeField, Range(0.1f, 0.9f)] public float ScreenAnchorNormalizedY { get; private set; } = 0.6f;

    /// <summary>Reservado; no usado en lock souls.</summary>
    [field: SerializeField, Min(0)] public int BreakAngleGraceFrames { get; private set; } = 8;
}
