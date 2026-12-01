using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barras del jugador, esquina inferior izquierda: vida arriba y curas debajo, sin número.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerHealthBarView : MonoBehaviour
{
    [SerializeField] Health targetHealth;
    [SerializeField] PlayerHealUse healUse;
    [SerializeField] RectTransform fillRect;
    [SerializeField] RectTransform trailRect;
    [SerializeField] RectTransform lifeDrain;
    [SerializeField] RectTransform healDrain;

    const int HealBarFullCharges = 5;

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
        rootRect.anchoredPosition = new Vector2(24f, 20f);
        rootRect.sizeDelta = new Vector2(288f, 140.8f);

        var group = barRoot.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        var lifeGo = new GameObject("Life", typeof(RectTransform));
        lifeGo.transform.SetParent(barRoot.transform, false);
        var lifeRect = lifeGo.GetComponent<RectTransform>();
        lifeRect.anchorMin = new Vector2(0f, 1f);
        lifeRect.anchorMax = new Vector2(1f, 1f);
        lifeRect.pivot = new Vector2(0.5f, 1f);
        lifeRect.anchoredPosition = Vector2.zero;
        lifeRect.sizeDelta = new Vector2(0f, 67.2f);
        FantasyHudBars.CreateArt(lifeGo.transform, FantasyHudBars.HealthPath);
        FantasyHudBars.CreateFrame(lifeGo.transform);
        var lifeDrain = FantasyHudBars.CreateDrain(lifeGo.transform);

        var fillGo = new GameObject("Fill", typeof(RectTransform));
        fillGo.transform.SetParent(lifeGo.transform, false);
        var fill = fillGo.GetComponent<RectTransform>();
        var fillImage = fillGo.AddComponent<Image>();
        fillImage.sprite = EnemyHealthBarView.GetOrCreateBarSprite();
        fillImage.color = Color.clear;
        fillImage.raycastTarget = false;

        var trailLogic = HealthBarTrail.CreateBound();
        var trail = HealthBarTrail.EnsureChild(
            lifeGo.transform,
            EnemyHealthBarView.GetOrCreateBarSprite(),
            trailLogic.TrailColor);

        var healGo = new GameObject("Heals", typeof(RectTransform));
        healGo.transform.SetParent(barRoot.transform, false);
        var healRect = healGo.GetComponent<RectTransform>();
        healRect.anchorMin = new Vector2(0f, 0f);
        healRect.anchorMax = new Vector2(1f, 0f);
        healRect.pivot = new Vector2(0.5f, 0f);
        healRect.anchoredPosition = Vector2.zero;
        healRect.sizeDelta = new Vector2(0f, 67.2f);
        FantasyHudBars.CreateArt(healGo.transform, FantasyHudBars.ManaPath);
        FantasyHudBars.CreateFrame(healGo.transform);
        var healDrain = FantasyHudBars.CreateDrain(healGo.transform);

        var view = barRoot.AddComponent<PlayerHealthBarView>();
        view.fillRect = fill;
        view.trailRect = trail;
        view.trail = trailLogic;
        view.lifeDrain = lifeDrain;
        view.healDrain = healDrain;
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
            var fill = transform.Find("Life/Fill") as RectTransform;
            if (fill == null)
                fill = transform.Find("Fill") as RectTransform;
            if (fill != null)
                fillRect = fill;
        }

        var oldCount = transform.Find("Charges");
        if (oldCount != null)
            oldCount.gameObject.SetActive(false);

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
        var count = healUse != null ? healUse.Charges : 0;
        FantasyHudBars.SetDrain(healDrain, Mathf.Clamp01(count / (float)HealBarFullCharges));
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
            var life = transform.Find("Life");
            var parent = life != null ? life : transform;
            var existing = parent.Find("Trail") as RectTransform;
            trailRect = existing != null
                ? existing
                : HealthBarTrail.EnsureChild(
                    parent,
                    EnemyHealthBarView.GetOrCreateBarSprite(),
                    trail.TrailColor);
        }

        if (trailRect != null && _trailGraphic == null)
            _trailGraphic = trailRect.GetComponent<Graphic>();
    }

    /// <summary>
    /// Actualiza vida, rastro blancuzco y cargas. Permanece visible al morir (barra vacía).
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
        FantasyHudBars.ApplyTrail(lifeDrain, fillRect, trailRect);
        RefreshCharges();
    }

    /// <summary>Deja la barra en la vida actual, sin rastro a medio camino.</summary>
    public void SnapDisplayed()
    {
        ResolveHealth();
        EnsureTrailLayer();
        if (trail == null || targetHealth == null)
            return;
        trail.ResetTo(Mathf.Clamp01(targetHealth.Normalized));
    }

    static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

}
