using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Pantalla de inicio: el arcángel a la derecha, el título a la izquierda y Jugar / Configuración.
/// El botón elegido se aplasta, como si se estuviera presionando.
/// Ctrl+Alt+S (oculto) abre el sandbox del jugador.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-200)]
public sealed class MainMenuView : MonoBehaviour
{
    const string GameSceneName = "Volcan";
    const string SandboxSceneName = "SampleScene";
    const string IdleStateName = "archangel_lobbyStand00";

    static readonly Color Parchment = new Color(0.78f, 0.7f, 0.58f, 1f);
    static readonly Color Gold = new Color(0.96f, 0.82f, 0.45f, 1f);
    static readonly Color Blood = new Color(0.45f, 0.05f, 0.06f, 0.92f);

    MainMenuButton _play;
    MainMenuButton _settings;
    GameObject _menuRoot;
    InputAction _cancel;
    bool _settingsOpen;
    bool _busy;

    /// <summary>
    /// Apaga el control del personaje, encuadra la cámara y construye el menú.
    /// </summary>
    void Awake()
    {
        var angel = FindAngel();
        SilencePortrait(angel);
        FrameCamera(angel);
        Stage(angel);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        BuildUi();
    }

    /// <summary>
    /// Deja Jugar seleccionado para el control y escucha Cancel para salir de Configuración.
    /// </summary>
    void Start()
    {
        var angel = FindAngel();
        SilencePortrait(angel);
        FrameCamera(angel);

        var map = InputSystem.actions != null ? InputSystem.actions.FindActionMap("UI", false) : null;
        _cancel = map != null ? map.FindAction("Cancel", false) : null;
        _cancel?.Enable();

        if (_play != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(_play.gameObject);
    }

    /// <summary>
    /// Ctrl+Alt+S entra al sandbox. Escape o B cierra Configuración y vuelve a Jugar.
    /// </summary>
    void Update()
    {
        if (!_busy && SandboxHotkeyPressed())
        {
            EnterSandbox();
            return;
        }

        if (!_settingsOpen || _cancel == null || !_cancel.WasPressedThisFrame())
            return;

        if (PauseMenuView.Instance != null)
            PauseMenuView.Instance.HandleMenuBack();
    }

    /// <summary>
    /// El modelo trae otro objeto hijo que también se llama Archangel.
    /// Hay que tomar la raíz, la que tiene el Animator y la física.
    /// </summary>
    static GameObject FindAngel()
    {
        var deaths = Object.FindObjectsByType<PlayerDeath>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (deaths.Length > 0)
            return deaths[0].gameObject;

        var animators = Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (var i = 0; i < animators.Length; i++)
        {
            if (animators[i].gameObject.name == "Archangel")
                return animators[i].gameObject;
        }

        return GameObject.Find("Archangel");
    }

    /// <summary>
    /// Quita movimiento, físicas y scripts de juego. Deja la pose de espera.
    /// </summary>
    static void SilencePortrait(GameObject angel)
    {
        if (angel == null)
            return;

        var behaviours = angel.GetComponentsInChildren<MonoBehaviour>(true);
        for (var i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] != null && behaviours[i].GetType() != typeof(MainMenuView))
                behaviours[i].enabled = false;
        }

        var bodies = angel.GetComponentsInChildren<Rigidbody>(true);
        for (var i = 0; i < bodies.Length; i++)
        {
            var body = bodies[i];
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            body.isKinematic = true;
            body.useGravity = false;
        }

        angel.transform.position = new Vector3(0f, 0f, 0f);
        angel.transform.rotation = Quaternion.Euler(0f, -18f, 0f);

        var renderers = angel.GetComponentsInChildren<Renderer>(true);
        for (var i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = true;
            if (renderers[i] is SkinnedMeshRenderer skin)
                skin.updateWhenOffscreen = true;
        }

        var animator = angel.GetComponent<Animator>();
        if (animator == null)
            animator = angel.GetComponentInChildren<Animator>(true);
        if (animator == null)
            return;

        animator.enabled = true;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.Update(0f);
        if (animator.HasState(0, Animator.StringToHash(IdleStateName)))
            animator.Play(IdleStateName, 0, 0.2f);
        else
            animator.Play("archangel_stand", 0, 0f);
        animator.Update(0f);
    }

    /// <summary>
    /// Fondo, suelo y luces para que el arcángel se lea a la derecha, como un retrato.
    /// </summary>
    static void Stage(GameObject angel)
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.16f, 0.09f, 0.08f);

        var cam = Camera.main;
        if (cam != null)
            AddBackdrop(cam);

        TryChest(angel, out var chest);
        AddLight("Key Light", new Vector3(18f, -24f, 0f), new Color(1f, 0.94f, 0.86f), 2.4f);
        AddLight("Fill Light", new Vector3(4f, 150f, 0f), new Color(0.62f, 0.58f, 0.64f), 0.55f);
        AddLight("Rim Light", new Vector3(-8f, 198f, 0f), new Color(1f, 0.32f, 0.16f), 2.4f);

        var spotGo = new GameObject("Portrait Spot");
        var spot = spotGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.9f, 0.78f);
        spot.intensity = 10f;
        spot.range = 8f;
        spot.spotAngle = 42f;
        spot.shadows = LightShadows.None;
        spotGo.transform.position = chest + new Vector3(-0.45f, 0.7f, 2.2f);
        spotGo.transform.LookAt(chest);
    }

    static void AddBackdrop(Camera cam)
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            return;

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Portrait Backdrop";
        Object.Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(cam.transform, false);
        quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        quad.transform.localPosition = new Vector3(0.6f, 0f, 8f);
        quad.transform.localScale = new Vector3(20f, 12f, 1f);
        var material = new Material(shader);
        material.mainTexture = BuildGlow();
        material.SetTexture("_BaseMap", material.mainTexture);
        material.SetColor("_BaseColor", Color.white);
        material.SetInt("_Cull", 0);
        quad.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    static Texture2D BuildGlow()
    {
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        var hot = new Color(0.55f, 0.07f, 0.05f, 1f);
        var edge = new Color(0.03f, 0.008f, 0.01f, 1f);
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var dx = x / (size - 1f) - 0.58f;
                var dy = y / (size - 1f) - 0.38f;
                var d = Mathf.Sqrt(dx * dx * 0.85f + dy * dy);
                var t = Mathf.Clamp01(1f - d * 1.45f);
                t = t * t;
                pixels[y * size + x] = Color.Lerp(edge, hot, t);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    static void AddLight(string name, Vector3 euler, Color color, float intensity)
    {
        var go = new GameObject(name);
        var light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.shadows = LightShadows.Soft;
        go.transform.rotation = Quaternion.Euler(euler);
    }

    /// <summary>
    /// Hueso del pecho. Las alas empujan el centro del modelo hacia un lado y no sirven para encuadrar.
    /// </summary>
    static void TryChest(GameObject angel, out Vector3 chest)
    {
        chest = new Vector3(0f, 1.25f, 0f);
        if (angel == null)
            return;

        var bones = angel.GetComponentsInChildren<Transform>(true);
        for (var i = 0; i < bones.Length; i++)
        {
            if (bones[i].name == "Bip001 Spine1" || bones[i].name == "Bip001 Spine")
            {
                chest = bones[i].position;
                return;
            }
        }

        var skins = angel.GetComponentsInChildren<SkinnedMeshRenderer>();
        for (var i = 0; i < skins.Length; i++)
        {
            if (skins[i].gameObject.name.IndexOf("body", System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            var bounds = skins[i].bounds;
            chest = new Vector3(bounds.center.x, bounds.center.y, bounds.center.z);
            return;
        }
    }

    /// <summary>
    /// Deja el pecho en la derecha de la pantalla. El título se queda a la izquierda.
    /// </summary>
    static void FrameCamera(GameObject angel)
    {
        var cam = Camera.main;
        if (cam == null)
            return;

        TryChest(angel, out var chest);
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 50f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.012f, 0.014f, 1f);
        cam.transform.position = chest + new Vector3(0f, 0.05f, 3.8f);
        cam.transform.LookAt(chest);

        const float targetX = 0.74f;
        for (var i = 0; i < 14; i++)
        {
            var vp = cam.WorldToViewportPoint(chest);
            var error = vp.x - targetX;
            if (Mathf.Abs(error) < 0.012f)
                break;

            var look = cam.transform.position + cam.transform.forward * 3.8f;
            look += cam.transform.right * (error * 2.6f);
            cam.transform.LookAt(look);
        }
    }

    /// <summary>
    /// Canvas del título y los dos botones.
    /// </summary>
    void BuildUi()
    {
        var existing = FindFirstObjectByType<EventSystem>();
        if (existing == null)
        {
            var eventGo = new GameObject("EventSystem");
            eventGo.AddComponent<EventSystem>();
            var module = eventGo.AddComponent<InputSystemUIInputModule>();
            if (InputSystem.actions != null)
                module.actionsAsset = InputSystem.actions;
        }

        var canvasGo = new GameObject("MainMenuCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        AddWash(canvasGo.transform);

        var font = LoadTitleFont();
        var title = new GameObject("Title");
        title.transform.SetParent(canvasGo.transform, false);
        var titleRect = title.AddComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(0f, 1f);
        titleRect.pivot = new Vector2(0f, 1f);
        titleRect.anchoredPosition = new Vector2(96f, -64f);
        titleRect.sizeDelta = new Vector2(920f, 300f);

        var splatter = CreateImage(title.transform, "Splatter", Color.white);
        splatter.sprite = BuildSplatter();
        splatter.type = Image.Type.Simple;
        splatter.color = new Color(0.72f, 0.08f, 0.07f, 0.95f);
        var splatRect = splatter.rectTransform;
        splatRect.anchorMin = new Vector2(0f, 1f);
        splatRect.anchorMax = new Vector2(0f, 1f);
        splatRect.pivot = new Vector2(0.08f, 0.62f);
        splatRect.anchoredPosition = new Vector2(-10f, -8f);
        splatRect.sizeDelta = new Vector2(760f, 168f);

        AddTitleLine(title.transform, font, "MALDICIÓN", 86, new Vector2(28f, -8f));
        AddTitleLine(title.transform, font, "DEL ÁNGEL", 70, new Vector2(28f, -112f));

        var rule = CreateImage(title.transform, "Rule", Gold);
        var ruleRect = rule.rectTransform;
        ruleRect.anchorMin = new Vector2(0f, 1f);
        ruleRect.anchorMax = new Vector2(0f, 1f);
        ruleRect.pivot = new Vector2(0f, 0.5f);
        ruleRect.anchoredPosition = new Vector2(28f, -198f);
        ruleRect.sizeDelta = new Vector2(340f, 3f);

        _menuRoot = new GameObject("Choices");
        _menuRoot.transform.SetParent(canvasGo.transform, false);
        var menuRect = _menuRoot.AddComponent<RectTransform>();
        menuRect.anchorMin = new Vector2(0f, 1f);
        menuRect.anchorMax = new Vector2(0f, 1f);
        menuRect.pivot = new Vector2(0f, 1f);
        menuRect.anchoredPosition = new Vector2(88f, -330f);
        menuRect.sizeDelta = new Vector2(640f, 220f);

        _play = CreateChoice(_menuRoot.transform, font, "JUGAR", 0f, EnterGame);
        _settings = CreateChoice(_menuRoot.transform, font, "CONFIGURACIÓN", -96f, OpenSettings);
        WireNavigation(_play, _settings);

        var hint = CreateText(canvasGo.transform, font, "Ratón o cruceta para elegir    ·    Enter o A para confirmar", 18, Parchment);
        hint.color = new Color(Parchment.r, Parchment.g, Parchment.b, 0.7f);
        var hintRect = hint.rectTransform;
        hintRect.anchorMin = new Vector2(0f, 0f);
        hintRect.anchorMax = new Vector2(0f, 0f);
        hintRect.pivot = new Vector2(0f, 0f);
        hintRect.anchoredPosition = new Vector2(108f, 48f);
        hintRect.sizeDelta = new Vector2(900f, 36f);

    }

    /// <summary>
    /// Carga la partida en el volcán, con el arcángel y el jefe que ya están en esa escena.
    /// </summary>
    void EnterGame()
    {
        if (_busy || _settingsOpen)
            return;

        _busy = true;
        var screen = VolcanoLoadingScreen.Create();
        DontDestroyOnLoad(screen.gameObject);
        screen.Begin(GameSceneName);
    }

    /// <summary>
    /// Carga SampleScene, que monta PlayerSandbox + arena + jefe en aditivo.
    /// </summary>
    void EnterSandbox()
    {
        if (_busy)
            return;

        _busy = true;
        SceneManager.LoadScene(SandboxSceneName, LoadSceneMode.Single);
    }

    /// <summary>
    /// True el frame en que se pulsa Ctrl+Alt+S (izquierda o derecha).
    /// </summary>
    static bool SandboxHotkeyPressed()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null)
            return false;

        var ctrl = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
        var alt = keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed;
        return ctrl && alt && keyboard.sKey.wasPressedThisFrame;
    }

    /// <summary>
    /// Abre la misma configuración de la pausa, sin congelar el tiempo.
    /// </summary>
    void OpenSettings()
    {
        if (_busy)
            return;

        _settingsOpen = true;
        _menuRoot.SetActive(false);
        PauseMenuView.EnsureInScene().OpenFromMainMenu(CloseSettings);
    }

    /// <summary>
    /// Vuelve a mostrar Jugar y Configuración.
    /// </summary>
    void CloseSettings()
    {
        _settingsOpen = false;
        if (_menuRoot != null)
            _menuRoot.SetActive(true);

        if (_play != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(_play.gameObject);
    }

    static void WireNavigation(MainMenuButton first, MainMenuButton second)
    {
        var down = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnDown = second,
            selectOnUp = second
        };
        var up = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = first,
            selectOnDown = first
        };
        first.navigation = down;
        second.navigation = up;
    }

    static MainMenuButton CreateChoice(Transform parent, Font font, string label, float y, UnityEngine.Events.UnityAction action)
    {
        var go = new GameObject(label);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(28f, y - 40f);
        rect.sizeDelta = new Vector2(560f, 78f);

        var hit = go.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        var button = go.AddComponent<MainMenuButton>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;
        button.Label = CreateText(go.transform, font, label, 34, Parchment);
        var labelRect = button.Label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(36f, 0f);
        labelRect.offsetMax = Vector2.zero;
        button.Label.alignment = TextAnchor.MiddleLeft;

        button.Mark = CreateImage(go.transform, "Mark", Gold);
        var markRect = button.Mark.rectTransform;
        markRect.anchorMin = new Vector2(0f, 0.5f);
        markRect.anchorMax = new Vector2(0f, 0.5f);
        markRect.pivot = new Vector2(0f, 0.5f);
        markRect.anchoredPosition = new Vector2(0f, 0f);
        markRect.sizeDelta = new Vector2(18f, 8f);
        button.Mark.color = new Color(Gold.r, Gold.g, Gold.b, 0f);

        button.onClick.AddListener(action);
        return button;
    }

    static void AddTitleLine(Transform parent, Font font, string value, int size, Vector2 position)
    {
        var shadow = CreateText(parent, font, value, size, Blood);
        var shadowRect = shadow.rectTransform;
        shadowRect.anchorMin = new Vector2(0f, 1f);
        shadowRect.anchorMax = new Vector2(0f, 1f);
        shadowRect.pivot = new Vector2(0f, 1f);
        shadowRect.anchoredPosition = position + new Vector2(4f, -5f);
        shadowRect.sizeDelta = new Vector2(820f, size + 16f);

        var text = CreateText(parent, font, value, size, Gold);
        var rect = text.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(820f, size + 16f);
    }

    static void AddWash(Transform parent)
    {
        var image = CreateImage(parent, "Wash", new Color(0.02f, 0f, 0.005f, 1f));
        image.sprite = BuildWash();
        image.raycastTarget = false;
        Stretch(image.rectTransform);
    }

    /// <summary>
    /// Oscuro a la izquierda y se disuelve hacia la derecha, sin cortes verticales.
    /// </summary>
    static Sprite BuildWash()
    {
        const int width = 256;
        const int height = 4;
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color[width * height];
        for (var x = 0; x < width; x++)
        {
            var u = x / (width - 1f);
            var fade = Mathf.SmoothStep(0.02f, 0.78f, u);
            var alpha = (1f - fade) * (1f - fade * 0.35f);
            var color = new Color(1f, 1f, 1f, alpha);
            for (var y = 0; y < height; y++)
                pixels[y * width + x] = color;
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    static Font LoadTitleFont()
    {
        var cinzel = Resources.Load<Font>("UI/Cinzel");
        if (cinzel != null)
            return cinzel;

        try
        {
            return Font.CreateDynamicFontFromOSFont("Times New Roman", 64);
        }
        catch
        {
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }

    /// <summary>
    /// Mancha roja propia, detrás del título. No es arte de otro juego.
    /// </summary>
    static Sprite BuildSplatter()
    {
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var u = x / (size - 1f);
                var v = y / (size - 1f);
                var dx = (u - 0.42f) / 0.48f;
                var dy = (v - 0.55f) / 0.2f;
                var d = dx * dx + dy * dy;
                var edge = Mathf.Clamp01(1f - d);
                var fadeX = Mathf.Clamp01(u / 0.12f) * Mathf.Clamp01((1f - u) / 0.18f);
                var a = edge * edge * fadeX;
                var i = y * size + x;
                pixels[i] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    static Text CreateText(Transform parent, Font font, string value, int size, Color color)
    {
        var go = new GameObject(value);
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.color = color;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    static Image CreateImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var image = go.AddComponent<Image>();
        image.color = color;
        return image;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

/// <summary>
/// Opción del menú. Al pasar el ratón o al elegirla con el control se aplasta como un botón presionado.
/// </summary>
public sealed class MainMenuButton : Button, ISelectHandler, IDeselectHandler
{
    static readonly Color Idle = new Color(0.78f, 0.7f, 0.58f, 1f);
    static readonly Color Hot = new Color(1f, 0.9f, 0.62f, 1f);

    /// <summary>Texto de la opción.</summary>
    public Text Label;

    /// <summary>Marca dorada que entra al presionar.</summary>
    public Image Mark;

    RectTransform _rect;
    Vector2 _rest;
    float _press;
    bool _held;

    /// <summary>
    /// Guarda la posición de reposo.
    /// </summary>
    protected override void Awake()
    {
        base.Awake();
        _rect = (RectTransform)transform;
        _rest = _rect.anchoredPosition;
    }

    /// <summary>
    /// Interpola el aplastado. El eje Y baja para que se sienta hundido.
    /// </summary>
    void Update()
    {
        if (_rect == null)
            return;

        var target = _held ? 1f : 0f;
        _press = Mathf.MoveTowards(_press, target, Time.unscaledDeltaTime / 0.08f);
        var eased = 1f - Mathf.Pow(1f - _press, 3f);
        _rect.localScale = Vector3.Lerp(Vector3.one, new Vector3(0.98f, 0.82f, 1f), eased);
        _rect.anchoredPosition = _rest + new Vector2(14f * eased, -8f * eased);
        if (Label != null)
            Label.color = Color.Lerp(Idle, Hot, eased);
        if (Mark != null)
        {
            Mark.color = new Color(Hot.r, Hot.g, Hot.b, eased);
            Mark.rectTransform.localScale = new Vector3(Mathf.Lerp(0.2f, 1f, eased), 1f, 1f);
        }
    }

    /// <summary>
    /// El ratón deja esta opción elegida, igual que la cruceta.
    /// </summary>
    public override void OnPointerEnter(PointerEventData eventData)
    {
        base.OnPointerEnter(eventData);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(gameObject);
    }

    /// <summary>
    /// Cruceta o ratón: el botón se queda presionado.
    /// </summary>
    public override void OnSelect(BaseEventData eventData)
    {
        base.OnSelect(eventData);
        _held = true;
    }

    /// <summary>
    /// Al salir de la selección vuelve a su alto.
    /// </summary>
    public override void OnDeselect(BaseEventData eventData)
    {
        base.OnDeselect(eventData);
        _held = false;
    }
}

/// <summary>
/// Imagen del volcán y barra de 0 a 100. Entra a la escena solo al llegar a 100.
/// </summary>
public sealed class VolcanoLoadingScreen : MonoBehaviour
{
    const string ArtResource = "UI/VolcanoLoading";

    Image _fill;
    Text _percent;

    /// <summary>
    /// Arma el lienzo a pantalla completa.
    /// </summary>
    public static VolcanoLoadingScreen Create()
    {
        var canvasGo = new GameObject("VolcanoLoading");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var artGo = new GameObject("Art");
        artGo.transform.SetParent(canvasGo.transform, false);
        var art = artGo.AddComponent<RawImage>();
        art.texture = Resources.Load<Texture2D>(ArtResource);
        art.color = art.texture != null ? Color.white : new Color(0.12f, 0.03f, 0.02f, 1f);
        art.raycastTarget = true;
        Stretch(art.rectTransform);

        var shadeGo = new GameObject("Shade");
        shadeGo.transform.SetParent(canvasGo.transform, false);
        var shade = shadeGo.AddComponent<Image>();
        shade.color = new Color(0f, 0f, 0f, 0.55f);
        shade.raycastTarget = false;
        var shadeRect = shade.rectTransform;
        shadeRect.anchorMin = new Vector2(0f, 0f);
        shadeRect.anchorMax = new Vector2(1f, 0f);
        shadeRect.pivot = new Vector2(0.5f, 0f);
        shadeRect.anchoredPosition = Vector2.zero;
        shadeRect.sizeDelta = new Vector2(0f, 220f);

        var font = Resources.Load<Font>("UI/Cinzel");
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var percent = CreateLabel(canvasGo.transform, font, "0%", 28);
        var percentRect = percent.rectTransform;
        percentRect.anchorMin = new Vector2(0.5f, 0f);
        percentRect.anchorMax = new Vector2(0.5f, 0f);
        percentRect.pivot = new Vector2(0.5f, 0f);
        percentRect.anchoredPosition = new Vector2(0f, 78f);
        percentRect.sizeDelta = new Vector2(240f, 40f);

        var trackGo = new GameObject("Track");
        trackGo.transform.SetParent(canvasGo.transform, false);
        var track = trackGo.AddComponent<Image>();
        track.color = new Color(0.05f, 0.02f, 0.02f, 0.92f);
        track.raycastTarget = false;
        var trackRect = track.rectTransform;
        trackRect.anchorMin = new Vector2(0f, 0f);
        trackRect.anchorMax = new Vector2(1f, 0f);
        trackRect.pivot = new Vector2(0.5f, 0f);
        trackRect.anchoredPosition = new Vector2(0f, 36f);
        trackRect.sizeDelta = new Vector2(-96f, 22f);

        var fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(trackGo.transform, false);
        var fill = fillGo.AddComponent<Image>();
        fill.color = new Color(0.95f, 0.55f, 0.16f, 1f);
        fill.raycastTarget = false;
        var fillRect = fill.rectTransform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;

        var screen = canvasGo.AddComponent<VolcanoLoadingScreen>();
        screen._fill = fill;
        screen._percent = percent;
        screen.SetProgress(0f);
        return screen;
    }

    /// <summary>
    /// La barra sube de uno en uno. El mapa se abre antes del 100, tapado por esta pantalla.
    /// </summary>
    public void Begin(string sceneName)
    {
        StartCoroutine(LoadRoutine(sceneName));
    }

    System.Collections.IEnumerator LoadRoutine(string sceneName)
    {
        Time.timeScale = 1f;
        var op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        if (op == null)
        {
            SceneManager.LoadScene(sceneName);
            Destroy(gameObject);
            yield break;
        }

        op.allowSceneActivation = false;
        var shown = 0f;
        while (shown < 0.55f || op.progress < 0.9f)
        {
            var cap = op.progress >= 0.9f ? 0.55f : Mathf.Clamp01(op.progress / 0.9f) * 0.55f;
            shown = Mathf.MoveTowards(shown, cap, 0.4f * Time.unscaledDeltaTime);
            SetProgress(shown);
            yield return null;
        }

        op.allowSceneActivation = true;
        while (!op.isDone)
            yield return null;

        for (var i = 0; i < 5; i++)
            yield return new WaitForEndOfFrame();

        while (shown < 1f)
        {
            shown = Mathf.MoveTowards(shown, 1f, 0.5f * Time.unscaledDeltaTime);
            SetProgress(shown);
            yield return null;
        }

        Destroy(gameObject);
    }

    void SetProgress(float value)
    {
        var t = Mathf.Clamp01(value);
        if (_fill != null)
            _fill.rectTransform.anchorMax = new Vector2(t, 1f);
        if (_percent != null)
            _percent.text = Mathf.RoundToInt(t * 100f) + "%";
    }

    static Text CreateLabel(Transform parent, Font font, string value, int size)
    {
        var go = new GameObject(value);
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(0.96f, 0.82f, 0.45f, 1f);
        text.raycastTarget = false;
        return text;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
