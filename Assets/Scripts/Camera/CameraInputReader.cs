using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lee la acción Look (delta del mouse / stick derecho) del mismo asset que el jugador.
/// Vive en Main Camera; no desactiva el mapa Player (eso lo gestiona PlayerInputReader).
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-50)]
public sealed class CameraInputReader : MonoBehaviour
{
    const string PlayerMapName = "Player";
    const string LookActionName = "Look";

    [SerializeField] InputActionAsset inputActions;

    InputAction _lookAction;

    /// <summary>Delta de mirada este frame (mouse o stick derecho).</summary>
    public Vector2 LookInput { get; private set; }

    /// <summary>
    /// Resuelve el asset y busca la acción Look en el mapa Player.
    /// </summary>
    void Awake()
    {
        if (inputActions == null)
            inputActions = InputSystem.actions;

        if (inputActions == null)
            return;

        var map = inputActions.FindActionMap(PlayerMapName, throwIfNotFound: true);
        _lookAction = map.FindAction(LookActionName, throwIfNotFound: true);
    }

    /// <summary>
    /// Activa solo Look. El mapa Player lo habilita el jugador para no apagar Move/Attack.
    /// </summary>
    void OnEnable()
    {
        if (GamePause.IsPaused)
            return;

        _lookAction?.Enable();
    }

    /// <summary>
    /// Desactiva Look al apagar este componente (p. ej. al salir de Play).
    /// </summary>
    void OnDisable()
    {
        _lookAction?.Disable();
    }

    /// <summary>
    /// Copia el valor Vector2 de Look para que ThirdPersonFollowCamera lo use.
    /// </summary>
    void Update()
    {
        if (GamePause.IsPaused)
        {
            LookInput = Vector2.zero;
            return;
        }

        LookInput = _lookAction != null ? _lookAction.ReadValue<Vector2>() : Vector2.zero;
    }
}
