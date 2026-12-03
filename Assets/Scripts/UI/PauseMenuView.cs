using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Menú de pausa construido en runtime: Continuar, Configuración (resolución, gráficos, tabla teclado/mando, hitboxes y velocidad) y Salir.
/// </summary>
[DisallowMultipleComponent]
public sealed class PauseMenuView : MonoBehaviour
{
    const int MenuSortOrder = 5000;
    const string PlayerMapName = "Player";
    const string MoveActionName = "Move";
    const string AttackActionName = "Attack";
    const string LockOnActionName = "LockOn";
    const string DodgeActionName = "Dodge";
    const string HealActionName = "Heal";

    static readonly Color PanelColor = new Color(0.05f, 0.012f, 0.014f, 0.96f);
    static readonly Color ButtonColor = new Color(0.14f, 0.045f, 0.04f, 1f);
    static readonly Color ButtonHover = new Color(0.32f, 0.1f, 0.07f, 1f);
    static readonly Color Accent = new Color(0.96f, 0.82f, 0.45f, 1f);
    static readonly Color TitleGold = new Color(0.96f, 0.82f, 0.45f, 1f);
    static readonly Color Ink = new Color(0.9f, 0.82f, 0.68f, 1f);

    /// <summary>Instancia del canvas de pausa.</summary>
    public static PauseMenuView Instance { get; private set; }

    const string TipQuality =
        "Normal apunta a 60 FPS: escala 100 %, SMAA, SSAO a media resolución y sombras del sol en Media (4096) con 2 cascadas. Baja baja más la escala y apaga SSAO. La calidad del mapa de sombras se ajusta en avanzadas. Las sombras dinámicas siempre cubren 50 m al frente.";
    const string TipAdvanced =
        "Palancas sueltas. Cualquier cambio deja la calidad en Personalizado y se aplica al momento.";
    const string TipRenderScale =
        "Resolución interna (no el tamaño de la ventana). Bajarla es lo que más FPS da en gráficos integrados; la imagen se ve un poco más pixelada.";
    const string TipAntiAliasing =
        "Quita dientes de sierra. Off es el más barato; FXAA cuesta poco; SMAA se ve más nítido y cuesta más.";
    const string TipShadowQuality =
        "Tamaño del mapa de sombras del sol. Media o Máxima usan 2 cascadas (más definición cerca del personaje). Máxima (8192) es la opción más costosa en GPU.";
    const string TipExtraShadows =
        "Sombras de luces puntuales (rayos, etc.). Por defecto off: las luces de lava en Volcán no las usan. Encender es costoso en GPU.";
    const string TipSsao =
        "Oscurece rincones entre rocas y el suelo. En Normal va a media resolución para no matar FPS. Al iniciar o al cambiarlo el mundo se pone negro un momento; el menú y el HUD siguen visibles.";

    /// <summary>True si el panel de configuración está visible.</summary>
    public bool IsSettingsOpen { get; private set; }

    /// <summary>True si el subpanel de opciones avanzadas de gráficos está visible.</summary>
    public bool IsAdvancedGraphicsOpen => _advancedPanel != null && _advancedPanel.activeSelf;

    /// <summary>True mientras se espera una tecla para rebind.</summary>
    public bool IsRebinding { get; private set; }

    /// <summary>True el frame en que acaba un rebind, para que Escape no cierre Configuración.</summary>
    public bool SuppressMenuBackThisFrame => Time.frameCount <= _suppressMenuBackUntilFrame;

    int _suppressMenuBackUntilFrame = int.MinValue;
    Action _mainMenuSettingsClosed;

    GameObject _rootPanel;
    GameObject _settingsPanel;
    GameObject _rebindOverlay;
    Text _rebindOverlayText;
    Dropdown _resolutionDropdown;
    Toggle _fullscreenToggle;
    Dropdown _qualityDropdown;
    GameObject _advancedPanel;
    Slider _renderScaleSlider;
    Text _renderScaleValueLabel;
    Dropdown _antiAliasingDropdown;
    Dropdown _shadowQualityDropdown;
    Toggle _extraShadowsToggle;
    Toggle _ssaoToggle;
    GameObject _tooltipPanel;
    Text _tooltipText;
    Toggle _hitboxDebugToggle;
    Slider _timeScaleSlider;
    Text _timeScaleValueLabel;
    Slider _masterVolumeSlider;
    Text _masterVolumeLabel;
    Slider _musicVolumeSlider;
    Text _musicVolumeLabel;
    Slider _sfxVolumeSlider;
    Text _sfxVolumeLabel;
    Text _displayStatusLabel;
    bool _ignoreGraphicsUi;
    bool _ignoreAudioUi;
    Vector2Int[] _resolutions = Array.Empty<Vector2Int>();
    readonly List<RebindRow> _rebindRows = new List<RebindRow>();
    InputActionRebindingExtensions.RebindingOperation _rebindOperation;

    /// <summary>
    /// Crea el canvas del menú si no existe.
    /// </summary>
    public static PauseMenuView EnsureInScene()
    {
        if (Instance != null)
            return Instance;

        var existing = FindFirstObjectByType<PauseMenuView>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        EnsureEventSystem();

        var canvasGo = new GameObject("PauseCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = MenuSortOrder;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var view = canvasGo.AddComponent<PauseMenuView>();
        view.Build();
        view.Hide();
        Instance = view;
        return view;
    }

    /// <summary>
    /// Muestra Continuar / Configuración / Salir.
    /// </summary>
    public void ShowRoot()
    {
        gameObject.SetActive(true);
        _rootPanel.SetActive(true);
        _settingsPanel.SetActive(false);
        if (_advancedPanel != null)
            _advancedPanel.SetActive(false);
        _rebindOverlay.SetActive(false);
        HideGraphicsTooltip();
        IsSettingsOpen = false;
        CancelRebind();
    }

    /// <summary>
    /// Abre configuración desde la pantalla de inicio. Volver regresa a ese menú, sin pausar.
    /// </summary>
    public void OpenFromMainMenu(Action onClosed)
    {
        _mainMenuSettingsClosed = onClosed;
        ShowSettings();
    }

    /// <summary>
    /// Volver: cierra opciones avanzadas, regresa al inicio, o vuelve a la pausa.
    /// </summary>
    public void HandleMenuBack()
    {
        if (IsRebinding || SuppressMenuBackThisFrame)
            return;

        if (IsAdvancedGraphicsOpen)
        {
            ShowSettings();
            return;
        }

        if (_mainMenuSettingsClosed != null)
        {
            var closed = _mainMenuSettingsClosed;
            _mainMenuSettingsClosed = null;
            Hide();
            closed();
            return;
        }

        GamePause.Instance?.HandleBack();
    }

    /// <summary>
    /// Muestra resolución y rebinds.
    /// </summary>
    public void ShowSettings()
    {
        gameObject.SetActive(true);
        _rootPanel.SetActive(false);
        _settingsPanel.SetActive(true);
        if (_advancedPanel != null)
            _advancedPanel.SetActive(false);
        _rebindOverlay.SetActive(false);
        HideGraphicsTooltip();
        IsSettingsOpen = true;
        CancelRebind();
        RefreshDisplayControls();
        RefreshQualityDropdown();
        RefreshAudioSliders();
        RefreshBindingLabels();
    }

    /// <summary>
    /// Oculta el menú sin cambiar timeScale.
    /// </summary>
    public void Hide()
    {
        CancelRebind();
        HideGraphicsTooltip();
        IsSettingsOpen = false;
        gameObject.SetActive(false);
    }

    /// <summary>
    /// Libera la operación de rebind si sigue viva.
    /// </summary>
    void OnDisable()
    {
        CancelRebind();
        HideGraphicsTooltip();
    }

    /// <summary>
    /// Limpia la instancia estática y el evento de hitboxes.
    /// </summary>
    void OnDestroy()
    {
        CancelRebind();
        GameSettings.HitboxDebugChanged -= SyncHitboxDebugToggle;
        if (Instance == this)
            Instance = null;
    }

    /// <summary>
    /// Construye dimmer, menú raíz, panel de settings y overlay de rebind.
    /// </summary>
    void Build()
    {
        var dimmer = CreateImage(transform, "Dimmer", new Color(0.02f, 0f, 0f, 0.78f));
        StretchFull(dimmer.rectTransform);

        _rootPanel = CreatePanel(transform, "RootPanel", new Vector2(420f, 360f));
        var rootLayout = _rootPanel.AddComponent<VerticalLayoutGroup>();
        ConfigureLayout(rootLayout, 18f, 14f);
        _rootPanel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        CreateTitle(_rootPanel.transform, "Pausa", 32);
        CreateButton(_rootPanel.transform, "Continuar", () => GamePause.Instance?.Resume());
        CreateButton(_rootPanel.transform, "Configuración", ShowSettings);
        CreateButton(_rootPanel.transform, "Salir", () => GamePause.Instance?.ReturnToMainMenu());

        _settingsPanel = CreatePanel(transform, "SettingsPanel", new Vector2(1020f, 760f));
        var settingsLayout = _settingsPanel.AddComponent<VerticalLayoutGroup>();
        ConfigureLayout(settingsLayout, 14f, 10f);
        _settingsPanel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        CreateTitle(_settingsPanel.transform, "Configuración", 28);

        var displayRow = CreateUIObject("DisplayAndQualityRow", _settingsPanel.transform);
        displayRow.AddComponent<LayoutElement>().preferredHeight = 248f;
        var displayRowLayout = displayRow.AddComponent<HorizontalLayoutGroup>();
        displayRowLayout.spacing = 12f;
        displayRowLayout.childAlignment = TextAnchor.UpperCenter;
        displayRowLayout.childForceExpandWidth = true;
        displayRowLayout.childForceExpandHeight = true;
        displayRowLayout.childControlWidth = true;
        displayRowLayout.childControlHeight = true;

        var resolutionColumn = CreateSettingsColumn(displayRow.transform, "ResolutionColumn");
        CreateLabel(resolutionColumn, "Resolución", 18, FontStyle.Normal);
        _resolutionDropdown = CreateDropdown(resolutionColumn, "ResolutionDropdown");
        _fullscreenToggle = CreateLabeledToggle(resolutionColumn, "Pantalla completa");
        CreateButton(resolutionColumn, "Aplicar resolución", () => ApplyDisplay());
        _displayStatusLabel = CreateLabel(resolutionColumn, string.Empty, 14, FontStyle.Normal);
        _displayStatusLabel.alignment = TextAnchor.MiddleCenter;
        _displayStatusLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
        _displayStatusLabel.GetComponent<LayoutElement>().preferredHeight = 36f;

        var qualityColumn = CreateSettingsColumn(displayRow.transform, "QualityColumn");
        var qualityLabel = CreateLabel(qualityColumn, "Calidad gráfica", 18, FontStyle.Normal);
        AttachGraphicsTooltip(qualityLabel.gameObject, TipQuality);
        _qualityDropdown = CreateDropdown(qualityColumn, "QualityDropdown");
        _qualityDropdown.onValueChanged.AddListener(OnQualityDropdownChanged);
        AttachGraphicsTooltip(_qualityDropdown.gameObject, TipQuality);
        var advancedButton = CreateButton(qualityColumn, "Opciones avanzadas", ShowAdvancedGraphics);
        AttachGraphicsTooltip(advancedButton.gameObject, TipAdvanced);

        var audioColumn = CreateSettingsColumn(displayRow.transform, "AudioColumn");
        CreateLabel(audioColumn, "Audio", 18, FontStyle.Normal);
        _masterVolumeSlider = CreateLabeledSlider(audioColumn, "General", 0f, 1f, false, null, out _masterVolumeLabel);
        _masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
        _musicVolumeSlider = CreateLabeledSlider(audioColumn, "Música", 0f, 1f, false, null, out _musicVolumeLabel);
        _musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
        _sfxVolumeSlider = CreateLabeledSlider(audioColumn, "Sonidos", 0f, 1f, false, null, out _sfxVolumeLabel);
        _sfxVolumeSlider.onValueChanged.AddListener(OnSfxVolumeChanged);

        BuildControlsTable(_settingsPanel.transform);

        CreateButton(_settingsPanel.transform, "Restablecer controles", ResetBindings);

        CreateLabel(_settingsPanel.transform, "Depuración", 20, FontStyle.Bold);
        _hitboxDebugToggle = CreateLabeledToggle(_settingsPanel.transform, "Mostrar hitboxes (F3)");
        _hitboxDebugToggle.SetIsOnWithoutNotify(GameSettings.HitboxDebugEnabled);
        _hitboxDebugToggle.onValueChanged.AddListener(GameSettings.SetHitboxDebugEnabled);
        GameSettings.HitboxDebugChanged += SyncHitboxDebugToggle;
        CreateTimeScaleSlider(_settingsPanel.transform);
        CreateButton(_settingsPanel.transform, "Volver", HandleMenuBack);
        _settingsPanel.SetActive(false);

        BuildAdvancedGraphicsPanel();
        BuildGraphicsTooltip();

        _rebindOverlay = CreateImage(transform, "RebindOverlay", new Color(0f, 0f, 0f, 0.72f)).gameObject;
        StretchFull(_rebindOverlay.GetComponent<RectTransform>());
        _rebindOverlayText = CreateLabel(_rebindOverlay.transform, "Pulsa una tecla…", 28, FontStyle.Bold);
        var overlayRect = _rebindOverlayText.rectTransform;
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        _rebindOverlayText.alignment = TextAnchor.MiddleCenter;
        _rebindOverlay.SetActive(false);
    }

    /// <summary>
    /// Tabla Acción | Teclado y ratón | Mando. El stick de movimiento no se rebindea.
    /// </summary>
    void BuildControlsTable(Transform parent)
    {
        CreateLabel(parent, "Controles", 20, FontStyle.Bold);

        var table = CreateUIObject("ControlsTable", parent);
        var tableLayout = table.AddComponent<VerticalLayoutGroup>();
        tableLayout.spacing = 4f;
        tableLayout.padding = new RectOffset(0, 0, 0, 0);
        tableLayout.childAlignment = TextAnchor.UpperCenter;
        tableLayout.childForceExpandWidth = true;
        tableLayout.childForceExpandHeight = false;
        tableLayout.childControlWidth = true;
        tableLayout.childControlHeight = true;

        CreateControlsHeader(table.transform);
        AddControlsTableRow(table.transform, "Mover arriba", MoveActionName, "up", keyboard: true, gamepad: false, "Stick izq");
        AddControlsTableRow(table.transform, "Mover abajo", MoveActionName, "down", keyboard: true, gamepad: false, "—");
        AddControlsTableRow(table.transform, "Mover izquierda", MoveActionName, "left", keyboard: true, gamepad: false, "—");
        AddControlsTableRow(table.transform, "Mover derecha", MoveActionName, "right", keyboard: true, gamepad: false, "—");
        AddControlsTableRow(table.transform, "Atacar", AttackActionName, null, keyboard: true, gamepad: true, null);
        AddControlsTableRow(table.transform, "Fijar objetivo", LockOnActionName, null, keyboard: true, gamepad: true, null);
        AddControlsTableRow(table.transform, "Esquivar", DodgeActionName, null, keyboard: true, gamepad: true, null);
        AddControlsTableRow(table.transform, "Curar", HealActionName, null, keyboard: true, gamepad: true, null);
    }

    /// <summary>
    /// Cabecera de la tabla de controles.
    /// </summary>
    void CreateControlsHeader(Transform table)
    {
        var row = CreateUIObject("ControlsHeader", table);
        row.AddComponent<LayoutElement>().preferredHeight = 34f;
        var background = row.AddComponent<Image>();
        background.color = new Color(0.18f, 0.06f, 0.05f, 0.95f);
        background.raycastTarget = false;
        var layout = row.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.padding = new RectOffset(4, 4, 2, 2);
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;
        layout.childControlWidth = true;
        layout.childControlHeight = true;

        var action = CreateLabel(row.transform, "Acción", 15, FontStyle.Bold);
        action.alignment = TextAnchor.MiddleLeft;
        action.color = TitleGold;
        ApplyActionColumnLayout(action.GetComponent<LayoutElement>());

        var keyboard = CreateLabel(row.transform, "Teclado y ratón", 15, FontStyle.Bold);
        keyboard.alignment = TextAnchor.MiddleCenter;
        keyboard.color = TitleGold;
        ApplyDeviceColumnLayout(keyboard.GetComponent<LayoutElement>());

        var gamepad = CreateLabel(row.transform, "Mando", 15, FontStyle.Bold);
        gamepad.alignment = TextAnchor.MiddleCenter;
        gamepad.color = TitleGold;
        ApplyDeviceColumnLayout(gamepad.GetComponent<LayoutElement>());
    }

    /// <summary>
    /// Una fila de la tabla: nombre de la acción + celda de teclado + celda de mando.
    /// </summary>
    void AddControlsTableRow(
        Transform table,
        string label,
        string actionName,
        string compositePart,
        bool keyboard,
        bool gamepad,
        string gamepadStaticText)
    {
        var row = CreateUIObject("ControlRow_" + label, table);
        row.AddComponent<LayoutElement>().preferredHeight = 40f;
        var layout = row.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.padding = new RectOffset(4, 4, 2, 2);
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;
        layout.childControlWidth = true;
        layout.childControlHeight = true;

        var nameText = CreateLabel(row.transform, label, 16, FontStyle.Normal);
        nameText.alignment = TextAnchor.MiddleLeft;
        ApplyActionColumnLayout(nameText.GetComponent<LayoutElement>());

        AddRebindCell(row.transform, label, actionName, compositePart, gamepad: false, rebindable: keyboard, staticText: null);
        AddRebindCell(row.transform, label, actionName, compositePart, gamepad: true, rebindable: gamepad, staticText: gamepadStaticText);
    }

    /// <summary>
    /// Celda de dispositivo: binding + Cambiar, o texto fijo si no se rebindea.
    /// </summary>
    void AddRebindCell(
        Transform parent,
        string label,
        string actionName,
        string compositePart,
        bool gamepad,
        bool rebindable,
        string staticText)
    {
        var cell = CreateUIObject(gamepad ? "GamepadCell" : "KeyboardCell", parent);
        ApplyDeviceColumnLayout(cell.AddComponent<LayoutElement>());
        var layout = cell.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = true;
        layout.childControlWidth = true;
        layout.childControlHeight = true;

        if (!rebindable)
        {
            var text = CreateLabel(cell.transform, staticText ?? string.Empty, 16, FontStyle.Bold);
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(Ink.r, Ink.g, Ink.b, 0.72f);
            text.GetComponent<LayoutElement>().flexibleWidth = 1f;
            return;
        }

        var bindingText = CreateLabel(cell.transform, "—", 16, FontStyle.Bold);
        bindingText.alignment = TextAnchor.MiddleCenter;
        bindingText.color = Accent;
        var bindingLayout = bindingText.GetComponent<LayoutElement>();
        bindingLayout.preferredWidth = 140f;
        bindingLayout.flexibleWidth = 1f;
        bindingLayout.minWidth = 96f;
        bindingText.horizontalOverflow = HorizontalWrapMode.Overflow;

        var button = CreateCompactButton(
            cell.transform,
            (gamepad ? "CambiarPad_" : "CambiarKey_") + label,
            "Cambiar");

        var rebind = new RebindRow
        {
            Label = label,
            ActionName = actionName,
            CompositePart = compositePart,
            Gamepad = gamepad,
            BindingLabel = bindingText,
            Button = button
        };
        button.onClick.AddListener(() => BeginRebind(rebind));
        _rebindRows.Add(rebind);
    }

    /// <summary>
    /// Botón estrecho para celdas de la tabla de rebind.
    /// </summary>
    static Button CreateCompactButton(Transform parent, string name, string text)
    {
        var go = CreateUIObject(name, parent);
        var layout = go.AddComponent<LayoutElement>();
        layout.preferredHeight = 34f;
        layout.preferredWidth = 110f;
        layout.flexibleWidth = 0f;
        var image = go.AddComponent<Image>();
        image.color = ButtonColor;
        var button = go.AddComponent<Button>();
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = ButtonHover;
        colors.pressedColor = Accent;
        colors.selectedColor = ButtonHover;
        button.colors = colors;
        go.AddComponent<UiSfxHook>();

        var label = CreateLabel(go.transform, text, 15, FontStyle.Bold);
        StretchFull(label.rectTransform);
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Ink;
        label.raycastTarget = false;
        return button;
    }

    static void ApplyActionColumnLayout(LayoutElement layout)
    {
        layout.preferredWidth = 168f;
        layout.minWidth = 140f;
        layout.flexibleWidth = 0.8f;
    }

    static void ApplyDeviceColumnLayout(LayoutElement layout)
    {
        layout.preferredWidth = 280f;
        layout.minWidth = 220f;
        layout.flexibleWidth = 1.15f;
    }

    /// <summary>
    /// Rellena el dropdown de resoluciones y el toggle de pantalla completa.
    /// </summary>
    void RefreshDisplayControls()
    {
        _resolutions = GameSettings.GetUniqueResolutions();
        _resolutionDropdown.ClearOptions();
        var options = new List<string>(_resolutions.Length);
        var selected = 0;
        var targetWidth = GameSettings.HasSavedDisplay ? GameSettings.SavedWidth : Screen.width;
        var targetHeight = GameSettings.HasSavedDisplay ? GameSettings.SavedHeight : Screen.height;
        for (var i = 0; i < _resolutions.Length; i++)
        {
            var res = _resolutions[i];
            options.Add(res.x + " × " + res.y);
            if (res.x == targetWidth && res.y == targetHeight)
                selected = i;
        }

        if (options.Count == 0)
        {
            options.Add(Screen.width + " × " + Screen.height);
            _resolutions = new[] { new Vector2Int(Screen.width, Screen.height) };
        }

        _resolutionDropdown.AddOptions(options);
        _resolutionDropdown.value = selected;
        _resolutionDropdown.RefreshShownValue();
        _fullscreenToggle.isOn = GameSettings.HasSavedDisplay ? GameSettings.SavedFullscreen : Screen.fullScreen;
        if (_hitboxDebugToggle != null)
            _hitboxDebugToggle.SetIsOnWithoutNotify(GameSettings.HitboxDebugEnabled);
        RefreshTimeScaleSlider();
        RefreshDisplayStatus();
    }

    /// <summary>
    /// Texto bajo el botón: resolución pedida vs lo que Unity está usando ahora.
    /// </summary>
    void RefreshDisplayStatus()
    {
        if (_displayStatusLabel == null)
            return;

        if (!GameSettings.HasSavedDisplay)
        {
            _displayStatusLabel.text = Application.isEditor
                ? "En Play el Game view debe mostrar el tamaño elegido."
                : string.Empty;
            return;
        }

        var wanted = GameSettings.SavedWidth + " × " + GameSettings.SavedHeight;
        var current = Screen.width + " × " + Screen.height;
        if (Screen.width == GameSettings.SavedWidth && Screen.height == GameSettings.SavedHeight)
            _displayStatusLabel.text = "Activa: " + wanted;
        else
            _displayStatusLabel.text = "Pedida " + wanted + " · ahora " + current;
    }

    /// <summary>
    /// Alinea el toggle de hitboxes si se cambió con F3.
    /// </summary>
    void SyncHitboxDebugToggle(bool enabled)
    {
        if (_hitboxDebugToggle == null || _hitboxDebugToggle.isOn == enabled)
            return;

        _hitboxDebugToggle.SetIsOnWithoutNotify(enabled);
    }

    /// <summary>
    /// Slider de velocidad x0.25–x1 y etiqueta con el valor actual.
    /// </summary>
    void CreateTimeScaleSlider(Transform parent)
    {
        var header = CreateUIObject("TimeScaleHeader", parent);
        header.AddComponent<LayoutElement>().preferredHeight = 32f;
        var headerLayout = header.AddComponent<HorizontalLayoutGroup>();
        headerLayout.spacing = 10f;
        headerLayout.childAlignment = TextAnchor.MiddleLeft;
        headerLayout.childForceExpandWidth = false;
        headerLayout.childForceExpandHeight = true;
        headerLayout.childControlWidth = true;
        headerLayout.childControlHeight = true;

        var nameText = CreateLabel(header.transform, "Velocidad", 18, FontStyle.Normal);
        nameText.alignment = TextAnchor.MiddleLeft;
        nameText.GetComponent<LayoutElement>().flexibleWidth = 1f;

        _timeScaleValueLabel = CreateLabel(header.transform, FormatTimeScale(GameSettings.DebugTimeScale), 18, FontStyle.Bold);
        _timeScaleValueLabel.alignment = TextAnchor.MiddleRight;
        _timeScaleValueLabel.color = Accent;
        _timeScaleValueLabel.GetComponent<LayoutElement>().preferredWidth = 72f;

        var row = CreateUIObject("TimeScaleSlider", parent);
        row.AddComponent<LayoutElement>().preferredHeight = 28f;
        var background = row.AddComponent<Image>();
        background.color = ButtonColor;

        _timeScaleSlider = row.AddComponent<Slider>();
        _timeScaleSlider.minValue = 0.25f;
        _timeScaleSlider.maxValue = 1f;
        _timeScaleSlider.wholeNumbers = false;
        _timeScaleSlider.direction = Slider.Direction.LeftToRight;

        var fillArea = CreateUIObject("Fill Area", row.transform);
        StretchFull(fillArea.GetComponent<RectTransform>());
        var fillAreaRect = fillArea.GetComponent<RectTransform>();
        fillAreaRect.offsetMin = new Vector2(10f, 8f);
        fillAreaRect.offsetMax = new Vector2(-10f, -8f);

        var fill = CreateUIObject("Fill", fillArea.transform);
        StretchFull(fill.GetComponent<RectTransform>());
        var fillImage = fill.AddComponent<Image>();
        fillImage.color = Accent;

        var handleArea = CreateUIObject("Handle Slide Area", row.transform);
        StretchFull(handleArea.GetComponent<RectTransform>());
        var handleAreaRect = handleArea.GetComponent<RectTransform>();
        handleAreaRect.offsetMin = new Vector2(10f, 0f);
        handleAreaRect.offsetMax = new Vector2(-10f, 0f);

        var handle = CreateUIObject("Handle", handleArea.transform);
        var handleRect = handle.GetComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(18f, 22f);
        var handleImage = handle.AddComponent<Image>();
        handleImage.color = Color.white;

        _timeScaleSlider.fillRect = fill.GetComponent<RectTransform>();
        _timeScaleSlider.handleRect = handleRect;
        _timeScaleSlider.targetGraphic = handleImage;
        _timeScaleSlider.SetValueWithoutNotify(GameSettings.DebugTimeScale);
        _timeScaleSlider.onValueChanged.AddListener(OnTimeScaleSliderChanged);
    }

    /// <summary>
    /// Alinea el slider con el valor guardado.
    /// </summary>
    void RefreshTimeScaleSlider()
    {
        if (_timeScaleSlider == null)
            return;

        _timeScaleSlider.SetValueWithoutNotify(GameSettings.DebugTimeScale);
        if (_timeScaleValueLabel != null)
            _timeScaleValueLabel.text = FormatTimeScale(GameSettings.DebugTimeScale);
    }

    /// <summary>
    /// Recorta al paso 0.25 y guarda la velocidad de debug.
    /// </summary>
    void OnTimeScaleSliderChanged(float value)
    {
        GameSettings.SetDebugTimeScale(value);
        var snapped = GameSettings.DebugTimeScale;
        if (_timeScaleSlider != null && !Mathf.Approximately(_timeScaleSlider.value, snapped))
            _timeScaleSlider.SetValueWithoutNotify(snapped);
        if (_timeScaleValueLabel != null)
            _timeScaleValueLabel.text = FormatTimeScale(snapped);
    }

    /// <summary>
    /// Texto tipo x0.25 / x0.5 / x1.
    /// </summary>
    static string FormatTimeScale(float scale)
    {
        if (scale >= 0.99f)
            return "x1";
        if (Mathf.Approximately(scale, 0.5f))
            return "x0.5";
        return "x" + scale.ToString("0.00");
    }

    /// <summary>
    /// Aplica y guarda la resolución y el modo de pantalla elegidos.
    /// </summary>
    async void ApplyDisplay()
    {
        if (_resolutions == null || _resolutions.Length == 0)
            return;

        var index = Mathf.Clamp(_resolutionDropdown.value, 0, _resolutions.Length - 1);
        var res = _resolutions[index];
        GameSettings.ApplyDisplay(res.x, res.y, _fullscreenToggle.isOn);
        RefreshDisplayStatus();
        await Awaitable.NextFrameAsync();
        if (this == null)
            return;
        RefreshDisplayStatus();
    }

    void RefreshAudioSliders()
    {
        _ignoreAudioUi = true;
        if (_masterVolumeSlider != null)
            _masterVolumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
        if (_musicVolumeSlider != null)
            _musicVolumeSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
        if (_sfxVolumeSlider != null)
            _sfxVolumeSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
        RefreshAudioValueLabels();
        _ignoreAudioUi = false;
    }

    void RefreshAudioValueLabels()
    {
        if (_masterVolumeLabel != null)
            _masterVolumeLabel.text = FormatPercent(GameSettings.MasterVolume);
        if (_musicVolumeLabel != null)
            _musicVolumeLabel.text = FormatPercent(GameSettings.MusicVolume);
        if (_sfxVolumeLabel != null)
            _sfxVolumeLabel.text = FormatPercent(GameSettings.SfxVolume);
    }

    static string FormatPercent(float linear)
    {
        return Mathf.RoundToInt(Mathf.Clamp01(linear) * 100f) + "%";
    }

    void OnMasterVolumeChanged(float value)
    {
        if (_ignoreAudioUi)
            return;
        GameSettings.SetMasterVolume(value);
        RefreshAudioValueLabels();
    }

    void OnMusicVolumeChanged(float value)
    {
        if (_ignoreAudioUi)
            return;
        GameSettings.SetMusicVolume(value);
        RefreshAudioValueLabels();
    }

    void OnSfxVolumeChanged(float value)
    {
        if (_ignoreAudioUi)
            return;
        GameSettings.SetSfxVolume(value);
        RefreshAudioValueLabels();
    }

    /// <summary>
    /// Sigue el puntero con el tooltip de gráficos.
    /// </summary>
    void LateUpdate()
    {
        if (_tooltipPanel == null || !_tooltipPanel.activeSelf)
            return;

        PositionGraphicsTooltip(Input.mousePosition);
    }

    /// <summary>
    /// Abre el subpanel de palancas de gráficos.
    /// </summary>
    void ShowAdvancedGraphics()
    {
        _rootPanel.SetActive(false);
        _settingsPanel.SetActive(false);
        _advancedPanel.SetActive(true);
        HideGraphicsTooltip();
        IsSettingsOpen = true;
        RefreshAdvancedGraphicsControls();
    }

    /// <summary>
    /// Subpanel con sliders/toggles y scroll.
    /// </summary>
    void BuildAdvancedGraphicsPanel()
    {
        _advancedPanel = CreatePanel(transform, "AdvancedGraphicsPanel", new Vector2(560f, 700f));
        var layout = _advancedPanel.AddComponent<VerticalLayoutGroup>();
        ConfigureLayout(layout, 14f, 10f);

        CreateTitle(_advancedPanel.transform, "Opciones avanzadas", 28);

        var scrollRoot = CreateUIObject("AdvancedScroll", _advancedPanel.transform);
        var scrollLayout = scrollRoot.AddComponent<LayoutElement>();
        scrollLayout.preferredHeight = 520f;
        scrollLayout.flexibleHeight = 1f;
        var scrollImage = scrollRoot.AddComponent<Image>();
        scrollImage.color = new Color(0.05f, 0.06f, 0.07f, 0.5f);
        var scroll = scrollRoot.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 24f;

        var viewport = CreateUIObject("Viewport", scrollRoot.transform);
        StretchFull(viewport.GetComponent<RectTransform>());
        viewport.AddComponent<Image>().color = Color.white;
        var mask = viewport.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        var content = CreateUIObject("Content", viewport.transform);
        var contentRect = content.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.sizeDelta = new Vector2(0f, 0f);
        var contentLayout = content.AddComponent<VerticalLayoutGroup>();
        ConfigureLayout(contentLayout, 8f, 8f);
        content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.content = contentRect;
        scroll.viewport = viewport.GetComponent<RectTransform>();

        _renderScaleSlider = CreateLabeledSlider(
            content.transform,
            "Escala de render",
            GameSettings.GraphicsMinRenderScale,
            GameSettings.GraphicsMaxRenderScale,
            false,
            TipRenderScale,
            out _renderScaleValueLabel);
        _renderScaleSlider.onValueChanged.AddListener(_ => OnAdvancedGraphicsChanged());

        var aaLabel = CreateLabel(content.transform, "Suavizado", 18, FontStyle.Normal);
        AttachGraphicsTooltip(aaLabel.gameObject, TipAntiAliasing);
        _antiAliasingDropdown = CreateDropdown(content.transform, "AntiAliasingDropdown");
        _antiAliasingDropdown.ClearOptions();
        _antiAliasingDropdown.AddOptions(new List<string> { "Off", "FXAA", "SMAA" });
        _antiAliasingDropdown.onValueChanged.AddListener(_ => OnAdvancedGraphicsChanged());
        AttachGraphicsTooltip(_antiAliasingDropdown.gameObject, TipAntiAliasing);

        var shadowLabel = CreateLabel(content.transform, "Calidad de sombras", 18, FontStyle.Normal);
        AttachGraphicsTooltip(shadowLabel.gameObject, TipShadowQuality);
        _shadowQualityDropdown = CreateDropdown(content.transform, "ShadowQualityDropdown");
        _shadowQualityDropdown.ClearOptions();
        _shadowQualityDropdown.AddOptions(new List<string>
        {
            "Baja (1024)",
            "Media (4096)",
            "Máxima (8192)"
        });
        _shadowQualityDropdown.onValueChanged.AddListener(_ => OnAdvancedGraphicsChanged());
        AttachGraphicsTooltip(_shadowQualityDropdown.gameObject, TipShadowQuality);

        _extraShadowsToggle = CreateLabeledToggle(content.transform, "Sombras de luces extra");
        _extraShadowsToggle.onValueChanged.AddListener(_ => OnAdvancedGraphicsChanged());
        AttachGraphicsTooltip(_extraShadowsToggle.transform.parent.gameObject, TipExtraShadows);

        _ssaoToggle = CreateLabeledToggle(content.transform, "SSAO");
        _ssaoToggle.onValueChanged.AddListener(_ => OnAdvancedGraphicsChanged());
        AttachGraphicsTooltip(_ssaoToggle.transform.parent.gameObject, TipSsao);

        CreateButton(_advancedPanel.transform, "Volver", ShowSettings);
        _advancedPanel.SetActive(false);
    }

    /// <summary>
    /// Recuadro de ayuda junto al cursor.
    /// </summary>
    void BuildGraphicsTooltip()
    {
        var image = CreateImage(transform, "GraphicsTooltip", new Color(0.08f, 0.09f, 0.12f, 0.96f));
        _tooltipPanel = image.gameObject;
        var rect = image.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(280f, 120f);
        image.raycastTarget = false;

        var layout = _tooltipPanel.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(12, 12, 10, 10);
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        var fitter = _tooltipPanel.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        _tooltipText = CreateLabel(_tooltipPanel.transform, string.Empty, 15, FontStyle.Normal);
        _tooltipText.alignment = TextAnchor.UpperLeft;
        _tooltipText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _tooltipText.verticalOverflow = VerticalWrapMode.Overflow;
        _tooltipText.raycastTarget = false;
        var tooltipLayout = _tooltipText.GetComponent<LayoutElement>();
        tooltipLayout.minHeight = 48f;
        tooltipLayout.preferredHeight = 96f;
        tooltipLayout.flexibleHeight = 1f;
        _tooltipPanel.SetActive(false);
    }

    /// <summary>
    /// Muestra el texto de ayuda junto al puntero.
    /// </summary>
    public void ShowGraphicsTooltip(string message)
    {
        if (_tooltipPanel == null || _tooltipText == null)
            return;

        _tooltipText.text = message;
        _tooltipPanel.SetActive(true);
        _tooltipPanel.transform.SetAsLastSibling();
        PositionGraphicsTooltip(Input.mousePosition);
    }

    /// <summary>
    /// Oculta el recuadro de ayuda.
    /// </summary>
    public void HideGraphicsTooltip()
    {
        if (_tooltipPanel != null)
            _tooltipPanel.SetActive(false);
    }

    void PositionGraphicsTooltip(Vector2 screenPosition)
    {
        var canvasRect = (RectTransform)transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect,
                screenPosition,
                null,
                out var local))
            return;

        var rect = _tooltipPanel.GetComponent<RectTransform>();
        var size = rect.sizeDelta;
        var half = canvasRect.rect.size * 0.5f;
        var pos = local + new Vector2(18f, -12f);
        pos.x = Mathf.Clamp(pos.x, -half.x + 8f, half.x - size.x - 8f);
        pos.y = Mathf.Clamp(pos.y, -half.y + size.y + 8f, half.y - 8f);
        rect.anchoredPosition = pos;
    }

    /// <summary>
    /// Baja / Normal / Personalizado según el estado guardado.
    /// </summary>
    void RefreshQualityDropdown()
    {
        if (_qualityDropdown == null)
            return;

        var state = GameSettings.LoadGraphics();
        _ignoreGraphicsUi = true;
        _qualityDropdown.ClearOptions();
        var options = new List<string> { "Baja", "Normal" };
        if (state.Preset == GraphicsQualityPreset.Custom)
            options.Add("Personalizado");
        _qualityDropdown.AddOptions(options);
        if (state.Preset == GraphicsQualityPreset.Low)
            _qualityDropdown.value = 0;
        else if (state.Preset == GraphicsQualityPreset.Normal)
            _qualityDropdown.value = 1;
        else
            _qualityDropdown.value = options.Count - 1;
        _qualityDropdown.RefreshShownValue();
        _ignoreGraphicsUi = false;
    }

    /// <summary>
    /// Rellena sliders avanzados sin marcar Personalizado.
    /// </summary>
    void RefreshAdvancedGraphicsControls()
    {
        var state = GameSettings.LoadGraphics();
        _ignoreGraphicsUi = true;
        if (_renderScaleSlider != null)
            _renderScaleSlider.SetValueWithoutNotify(state.RenderScale);
        if (_antiAliasingDropdown != null)
        {
            _antiAliasingDropdown.SetValueWithoutNotify(state.AntiAliasing);
            _antiAliasingDropdown.RefreshShownValue();
        }

        if (_extraShadowsToggle != null)
            _extraShadowsToggle.SetIsOnWithoutNotify(state.AdditionalLightShadows);
        if (_ssaoToggle != null)
            _ssaoToggle.SetIsOnWithoutNotify(state.Ssao);
        if (_shadowQualityDropdown != null)
        {
            _shadowQualityDropdown.SetValueWithoutNotify(
                GameSettings.ShadowResolutionTierIndex(state.MainLightShadowmapResolution));
            _shadowQualityDropdown.RefreshShownValue();
        }

        RefreshAdvancedValueLabels();
        _ignoreGraphicsUi = false;
    }

    void RefreshAdvancedValueLabels()
    {
        if (_renderScaleValueLabel != null && _renderScaleSlider != null)
            _renderScaleValueLabel.text = Mathf.RoundToInt(_renderScaleSlider.value * 100f) + " %";
    }

    void OnQualityDropdownChanged(int index)
    {
        if (_ignoreGraphicsUi)
            return;

        if (index == 0)
        {
            GameSettings.ApplyGraphics(GameSettings.GetPresetState(GraphicsQualityPreset.Low));
            RefreshQualityDropdown();
            RefreshAdvancedGraphicsControls();
            return;
        }

        if (index == 1)
        {
            GameSettings.ApplyGraphics(GameSettings.GetPresetState(GraphicsQualityPreset.Normal));
            RefreshQualityDropdown();
            RefreshAdvancedGraphicsControls();
            return;
        }

        RefreshQualityDropdown();
    }

    void OnAdvancedGraphicsChanged()
    {
        if (_ignoreGraphicsUi)
            return;

        var current = GameSettings.LoadGraphics();
        var state = ReadAdvancedGraphicsControls();
        state.ShadowCascadeCount = current.ShadowCascadeCount;
        state.SoftShadows = current.SoftShadows;
        var shadowTier = _shadowQualityDropdown != null ? _shadowQualityDropdown.value : 0;
        if (shadowTier >= 1)
        {
            state.ShadowCascadeCount = 2;
            state.SoftShadows = false;
        }

        state = GameSettings.ResolvePresetLabel(state);
        GameSettings.ApplyGraphics(state);
        RefreshAdvancedValueLabels();
        RefreshQualityDropdown();
    }

    GraphicsSettingsState ReadAdvancedGraphicsControls()
    {
        var shadowTier = _shadowQualityDropdown != null ? _shadowQualityDropdown.value : 1;
        return new GraphicsSettingsState
        {
            RenderScale = _renderScaleSlider != null ? _renderScaleSlider.value : GameSettings.GraphicsMaxRenderScale,
            ShadowDistance = GameSettings.GraphicsLockedShadowDistance,
            AntiAliasing = _antiAliasingDropdown != null ? _antiAliasingDropdown.value : 0,
            FarClip = GameSettings.GraphicsLockedFarClip,
            AdditionalLightShadows = _extraShadowsToggle != null && _extraShadowsToggle.isOn,
            Ssao = _ssaoToggle != null && _ssaoToggle.isOn,
            MainLightShadowmapResolution = GameSettings.ShadowResolutionFromTierIndex(shadowTier),
        };
    }

    /// <summary>
    /// Slider con etiqueta de nombre y valor (%, m).
    /// </summary>
    Slider CreateLabeledSlider(
        Transform parent,
        string label,
        float min,
        float max,
        bool wholeNumbers,
        string tooltip,
        out Text valueLabel)
    {
        var header = CreateUIObject(label + "Header", parent);
        header.AddComponent<LayoutElement>().preferredHeight = 28f;
        var headerLayout = header.AddComponent<HorizontalLayoutGroup>();
        headerLayout.spacing = 10f;
        headerLayout.childAlignment = TextAnchor.MiddleLeft;
        headerLayout.childForceExpandWidth = false;
        headerLayout.childForceExpandHeight = true;
        headerLayout.childControlWidth = true;
        headerLayout.childControlHeight = true;

        var nameText = CreateLabel(header.transform, label, 18, FontStyle.Normal);
        nameText.alignment = TextAnchor.MiddleLeft;
        nameText.GetComponent<LayoutElement>().flexibleWidth = 1f;

        valueLabel = CreateLabel(header.transform, string.Empty, 18, FontStyle.Bold);
        valueLabel.alignment = TextAnchor.MiddleRight;
        valueLabel.color = Accent;
        valueLabel.GetComponent<LayoutElement>().preferredWidth = 72f;

        var row = CreateUIObject(label + "Slider", parent);
        row.AddComponent<LayoutElement>().preferredHeight = 28f;
        var background = row.AddComponent<Image>();
        background.color = ButtonColor;

        var slider = row.AddComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = wholeNumbers;
        slider.direction = Slider.Direction.LeftToRight;

        var fillArea = CreateUIObject("Fill Area", row.transform);
        StretchFull(fillArea.GetComponent<RectTransform>());
        var fillAreaRect = fillArea.GetComponent<RectTransform>();
        fillAreaRect.offsetMin = new Vector2(10f, 8f);
        fillAreaRect.offsetMax = new Vector2(-10f, -8f);

        var fill = CreateUIObject("Fill", fillArea.transform);
        StretchFull(fill.GetComponent<RectTransform>());
        fill.AddComponent<Image>().color = Accent;

        var handleArea = CreateUIObject("Handle Slide Area", row.transform);
        StretchFull(handleArea.GetComponent<RectTransform>());
        var handleAreaRect = handleArea.GetComponent<RectTransform>();
        handleAreaRect.offsetMin = new Vector2(10f, 0f);
        handleAreaRect.offsetMax = new Vector2(-10f, 0f);

        var handle = CreateUIObject("Handle", handleArea.transform);
        var handleRect = handle.GetComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(18f, 22f);
        var handleImage = handle.AddComponent<Image>();
        handleImage.color = Color.white;

        slider.fillRect = fill.GetComponent<RectTransform>();
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImage;
        if (!string.IsNullOrEmpty(tooltip))
        {
            AttachGraphicsTooltip(header, tooltip);
            AttachGraphicsTooltip(row, tooltip);
        }

        return slider;
    }

    void AttachGraphicsTooltip(GameObject target, string message)
    {
        if (target == null)
            return;

        if (target.GetComponent<Graphic>() == null)
        {
            var image = target.AddComponent<Image>();
            image.color = Color.clear;
            image.raycastTarget = true;
        }

        var hover = target.GetComponent<UiHoverTooltip>();
        if (hover == null)
            hover = target.AddComponent<UiHoverTooltip>();
        hover.Configure(this, message);
    }

    /// <summary>
    /// Actualiza el texto de cada fila con el binding efectivo.
    /// </summary>
    void RefreshBindingLabels()
    {
        for (var i = 0; i < _rebindRows.Count; i++)
        {
            var row = _rebindRows[i];
            if (row.BindingLabel != null)
                row.BindingLabel.text = GetBindingLabel(row);
        }
    }

    /// <summary>
    /// Quita overrides y vuelve a las teclas por defecto.
    /// </summary>
    void ResetBindings()
    {
        CancelRebind();
        GameSettings.ResetBindingOverrides();
        RefreshBindingLabels();
    }

    /// <summary>
    /// Escucha la siguiente tecla o botón de ratón para esa acción.
    /// </summary>
    void BeginRebind(RebindRow row)
    {
        if (IsRebinding)
            return;

        var action = FindPlayerAction(row.ActionName);
        if (action == null)
            return;

        var bindingIndex = FindBindingIndex(action, row.CompositePart, row.Gamepad);
        if (bindingIndex < 0)
            return;

        CancelRebind();
        IsRebinding = true;
        _rebindOverlay.SetActive(true);
        _rebindOverlayText.text = row.Gamepad
            ? "Pulsa un botón para «" + row.Label + "»\nEscape o Start cancela"
            : "Pulsa una tecla para «" + row.Label + "»\nEscape cancela";

        action.Disable();
        var op = action
            .PerformInteractiveRebinding(bindingIndex)
            .WithCancelingThrough("<Keyboard>/escape")
            .WithControlsExcluding("<Mouse>/position")
            .WithControlsExcluding("<Mouse>/delta")
            .WithControlsExcluding("<Pointer>/position")
            .WithControlsExcluding("<Pointer>/delta")
            .WithControlsExcluding("<Gamepad>/leftStick")
            .WithControlsExcluding("<Gamepad>/rightStick")
            .OnComplete(_ => FinishRebind(action, save: true))
            .OnCancel(_ => FinishRebind(action, save: false));
        if (row.Gamepad)
        {
            op = op
                .WithCancelingThrough("<Gamepad>/start")
                .WithExpectedControlType("Button");
        }

        _rebindOperation = op.Start();
    }

    /// <summary>
    /// Cierra el listening, opcionalmente guarda y refresca etiquetas.
    /// </summary>
    void FinishRebind(InputAction action, bool save)
    {
        _rebindOperation?.Dispose();
        _rebindOperation = null;
        IsRebinding = false;
        _suppressMenuBackUntilFrame = Time.frameCount;
        if (_rebindOverlay != null)
            _rebindOverlay.SetActive(false);

        if (action != null && !GamePause.IsPaused)
            action.Enable();
        if (save)
            GameSettings.SaveBindingOverrides();
        RefreshBindingLabels();
    }

    /// <summary>
    /// Aborta el listening si hay una operación en curso.
    /// </summary>
    void CancelRebind()
    {
        if (_rebindOperation == null)
        {
            IsRebinding = false;
            if (_rebindOverlay != null)
                _rebindOverlay.SetActive(false);
            return;
        }

        _rebindOperation.Cancel();
    }

    /// <summary>
    /// Texto legible del binding de teclado/ratón de esa fila.
    /// </summary>
    static string GetBindingLabel(RebindRow row)
    {
        var action = FindPlayerAction(row.ActionName);
        if (action == null)
            return "—";

        var index = FindBindingIndex(action, row.CompositePart, row.Gamepad);
        if (index < 0)
            return "—";

        var display = action.GetBindingDisplayString(index, InputBinding.DisplayStringOptions.DontIncludeInteractions);
        return string.IsNullOrEmpty(display) ? "—" : display;
    }

    /// <summary>
    /// Acción del mapa Player en el asset project-wide.
    /// </summary>
    static InputAction FindPlayerAction(string actionName)
    {
        var asset = InputSystem.actions;
        if (asset == null)
            return null;

        var map = asset.FindActionMap(PlayerMapName, throwIfNotFound: false);
        return map != null ? map.FindAction(actionName, throwIfNotFound: false) : null;
    }

    /// <summary>
    /// Índice del binding de teclado/ratón, o de una parte del compuesto Move.
    /// </summary>
    static int FindBindingIndex(InputAction action, string compositePart, bool gamepad)
    {
        var bindings = action.bindings;
        for (var i = 0; i < bindings.Count; i++)
        {
            var binding = bindings[i];
            if (!MatchesScheme(binding, gamepad))
                continue;
            if (!string.IsNullOrEmpty(compositePart))
            {
                if (!binding.isPartOfComposite)
                    continue;
                if (!string.Equals(binding.name, compositePart, StringComparison.OrdinalIgnoreCase))
                    continue;
                return i;
            }

            if (binding.isComposite || binding.isPartOfComposite)
                continue;
            return i;
        }

        return -1;
    }

    /// <summary>
    /// True si el binding pertenece al grupo Keyboard&Mouse o a teclado/ratón por path.
    /// </summary>
    static bool MatchesScheme(InputBinding binding, bool gamepad)
    {
        return gamepad ? IsGamepadBinding(binding) : IsKeyboardOrMouseBinding(binding);
    }

    static bool IsGamepadBinding(InputBinding binding)
    {
        var groups = binding.groups ?? string.Empty;
        if (groups.IndexOf("Gamepad", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        var path = binding.path ?? string.Empty;
        return path.IndexOf("<Gamepad>", StringComparison.OrdinalIgnoreCase) >= 0
            || path.IndexOf("Gamepad", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsKeyboardOrMouseBinding(InputBinding binding)
    {
        if (IsGamepadBinding(binding))
            return false;
        var groups = binding.groups ?? string.Empty;
        if (groups.IndexOf("Keyboard&Mouse", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        var path = binding.path ?? string.Empty;
        return path.IndexOf("Keyboard", StringComparison.OrdinalIgnoreCase) >= 0
            || path.IndexOf("Mouse", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>
    /// Crea EventSystem + InputSystemUIInputModule si la escena no tiene uno.
    /// </summary>
    static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null)
            return;

        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>();
    }

    /// <summary>
    /// Columna de Configuración (resolución o calidad) dentro de una fila de dos.
    /// </summary>
    static Transform CreateSettingsColumn(Transform parent, string name)
    {
        var go = CreateUIObject(name, parent);
        go.AddComponent<LayoutElement>().flexibleWidth = 1f;
        var layout = go.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 8f;
        layout.padding = new RectOffset(0, 0, 0, 0);
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        return go.transform;
    }

    /// <summary>
    /// Panel centrado con fondo oscuro.
    /// </summary>
    static GameObject CreatePanel(Transform parent, string name, Vector2 size)
    {
        var image = CreateImage(parent, name, PanelColor);
        var rect = image.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        image.raycastTarget = true;
        return image.gameObject;
    }

    /// <summary>
    /// Título centrado para los paneles.
    /// </summary>
    static Text CreateTitle(Transform parent, string text, int size)
    {
        var label = CreateLabel(parent, text, size, FontStyle.Bold);
        label.alignment = TextAnchor.MiddleCenter;
        label.color = TitleGold;
        label.GetComponent<LayoutElement>().preferredHeight = size + 16f;

        var rule = CreateImage(parent, text + "Rule", TitleGold);
        rule.raycastTarget = false;
        var ruleLayout = rule.gameObject.AddComponent<LayoutElement>();
        ruleLayout.preferredHeight = 3f;
        ruleLayout.preferredWidth = 180f;
        ruleLayout.flexibleWidth = 0f;
        return label;
    }

    /// <summary>
    /// Botón de menú con texto blanco.
    /// </summary>
    static Button CreateButton(Transform parent, string text, UnityEngine.Events.UnityAction onClick)
    {
        var go = CreateUIObject(text + "Button", parent);
        go.AddComponent<LayoutElement>().preferredHeight = 44f;
        var image = go.AddComponent<Image>();
        image.color = ButtonColor;
        var button = go.AddComponent<Button>();
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = ButtonHover;
        colors.pressedColor = Accent;
        colors.selectedColor = ButtonHover;
        button.colors = colors;
        if (onClick != null)
            button.onClick.AddListener(onClick);
        go.AddComponent<UiSfxHook>();

        var label = CreateLabel(go.transform, text, 18, FontStyle.Bold);
        StretchFull(label.rectTransform);
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Ink;
        label.raycastTarget = false;
        return button;
    }

    /// <summary>
    /// Dropdown uGUI con template mínimo (viewport + item).
    /// </summary>
    static Dropdown CreateDropdown(Transform parent, string name)
    {
        var root = CreateUIObject(name, parent);
        root.AddComponent<LayoutElement>().preferredHeight = 40f;
        var background = root.AddComponent<Image>();
        background.color = ButtonColor;
        var dropdown = root.AddComponent<Dropdown>();

        var caption = CreateLabel(root.transform, "Resolución", 16, FontStyle.Normal);
        StretchFull(caption.rectTransform);
        caption.alignment = TextAnchor.MiddleCenter;
        caption.raycastTarget = false;

        var template = CreateUIObject("Template", root.transform);
        var templateRect = template.GetComponent<RectTransform>();
        templateRect.anchorMin = new Vector2(0f, 0f);
        templateRect.anchorMax = new Vector2(1f, 0f);
        templateRect.pivot = new Vector2(0.5f, 1f);
        templateRect.anchoredPosition = Vector2.zero;
        templateRect.sizeDelta = new Vector2(0f, 180f);
        template.AddComponent<Image>().color = new Color(0.1f, 0.11f, 0.13f, 1f);
        var scroll = template.AddComponent<ScrollRect>();
        scroll.horizontal = false;

        var viewport = CreateUIObject("Viewport", template.transform);
        StretchFull(viewport.GetComponent<RectTransform>());
        viewport.AddComponent<Image>().color = Color.white;
        var mask = viewport.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        var content = CreateUIObject("Content", viewport.transform);
        var contentRect = content.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.sizeDelta = new Vector2(0f, 32f);
        var contentLayout = content.AddComponent<VerticalLayoutGroup>();
        contentLayout.childForceExpandHeight = false;
        contentLayout.childForceExpandWidth = true;
        contentLayout.childControlHeight = true;
        contentLayout.childControlWidth = true;
        var fitter = content.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var item = CreateUIObject("Item", content.transform);
        item.AddComponent<LayoutElement>().preferredHeight = 32f;
        var itemImage = item.AddComponent<Image>();
        itemImage.color = new Color(0.18f, 0.2f, 0.24f, 1f);
        var toggle = item.AddComponent<Toggle>();
        toggle.targetGraphic = itemImage;

        var itemLabel = CreateLabel(item.transform, "Item Label", 16, FontStyle.Normal);
        StretchFull(itemLabel.rectTransform);
        itemLabel.alignment = TextAnchor.MiddleCenter;
        itemLabel.raycastTarget = false;

        scroll.content = contentRect;
        scroll.viewport = viewport.GetComponent<RectTransform>();
        dropdown.targetGraphic = background;
        dropdown.template = templateRect;
        dropdown.captionText = caption;
        dropdown.itemText = itemLabel;
        template.SetActive(false);
        return dropdown;
    }

    /// <summary>
    /// Toggle con caja y etiqueta a la derecha.
    /// </summary>
    static Toggle CreateLabeledToggle(Transform parent, string label)
    {
        var row = CreateUIObject(label + "Toggle", parent);
        row.AddComponent<LayoutElement>().preferredHeight = 40f;
        var layout = row.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;
        layout.childControlWidth = true;
        layout.childControlHeight = true;

        var box = CreateUIObject("Box", row.transform);
        box.AddComponent<LayoutElement>().preferredWidth = 28f;
        var boxImage = box.AddComponent<Image>();
        boxImage.color = ButtonColor;

        var check = CreateUIObject("Checkmark", box.transform);
        StretchFull(check.GetComponent<RectTransform>());
        var checkImage = check.AddComponent<Image>();
        checkImage.color = Accent;

        var toggle = box.AddComponent<Toggle>();
        toggle.targetGraphic = boxImage;
        toggle.graphic = checkImage;
        toggle.isOn = Screen.fullScreen;

        var text = CreateLabel(row.transform, label, 18, FontStyle.Normal);
        text.alignment = TextAnchor.MiddleLeft;
        text.GetComponent<LayoutElement>().flexibleWidth = 1f;
        return toggle;
    }

    /// <summary>
    /// Texto uGUI con la fuente builtin.
    /// </summary>
    static Text CreateLabel(Transform parent, string text, int size, FontStyle style)
    {
        var go = CreateUIObject(text + "Label", parent);
        var uiText = go.AddComponent<Text>();
        uiText.font = ResolveUiFont();
        uiText.fontSize = size;
        uiText.fontStyle = style;
        uiText.color = Ink;
        uiText.text = text;
        uiText.alignment = TextAnchor.MiddleLeft;
        uiText.horizontalOverflow = HorizontalWrapMode.Overflow;
        uiText.verticalOverflow = VerticalWrapMode.Overflow;
        if (go.GetComponent<LayoutElement>() == null)
            go.AddComponent<LayoutElement>().preferredHeight = size + 10f;
        return uiText;
    }

    /// <summary>
    /// Image de color sólido.
    /// </summary>
    static Image CreateImage(Transform parent, string name, Color color)
    {
        var go = CreateUIObject(name, parent);
        var image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = true;
        return image;
    }

    /// <summary>
    /// RectTransform vacío hijo de parent.
    /// </summary>
    static GameObject CreateUIObject(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    /// <summary>
    /// Padding y spacing de un VerticalLayoutGroup de menú.
    /// </summary>
    static void ConfigureLayout(VerticalLayoutGroup layout, float padding, float spacing)
    {
        layout.padding = new RectOffset((int)padding, (int)padding, (int)padding, (int)padding);
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
    }

    /// <summary>
    /// Ancla el rect a los cuatro bordes del padre.
    /// </summary>
    static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// Fuente builtin de Unity (LegacyRuntime o Arial).
    /// </summary>
    static Font ResolveUiFont()
    {
        var cinzel = Resources.Load<Font>("UI/Cinzel");
        if (cinzel != null)
            return cinzel;

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null)
            return font;

        return Resources.GetBuiltinResource<Font>("Arial.ttf");
    }

    sealed class RebindRow
    {
        public string Label;
        public string ActionName;
        public string CompositePart;
        public bool Gamepad;
        public Text BindingLabel;
        public Button Button;
    }
}

/// <summary>
/// Dispara el tooltip de gráficos al pasar el puntero por un control del menú.
/// </summary>
public sealed class UiHoverTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    PauseMenuView _host;
    string _message;

    /// <summary>
    /// Asigna el menú y el texto a mostrar.
    /// </summary>
    public void Configure(PauseMenuView host, string message)
    {
        _host = host;
        _message = message;
    }

    /// <summary>
    /// Muestra el recuadro.
    /// </summary>
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_host != null)
            _host.ShowGraphicsTooltip(_message);
    }

    /// <summary>
    /// Oculta el recuadro.
    /// </summary>
    public void OnPointerExit(PointerEventData eventData)
    {
        if (_host != null)
            _host.HideGraphicsTooltip();
    }
}
