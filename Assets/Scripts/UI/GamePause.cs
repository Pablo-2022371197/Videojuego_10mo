using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Pausa el juego con Escape / Start: timeScale 0, mapa UI, cursor libre.
/// Se crea solo en cualquier escena (incluido el volcán), no solo en el bootstrap.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-60)]
public sealed class GamePause : MonoBehaviour
{
    const string MainMenuSceneName = "MainMenu";
    const string PlayerMapName = "Player";
    const string UiMapName = "UI";
    const string PauseActionName = "Pause";
    const string CancelActionName = "Cancel";
    const string LookActionName = "Look";

    /// <summary>Instancia activa, o null si aún no se creó.</summary>
    public static GamePause Instance { get; private set; }

    /// <summary>True mientras el menú de pausa está abierto.</summary>
    public static bool IsPaused { get; private set; }

    InputActionAsset _actions;
    InputActionMap _playerMap;
    InputActionMap _uiMap;
    InputAction _pauseAction;
    InputAction _cancelAction;
    InputAction _lookAction;
    int _openedFrame = int.MinValue;
    CursorLockMode _cursorLockBeforePause;
    bool _cursorVisibleBeforePause;

    /// <summary>
    /// AfterSceneLoad solo corre en la primera escena (el menú). Jugar carga el
    /// volcán después: hay que enganchar sceneLoaded para crear la pausa y
    /// devolver el mapa Player (WASD). El mapa UI del menú se queda encendido
    /// si nadie lo apaga.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void BootstrapAfterSceneLoad()
    {
        EnsureInScene();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == MainMenuSceneName)
            return;

        var pause = EnsureInScene();
        if (pause != null && !IsPaused)
            pause.EnableGameplayMaps();
    }

    /// <summary>
    /// La pantalla de inicio no usa pausa: Escape no debe congelar el menú.
    /// </summary>
    static bool InMainMenu()
    {
        var scene = SceneManager.GetActiveScene();
        return scene.IsValid() && scene.name == MainMenuSceneName;
    }

    /// <summary>
    /// Crea el coordinador de pausa si no hay uno en la escena.
    /// </summary>
    public static GamePause EnsureInScene()
    {
        if (InMainMenu())
            return Instance;

        if (Instance != null)
            return Instance;

        var existing = FindFirstObjectByType<GamePause>();
        if (existing != null)
            return existing;

        var go = new GameObject("GamePause");
        return go.AddComponent<GamePause>();
    }

    /// <summary>
    /// Cachea mapas y acciones del asset project-wide.
    /// </summary>
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        GameSettings.ApplyOnStartup();
        _actions = InputSystem.actions;
        if (_actions == null)
            return;

        _playerMap = _actions.FindActionMap(PlayerMapName, throwIfNotFound: false);
        _uiMap = _actions.FindActionMap(UiMapName, throwIfNotFound: false);
        _pauseAction = _playerMap != null ? _playerMap.FindAction(PauseActionName, throwIfNotFound: false) : null;
        _cancelAction = _uiMap != null ? _uiMap.FindAction(CancelActionName, throwIfNotFound: false) : null;
        _lookAction = _playerMap != null ? _playerMap.FindAction(LookActionName, throwIfNotFound: false) : null;
        EnablePauseAction();
    }

    /// <summary>
    /// Asegura el canvas del menú y deja Pause escuchando aunque el mapa Player se apague.
    /// </summary>
    void Start()
    {
        EnablePauseAction();
        PauseMenuView.EnsureInScene();
        CombatDebugDrawer.EnsureInScene();
        GameSettings.ApplyGraphics();
        if (!IsPaused && !InMainMenu())
            EnableGameplayMaps();
    }

    /// <summary>
    /// Restaura timeScale si este objeto se destruye pausado.
    /// </summary>
    void OnDestroy()
    {
        if (Instance != this)
            return;

        Instance = null;
        if (!IsPaused)
            return;

        IsPaused = false;
        Time.timeScale = 1f;
        EnableGameplayMaps();
    }

    /// <summary>
    /// Abre, cierra o vuelve atrás según Escape/Start y Cancel.
    /// </summary>
    void Update()
    {
        if (InMainMenu() || GameOverView.IsOpen || DemoCompleteView.IsOpen || VolcanoLoadingScreen.IsCovering)
            return;

        if (_pauseAction != null && _pauseAction.WasPressedThisFrame())
        {
            HandlePausePressed();
            return;
        }

        if (!IsPaused || Time.frameCount <= _openedFrame)
            return;

        var menu = PauseMenuView.Instance;
        if (menu != null && (menu.IsRebinding || menu.SuppressMenuBackThisFrame))
            return;

        if (_cancelAction != null && _cancelAction.WasPressedThisFrame())
            HandleBack();
    }

    /// <summary>
    /// Congela el juego y muestra el menú raíz.
    /// </summary>
    public void Pause()
    {
        if (IsPaused)
            return;

        IsPaused = true;
        _openedFrame = Time.frameCount;
        Time.timeScale = 0f;
        _cursorLockBeforePause = Cursor.lockState;
        _cursorVisibleBeforePause = Cursor.visible;
        DisableGameplayMaps();
        ApplyCursor(false);
        PauseMenuView.EnsureInScene().ShowRoot();
    }

    /// <summary>
    /// Cursor libre y mapa de interfaz, sin abrir la pausa.
    /// El game over lo usa para que sus botones reciban el clic.
    /// </summary>
    public void UseMenuInput()
    {
        DisableGameplayMaps();
        ApplyCursor(false);
    }

    /// <summary>
    /// Devuelve el mapa de juego. La revancha lo usa antes de cargar el volcán.
    /// </summary>
    public void RestoreGameplayInput()
    {
        EnableGameplayMaps();
    }

    /// <summary>
    /// Reanuda el juego y oculta el menú.
    /// </summary>
    public void Resume()
    {
        if (!IsPaused)
            return;

        IsPaused = false;
        GameSettings.ApplyGameplayTimeScale();
        EnableGameplayMaps();
        RestoreCursor();
        if (PauseMenuView.Instance != null)
            PauseMenuView.Instance.Hide();
    }

    /// <summary>
    /// En configuración vuelve al menú; en la raíz reanuda.
    /// </summary>
    public void HandleBack()
    {
        var menu = PauseMenuView.Instance;
        if (menu != null && menu.IsRebinding)
            return;

        if (menu != null && menu.IsAdvancedGraphicsOpen)
        {
            menu.ShowSettings();
            return;
        }

        if (menu != null && menu.IsSettingsOpen)
        {
            menu.ShowRoot();
            return;
        }

        Resume();
    }

    /// <summary>
    /// Cierra la partida y carga la pantalla de inicio. Restaura input y timeScale
    /// porque el asset de acciones sobrevive al cambio de escena.
    /// </summary>
    public void ReturnToMainMenu()
    {
        if (InMainMenu())
            return;

        IsPaused = false;
        Time.timeScale = 1f;
        EnableGameplayMaps();
        _uiMap?.Enable();
        if (PauseMenuView.Instance != null)
            PauseMenuView.Instance.Hide();

        HurtMusic.StopIfPlaying();

        var overlay = FindFirstObjectByType<SsaoWarmupOverlay>();
        if (overlay != null)
            Destroy(overlay.gameObject);

        SceneManager.LoadScene(MainMenuSceneName, LoadSceneMode.Single);
    }

    /// <summary>
    /// Escape/Start: abre si está jugando; si está en pausa, vuelve atrás o reanuda.
    /// </summary>
    void HandlePausePressed()
    {
        if (!IsPaused)
        {
            Pause();
            return;
        }

        var menu = PauseMenuView.Instance;
        if (menu != null && (menu.IsRebinding || menu.SuppressMenuBackThisFrame))
            return;

        HandleBack();
    }

    /// <summary>
    /// Apaga el mapa Player (menos Pause) y enciende el mapa UI.
    /// </summary>
    void DisableGameplayMaps()
    {
        _playerMap?.Disable();
        _lookAction?.Disable();
        EnablePauseAction();
        _uiMap?.Enable();
    }

    /// <summary>
    /// Restaura el mapa Player y Look; apaga el mapa UI.
    /// </summary>
    void EnableGameplayMaps()
    {
        _uiMap?.Disable();
        _playerMap?.Enable();
        _lookAction?.Enable();
        EnablePauseAction();
    }

    /// <summary>
    /// Enciende la acción Pause (sigue viva si el mapa Player se apaga).
    /// </summary>
    void EnablePauseAction()
    {
        _pauseAction?.Enable();
    }

    /// <summary>
    /// Cursor libre para el menú. Con cámara del jugador, usa su lock.
    /// </summary>
    static void ApplyCursor(bool lockCursor)
    {
        var camera = FindFirstObjectByType<ThirdPersonFollowCamera>();
        if (camera != null)
        {
            camera.SetCursorLock(lockCursor);
            return;
        }

        Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !lockCursor;
    }

    /// <summary>
    /// Con jugador, vuelve a bloquear el cursor. En el volcán restaura el estado previo.
    /// </summary>
    void RestoreCursor()
    {
        var camera = FindFirstObjectByType<ThirdPersonFollowCamera>();
        if (camera != null)
        {
            camera.SetCursorLock(true);
            return;
        }

        Cursor.lockState = _cursorLockBeforePause;
        Cursor.visible = _cursorVisibleBeforePause;
    }
}
