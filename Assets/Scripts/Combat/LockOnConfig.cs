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

    /// <summary>Distancia horizontal para mostrar la barra de vida del jefe. El lock sigue usando MaxDistance.</summary>
    [field: SerializeField, Min(0f)] public float BossHealthBarDistance { get; private set; } = 20f;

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

    /// <summary>
    /// Recorrido de mouse (px) de un flick marcado para cambiar de objetivo.
    /// Movimientos suaves por debajo no cuentan.
    /// </summary>
    [field: SerializeField, Min(1f)] public float SwitchMouseLookThreshold { get; private set; } = 120f;

    /// <summary>Deflexión del stick derecho para un flick de cambio de objetivo.</summary>
    [field: SerializeField, Range(0.1f, 1f)] public float SwitchStickLookThreshold { get; private set; } = 0.45f;

    /// <summary>Hay que volver bajo este valor (stick) antes del siguiente salto.</summary>
    [field: SerializeField, Range(0.05f, 0.4f)] public float SwitchLookDeadzone { get; private set; } = 0.2f;

    /// <summary>Segundos mínimos entre dos cambios de objetivo.</summary>
    [field: SerializeField, Min(0f)] public float SwitchCooldownSeconds { get; private set; } = 0.2f;

    /// <summary>
    /// Metros extra (vs el lock actual) que duplican el umbral de flick.
    /// Más bajo = el lejano en la misma dirección pide un gesto más marcado.
    /// </summary>
    [field: SerializeField, Min(1f)] public float SwitchFarTargetExtraMeters { get; private set; } = 3f;

    /// <summary>Tope del multiplicador de umbral hacia un objetivo más lejano.</summary>
    [field: SerializeField, Min(1f)] public float SwitchFarTargetMaxMultiplier { get; private set; } = 3.5f;

    /// <summary>
    /// Separación mínima en pantalla (px) para saltar a otro objetivo.
    /// Sube si el candidato está más lejos; evita quitar el lock a uno cercano alineado.
    /// </summary>
    [field: SerializeField, Min(8f)] public float SwitchMinScreenPixels { get; private set; } = 80f;

    /// <summary>
    /// Alineación mínima del flick con el offset en pantalla (0–1, 1 = misma dirección).
    /// El lejano exige un cono más estrecho.
    /// </summary>
    [field: SerializeField, Range(0.1f, 0.9f)] public float SwitchAlignmentMin { get; private set; } = 0.4f;

    /// <summary>Distancia XZ para mostrar la barra overhead de un enemigo no-jefe.</summary>
    [field: SerializeField, Min(0.5f)] public float OverheadHealthDistance { get; private set; } = 5f;

    /// <summary>Metros por encima del punto de lock para la barra overhead.</summary>
    [field: SerializeField, Min(0f)] public float OverheadBarWorldOffset { get; private set; } = 0.55f;

    /// <summary>Duración del fade in/out de barras overhead (no jefe).</summary>
    [field: SerializeField, Min(0.05f)] public float OverheadBarFadeSeconds { get; private set; } = 0.25f;

    /// <summary>Duración del despliegue centro→lados de la barra de jefe.</summary>
    [field: SerializeField, Min(0.05f)] public float BossBarRevealSeconds { get; private set; } = 0.35f;
}
