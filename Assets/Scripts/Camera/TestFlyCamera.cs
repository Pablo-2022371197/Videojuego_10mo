using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Cámara libre para mapa/jefes. Lee teclado y mouse directo (no depende del mapa Player).
/// WASD en XZ según la mirada; E/Q altura. Si hay cámara del Arcángel, se apaga.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class TestFlyCamera : MonoBehaviour
{
    [Header("Move")]
    [SerializeField, Min(0.1f)] float moveSpeed = 12f;
    [SerializeField, Min(0.1f)] float fastMoveMultiplier = 2.5f;

    [Header("Look")]
    [SerializeField, Min(0.001f)] float lookSensitivity = 0.15f;
    [SerializeField, Range(-89f, 0f)] float minPitch = -80f;
    [SerializeField, Range(0f, 89f)] float maxPitch = 80f;
    [SerializeField] bool lockCursorOnPlay = true;

    Camera _camera;
    AudioListener _listener;
    float _yaw;
    float _pitch;

    /// <summary>
    /// Cachea cámara y orientación; cede el puesto si el jugador ya tiene follow cam.
    /// </summary>
    void Awake()
    {
        _camera = GetComponent<Camera>();
        _listener = GetComponent<AudioListener>();

        if (TryYieldToPlayer())
            return;

        var euler = transform.eulerAngles;
        _yaw = euler.y;
        _pitch = euler.x > 180f ? euler.x - 360f : euler.x;
        gameObject.tag = "MainCamera";
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (FindFirstObjectByType<ThirdPersonFollowCamera>() == null)
            SetCursorLocked(false);
    }

    void Start()
    {
        if (enabled)
            SetCursorLocked(lockCursorOnPlay);
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryYieldToPlayer();
    }

    /// <summary>
    /// Clic en Game captura el mouse; Escape lo suelta. Luego mira y mueve.
    /// </summary>
    void Update()
    {
        if (TryYieldToPlayer())
            return;

        HandleCursorCapture();
        ApplyLook();
        ApplyMove();
    }

    void HandleCursorCapture()
    {
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;

        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            SetCursorLocked(false);
            return;
        }

        if (!lockCursorOnPlay || mouse == null)
            return;

        if (mouse.leftButton.wasPressedThisFrame)
            SetCursorLocked(true);
    }

    void ApplyLook()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        var mouse = Mouse.current;
        if (mouse == null)
            return;

        var look = mouse.delta.ReadValue();
        if (look.sqrMagnitude < 0.0001f)
            return;

        _yaw += look.x * lookSensitivity;
        _pitch -= look.y * lookSensitivity;
        _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
        transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
    }

    void ApplyMove()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        var x = 0f;
        var z = 0f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
            x -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
            x += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
            z -= 1f;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
            z += 1f;

        var speed = moveSpeed;
        if (keyboard.leftShiftKey.isPressed)
            speed *= fastMoveMultiplier;

        // Adelante sigue la mirada (incluye Y si miras arriba o abajo). Strafe solo en XZ.
        var forward = transform.forward;
        var right = transform.right;
        right.y = 0f;
        if (right.sqrMagnitude > 0.0001f)
            right.Normalize();

        var delta = (forward * z + right * x) * speed * Time.deltaTime;

        if (keyboard.eKey.isPressed || keyboard.spaceKey.isPressed)
            delta += Vector3.up * speed * Time.deltaTime;
        if (keyboard.qKey.isPressed || keyboard.leftCtrlKey.isPressed)
            delta += Vector3.down * speed * Time.deltaTime;

        if (delta.sqrMagnitude > 0f)
            transform.position += delta;
    }

    /// <summary>
    /// True si la cámara del jugador está activa: esta deja de renderizar.
    /// </summary>
    bool TryYieldToPlayer()
    {
        var playerCam = FindFirstObjectByType<ThirdPersonFollowCamera>();
        if (playerCam == null || !playerCam.isActiveAndEnabled)
            return false;

        DisableAsViewer();
        enabled = false;
        return true;
    }

    void DisableAsViewer()
    {
        if (_camera != null)
            _camera.enabled = false;
        if (_listener != null)
            _listener.enabled = false;
        gameObject.tag = "Untagged";
    }

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
