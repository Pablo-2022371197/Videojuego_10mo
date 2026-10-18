using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barra de vida roja arriba-centro; visible en rango de lock-on, sin texto numérico.
/// </summary>
[DisallowMultipleComponent]
public sealed class EnemyHealthBarView : MonoBehaviour
{
    [SerializeField] PlayerLockOn playerLockOn;
    [SerializeField] Health targetHealth;
    [SerializeField] RectTransform fillRect;
    [SerializeField] CanvasGroup canvasGroup;

    static Sprite _uiSprite;

    /// <summary>
    /// Crea la barra en el canvas de combate si no existe.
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
        rootRect.pivot = new Vector2(0.5f, 1f);
        rootRect.anchoredPosition = new Vector2(0f, -24f);
        rootRect.sizeDelta = new Vector2(320f, 16f);

        var group = barRoot.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        var bgGo = new GameObject("Background", typeof(RectTransform));
        bgGo.transform.SetParent(barRoot.transform, false);
        var bgRect = bgGo.GetComponent<RectTransform>();
        StretchFull(bgRect);
        var bgImage = bgGo.AddComponent<Image>();
        bgImage.sprite = GetOrCreateBarSprite();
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
        fillImage.sprite = GetOrCreateBarSprite();
        fillImage.type = Image.Type.Simple;
        fillImage.color = new Color(0.85f, 0.1f, 0.1f, 1f);
        fillImage.raycastTarget = false;

        var view = barRoot.AddComponent<EnemyHealthBarView>();
        view.Configure(lockOn, health);
        view.fillRect = fill;
        view.canvasGroup = group;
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
    /// Asigna referencias tras crear la UI en runtime.
    /// </summary>
    public void Configure(PlayerLockOn lockOn, Health health)
    {
        playerLockOn = lockOn;
        targetHealth = health;
    }

    /// <summary>
    /// Resuelve referencias si faltan (p. ej. barra creada en editor).
    /// </summary>
    void Awake()
    {
        if (fillRect == null)
        {
            var fill = transform.Find("Fill") as RectTransform;
            if (fill != null)
                fillRect = fill;
        }

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        ResolveReferences();
    }

    void ResolveReferences()
    {
        if (playerLockOn == null)
        {
            var player = GameObject.Find("Archangel");
            if (player != null)
                playerLockOn = player.GetComponent<PlayerLockOn>();
        }

        if (targetHealth == null && playerLockOn != null)
            targetHealth = playerLockOn.TargetHealth;
    }

    /// <summary>
    /// Actualiza ancho del fill y visibilidad según rango y vida.
    /// </summary>
    void LateUpdate()
    {
        ResolveReferences();

        if (fillRect == null)
            return;

        var show = targetHealth != null && targetHealth.IsAlive
            && playerLockOn != null && playerLockOn.IsInLockRange;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = show ? 1f : 0f;
            canvasGroup.blocksRaycasts = false;
        }

        if (!show)
            return;

        var normalized = Mathf.Clamp01(targetHealth.Normalized);
        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(normalized, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
    }
}
