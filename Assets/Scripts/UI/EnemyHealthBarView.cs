using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barra de vida del jefe, arriba-centro. Se despliega desde el centro hacia los lados
/// al entrar a BossHealthBarDistance (20 m); el lock-on sigue a 15 m. Sin fade de alpha.
/// </summary>
[DisallowMultipleComponent]
public sealed class EnemyHealthBarView : MonoBehaviour
{
    [SerializeField] PlayerLockOn playerLockOn;
    [SerializeField] Health targetHealth;
    [SerializeField] RectTransform fillRect;
    [SerializeField] RectTransform trailRect;
    [SerializeField] CanvasGroup canvasGroup;
    HealthBarTrail trail = new HealthBarTrail();

    Graphic _trailGraphic;
    RectTransform _rootRect;
    RectTransform _drain;
    float _reveal;

    static Sprite _uiSprite;

    /// <summary>
    /// Crea la barra de jefe en el canvas de combate si no existe.
    /// </summary>
    public static EnemyHealthBarView EnsureInScene(PlayerLockOn lockOn, Health health)
    {
        var existing = FindFirstObjectByType<EnemyHealthBarView>();
        if (existing != null)
        {
            existing.Configure(lockOn, health);
            return existing;
        }

        var canvas = LockOnReticleView.EnsureInScene(lockOn, Camera.main);
        var canvasTransform = canvas.transform.parent != null ? canvas.transform.parent : canvas.transform;

        var barRoot = new GameObject("EnemyHealthBar", typeof(RectTransform));
        barRoot.transform.SetParent(canvasTransform, false);

        var rootRect = barRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 1f);
        rootRect.anchorMax = new Vector2(0.5f, 1f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = new Vector2(0f, -92f);
        rootRect.sizeDelta = new Vector2(680f, 158f);
        rootRect.localScale = new Vector3(0f, 1f, 1f);

        var group = barRoot.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 1f;

        FantasyHudBars.CreateArt(barRoot.transform, FantasyHudBars.HealthPath);
        var drain = FantasyHudBars.CreateDrain(barRoot.transform);

        var fillGo = new GameObject("Fill", typeof(RectTransform));
        fillGo.transform.SetParent(barRoot.transform, false);
        var fill = fillGo.GetComponent<RectTransform>();
        var fillImage = fillGo.AddComponent<Image>();
        fillImage.sprite = GetOrCreateBarSprite();
        fillImage.color = Color.clear;
        fillImage.raycastTarget = false;

        var trailLogic = HealthBarTrail.CreateBound();
        var trailLayer = HealthBarTrail.EnsureChild(barRoot.transform, GetOrCreateBarSprite(), trailLogic.TrailColor);
        var trailImage = trailLayer.GetComponent<Image>();
        if (trailImage != null)
            trailImage.color = Color.clear;

        var view = barRoot.AddComponent<EnemyHealthBarView>();
        view.fillRect = fill;
        view.trailRect = trailLayer;
        view.trail = trailLogic;
        view.canvasGroup = group;
        view._rootRect = rootRect;
        view._drain = drain;
        FantasyHudBars.CreateFrame(barRoot.transform);
        view.Configure(lockOn, health);
        return view;
    }

    /// <summary>Sprite blanco 8×8 para barras UI (el color lo da <see cref="Image.color"/>).</summary>
    public static Sprite GetOrCreateBarSprite()
    {
        if (_uiSprite != null)
            return _uiSprite;

        _uiSprite = CreateSolidSprite(8);
        return _uiSprite;
    }

    /// <summary>
    /// Cuadro sólido blanco; mismo enfoque que la retícula generada en código.
    /// </summary>
    static Sprite CreateSolidSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var fill = new Color(1f, 1f, 1f, 1f);

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
                tex.SetPixel(x, y, fill);
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }


    static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// Asigna referencias tras crear la UI en runtime. Si cambia el objetivo, reinicia el rastro.
    /// </summary>
    public void Configure(PlayerLockOn lockOn, Health health)
    {
        var healthChanged = targetHealth != health;
        playerLockOn = lockOn;
        targetHealth = health;
        if (healthChanged)
        {
            if (trail == null)
                trail = HealthBarTrail.CreateBound();
            trail.ResetTo(health != null ? Mathf.Clamp01(health.Normalized) : 0f);
        }
    }

    /// <summary>
    /// Resuelve referencias si faltan (p. ej. barra creada en editor).
    /// </summary>
    void Awake()
    {
        _rootRect = GetComponent<RectTransform>();
        if (_rootRect != null)
        {
            _rootRect.pivot = new Vector2(0.5f, 0.5f);
            var scale = _rootRect.localScale;
            scale.x = 0f;
            _rootRect.localScale = scale;
        }

        if (fillRect == null)
        {
            var fill = transform.Find("Blade/Fill") as RectTransform;
            if (fill == null)
                fill = transform.Find("Fill") as RectTransform;
            if (fill != null)
                fillRect = fill;
        }

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup != null)
            canvasGroup.alpha = 1f;

        EnsureTrailLayer();
        ResolveReferences();
        if (targetHealth != null)
            trail.ResetTo(Mathf.Clamp01(targetHealth.Normalized));
    }

    void ResolveReferences()
    {
        if (playerLockOn == null)
        {
            var player = GameObject.Find("Archangel");
            if (player != null)
                playerLockOn = player.GetComponent<PlayerLockOn>();
        }

        if (playerLockOn != null)
        {
            var bossHealth = playerLockOn.BossHealthInLockRange;
            if (bossHealth != targetHealth)
                Configure(playerLockOn, bossHealth);
        }
    }

    /// <summary>
    /// Crea el hijo Trail si la barra vino sin él (p. ej. setup de editor).
    /// </summary>
    void EnsureTrailLayer()
    {
        if (trail == null)
            trail = HealthBarTrail.CreateBound();
        else
            trail.Bind(HealthBarTrailConfig.LoadDefault());

        if (trailRect == null)
        {
            var blade = transform.Find("Blade");
            var parent = blade != null ? blade : transform;
            trailRect = HealthBarTrail.EnsureChild(
                parent,
                GetOrCreateBarSprite(),
                trail.TrailColor);
        }

        if (trailRect != null && _trailGraphic == null)
            _trailGraphic = trailRect.GetComponent<Graphic>();
    }

    /// <summary>
    /// Actualiza rastro, fill y el despliegue horizontal. Alpha siempre 1.
    /// </summary>
    void LateUpdate()
    {
        ResolveReferences();
        EnsureTrailLayer();

        if (_rootRect == null)
            _rootRect = GetComponent<RectTransform>();

        var show = targetHealth != null && targetHealth.IsAlive;
        var duration = 0.35f;
        if (playerLockOn != null && playerLockOn.LockOnSettings != null)
            duration = playerLockOn.LockOnSettings.BossBarRevealSeconds;
        if (duration < 0.01f)
            duration = 0.01f;

        var step = Time.deltaTime / duration;
        if (show)
            _reveal = Mathf.Min(1f, _reveal + step);
        else
            _reveal = Mathf.Max(0f, _reveal - step);

        var eased = 1f - (1f - _reveal) * (1f - _reveal);
        if (_rootRect != null)
            _rootRect.localScale = new Vector3(eased, 1f, 1f);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = false;
        }

        if (fillRect == null)
            return;

        var normalized = targetHealth != null ? Mathf.Clamp01(targetHealth.Normalized) : 0f;
        trail.Notify(normalized);
        trail.Tick(Time.deltaTime);
        trail.Apply(fillRect, trailRect, _trailGraphic);
        if (_trailGraphic != null)
            _trailGraphic.color = Color.clear;
        FantasyHudBars.SetDrain(_drain, fillRect.anchorMax.x);
    }
}
