using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Tutorial del volcán: letras 3D sobre el ángel. No avanza hasta que se hace
/// la acción del paso. El último paso (golpe) saca un demonio del pack importado.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public sealed class CombatTutorial : MonoBehaviour
{
    const string DevilAssetPath = "Assets/SimpleAssets/Demons/Devil/Prefab/Devil_Red (Origin).prefab";
    const string DuendePrefabPath = "Assets/Prefabs/Enemies/Duende.prefab";
    const float AngelPushMeters = 14f;
    const float BossPushMeters = 12f;
    const float StickThreshold = 0.45f;
    const float DevilDistance = 7.5f;
    const int TutorialMissingHealth = 20;

    enum Step
    {
        Move,
        Dodge,
        Heal,
        LockOn,
        Attack,
        Done
    }

    static readonly Color Gold = new Color(0.96f, 0.82f, 0.45f, 1f);
    static readonly Color Depth = new Color(0.28f, 0.05f, 0.04f, 1f);

    Step _step = Step.Move;
    PlayerInputReader _input;
    Transform _angel;
    Transform _promptRoot;
    Text _glyph;
    Text _glyphDepth;
    Text _caption;
    Text _captionDepth;
    Text _worldGlyph;
    GameObject _screenRoot;
    bool _spawned;
    bool _stepJustChanged;
    bool _preferGamepad;
    int _holdSeparationFrames;
    bool _targetsReady;
    Vector3 _angelTarget;
    Vector3 _bossTarget;
    Transform _boss;
    static Transform _pendingAngel;
    static bool _skipVisit;

    /// <summary>
    /// La revancha entra al combate. El tutorial no se arma en esa carga.
    /// </summary>
    public static void SkipNextVisit()
    {
        _skipVisit = true;
        BossMotor.TutorialHoldsChase = false;
    }

    /// <summary>
    /// Lo llama el ángel al entrar al volcán. Así arranca aunque la escena
    /// no se llame exactamente como el menú espera.
    /// </summary>
    public static void Ensure(PlayerInputReader reader)
    {
        if (reader == null || reader.gameObject.scene.name == "MainMenu")
            return;

        if (_skipVisit)
        {
            BossMotor.TutorialHoldsChase = false;
            return;
        }

        if (UnityEngine.Object.FindAnyObjectByType<CombatTutorial>() != null)
            return;

        _pendingAngel = reader.transform;
        var host = new GameObject("CombatTutorial");
        host.AddComponent<CombatTutorial>();
    }

    /// <summary>
    /// Se engancha antes de la primera escena. Jugar carga el volcán después
    /// del menú, y AfterSceneLoad solo corre una vez, en el menú.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    /// <summary>
    /// Crea el tutorial cuando el volcán ya está activo.
    /// </summary>
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu")
        {
            _skipVisit = false;
            return;
        }

        if (scene.name != "Volcan")
            return;

        if (_skipVisit)
        {
            BossMotor.TutorialHoldsChase = false;
            return;
        }

        if (UnityEngine.Object.FindAnyObjectByType<CombatTutorial>() != null)
            return;

        var host = new GameObject("CombatTutorial");
        host.AddComponent<CombatTutorial>();
    }

    /// <summary>
    /// Frena al jefe y arma el letrero antes de que mida la distancia.
    /// </summary>
    void Awake()
    {
        BossMotor.TutorialHoldsChase = true;
        _pendingAngel = null;
        _angel = FindAngel();
        _holdSeparationFrames = 8;
        BuildPrompt();
    }

    /// <summary>
    /// Separa al ángel y al jefe cuando los colliders del suelo ya existen.
    /// </summary>
    void Start()
    {
        StartCoroutine(BeginWhenReady());
    }

    /// <summary>
    /// La letra de pantalla no es hija de este objeto: se apaga con él.
    /// </summary>
    void OnDestroy()
    {
        if (_screenRoot != null)
            Destroy(_screenRoot);
    }

    /// <summary>
    /// Espera un frame para el suelo y el spawn, y reintenta si el ángel aún no está.
    /// </summary>
    IEnumerator BeginWhenReady()
    {
        yield return null;
        for (var i = 0; i < 60; i++)
        {
            _angel = FindAngel();
            if (_angel != null)
            {
                VolcanPlayerSpawn.Apply();
                SeparateFromBoss();
                PrepareHealPractice();
                for (var n = 0; n < 180; n++)
                {
                    VolcanPlayerSpawn.EnsureHealBreadcrumb();
                    if (UnityEngine.Object.FindFirstObjectByType<HealPickup>(FindObjectsInactive.Exclude) != null)
                        yield break;
                    yield return null;
                }

                yield break;
            }

            yield return null;
        }

        BossMotor.TutorialHoldsChase = false;
        Destroy(gameObject);
    }

    /// <summary>
    /// Espera la acción del paso actual. El dispositivo que se usó cambia la letra.
    /// </summary>
    void Update()
    {
        if (_step == Step.Done || _angel == null)
            return;

        if (_input == null)
            _input = _angel.GetComponent<PlayerInputReader>();

        NoteDevice();
        RefreshPrompt(_preferGamepad);

        if (_stepJustChanged)
        {
            _stepJustChanged = false;
            return;
        }

        if (GamePause.IsPaused)
            return;

        if (_input == null)
            return;

        if (_step == Step.Move && _input.MoveInput.magnitude >= StickThreshold)
            Advance();
        else if (_step == Step.Dodge && _input.DodgePressedThisFrame)
            Advance();
        else if (_step == Step.Heal && _input.HealPressedThisFrame && HasHealCharge())
            Advance();
        else if (_step == Step.LockOn && _input.LockOnPressedThisFrame)
            Advance();
        else if (_step == Step.Attack && _input.AttackPressedThisFrame)
            Advance();
    }

    /// <summary>
    /// El letrero sigue la cabeza y mira a la cámara.
    /// </summary>
    void LateUpdate()
    {
        if (_promptRoot == null || _angel == null || _step == Step.Done)
            return;

        var worldPos = _angel.position + Vector3.up * 2.35f;
        var cam = Camera.main;
        if (cam == null)
            return;

        if (IsWorldPromptBlocked(cam, worldPos))
        {
            var screen = cam.WorldToScreenPoint(_angel.position + Vector3.up * 1.8f);
            if (screen.z < 0.2f)
                screen.z = 0.2f;
            screen.x = Mathf.Clamp(screen.x, Screen.width * 0.16f, Screen.width * 0.84f);
            screen.y = Mathf.Clamp(screen.y, Screen.height * 0.22f, Screen.height * 0.72f);
            var ray = cam.ScreenPointToRay(screen);
            worldPos = ray.GetPoint(4.2f);
        }

        _promptRoot.position = worldPos;
        var away = _promptRoot.position - cam.transform.position;
        away.y = 0f;
        if (away.sqrMagnitude > 0.001f)
            _promptRoot.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);

        if (_holdSeparationFrames > 0 && _targetsReady)
        {
            _holdSeparationFrames--;
            if (!VolcanPlayerSpawn.HasPlayerMarker())
                PlaceOnGround(_angel, _angelTarget);
            if (_boss != null)
                PlaceOnGround(_boss, _bossTarget);
        }
    }

    bool IsWorldPromptBlocked(Camera cam, Vector3 worldPos)
    {
        var viewport = cam.WorldToViewportPoint(worldPos);
        if (viewport.z < 0.35f
            || viewport.x < 0.08f || viewport.x > 0.92f
            || viewport.y < 0.12f || viewport.y > 0.88f)
            return true;

        var origin = cam.transform.position + cam.transform.forward * 0.35f;
        if (!Physics.Linecast(origin, worldPos, out var hit, ~0, QueryTriggerInteraction.Ignore))
            return false;
        if (hit.transform == null)
            return false;
        if (hit.transform == _angel || hit.transform.IsChildOf(_angel))
            return false;
        return true;
    }

    /// <summary>
    /// Avanza un paso. El duende sale al llegar a enfocar, y el golpe es el último.
    /// </summary>
    void Advance()
    {
        _stepJustChanged = true;
        if (_step == Step.Move)
        {
            _step = Step.Dodge;
            return;
        }

        if (_step == Step.Dodge)
        {
            _step = Step.Heal;
            return;
        }

        if (_step == Step.Heal)
        {
            _step = Step.LockOn;
            if (!HasPathGoblin())
                SpawnDevil();
            return;
        }

        if (_step == Step.LockOn)
        {
            _step = Step.Attack;
            return;
        }

        _step = Step.Done;
        BossMotor.TutorialHoldsChase = false;
        _holdSeparationFrames = 0;
        if (_promptRoot != null)
            Destroy(_promptRoot.gameObject);
        if (_screenRoot != null)
            Destroy(_screenRoot);
    }

    /// <summary>
    /// Baja 20 de vida. La carga se recoge en el HealGlow del camino.
    /// </summary>
    void PrepareHealPractice()
    {
        if (_angel == null)
            return;

        var health = _angel.GetComponent<Health>();
        if (health != null)
            health.SetCurrent(health.MaxHealth - TutorialMissingHealth);
    }

    bool HasHealCharge()
    {
        if (_angel == null)
            return false;
        var heal = _angel.GetComponent<PlayerHealUse>();
        return heal != null && heal.Charges > 0;
    }

    static bool HasPathGoblin()
    {
        var motors = UnityEngine.Object.FindObjectsByType<DuendeMotor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < motors.Length; i++)
        {
            if (motors[i] != null && motors[i].IsPooledLive && !motors[i].HoldStill)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Cambia la letra cuando se usa el mando o el teclado. Un mando enchufado
    /// en reposo no cuenta: hace falta mover el stick o pulsar un botón.
    /// </summary>
    void NoteDevice()
    {
        var pad = Gamepad.current;
        if (pad != null)
        {
            if (pad.leftStick.ReadValue().magnitude >= 0.35f
                || pad.rightStick.ReadValue().magnitude >= 0.35f
                || pad.dpad.ReadValue().sqrMagnitude > 0.1f
                || pad.buttonSouth.wasPressedThisFrame
                || pad.buttonNorth.wasPressedThisFrame
                || pad.buttonEast.wasPressedThisFrame
                || pad.buttonWest.wasPressedThisFrame
                || pad.leftShoulder.wasPressedThisFrame
                || pad.rightShoulder.wasPressedThisFrame
                || pad.leftTrigger.wasPressedThisFrame
                || pad.rightTrigger.wasPressedThisFrame
                || pad.leftStickButton.wasPressedThisFrame
                || pad.rightStickButton.wasPressedThisFrame
                || pad.startButton.wasPressedThisFrame
                || pad.selectButton.wasPressedThisFrame)
                _preferGamepad = true;
        }

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            _preferGamepad = false;

        var mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.delta.ReadValue().sqrMagnitude > 4f))
            _preferGamepad = false;
    }

    /// <summary>
    /// Letra del paso según el dispositivo y el binding actual.
    /// </summary>
    void RefreshPrompt(bool gamepad)
    {
        if (_glyph == null)
            return;

        if (_step == Step.Move)
            SetLetters(BindingGlyph("Move", gamepad, gamepad ? "LS" : "WASD"), "moverte", gamepad ? 72 : 56);
        else if (_step == Step.Dodge)
            SetLetters(BindingGlyph("Dodge", gamepad, gamepad ? "B" : "SHIFT"), "esquiva", 64);
        else if (_step == Step.Heal)
            SetLetters(BindingGlyph("Heal", gamepad, gamepad ? "ARRIBA" : "R"), "curarte", 56);
        else if (_step == Step.LockOn)
            SetLetters(BindingGlyph("LockOn", gamepad, gamepad ? "R3" : "Q"), "enfoca", 64);
        else
            SetLetters(BindingGlyph("Attack", gamepad, gamepad ? "X" : "CLICK"), "golpea", 64);
    }

    static string BindingGlyph(string actionName, bool gamepad, string fallback)
    {
        var asset = InputSystem.actions;
        if (asset == null)
            return fallback;
        var action = asset.FindAction("Player/" + actionName, throwIfNotFound: false);
        if (action == null)
            return fallback;

        for (var i = 0; i < action.bindings.Count; i++)
        {
            var binding = action.bindings[i];
            var groups = binding.groups ?? string.Empty;
            var path = binding.path ?? string.Empty;
            var isPad = groups.IndexOf("Gamepad", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("<Gamepad>", StringComparison.OrdinalIgnoreCase) >= 0;
            if (gamepad != isPad)
                continue;
            if (!gamepad && path.IndexOf("Arrow", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            if (!gamepad && binding.isPartOfComposite)
                continue;
            if (binding.isComposite && gamepad)
                continue;
            if (binding.isComposite)
            {
                var display = action.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions);
                if (string.IsNullOrEmpty(display))
                    return fallback;
                display = display.Replace("/", " ").ToUpperInvariant();
                if (actionName == "Move" && !gamepad && (display.IndexOf("FLECHA", StringComparison.OrdinalIgnoreCase) >= 0 || display.Length > 18))
                    return fallback;
                return display;
            }

            if (binding.isPartOfComposite)
                continue;
            var label = action.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions);
            return string.IsNullOrEmpty(label) ? fallback : label.ToUpperInvariant();
        }

        return fallback;
    }

    /// <summary>
    /// Escribe la letra y su copia hundida para que se lea con volumen.
    /// </summary>
    void SetLetters(string glyph, string caption, int glyphSize)
    {
        _glyph.text = glyph;
        _glyph.fontSize = 42;
        _glyphDepth.text = glyph;
        _glyphDepth.fontSize = 72;
        _worldGlyph.text = glyph;
        _worldGlyph.fontSize = 72;
        _caption.text = caption;
        _caption.fontSize = 22;
        _captionDepth.text = caption;
        _captionDepth.fontSize = 36;
    }

    /// <summary>
    /// Letra grande en pantalla y otra encima de la cabeza, mirando a la cámara.
    /// </summary>
    void BuildPrompt()
    {
        var font = Resources.Load<Font>("UI/Cinzel");
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var screen = new GameObject("TutorialScreen");
        _screenRoot = screen;
        var screenCanvas = screen.AddComponent<Canvas>();
        screenCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        screenCanvas.sortingOrder = 150;
        var scaler = screen.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _glyph = MakePlate(screen.transform, "Glyph", font, Gold, new Vector2(0f, -28f));
        _glyph.fontSize = 42;
        _glyph.alignment = TextAnchor.MiddleCenter;
        _glyph.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        _glyph.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        _glyph.rectTransform.pivot = new Vector2(0.5f, 1f);
        _glyph.rectTransform.sizeDelta = new Vector2(720f, 56f);
        _caption = MakePlate(screen.transform, "Caption", font, Gold, new Vector2(0f, -84f));
        _caption.fontSize = 22;
        _caption.alignment = TextAnchor.MiddleCenter;
        _caption.rectTransform.anchorMin = new Vector2(0.5f, 1f);
        _caption.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        _caption.rectTransform.pivot = new Vector2(0.5f, 1f);
        _caption.rectTransform.sizeDelta = new Vector2(720f, 36f);

        var root = new GameObject("TutorialPrompt");
        root.transform.SetParent(transform, false);
        _promptRoot = root.transform;
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(500f, 280f);
        rect.localScale = Vector3.one * 0.015f;

        _glyphDepth = MakePlate(root.transform, "GlyphDepth", font, Depth, new Vector2(8f, -8f));
        _glyphDepth.fontSize = 72;
        _worldGlyph = MakePlate(root.transform, "Glyph", font, Gold, new Vector2(0f, 12f));
        _worldGlyph.fontSize = 72;
        _captionDepth = MakePlate(root.transform, "CaptionDepth", font, Depth, new Vector2(4f, -70f));
        _captionDepth.fontSize = 36;
        RefreshPrompt(false);
    }

    /// <summary>
    /// Una letra del letrero. El canvas del mundo ya trae la escala.
    /// </summary>
    static Text MakePlate(Transform parent, string name, Font font, Color color, Vector2 anchored)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var plate = go.AddComponent<RectTransform>();
        plate.sizeDelta = new Vector2(480f, 160f);
        plate.anchoredPosition = anchored;
        var text = go.AddComponent<Text>();
        text.font = font;
        text.fontSize = 180;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>
    /// Si hay spawning point, el ángel no se mueve. El jefe sí se separa un poco.
    /// </summary>
    void SeparateFromBoss()
    {
        if (_angel == null)
            return;

        var keepAngel = VolcanPlayerSpawn.HasPlayerMarker();
        if (!_targetsReady)
        {
            var bossObject = GameObject.Find("ImmortalDemonic");
            if (bossObject == null)
                return;

            _boss = bossObject.transform;
            var away = _angel.position - _boss.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
                away = Vector3.back;
            away.Normalize();

            _angelTarget = keepAngel ? _angel.position : _angel.position + away * AngelPushMeters;
            _bossTarget = _boss.position - away * BossPushMeters;
            _targetsReady = true;
        }

        if (!keepAngel)
            PlaceOnGround(_angel, _angelTarget);
        if (_boss != null)
            PlaceOnGround(_boss, _bossTarget);

        if (_boss == null)
            return;

        if (!keepAngel)
        {
            var face = _boss.position - _angel.position;
            face.y = 0f;
            if (face.sqrMagnitude > 0.01f)
            {
                _angel.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
                _boss.rotation = Quaternion.LookRotation(-face.normalized, Vector3.up);
            }
        }

        var motor = _boss.GetComponent<BossMotor>();
        if (motor != null)
            motor.RefreshRestY();
    }

    /// <summary>
    /// Baja un rayo y apoya la raíz en el suelo, sin contar el propio collider.
    /// </summary>
    static void PlaceOnGround(Transform body, Vector3 desired)
    {
        var y = desired.y;
        var origin = new Vector3(desired.x, desired.y + 40f, desired.z);
        var hits = Physics.RaycastAll(origin, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore);
        var best = float.MaxValue;
        for (var i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider == null)
                continue;
            if (hits[i].collider.transform == body || hits[i].collider.transform.IsChildOf(body))
                continue;
            if (hits[i].distance < best)
            {
                best = hits[i].distance;
                y = hits[i].point.y;
            }
        }

        var placed = new Vector3(desired.x, y, desired.z);
        body.SetPositionAndRotation(placed, body.rotation);
        var rigidbody = body.GetComponent<Rigidbody>();
        if (rigidbody == null)
            return;

        rigidbody.position = placed;
        if (rigidbody.isKinematic)
            return;

        rigidbody.linearVelocity = Vector3.zero;
        rigidbody.angularVelocity = Vector3.zero;
    }

    /// <summary>
    /// Saca un demonio rojo delante del ángel, en idle, mirándolo.
    /// </summary>
    void SpawnDevil()
    {
        if (_spawned || _angel == null)
            return;

        _spawned = true;
        var ahead = _angel.forward;
        var cam = Camera.main;
        if (cam != null)
            ahead = cam.transform.forward;
        ahead.y = 0f;
        if (ahead.sqrMagnitude < 0.01f)
            ahead = Vector3.forward;
        ahead.Normalize();

        _angelTarget = _angel.position - ahead * 3.5f;
        _targetsReady = true;
        _holdSeparationFrames = 0;
        if (!VolcanPlayerSpawn.HasPlayerMarker())
            PlaceOnGround(_angel, _angelTarget);

        var spot = _angel.position + ahead * DevilDistance;
        var lookRot = Quaternion.identity;
        var lookDir = _angel.position - spot;
        lookDir.y = 0f;
        if (lookDir.sqrMagnitude > 0.01f)
            lookRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

        var motor = DuendePool.TryGet(spot, lookRot, 1, holdStill: true);
        GameObject instance;
        if (motor != null)
        {
            instance = motor.gameObject;
        }
        else
        {
            var prefab = LoadDevil();
            if (prefab == null)
            {
                _spawned = false;
                return;
            }

            instance = Instantiate(prefab);
            instance.name = "Duende";
            motor = instance.GetComponent<DuendeMotor>();
            if (motor != null)
                motor.HoldStill = true;
            instance.transform.SetPositionAndRotation(spot, lookRot);
        }

        var cleanup = instance.GetComponent<TutorialDevilCleanup>();
        if (cleanup == null)
            cleanup = instance.AddComponent<TutorialDevilCleanup>();
        FixDevilMaterials(instance, cleanup);
        PlaceOnGround(instance.transform, instance.transform.position);
        FitHeight(instance, 1.55f);

        var agent = instance.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null)
            agent.enabled = false;

        var health = instance.GetComponent<Health>();
        if (health == null)
        {
            var body = instance.AddComponent<CapsuleCollider>();
            body.height = 1.5f;
            body.radius = 0.35f;
            body.center = new Vector3(0f, 0.75f, 0f);
            var rigidbody = instance.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;
            health = instance.AddComponent<Health>();
        }

        health.ResetTo(1, destroyWhenDead: false);
        if (instance.GetComponentInChildren<LockOnTarget>() == null)
        {
            var aim = new GameObject("DuendeAim");
            aim.transform.SetParent(instance.transform, false);
            aim.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            aim.AddComponent<LockOnTarget>();
        }

        var animator = instance.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.SetFloat("WalkSpeed", 0f);
            animator.SetFloat("RunSpeed", 0f);
            animator.Play("Idle", 0, 0f);
        }

        StartCoroutine(HoldIdle(animator));
    }

    /// <summary>
    /// El pack trae el shader Standard. En URP se ve rosa; se pasa la textura a Lit.
    /// </summary>
    static void FixDevilMaterials(GameObject instance, TutorialDevilCleanup cleanup)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            return;

        var renderers = instance.GetComponentsInChildren<Renderer>(true);
        for (var i = 0; i < renderers.Length; i++)
        {
            var source = renderers[i].sharedMaterials;
            var next = new Material[source.Length];
            var changed = false;
            for (var m = 0; m < source.Length; m++)
            {
                if (IsUrpLit(source[m]))
                {
                    next[m] = source[m];
                    continue;
                }

                next[m] = ToUrpLit(source[m], shader);
                cleanup.Track(next[m]);
                changed = true;
            }

            if (changed)
                renderers[i].sharedMaterials = next;
        }
    }

    static bool IsUrpLit(Material material)
    {
        return material != null && material.shader != null && material.shader.name.StartsWith("Universal Render Pipeline");
    }

    /// <summary>
    /// Copia el albedo del material viejo. Si no hay textura, deja un rojo oscuro.
    /// </summary>
    static Material ToUrpLit(Material source, Shader shader)
    {
        var mat = new Material(shader);
        Texture albedo = null;
        if (source != null)
        {
            albedo = source.GetTexture("_MainTex");
            if (albedo == null)
                albedo = source.GetTexture("_BaseMap");
            if (albedo == null)
                albedo = source.mainTexture;
        }

#if UNITY_EDITOR
        if (albedo == null)
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/SimpleAssets/Demons/Devil/Textures/Demon_Red_Albedo.png");
#endif

        if (albedo != null && mat.HasProperty("_BaseMap"))
            mat.SetTexture("_BaseMap", albedo);
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", albedo != null ? Color.white : new Color(0.45f, 0.08f, 0.07f));
        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", 0.25f);
        return mat;
    }

    /// <summary>
    /// El controller del pack arranca en otro estado; un frame después lo deja en Idle.
    /// </summary>
    static IEnumerator HoldIdle(Animator animator)
    {
        yield return null;
        if (animator == null)
            yield break;

        animator.applyRootMotion = false;
        animator.SetFloat("WalkSpeed", 0f);
        animator.SetFloat("RunSpeed", 0f);
        animator.Play("Idle", 0, 0f);
    }

    /// <summary>
    /// Escala el modelo para que mida cerca de un metro y medio.
    /// </summary>
    static void FitHeight(GameObject instance, float targetHeight)
    {
        var height = MeshHeight(instance);
        if (height < 0.05f)
            return;

        instance.transform.localScale *= targetHeight / height;
        PlaceOnGround(instance.transform, instance.transform.position);

        var sunk = instance.transform.position.y - MeshBottom(instance);
        if (Mathf.Abs(sunk) > 0.02f)
            instance.transform.position += Vector3.up * sunk;
    }

    /// <summary>
    /// Alto del modelo en el mundo.
    /// </summary>
    static float MeshHeight(GameObject instance)
    {
        var bounds = CombinedBounds(instance);
        return bounds.size.y;
    }

    /// <summary>
    /// Punto más bajo de la malla.
    /// </summary>
    static float MeshBottom(GameObject instance)
    {
        return CombinedBounds(instance).min.y;
    }

    /// <summary>
    /// Caja que envuelve todos los renderers del modelo.
    /// </summary>
    static Bounds CombinedBounds(GameObject instance)
    {
        var renderers = instance.GetComponentsInChildren<Renderer>();
        var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(instance.transform.position, Vector3.zero);
        for (var i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    /// <summary>
    /// El prefab del pack Demons army. En el editor se carga por ruta para no editar la escena.
    /// </summary>
    static GameObject LoadDevil()
    {
#if UNITY_EDITOR
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DuendePrefabPath);
        if (prefab != null)
            return prefab;
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(DevilAssetPath);
        if (asset != null)
            return asset;
#endif
        var resourcePrefab = Resources.Load<GameObject>("Prefabs/Enemies/Duende");
        if (resourcePrefab != null)
            return resourcePrefab;
        return Resources.Load<GameObject>("Tutorial/DevilRed");
    }

    /// <summary>
    /// La raíz con el lector de input, no el hijo de la malla que también se llama Archangel.
    /// </summary>
    static Transform FindAngel()
    {
        var readers = UnityEngine.Object.FindObjectsByType<PlayerInputReader>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < readers.Length; i++)
        {
            if (readers[i] == null || readers[i].gameObject.scene.name == "MainMenu")
                continue;
            return readers[i].transform;
        }

        var named = GameObject.Find("Archangel");
        return named != null ? named.transform : null;
    }
}

/// <summary>
/// Al morir el duende apaga malla y animator y tira los materiales creados en runtime.
/// El modelo del pack no se descarga: es un asset compartido.
/// </summary>
public sealed class TutorialDevilCleanup : MonoBehaviour
{
    readonly List<Material> _runtimeMaterials = new List<Material>();
    bool _released;

    /// <summary>
    /// Anota un material creado solo para este duende.
    /// </summary>
    public void Track(Material material)
    {
        if (material != null)
            _runtimeMaterials.Add(material);
    }

    /// <summary>
    /// Suelta materiales runtime. No apaga malla ni animator: el pool reutiliza el objeto.
    /// </summary>
    public void ReleaseNow()
    {
        if (_released)
            return;

        _released = true;
        for (var i = 0; i < _runtimeMaterials.Count; i++)
        {
            if (_runtimeMaterials[i] != null)
                Destroy(_runtimeMaterials[i]);
        }

        _runtimeMaterials.Clear();
    }

    /// <summary>
    /// Por si el objeto se destruye sin pasar por la muerte.
    /// </summary>
    void OnDestroy()
    {
        ReleaseNow();
    }
}
