using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barra de vida del jugador, esquina inferior izquierda, con rastro blancuzco de daño/cura y contador de cargas.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerHealthBarView : MonoBehaviour
{
    [SerializeField] Health targetHealth;
    [SerializeField] PlayerHealUse healUse;
    [SerializeField] RectTransform fillRect;
    [SerializeField] RectTransform trailRect;
    [SerializeField] Text chargesText;

    HealthBarTrail trail = new HealthBarTrail();

    Graphic _trailGraphic;

    /// <summary>
    /// Crea la barra en el canvas de combate si no existe.
    /// </summary>
    public static PlayerHealthBarView EnsureInScene(Health health)
    {
        var existing = FindFirstObjectByType<PlayerHealthBarView>();
        if (existing != null)
        {
            existing.Configure(health);
            return existing;
        }

        PlayerLockOn lockOn = null;
        if (health != null)
            lockOn = health.GetComponent<PlayerLockOn>();

        var canvas = LockOnReticleView.EnsureInScene(lockOn, Camera.main);
        var canvasTransform = canvas.transform.parent != null ? canvas.transform.parent : canvas.transform;

        var barRoot = new GameObject("PlayerHealthBar", typeof(RectTransform));
        barRoot.transform.SetParent(canvasTransform, false);

        var rootRect = barRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.zero;
        rootRect.pivot = Vector2.zero;
        rootRect.anchoredPosition = new Vector2(24f, 24f);
        rootRect.sizeDelta = new Vector2(280f, 18f);

        var group = barRoot.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        var bgGo = new GameObject("Background", typeof(RectTransform));
        bgGo.transform.SetParent(barRoot.transform, false);
        var bgRect = bgGo.GetComponent<RectTransform>();
        StretchFull(bgRect);
        var bgImage = bgGo.AddComponent<Image>();
        bgImage.sprite = EnemyHealthBarView.GetOrCreateBarSprite();
        bgImage.type = Image.Type.Simple;
        bgImage.color = new Color(0.1f, 0.1f, 0.1f, 0.85f);
        bgImage.raycastTarget = false;

        var fillGo = new GameObject("Fill", typeof(RectTransform));
        fillGo.transform.SetParent(barRoot.transform, false);
        var fill = fillGo.GetComponent<RectTransform>();
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.pivot = new Vector2(0f, 0.5f);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;

        var fillImage = fillGo.AddComponent<Image>();
        fillImage.sprite = EnemyHealthBarView.GetOrCreateBarSprite();
        fillImage.type = Image.Type.Simple;
        fillImage.color = new Color(0.85f, 0.1f, 0.1f, 1f);
        fillImage.raycastTarget = false;

        var trailLogic = HealthBarTrail.CreateBound();
        var trail = HealthBarTrail.EnsureChild(
            barRoot.transform,
            EnemyHealthBarView.GetOrCreateBarSprite(),
            trailLogic.TrailColor);

        var countGo = new GameObject("Charges", typeof(RectTransform));
        countGo.transform.SetParent(barRoot.transform, false);
        var countRect = countGo.GetComponent<RectTransform>();
        countRect.anchorMin = new Vector2(0f, 1f);
        countRect.anchorMax = new Vector2(1f, 1f);
        countRect.pivot = new Vector2(0f, 0f);
        countRect.anchoredPosition = new Vector2(0f, 4f);
        countRect.sizeDelta = new Vector2(0f, 22f);

        var countText = countGo.AddComponent<Text>();
        countText.font = ResolveUiFont();
        countText.fontSize = 18;
        countText.alignment = TextAnchor.LowerLeft;
        countText.color = Color.white;
        countText.raycastTarget = false;
        countText.text = "0";

        var view = barRoot.AddComponent<PlayerHealthBarView>();
        view.fillRect = fill;
        view.trailRect = trail;
        view.trail = trailLogic;
        view.chargesText = countText;
        view.Configure(health);
        return view;
    }

    /// <summary>
    /// Asigna la vida y las cargas del jugador tras crear la UI en runtime.
    /// </summary>
    public void Configure(Health health)
    {
        UnsubscribeHeal();
        targetHealth = health;
        healUse = health != null ? health.GetComponent<PlayerHealUse>() : null;
        SubscribeHeal();
        RefreshCharges();
    }

    void OnEnable()
    {
        SubscribeHeal();
        RefreshCharges();
    }

    void OnDisable()
    {
        UnsubscribeHeal();
    }

    /// <summary>
    /// Resuelve fill, rastro, texto y Health si faltan.
    /// </summary>
    void Awake()
    {
        if (fillRect == null)
        {
            var fill = transform.Find("Fill") as RectTransform;
            if (fill != null)
                fillRect = fill;
        }

        if (chargesText == null)
        {
            var charges = transform.Find("Charges");
            if (charges != null)
                chargesText = charges.GetComponent<Text>();
        }

        EnsureTrailLayer();
        ResolveHealth();
        if (targetHealth != null)
            trail.ResetTo(Mathf.Clamp01(targetHealth.Normalized));
    }

    void ResolveHealth()
    {
        if (targetHealth == null)
        {
            var player = GameObject.Find("Archangel");
            if (player != null)
                targetHealth = player.GetComponent<Health>();
        }

        if (healUse == null && targetHealth != null)
            healUse = targetHealth.GetComponent<PlayerHealUse>();
    }

    void SubscribeHeal()
    {
        if (healUse != null)
            healUse.ChargesChanged += RefreshCharges;
    }

    void UnsubscribeHeal()
    {
        if (healUse != null)
            healUse.ChargesChanged -= RefreshCharges;
    }

    void RefreshCharges()
    {
        if (chargesText == null)
            return;

        var count = healUse != null ? healUse.Charges : 0;
        chargesText.text = count.ToString();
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
            trailRect = HealthBarTrail.EnsureChild(
                transform,
                EnemyHealthBarView.GetOrCreateBarSprite(),
                trail.TrailColor);
        }

        if (trailRect != null && _trailGraphic == null)
            _trailGraphic = trailRect.GetComponent<Graphic>();
    }

    /// <summary>
    /// Actualiza el rastro blancuzco y el fill rojo. Permanece visible al morir (barra vacía).
    /// </summary>
    void LateUpdate()
    {
        ResolveHealth();
        EnsureTrailLayer();
        if (fillRect == null)
            return;

        var normalized = targetHealth != null ? Mathf.Clamp01(targetHealth.Normalized) : 0f;
        trail.Notify(normalized);
        trail.Tick(Time.deltaTime);
        trail.Apply(fillRect, trailRect, _trailGraphic);
    }

    static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static Font ResolveUiFont()
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null)
            return font;

        return Resources.GetBuiltinResource<Font>("Arial.ttf");
    }
}
