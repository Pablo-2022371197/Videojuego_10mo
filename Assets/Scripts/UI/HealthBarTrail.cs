using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Rastro blancuzco de daño y cura sobre una barra de vida: el rojo es la vida
/// comprometida y el blanco cubre el tramo cambiado, espera y se recorta sólido hasta desaparecer.
/// Tiempos y color salen de <see cref="HealthBarTrailConfig"/>.
/// </summary>
public sealed class HealthBarTrail
{
    enum Phase
    {
        Idle,
        Hold,
        Fade
    }

    enum Kind
    {
        Damage,
        Heal
    }

    HealthBarTrailConfig _config;
    float _redNormalized;
    float _trailNormalized;
    float _lastCurrent;
    float _holdElapsed;
    float _fadeElapsed;
    float _fadeRedFrom;
    float _fadeTrailFrom;
    float _trailAlpha;
    Phase _phase;
    Kind _kind;
    bool _initialized;

    /// <summary>Espera antes de recortar; sale del config o del default.</summary>
    float HoldSeconds => _config != null ? _config.HoldSeconds : HealthBarTrailConfig.DefaultHoldSeconds;

    /// <summary>Duración del recorte; sale del config o del default.</summary>
    float FadeSeconds => _config != null ? _config.FadeSeconds : HealthBarTrailConfig.DefaultFadeSeconds;

    /// <summary>Color RGB del rastro; opaco mientras recorta, alpha 0 al terminar.</summary>
    public Color TrailColor => _config != null
        ? _config.TrailColor
        : new Color(0.92f, 0.92f, 0.95f, 1f);

    /// <summary>
    /// Crea un rastro ya enlazado al <see cref="HealthBarTrailConfig"/> de Data.
    /// </summary>
    public static HealthBarTrail CreateBound()
    {
        var trail = new HealthBarTrail();
        trail.Bind(HealthBarTrailConfig.LoadDefault());
        return trail;
    }

    /// <summary>
    /// Asigna el asset de tiempos y color. Puede ser null (usa defaults).
    /// </summary>
    public void Bind(HealthBarTrailConfig config)
    {
        _config = config;
    }

    /// <summary>
    /// Crea o reutiliza el hijo Trail, insertado justo detrás del Fill rojo.
    /// </summary>
    public static RectTransform EnsureChild(Transform parent, Sprite sprite, Color color)
    {
        if (parent == null)
            return null;

        var existing = parent.Find("Trail") as RectTransform;
        if (existing != null)
        {
            var existingImage = existing.GetComponent<Image>();
            if (existingImage == null)
            {
                existingImage = existing.gameObject.AddComponent<Image>();
                existingImage.sprite = sprite;
                existingImage.type = Image.Type.Simple;
                existingImage.raycastTarget = false;
            }

            existingImage.color = new Color(color.r, color.g, color.b, 0f);
            PlaceBehindFill(existing);
            return existing;
        }

        var trailGo = new GameObject("Trail", typeof(RectTransform));
        trailGo.transform.SetParent(parent, false);

        var rect = trailGo.GetComponent<RectTransform>();
        SetNormalizedWidth(rect, 1f);

        var image = trailGo.AddComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.color = new Color(color.r, color.g, color.b, 0f);
        image.raycastTarget = false;

        PlaceBehindFill(rect);
        return rect;
    }

    /// <summary>
    /// Iguala rojo y blanco al HP actual y cancela cualquier rastro en curso.
    /// </summary>
    public void ResetTo(float normalized)
    {
        Snap(Mathf.Clamp01(normalized));
    }

    /// <summary>
    /// Compara con el HP mostrado y arma, alarga o invierte el rastro.
    /// </summary>
    public void Notify(float currentNormalized)
    {
        currentNormalized = Mathf.Clamp01(currentNormalized);
        if (!_initialized)
        {
            Snap(currentNormalized);
            return;
        }

        if (Mathf.Approximately(currentNormalized, _lastCurrent))
            return;

        var goingUp = currentNormalized > _lastCurrent;
        if (_phase != Phase.Idle)
        {
            var sameDirection = (_kind == Kind.Heal && goingUp) || (_kind == Kind.Damage && !goingUp);
            if (sameDirection)
            {
                Extend(currentNormalized);
                _lastCurrent = currentNormalized;
                return;
            }

            SnapVisual(_lastCurrent);
        }

        StartTrail(_lastCurrent, currentNormalized);
        _lastCurrent = currentNormalized;
    }

    /// <summary>
    /// Avanza hold y fade. Llamar cada frame antes de <see cref="Apply"/>.
    /// </summary>
    public void Tick(float dt)
    {
        if (!_initialized || _phase == Phase.Idle || dt <= 0f)
            return;

        if (_phase == Phase.Hold)
        {
            _holdElapsed += dt;
            if (_holdElapsed >= HoldSeconds)
                BeginFade();
            return;
        }

        var duration = Mathf.Max(0.01f, FadeSeconds);
        _fadeElapsed += dt;
        var t = Mathf.Clamp01(_fadeElapsed / duration);

        if (_kind == Kind.Damage)
        {
            _trailNormalized = Mathf.Lerp(_fadeTrailFrom, _redNormalized, t);
        }
        else
        {
            _redNormalized = Mathf.Lerp(_fadeRedFrom, _trailNormalized, t);
        }

        _trailAlpha = 1f;
        if (t >= 1f)
            CompleteFade();
    }

    /// <summary>
    /// Escribe anclas del fill rojo y del rastro blanco. El blanco se mantiene opaco hasta que termina.
    /// </summary>
    public void Apply(RectTransform fill, RectTransform trail, Graphic trailGraphic)
    {
        SetNormalizedWidth(fill, _redNormalized);
        SetNormalizedWidth(trail, _trailNormalized);

        if (trailGraphic == null)
            return;

        var color = TrailColor;
        color.a = TrailColor.a * _trailAlpha;
        trailGraphic.color = color;
    }

    /// <summary>
    /// Pone el Trail como hermano inmediato anterior al Fill.
    /// </summary>
    static void PlaceBehindFill(Transform trail)
    {
        if (trail == null || trail.parent == null)
            return;

        var fill = trail.parent.Find("Fill");
        if (fill == null)
            return;

        var fillIndex = fill.GetSiblingIndex();
        var trailIndex = trail.GetSiblingIndex();
        if (trailIndex < fillIndex)
            trail.SetSiblingIndex(fillIndex - 1);
        else
            trail.SetSiblingIndex(fillIndex);
    }

    /// <summary>
    /// Ancla izquierda fija; el ancho normalizado sale por <c>anchorMax.x</c>.
    /// </summary>
    static void SetNormalizedWidth(RectTransform rect, float normalized)
    {
        if (rect == null)
            return;

        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(Mathf.Clamp01(normalized), 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// Estado inicial o cierre: rojo y blanco iguales, sin rastro visible.
    /// </summary>
    void Snap(float normalized)
    {
        _redNormalized = normalized;
        _trailNormalized = normalized;
        _lastCurrent = normalized;
        _trailAlpha = 0f;
        _holdElapsed = 0f;
        _fadeElapsed = 0f;
        _phase = Phase.Idle;
        _initialized = true;
    }

    /// <summary>
    /// Cierra el rastro visual al HP indicado, sin olvidar el último valor notificado.
    /// </summary>
    void SnapVisual(float normalized)
    {
        _redNormalized = normalized;
        _trailNormalized = normalized;
        _trailAlpha = 0f;
        _holdElapsed = 0f;
        _fadeElapsed = 0f;
        _phase = Phase.Idle;
    }

    /// <summary>
    /// Daño: rojo al HP nuevo, blanco al anterior. Cura: rojo se queda, blanco al nuevo.
    /// </summary>
    void StartTrail(float fromNormalized, float toNormalized)
    {
        if (toNormalized < fromNormalized)
        {
            _kind = Kind.Damage;
            _redNormalized = toNormalized;
            _trailNormalized = fromNormalized;
        }
        else
        {
            _kind = Kind.Heal;
            _redNormalized = fromNormalized;
            _trailNormalized = toNormalized;
        }

        _trailAlpha = 1f;
        _holdElapsed = 0f;
        _fadeElapsed = 0f;
        _phase = Phase.Hold;
    }

    /// <summary>
    /// Mismo sentido: el rojo sigue la regla y el blanco cubre todo el pendiente; reinicia el hold.
    /// </summary>
    void Extend(float currentNormalized)
    {
        if (_kind == Kind.Damage)
        {
            _redNormalized = currentNormalized;
            _trailNormalized = Mathf.Max(_trailNormalized, _lastCurrent);
        }
        else
        {
            _trailNormalized = Mathf.Max(_trailNormalized, currentNormalized);
        }

        _trailAlpha = 1f;
        _holdElapsed = 0f;
        _fadeElapsed = 0f;
        _phase = Phase.Hold;
    }

    /// <summary>
    /// Guarda los extremos actuales y pasa de espera a recorte/fade.
    /// </summary>
    void BeginFade()
    {
        _phase = Phase.Fade;
        _fadeElapsed = 0f;
        _fadeRedFrom = _redNormalized;
        _fadeTrailFrom = _trailNormalized;
    }

    /// <summary>
    /// Termina el fade con rojo y blanco en el HP actual.
    /// </summary>
    void CompleteFade()
    {
        _redNormalized = _lastCurrent;
        _trailNormalized = _lastCurrent;
        _trailAlpha = 0f;
        _holdElapsed = 0f;
        _fadeElapsed = 0f;
        _phase = Phase.Idle;
    }
}
