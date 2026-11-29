using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lee el asset <c>InputSystem_Actions</c> (mapa Player) y expone intención de juego
/// (mover, atacar, dodge, cura) sin atar teclas en el resto de scripts.
/// Corre antes que <see cref="PlayerMotor"/> y <see cref="PlayerAttack"/> (execution order -50).
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-50)]
public sealed class PlayerInputReader : MonoBehaviour
{
    const string PlayerMapName = "Player";
    const string MoveActionName = "Move";
    const string AttackActionName = "Attack";
    const string LockOnActionName = "LockOn";
    const string DodgeActionName = "Dodge";
    const string HealActionName = "Heal";

    [Tooltip("Si está vacío, usa Project Settings > Input System Package > Project-wide Actions.")]
    [SerializeField] InputActionAsset inputActions;

    InputActionMap _playerMap;
    InputAction _moveAction;
    InputAction _attackAction;
    InputAction _lockOnAction;
    InputAction _dodgeAction;
    InputAction _healAction;

    /// <summary>Dirección WASD / stick (plano XZ).</summary>
    public Vector2 MoveInput { get; private set; }

    /// <summary>True solo el frame en que se pulsó Attack (click izquierdo por defecto).</summary>
    public bool AttackPressedThisFrame { get; private set; }

    /// <summary>True mientras Attack sigue pulsado.</summary>
    public bool AttackHeld { get; private set; }

    /// <summary>True solo el frame en que se pulsó LockOn (Q / click stick derecho).</summary>
    public bool LockOnPressedThisFrame { get; private set; }

    /// <summary>True solo el frame en que se pulsó Dodge (Shift / B en mando).</summary>
    public bool DodgePressedThisFrame { get; private set; }

    /// <summary>True solo el frame en que se pulsó Heal (R / D-pad arriba).</summary>
    public bool HealPressedThisFrame { get; private set; }

    /// <summary>
    /// Resuelve el asset de acciones y busca Move y Attack en el mapa Player.
    /// </summary>
    void Awake()
    {
        if (inputActions == null)
            inputActions = InputSystem.actions;

        if (inputActions == null)
            return;

        _playerMap = inputActions.FindActionMap(PlayerMapName, throwIfNotFound: true);
        _moveAction = _playerMap.FindAction(MoveActionName, throwIfNotFound: true);
        _attackAction = _playerMap.FindAction(AttackActionName, throwIfNotFound: true);
        _lockOnAction = _playerMap.FindAction(LockOnActionName, throwIfNotFound: false);
        _dodgeAction = _playerMap.FindAction(DodgeActionName, throwIfNotFound: false);
        _healAction = _playerMap.FindAction(HealActionName, throwIfNotFound: false);
    }

    /// <summary>
    /// En el volcán abre el tutorial. En el menú no, porque ahí el ángel es solo el retrato.
    /// </summary>
    void Start()
    {
        if (gameObject.scene.name == "MainMenu")
            return;

        CombatTutorial.Ensure(this);
    }

    /// <summary>
    /// Activa el mapa Player. No se desactiva en OnDisable porque es el asset
    /// project-wide: Disable() apagaría Move/Attack para todo el juego.
    /// </summary>
    void OnEnable()
    {
        if (GamePause.IsPaused)
            return;

        _playerMap?.Enable();
        _moveAction?.Enable();
        _attackAction?.Enable();
        _lockOnAction?.Enable();
        _dodgeAction?.Enable();
        _healAction?.Enable();
    }

    /// <summary>
    /// Actualiza MoveInput, AttackPressedThisFrame y AttackHeld para el resto de scripts.
    /// </summary>
    void Update()
    {
        if (GamePause.IsPaused)
        {
            MoveInput = Vector2.zero;
            AttackPressedThisFrame = false;
            AttackHeld = false;
            LockOnPressedThisFrame = false;
            DodgePressedThisFrame = false;
            HealPressedThisFrame = false;
            return;
        }

        MoveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
        AttackPressedThisFrame = _attackAction != null && _attackAction.WasPressedThisFrame();
        AttackHeld = _attackAction != null && _attackAction.IsPressed();
        LockOnPressedThisFrame = _lockOnAction != null && _lockOnAction.WasPressedThisFrame();
        DodgePressedThisFrame = _dodgeAction != null && _dodgeAction.WasPressedThisFrame();
        HealPressedThisFrame = _healAction != null && _healAction.WasPressedThisFrame();
    }
}
