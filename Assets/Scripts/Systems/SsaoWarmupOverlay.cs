using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cubre el mundo (no el menú Overlay) con negro al iniciar o al cambiar SSAO,
/// mientras el historial del pass se calienta.
/// </summary>
[DisallowMultipleComponent]
public sealed class SsaoWarmupOverlay : MonoBehaviour
{
    const int SortOrder = -100;
    const float HoldSeconds = 1.5f;
    const float FadeSeconds = 0.25f;

    static SsaoWarmupOverlay _instance;

    Canvas _canvas;
    CanvasGroup _group;
    float _fadeStartUnscaled;
    bool _covering;

    /// <summary>
    /// Pone negro inmediato sobre el 3D. Los canvas Overlay (HUD y pausa) siguen encima.
    /// </summary>
    public static void CoverWorld()
    {
        Ensure().Begin();
    }

    static SsaoWarmupOverlay Ensure()
    {
        if (_instance != null)
            return _instance;

        var existing = FindFirstObjectByType<SsaoWarmupOverlay>();
        if (existing != null)
        {
            _instance = existing;
            return existing;
        }

        var go = new GameObject("SsaoWarmupOverlay");
        DontDestroyOnLoad(go);
        var overlay = go.AddComponent<SsaoWarmupOverlay>();
        overlay.Build();
        _instance = overlay;
        return overlay;
    }

    /// <summary>
    /// Canvas Overlay por debajo del menú de pausa, sin raycast.
    /// </summary>
    void Build()
    {
        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.overrideSorting = true;
        _canvas.sortingOrder = SortOrder;
        _canvas.pixelPerfect = false;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.interactable = false;
        _group.blocksRaycasts = false;
        _group.ignoreParentGroups = true;

        var imageGo = new GameObject("Blackout", typeof(RectTransform));
        imageGo.transform.SetParent(transform, false);
        var rect = imageGo.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = imageGo.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
    }

    void Begin()
    {
        if (_canvas == null)
            Build();

        gameObject.SetActive(true);
        _canvas.enabled = true;
        _group.alpha = 1f;
        _covering = true;
        _fadeStartUnscaled = Time.unscaledTime + HoldSeconds;
    }

    void Update()
    {
        if (!_covering)
            return;

        var elapsed = Time.unscaledTime - _fadeStartUnscaled;
        if (elapsed < 0f)
            return;

        if (FadeSeconds <= 0f)
        {
            Hide();
            return;
        }

        _group.alpha = 1f - Mathf.Clamp01(elapsed / FadeSeconds);
        if (_group.alpha <= 0.001f)
            Hide();
    }

    void Hide()
    {
        _covering = false;
        if (_group != null)
            _group.alpha = 0f;
        if (_canvas != null)
            _canvas.enabled = false;
    }

    void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }
}
