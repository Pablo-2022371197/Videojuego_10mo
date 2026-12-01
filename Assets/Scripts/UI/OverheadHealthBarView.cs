using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barra de vida pequeña sobre la cabeza de un enemigo no-jefe.
/// Visible a 5 m o si está fijado; fade in/out de alpha al entrar o salir.
/// </summary>
[DisallowMultipleComponent]
public sealed class OverheadHealthBarView : MonoBehaviour
{
    [SerializeField] PlayerLockOn playerLockOn;
    [SerializeField] LockOnTarget lockOnTarget;
    [SerializeField] Health targetHealth;
    [SerializeField] RectTransform fillRect;
    [SerializeField] RectTransform trailRect;
    [SerializeField] CanvasGroup canvasGroup;

    HealthBarTrail trail = new HealthBarTrail();
    Graphic _trailGraphic;
    RectTransform _rootRect;
    Camera _viewCamera;
    float _fade;

    /// <summary>
    /// Crea una barra overhead por cada <see cref="LockOnTarget"/> que no es jefe.
    /// </summary>
    public static void EnsureAll(PlayerLockOn lockOn)
    {
        if (lockOn == null)
            return;

        var canvas = LockOnReticleView.EnsureInScene(lockOn, Camera.main);
        var canvasTransform = canvas.transform.parent != null ? canvas.transform.parent : canvas.transform;
        var targets = Object.FindObjectsByType<LockOnTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (var i = 0; i < targets.Length; i++)
        {
            var target = targets[i];
            if (PlayerLockOn.IsBossTarget(target))
                continue;

            EnsureFor(lockOn, target, canvasTransform);
        }
    }

    /// <summary>
    /// Crea o reutiliza la barra overlay de un enemigo normal.
    /// </summary>
    public static OverheadHealthBarView EnsureFor(PlayerLockOn lockOn, LockOnTarget target, Transform canvasTransform)
    {
        if (target == null || canvasTransform == null)
            return null;

        var existing = Object.FindObjectsByType<OverheadHealthBarView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (var i = 0; i < existing.Length; i++)
        {
            if (existing[i] != null && existing[i].lockOnTarget == target)
            {
                existing[i].Configure(lockOn, target);
                return existing[i];
            }
        }

        var barRoot = new GameObject("OverheadHealthBar", typeof(RectTransform));
        barRoot.transform.SetParent(canvasTransform, false);

        var rootRect = barRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0f);
        rootRect.sizeDelta = new Vector2(128f, 5f);

        var group = barRoot.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 0f;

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
        var trailLayer = HealthBarTrail.EnsureChild(barRoot.transform, EnemyHealthBarView.GetOrCreateBarSprite(), trailLogic.TrailColor);

        var view = barRoot.AddComponent<OverheadHealthBarView>();
        view.fillRect = fill;
        view.trailRect = trailLayer;
        view.trail = trailLogic;
        view.canvasGroup = group;
        view._rootRect = rootRect;
        view.Configure(lockOn, target);
        return view;
    }

    static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// Asigna lock y objetivo; reinicia el rastro si cambia la vida.
    /// </summary>
    public void Configure(PlayerLockOn lockOn, LockOnTarget target)
    {
        playerLockOn = lockOn;
        lockOnTarget = target;
        var health = target != null ? target.OwnerHealth : null;
        var healthChanged = targetHealth != health;
        targetHealth = health;
        if (healthChanged)
        {
            if (trail == null)
                trail = HealthBarTrail.CreateBound();
            trail.ResetTo(health != null ? Mathf.Clamp01(health.Normalized) : 0f);
        }
    }

    /// <summary>
    /// Cachea rect y canvas group.
    /// </summary>
    void Awake()
    {
        if (_rootRect == null)
            _rootRect = GetComponent<RectTransform>();
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();
        if (trail == null)
            trail = HealthBarTrail.CreateBound();
        if (trailRect != null)
            _trailGraphic = trailRect.GetComponent<Graphic>();
        _viewCamera = Camera.main;
    }

    /// <summary>
    /// Sigue la cabeza en pantalla, actualiza fill y hace fade in/out.
    /// </summary>
    void LateUpdate()
    {
        if (lockOnTarget == null)
        {
            FadeToward(0f);
            ApplyFade();
            if (_fade <= 0.001f)
                Destroy(gameObject);
            return;
        }

        if (!lockOnTarget.gameObject.activeInHierarchy || targetHealth == null)
        {
            FadeToward(0f);
            ApplyFade();
            return;
        }

        if (playerLockOn == null)
        {
            var player = GameObject.Find("Archangel");
            if (player != null)
                playerLockOn = player.GetComponent<PlayerLockOn>();
        }

        if (_viewCamera == null)
            _viewCamera = Camera.main;

        var wantVisible = ShouldShow();
        FadeToward(wantVisible ? 1f : 0f);
        ApplyFade();
        FollowHead();

        if (fillRect == null)
            return;

        var normalized = Mathf.Clamp01(targetHealth.Normalized);
        trail.Notify(normalized);
        trail.Tick(Time.deltaTime);
        if (_trailGraphic == null && trailRect != null)
            _trailGraphic = trailRect.GetComponent<Graphic>();
        trail.Apply(fillRect, trailRect, _trailGraphic);
    }

    bool ShouldShow()
    {
        if (!targetHealth.IsAlive || !lockOnTarget.gameObject.activeInHierarchy)
            return false;

        if (playerLockOn != null && playerLockOn.IsLockedOnto(lockOnTarget))
            return true;

        var distance = playerLockOn != null
            ? playerLockOn.GetHorizontalDistance(lockOnTarget.transform.position)
            : float.MaxValue;
        var limit = 5f;
        if (playerLockOn != null && playerLockOn.LockOnSettings != null)
            limit = playerLockOn.LockOnSettings.OverheadHealthDistance;
        return distance <= limit;
    }

    void FadeToward(float target)
    {
        var duration = 0.25f;
        if (playerLockOn != null && playerLockOn.LockOnSettings != null)
            duration = playerLockOn.LockOnSettings.OverheadBarFadeSeconds;
        if (duration < 0.01f)
            duration = 0.01f;

        var step = Time.deltaTime / duration;
        if (_fade < target)
            _fade = Mathf.Min(target, _fade + step);
        else
            _fade = Mathf.Max(target, _fade - step);
    }

    void ApplyFade()
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            return;

        canvasGroup.alpha = _fade;
        canvasGroup.blocksRaycasts = false;
    }

    void FollowHead()
    {
        if (_rootRect == null)
            _rootRect = GetComponent<RectTransform>();
        if (_rootRect == null || _viewCamera == null || lockOnTarget == null)
            return;

        var offset = 0.55f;
        if (playerLockOn != null && playerLockOn.LockOnSettings != null)
            offset = playerLockOn.LockOnSettings.OverheadBarWorldOffset;

        var world = lockOnTarget.AimWorldPoint + Vector3.up * offset;
        var body = lockOnTarget.GetComponent<Collider>();
        if (body == null)
            body = lockOnTarget.GetComponentInParent<Collider>();
        if (body != null)
            world = new Vector3(body.bounds.center.x, body.bounds.max.y + 0.12f, body.bounds.center.z);
        var screen = _viewCamera.WorldToScreenPoint(world);
        if (screen.z <= 0f)
        {
            if (canvasGroup != null)
                canvasGroup.alpha = 0f;
            return;
        }

        _rootRect.position = screen;
    }
}
